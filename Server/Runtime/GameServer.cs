using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using Ledgefall.Netcode;
using Ledgefall.Simulation;

namespace Ledgefall.Server
{
    public sealed class ServerOptions
    {
        public int Port = Protocol.DefaultPort, MaxConnections = 400, MaxPerAddress = 8;
        /// <summary>New connections one address may open per ten seconds.</summary>
        public int MaxConnectsPerWindow = 30;
        public Func<long> Clock;
        public Action<string> Log = _ => { };
    }

    internal sealed class Session
    {
        public ulong Token;
        public string Name = "Player";
        public MessageChannel Channel;
        public IPAddress Address;
        public IPEndPoint Udp;
        public bool UseTcp, Greeted;
        public Room Room;
        public int Slot;
        public long LostAt, ConnectedAt, LastHeard;
        public int Budget = 40, Messages;
        public long LastAction;
        public bool Connected => Channel != null && Channel.Open;
    }

    /// <summary>
    /// Lobby and match host in one single-threaded loop. It owns rooms, runs the real simulation for every match,
    /// and is the only source of confirmed inputs and results. Clients never report hits, damage or winners.
    /// </summary>
    public sealed class GameServer : IDisposable
    {
        private const int ResumeWindowMs = 30000, IdleTimeoutMs = 20000, HelloTimeoutMs = 5000, LobbyIdleMs = 15 * 60000;
        private const int MaxMessagesPerSecond = 300, MaxWrongCodes = 20;

        /// <summary>Limits that must survive reconnecting, so they belong to the address and not the connection.</summary>
        private sealed class AddressRecord { public int Connects, WrongCodes; }

        private readonly ServerOptions _options;
        private readonly Func<long> _now;
        private readonly Socket _listener, _udp;
        private readonly List<Session> _sessions = new List<Session>();
        private readonly Dictionary<ulong, Session> _byToken = new Dictionary<ulong, Session>();
        private readonly Dictionary<string, Room> _rooms = new Dictionary<string, Room>();
        private readonly byte[] _buffer = new byte[2048];
        private readonly Dictionary<IPAddress, AddressRecord> _addresses = new Dictionary<IPAddress, AddressRecord>();
        private long _lastRefill, _lastWindow;

        public int Port { get; }
        public int RoomCount => _rooms.Count;
        public int SessionCount => _sessions.Count;

