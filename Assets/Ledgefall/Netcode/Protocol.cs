using System;
using System.IO;
using System.Text;
using Ledgefall.Simulation;

namespace Ledgefall.Netcode
{
    /// <summary>Message ids on the reliable (TCP) channel.</summary>
    public enum Msg : byte
    {
        // Client to server
        Hello = 1, CreateRoom, JoinRoom, QuickMatch, LeaveRoom, SetPick, SetReady, SetRules, NeedSnapshot, Ping,
        // Server to client
        Welcome = 64, Error, RoomState, LeftRoom, MatchStart, Snapshot, MatchEnd, Pong,
        // Either way: a match datagram carried over TCP when UDP is blocked
        Datagram = 128
    }

    public enum NetError : byte { None, VersionMismatch, RoomNotFound, RoomFull, MatchInProgress, ServerFull, TooManyRequests, BadRequest, SessionExpired }

    public static class Protocol
    {
        /// <summary>Raise when the wire format changes. Gameplay changes are caught by <see cref="Fingerprint"/>.</summary>
        public const int Version = 2;
        public const int DefaultPort = 7777;
        public const int MaxMessage = 32 * 1024, MaxDatagram = 1200;
        public const ushort DatagramMagic = 0x4C46;
        public const int CodeLength = 5;
        /// <summary>No 0/O or 1/I/L, so codes survive being read aloud.</summary>
        public const string CodeAlphabet = "ABCDEFGHJKMNPQRSTUVWXYZ23456789";

        private static uint _fingerprint;

        /// <summary>
        /// Hash of all gameplay data plus the result of a short reference match. Two builds can only play
        /// together when this matches, because rollback needs identical simulations.
        /// </summary>
        public static uint Fingerprint
        {
            get
            {
                if (_fingerprint != 0) return _fingerprint;
                var io = StateIO.Writer();
                void Add(int v) => io.I(ref v);
                foreach (var f in Content.Fighters)
                {
                    Add(f.Weight); Add(f.RunSpeed); Add(f.GroundAccel); Add(f.AirSpeed); Add(f.AirAccel); Add(f.Gravity); Add(f.FallSpeed); Add(f.FastFall);
                    Add(f.JumpSpeed); Add(f.DoubleJumpSpeed); Add(f.AirJumps); Add(f.HalfWidth); Add(f.Height);
                    foreach (var m in f.Moves)
                    {
                        if (m == null) { Add(-1); continue; }
                        Add(m.Total); Add(m.LandLag); Add(m.ChargeFrame); Add(m.ArmorStart); Add(m.ArmorEnd); Add(m.ArmorLimit); Add(m.InvulnStart); Add(m.InvulnEnd);
                        Add(m.CounterStart); Add(m.CounterEnd); Add(m.TeleportFrame); Add(m.TeleportDistance); Add(m.FloatStart); Add(m.FloatEnd);
                        Add(m.Unblockable ? 1 : 0); Add(m.Helpless ? 1 : 0); Add(m.OncePerAir ? 1 : 0); Add(m.ProjectileFrame); Add(m.ProjectileId); Add(m.ProjectileCount);
                        foreach (var h in m.Hitboxes) { Add(h.Start); Add(h.End); Add(h.X); Add(h.Y); Add(h.Radius); Add(h.Damage); Add(h.Angle); Add(h.Base); Add(h.Growth); Add(h.Group); }
                        foreach (var v in m.Motions) { Add(v.Frame); Add(v.VX); Add(v.VY); }
                    }
                }
                foreach (var p in Content.Projectiles) { Add(p.Radius); Add(p.SpeedX); Add(p.SpeedY); Add(p.Gravity); Add(p.Life); Add(p.Damage); Add(p.Angle); Add(p.Base); Add(p.Growth); Add(p.Ground ? 1 : 0); Add(p.SpawnX); Add(p.SpawnY); }
                foreach (var s in Content.Stages)
                {
                    Add(s.BlastLeft); Add(s.BlastRight); Add(s.BlastTop); Add(s.BlastBottom);
                    foreach (var p in s.Platforms) { Add(p.X1); Add(p.X2); Add(p.Top); Add(p.Bottom); Add(p.Solid ? 1 : 0); Add(p.MoveX); Add(p.MoveY); Add(p.Period); Add(p.Phase); }
                }
                var config = new MatchConfig { Stage = 2, Seed = 77 };
                for (int i = 0; i < 4; i++) config.Slots[i] = new SlotConfig { Active = true, Cpu = true, Fighter = i, Team = i, CpuLevel = 9 };
                var world = new World(config);
                for (int i = 0; i < 1200; i++) world.Step(null);
                Add(unchecked((int)world.Hash()));
                return _fingerprint = StateIO.Hash(io.ToArray()) | 1;
            }
        }

