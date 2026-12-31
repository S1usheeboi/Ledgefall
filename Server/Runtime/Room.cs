using System;
using System.Linq;
using Ledgefall.Netcode;
using Ledgefall.Simulation;

namespace Ledgefall.Server
{
    internal sealed class Room
    {
        private static uint _nextMatchId = 1;
        public RoomInfo Info;
        public readonly Session[] Seats = new Session[MatchConfig.PlayerSlots];
        public ServerMatch Match;

        public int FreeSlot() => Array.FindIndex(Seats, s => s == null);

        public void Broadcast()
        {
            for (int i = 0; i < Seats.Length; i++) if (Seats[i] != null) Info.Members[i].Connected = Seats[i].Connected;
            foreach (var s in Seats)
                if (s != null && s.Connected) s.Channel.Send(Protocol.Message(Msg.RoomState, w => Info.Write(w, s.Slot)));
        }

        /// <summary>Starts once everyone present is ready and there is someone to fight.</summary>
        public void TryStart(long now, Action<string> log)
        {
            if (Match != null) return;
            int humans = Seats.Count(s => s != null);
            if (humans == 0 || Info.Members.Any(m => m.Present && !m.Ready)) return;
            bool coop = Info.Rules.IsCoop;
            if (humans < 2 && Info.CpuFill == 0) return;

            var config = MatchConfig.FromBytes(Info.Rules.ToBytes());
            config.Seed = (uint)System.Security.Cryptography.RandomNumberGenerator.GetInt32(1, int.MaxValue);
            for (int i = 0; i < Seats.Length; i++)
            {
                var m = Info.Members[i];
                if (m.Present) config.Slots[i] = new SlotConfig { Active = true, Fighter = m.Fighter, Palette = m.Palette, Team = m.Team, CpuLevel = 6 };
                else if (Info.CpuFill > 0) config.Slots[i] = new SlotConfig { Active = true, Cpu = true, Fighter = (int)((config.Seed >> i * 4) % Content.PlayableCount), Palette = i, Team = i, CpuLevel = Info.CpuFill };
            }
            // Everyone on one team would end instantly, so spread them out.
            if (!coop && config.Slots.Where(s => s.Active).Select(s => s.Team).Distinct().Count() < 2)
                for (int i = 0; i < Seats.Length; i++) config.Slots[i].Team = i;

            Match = new ServerMatch(this, _nextMatchId++, config, now, log);
        }

        public void MatchFinished()
        {
            Match = null;
            for (int i = 0; i < Seats.Length; i++) Info.Members[i].Ready = false;
            Broadcast();
        }
    }

    /// <summary>
    /// Authoritative match. Collects inputs, fixes each frame's inputs once everyone's have arrived (or time runs
    /// out), steps the real simulation, and sends the confirmed inputs back.
    /// </summary>
    internal sealed class ServerMatch
    {
        /// <summary>How long the server waits for a late input before going on without it.</summary>
        private const int GraceFrames = 9;
        private const int History = 1024, HashEvery = 30, TakeoverAfter = 90, LingerFrames = 150;

        private sealed class Seat
        {
            public readonly uint[] Inputs = new uint[History];
            public readonly int[] Frames = new int[History];
            public InputFrame Last;
            public int Ack, Echo, Missed;
            public readonly InputAudit Audit = new InputAudit();
            public bool WantsSnapshot;
            public long SnapshotAt = -10000;
        }

        private readonly Room _room;
        private readonly uint _id;
        private readonly long _start;
        private readonly World _world;
        private readonly Seat[] _seats = new Seat[MatchConfig.PlayerSlots];
        private readonly InputFrame[][] _confirmed = new InputFrame[History][];
        private readonly Action<string> _log;
        private int _hashFrame = -1, _finishedAt = -1, _lastClock = -1;
        private uint _hash;

        public ServerMatch(Room room, uint id, MatchConfig config, long now, Action<string> log)
        {
            _room = room;
            _id = id;
            _start = now;
            _log = log;
            _world = new World(config);
            for (int i = 0; i < _confirmed.Length; i++) _confirmed[i] = new InputFrame[MatchConfig.PlayerSlots];
            for (int i = 0; i < _seats.Length; i++)
                if (room.Seats[i] != null) { _seats[i] = new Seat(); SendStart(i); }
            log($"{room.Info.Code}: match {id} started, {room.Seats.Count(s => s != null)} players");
        }

        private void SendStart(int slot)
        {
            var bytes = _world.Config.ToBytes();
            _room.Seats[slot].Channel?.Send(Protocol.Message(Msg.MatchStart, w => { w.Write(_id); w.Write((byte)slot); Protocol.WriteBlob(w, bytes); }));
        }

        public void Rejoin(int slot)
        {
            SendStart(slot);
            _seats[slot].SnapshotAt = -10000;
            _seats[slot].WantsSnapshot = true;
        }

        public void RequestSnapshot(int slot) => _seats[slot].WantsSnapshot = true;