        public GameServer(ServerOptions options)
        {
            _options = options;
            var sw = System.Diagnostics.Stopwatch.StartNew();
            _now = options.Clock ?? (() => sw.ElapsedMilliseconds);
            _listener = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp) { Blocking = false };
            _listener.Bind(new IPEndPoint(IPAddress.Any, options.Port));
            _listener.Listen(64);
            Port = ((IPEndPoint)_listener.LocalEndPoint).Port;
            _udp = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp) { Blocking = false };
            _udp.Bind(new IPEndPoint(IPAddress.Any, Port));
        }

        /// <summary>One pass over all sockets and rooms. Call about once per millisecond.</summary>
        public void Poll()
        {
            long now = _now();
            Accept(now);
            if (now - _lastRefill > 1000)
            {
                _lastRefill = now;
                foreach (var s in _sessions) { s.Budget = Math.Min(40, s.Budget + 15); s.Messages = 0; }
            }
            if (now - _lastWindow > 10000)
            {
                _lastWindow = now;
                foreach (var a in _addresses.ToArray())
                {
                    a.Value.Connects = 0;
                    a.Value.WrongCodes = Math.Max(0, a.Value.WrongCodes - 5);
                    if (a.Value.WrongCodes == 0) _addresses.Remove(a.Key); // Keeps the table from growing for ever.
                }
            }
            foreach (var s in _sessions.ToArray())
            {
                if (s.Channel == null) { if (now - s.LostAt > ResumeWindowMs) Remove(s); continue; }
                s.Channel.Poll(m =>
                {
                    s.LastHeard = now;
                    if (++s.Messages > MaxMessagesPerSecond) { s.Channel?.Dispose(); return; }
                    try { Handle(s, m); }
                    catch (Exception e)
                    {
                        // One bad message costs its sender the connection, never everyone else the server.
                        if (!(e is IOException || e is FormatException)) _options.Log("rejected message: " + e.GetType().Name + " " + e.Message);
                        s.Channel?.Dispose();
                    }
                });
                bool parked = s.Greeted && s.Room?.Match == null && now - s.LastAction > LobbyIdleMs;
                bool silent = parked || now - s.LastHeard > IdleTimeoutMs || !s.Greeted && now - s.ConnectedAt > HelloTimeoutMs;
                if (s.Channel != null && silent) s.Channel.Dispose();
                if (s.Channel == null || s.Channel.Open) continue;
                s.Channel = null;
                s.Udp = null;
                s.LostAt = now;
                // Only seats in a running match are worth holding for a reconnect.
                if (s.Room?.Match == null) Remove(s);
                else s.Room.Broadcast();
            }
            ReceiveUdp(now);
            foreach (var room in _rooms.Values.ToArray())
            {
                try { room.Match?.Update(now, SendDatagram); }
                catch (Exception e)
                {
                    _options.Log($"{room.Info.Code}: match stopped after an error: {e}");
                    room.MatchFinished();
                }
            }
        }

        private void Accept(long now)
        {
            while (_listener.Poll(0, SelectMode.SelectRead))
            {
                Socket socket = null;
                try
                {
                    socket = _listener.Accept();
                    var address = ((IPEndPoint)socket.RemoteEndPoint).Address;
                    bool refuse = ++Record(address).Connects > _options.MaxConnectsPerWindow || _sessions.Count >= _options.MaxConnections
                        || _sessions.Count(s => address.Equals(s.Address)) >= _options.MaxPerAddress;
                    if (refuse) { socket.Close(); continue; }
                    _sessions.Add(new Session { Channel = new MessageChannel(socket), Address = address, ConnectedAt = now, LastHeard = now, LastAction = now });
                }
                catch (Exception e) when (e is SocketException || e is ObjectDisposedException) { socket?.Close(); } // Gone before we looked.
            }
        }

        private AddressRecord Record(IPAddress a)
        {
            if (!_addresses.TryGetValue(a, out var r)) _addresses[a] = r = new AddressRecord();
            return r;
        }

        private void Remove(Session s)
        {
            Leave(s);
            s.Channel?.Dispose();
            _byToken.Remove(s.Token);
            _sessions.Remove(s);
        }

        private static void SendError(Session s, NetError e, string text) =>
            s.Channel?.Send(Protocol.Message(Msg.Error, w => { w.Write((byte)e); w.Write(text); }));

        private void Handle(Session s, byte[] data)
        {
            var r = new BinaryReader(new MemoryStream(data));
            var type = (Msg)r.ReadByte();
            if (!s.Greeted)
            {
                if (type != Msg.Hello) { s.Channel?.Dispose(); return; }
                Greet(s, r);
                return;
            }
            if (type == Msg.Datagram)
            {
                var bytes = r.ReadBytes(Protocol.MaxDatagram);
                var p = ClientPacket.Parse(bytes, bytes.Length);
                if (p != null && p.Token == s.Token) { s.UseTcp = true; s.Room?.Match?.Receive(s.Slot, p); }
                return;
            }
            if (type == Msg.Ping) { int t = r.ReadInt32(); s.Channel.Send(Protocol.Message(Msg.Pong, w => w.Write(t))); return; }
            if (--s.Budget < 0) { SendError(s, NetError.TooManyRequests, "Slow down a little."); return; }

            s.LastAction = _now();
            var room = s.Room;
            switch (type)
            {
                case Msg.CreateRoom:
                {
                    bool isPublic = r.ReadBoolean();
                    int fill = Math.Min(9, (int)r.ReadByte());
                    var rules = ReadRules(r);
                    Leave(s);
                    Join(s, NewRoom(rules, isPublic, fill));
                    break;
                }
                case Msg.JoinRoom:
                {
                    string code = r.ReadString();
                    var record = Record(s.Address);
                    if (record.WrongCodes >= MaxWrongCodes) { SendError(s, NetError.TooManyRequests, "Too many wrong codes. Wait a moment."); break; }
                    if (!_rooms.TryGetValue(code, out var target)) { record.WrongCodes++; SendError(s, NetError.RoomNotFound, "No room uses that code."); break; }
                    if (target.Match != null) { SendError(s, NetError.MatchInProgress, "That room is in a match. Try again when it ends."); break; }
                    if (target.FreeSlot() < 0) { SendError(s, NetError.RoomFull, "That room is full."); break; }
                    Leave(s);
                    Join(s, target);
                    break;
                }
                case Msg.QuickMatch:
                {
                    var rules = ReadRules(r);
                    Leave(s);
                    var open = _rooms.Values.FirstOrDefault(x => x.Info.Public && x.Match == null && x.FreeSlot() >= 0 && x.Info.Rules.IsCoop == rules.IsCoop && x.Info.Rules.Mode == rules.Mode);
                    Join(s, open ?? NewRoom(rules, true, 0));
                    break;
                }
                case Msg.LeaveRoom:
                    Leave(s);
                    s.Channel.Send(Protocol.Message(Msg.LeftRoom));
                    break;
                case Msg.SetPick:
                    if (room == null || room.Match != null) break;
                    var me = room.Info.Members[s.Slot];
                    me.Fighter = Math.Min((int)r.ReadByte(), Content.PlayableCount - 1);
                    me.Palette = Math.Min((int)r.ReadByte(), 3);
                    me.Team = Math.Min((int)r.ReadByte(), 3);
                    room.Broadcast();
                    break;
                case Msg.SetReady:
                    if (room == null || room.Match != null) break;
                    room.Info.Members[s.Slot].Ready = r.ReadBoolean();
                    room.Broadcast();
                    room.TryStart(_now(), _options.Log);
                    break;
                case Msg.SetRules:
                    if (room == null || room.Match != null || room.Info.Host != s.Slot) break;
                    room.Info.CpuFill = Math.Min(9, (int)r.ReadByte());
                    room.Info.Rules = ReadRules(r);
                    foreach (var m in room.Info.Members) m.Ready = false; // Nobody is bound to rules they have not seen.
                    room.Broadcast();
                    break;
                case Msg.NeedSnapshot:
                    room?.Match?.RequestSnapshot(s.Slot);
                    break;
                default:
                    s.Channel.Dispose();
                    break;
            }
        }

        private static MatchConfig ReadRules(BinaryReader r)
        {
            var c = MatchConfig.FromBytes(Protocol.ReadBlob(r, 4096));
            if (c.Mode == MatchMode.Training) c.Mode = MatchMode.Stock;
            c.Slots = new SlotConfig[MatchConfig.PlayerSlots];
            return c;
        }

        private void Greet(Session s, BinaryReader r)
        {
            int version = r.ReadInt32();
            uint fingerprint = r.ReadUInt32();
            string name = Protocol.CleanName(r.ReadString());
            ulong token = r.ReadUInt64();
            if (version != Protocol.Version || fingerprint != Protocol.Fingerprint)
            {
                SendError(s, NetError.VersionMismatch, "This server runs a different game version. Update the game to play online.");
                return;
            }
            // Resume: hand the held seat to this connection.
            if (token != 0 && _byToken.TryGetValue(token, out var old) && old != s && old.Room?.Match != null)
            {
                old.Channel?.Dispose();
                old.Channel = s.Channel;
                old.Address = s.Address;
                old.Udp = null;
                old.UseTcp = false;
                old.LastHeard = _now();
                s.Channel = null;
                _sessions.Remove(s);
                old.Channel.Send(Protocol.Message(Msg.Welcome, w => { w.Write(old.Token); w.Write(true); }));
                old.Room.Broadcast();
                old.Room.Match.Rejoin(old.Slot);
                _options.Log($"{old.Room.Info.Code}: {old.Name} reconnected");
                return;
            }
            var bytes = new byte[8];
            using (var rng = RandomNumberGenerator.Create()) rng.GetBytes(bytes);
            s.Token = BitConverter.ToUInt64(bytes, 0) | 1;
            s.Name = name;
            s.Greeted = true;
            _byToken[s.Token] = s;
            s.Channel.Send(Protocol.Message(Msg.Welcome, w => { w.Write(s.Token); w.Write(false); }));
        }

        private Room NewRoom(MatchConfig rules, bool isPublic, int fill)
        {
            string code;
            do
            {
                var bytes = new byte[Protocol.CodeLength];
                using (var rng = RandomNumberGenerator.Create()) rng.GetBytes(bytes);
                code = new string(bytes.Select(b => Protocol.CodeAlphabet[b % Protocol.CodeAlphabet.Length]).ToArray());
            } while (_rooms.ContainsKey(code));
            var room = new Room { Info = new RoomInfo { Code = code, Public = isPublic, CpuFill = fill, Rules = rules } };
            _rooms[code] = room;
            _options.Log($"{code}: room opened ({rules.Mode}{(isPublic ? ", public" : "")})");
            return room;
        }

        /// <summary>Two people in a room never share a name, however similar the letter case.</summary>
        private static string UniqueName(Room room, string name)
        {
            string candidate = name;
            for (int n = 2; room.Info.Members.Any(m => m.Present && string.Equals(m.Name, candidate, StringComparison.OrdinalIgnoreCase)); n++) candidate = name + " " + n;
            return candidate;
        }

        private static void Join(Session s, Room room)
        {
            int slot = room.FreeSlot();
            s.Room = room;
            s.Slot = slot;
            room.Seats[slot] = s;
            room.Info.Members[slot] = new RoomMember { Present = true, Connected = true, Name = UniqueName(room, s.Name), Fighter = slot, Team = slot };
            if (room.Seats.Count(x => x != null) == 1) room.Info.Host = slot;
            room.Broadcast();
        }

        private void Leave(Session s)
        {
            var room = s.Room;
            if (room == null) return;
            s.Room = null;
            room.Seats[s.Slot] = null;
            room.Info.Members[s.Slot] = new RoomMember();
            if (room.Seats.All(x => x == null))
            {
                _rooms.Remove(room.Info.Code);
                _options.Log($"{room.Info.Code}: room closed");
                return;
            }
            if (room.Info.Host == s.Slot) room.Info.Host = Array.FindIndex(room.Seats, x => x != null);
            room.Broadcast();
            room.TryStart(_now(), _options.Log);
        }

        // ---- Match datagrams ----
        private void ReceiveUdp(long now)
        {
            for (int i = 0; i < 4000; i++)
            {
                EndPoint from = new IPEndPoint(IPAddress.Any, 0);
                int n;
                try
                {
                    if (_udp.Available == 0) return;
                    n = _udp.ReceiveFrom(_buffer, ref from);
                }
                catch (SocketException) { continue; } // An ICMP reject from a player who left.
                var p = ClientPacket.Parse(_buffer, n);
                if (p == null || !_byToken.TryGetValue(p.Token, out var s) || s.Room?.Match == null) continue;
                s.Udp = (IPEndPoint)from;
                s.UseTcp = false;
                s.LastHeard = now;
                s.Room.Match.Receive(s.Slot, p);
            }
        }

        private void SendDatagram(Session s, byte[] data)
        {
            if (!s.Connected) return;
            if (s.UseTcp) { s.Channel.Send(Protocol.Message(Msg.Datagram, w => w.Write(data))); return; }
            if (s.Udp == null) return;
            try { _udp.SendTo(data, s.Udp); }
            catch (SocketException) { }
        }

        public void Dispose()
        {
            foreach (var s in _sessions) s.Channel?.Dispose();
            _listener.Close();
            _udp.Close();
        }
    }
}