        public static string CleanName(string name, int max = 14)
        {
            var sb = new StringBuilder();
            foreach (char c in name ?? "")
                if (sb.Length < max && (char.IsLetterOrDigit(c) || c == ' ' || c == '-' || c == '_' || c == '.')) sb.Append(c);
            string s = sb.ToString().Trim();
            return s.Length == 0 ? "Player" : s;
        }

        public static byte[] Message(Msg type, Action<BinaryWriter> body = null)
        {
            using (var ms = new MemoryStream())
            using (var w = new BinaryWriter(ms))
            {
                w.Write((byte)type);
                body?.Invoke(w);
                w.Flush();
                return ms.ToArray();
            }
        }

        public static byte[] ReadBlob(BinaryReader r, int max)
        {
            int n = r.ReadUInt16();
            if (n > max) throw new FormatException("Blob too large.");
            var data = r.ReadBytes(n);
            if (data.Length != n) throw new EndOfStreamException();
            return data;
        }

        public static void WriteBlob(BinaryWriter w, byte[] data)
        {
            w.Write((ushort)data.Length);
            w.Write(data);
        }
    }

    public sealed class RoomMember
    {
        public bool Present, Ready, Connected;
        public string Name = "";
        public int Fighter, Palette, Team;
    }

    /// <summary>What everyone in a lobby sees. The rules travel as a MatchConfig whose slots are ignored.</summary>
    public sealed class RoomInfo
    {
        public string Code = "";
        public bool Public;
        public int Host, YourSlot;
        /// <summary>0 = leave empty seats empty, 1-9 = fill them with CPUs of this level.</summary>
        public int CpuFill;
        public MatchConfig Rules = new MatchConfig();
        public RoomMember[] Members = new RoomMember[MatchConfig.PlayerSlots];

        public RoomInfo() { for (int i = 0; i < Members.Length; i++) Members[i] = new RoomMember(); }

        public void Write(BinaryWriter w, int yourSlot)
        {
            w.Write(Code); w.Write(Public); w.Write((byte)Host); w.Write((byte)yourSlot); w.Write((byte)CpuFill);
            Protocol.WriteBlob(w, Rules.ToBytes());
            foreach (var m in Members)
            {
                w.Write(m.Present);
                if (!m.Present) continue;
                w.Write(m.Ready); w.Write(m.Connected); w.Write(m.Name);
                w.Write((byte)m.Fighter); w.Write((byte)m.Palette); w.Write((byte)m.Team);
            }
        }

        public static RoomInfo Read(BinaryReader r)
        {
            var i = new RoomInfo { Code = r.ReadString(), Public = r.ReadBoolean(), Host = r.ReadByte(), YourSlot = r.ReadByte(), CpuFill = r.ReadByte() };
            if (i.YourSlot >= MatchConfig.PlayerSlots || i.Host >= MatchConfig.PlayerSlots) throw new FormatException("Impossible seat.");
            i.Code = i.Code.Length > Protocol.CodeLength ? i.Code.Substring(0, Protocol.CodeLength) : i.Code;
            i.Rules = MatchConfig.FromBytes(Protocol.ReadBlob(r, 4096));
            foreach (var m in i.Members)
            {
                m.Present = r.ReadBoolean();
                if (!m.Present) continue;
                m.Ready = r.ReadBoolean(); m.Connected = r.ReadBoolean(); m.Name = Protocol.CleanName(r.ReadString(), 20);
                m.Fighter = Math.Min((int)r.ReadByte(), Content.PlayableCount - 1); m.Palette = Math.Min((int)r.ReadByte(), 3); m.Team = Math.Min((int)r.ReadByte(), 3);
            }
            return i;
        }
    }
}