        public void Receive(int slot, ClientPacket p)
        {
            var seat = _seats[slot];
            if (seat == null || p.MatchId != _id) return;
            if (p.AckFrame <= _world.Frame) seat.Ack = Math.Max(seat.Ack, p.AckFrame);
            seat.Echo = p.SentAt;
            for (int i = 0; i < p.Inputs.Length; i++)
            {
                long frame = (long)p.FirstFrame + i;
                // Decided frames cannot be rewritten, and nobody may queue up far into the future.
                if (frame <= _world.Frame || frame > _world.Frame + 120) continue;
                int k = (int)(frame % History);
                if (seat.Frames[k] == frame) continue;
                seat.Frames[k] = (int)frame;
                seat.Inputs[k] = p.Inputs[i] & 0x7FFFFFFF; // Only the server may set the CPU takeover bit.
            }
        }

        public void Update(long now, Action<Session, byte[]> send)
        {
            int clock = (int)((now - _start) * World.Fps / 1000);
            while (_world.Frame < clock + 30 && TryAdvance(clock)) { }
            if (clock == _lastClock) return;
            _lastClock = clock;

            for (int i = 0; i < _seats.Length; i++)
            {
                var session = _room.Seats[i];
                var seat = _seats[i];
                if (seat == null || session == null || !session.Connected) continue;
                if ((seat.WantsSnapshot || _world.Frame - seat.Ack > 400) && now - seat.SnapshotAt > 1000) SendSnapshot(i, now);
                SendFrames(session, seat, clock, send);
            }

            bool deserted = _room.Seats.All(s => s == null || !s.Connected);
            if (deserted && _finishedAt < 0 && _world.Phase != Phase.Finished) return; // Held seats time out in GameServer.
            if (_world.Phase == Phase.Finished && _finishedAt < 0) _finishedAt = clock;
            if (_finishedAt >= 0 && clock > _finishedAt + LingerFrames) End();
        }

        private bool TryAdvance(int clock)
        {
            int next = _world.Frame + 1;
            bool late = clock >= next + GraceFrames;
            for (int i = 0; i < _seats.Length && !late; i++)
                if (_seats[i] != null && _room.Seats[i] != null && _room.Seats[i].Connected && _seats[i].Missed < TakeoverAfter && _seats[i].Frames[next % History] != next) return false;
            if (!late && next > clock + 20) return false;

            var inputs = _confirmed[next % History];
            for (int i = 0; i < _seats.Length; i++)
            {
                inputs[i] = default;
                var seat = _seats[i];
                if (seat == null) continue;
                if (seat.Frames[next % History] == next && _room.Seats[i] != null)
                {
                    inputs[i] = seat.Last = InputFrame.Unpack(seat.Inputs[next % History]);
                    seat.Audit.Frame(inputs[i]);
                    seat.Missed = 0;
                }
                else
                {
                    seat.Missed++;
                    seat.Audit.Late++;
                    // Brief gaps repeat the last input; longer ones hand the fighter to the AI until the player is back.
                    inputs[i] = seat.Missed < 12 ? seat.Last : new InputFrame(0, 0, seat.Missed < TakeoverAfter ? Buttons.None : Buttons.CpuTakeover);
                }
            }
            _world.Step(inputs);
            foreach (var e in _world.Events) if (e.Slot >= 0 && e.Slot < _seats.Length) _seats[e.Slot]?.Audit.Event(e.Type);
            if (_world.Frame % HashEvery == 0) { _hashFrame = _world.Frame; _hash = _world.Hash(); }
            return true;
        }

        private void SendFrames(Session session, Seat seat, int clock, Action<Session, byte[]> send)
        {
            int first = seat.Ack + 1, count = Math.Min(ServerPacket.MaxFrames, _world.Frame - seat.Ack);
            if (count < 0 || _world.Frame - first >= History) return;
            var p = new ServerPacket { MatchId = _id, ClockFrame = clock, Echo = seat.Echo, FirstFrame = first, Frames = new InputFrame[count][], HashFrame = _hashFrame, Hash = _hash };
            for (int i = 0; i < count; i++) p.Frames[i] = _confirmed[(first + i) % History];
            send(session, p.ToBytes());
        }

        private void SendSnapshot(int slot, long now)
        {
            var seat = _seats[slot];
            seat.WantsSnapshot = false;
            seat.SnapshotAt = now;
            seat.Ack = _world.Frame;
            var state = _world.Save();
            int frame = _world.Frame;
            _room.Seats[slot].Channel.Send(Protocol.Message(Msg.Snapshot, w => { w.Write(_id); w.Write(frame); Protocol.WriteBlob(w, state); }));
        }

        private void End()
        {
            _log($"{_room.Info.Code}: match {_id} finished, team {_world.WinnerTeam} won");
            for (int i = 0; i < _seats.Length; i++)
            {
                string note = _seats[i]?.Audit.Review();
                if (note != null) _log($"{_room.Info.Code}: review match {_id} seat {i} ({_room.Info.Members[i].Name}): {note}");
            }
            foreach (var s in _room.Seats)
                if (s != null && s.Connected) s.Channel.Send(Protocol.Message(Msg.MatchEnd, w => w.Write(_id)));
            _room.MatchFinished();
        }
    }
}
