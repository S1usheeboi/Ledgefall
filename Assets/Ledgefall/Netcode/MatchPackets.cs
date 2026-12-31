using System;
using System.IO;
using Ledgefall.Simulation;

namespace Ledgefall.Netcode
{
    /// <summary>
    /// Unreliable match traffic. Each packet repeats everything the other side has not acknowledged, so lost
    /// packets repair themselves with no resend delay.
    /// </summary>
    public sealed class ClientPacket
    {
        public const int MaxInputs = 40;
        public ulong Token;
        public uint MatchId;
        public int AckFrame, SentAt, FirstFrame;
        public uint[] Inputs = new uint[0];

        public byte[] ToBytes()
        {
            using (var ms = new MemoryStream(64 + Inputs.Length * 4))
            using (var w = new BinaryWriter(ms))
            {
                w.Write(Protocol.DatagramMagic); w.Write(Token); w.Write(MatchId); w.Write(AckFrame); w.Write(SentAt); w.Write(FirstFrame);
                w.Write((byte)Inputs.Length);
                foreach (uint i in Inputs) w.Write(i);
                w.Flush();
                return ms.ToArray();
            }
        }

        public static ClientPacket Parse(byte[] data, int length)
        {
            if (length < 27) return null;
            using (var r = new BinaryReader(new MemoryStream(data, 0, length)))
            {
                if (r.ReadUInt16() != Protocol.DatagramMagic) return null;
                var p = new ClientPacket { Token = r.ReadUInt64(), MatchId = r.ReadUInt32(), AckFrame = r.ReadInt32(), SentAt = r.ReadInt32(), FirstFrame = r.ReadInt32() };
                int n = r.ReadByte();
                if (n > MaxInputs || length != 27 + n * 4) return null;
                p.Inputs = new uint[n];
                for (int i = 0; i < n; i++) p.Inputs[i] = r.ReadUInt32();
                return p;
            }
        }
    }

    public sealed class ServerPacket
    {
        public const int MaxFrames = 60;
        public uint MatchId;
        /// <summary>The frame the server's clock says it is now, and the client timestamp being echoed.</summary>
        public int ClockFrame, Echo;
        public int FirstFrame;
        public InputFrame[][] Frames = new InputFrame[0][];
        public int HashFrame = -1;
        public uint Hash;

        public byte[] ToBytes()
        {
            using (var ms = new MemoryStream(64 + Frames.Length * 16))
            using (var w = new BinaryWriter(ms))
            {
                w.Write(Protocol.DatagramMagic); w.Write(MatchId); w.Write(ClockFrame); w.Write(Echo); w.Write(HashFrame); w.Write(Hash); w.Write(FirstFrame);
                w.Write((byte)Frames.Length);
                foreach (var f in Frames) for (int i = 0; i < MatchConfig.PlayerSlots; i++) w.Write(f[i].Pack());
                w.Flush();
                return ms.ToArray();
            }
        }

        public static ServerPacket Parse(byte[] data, int length)
        {
            if (length < 27) return null;
            using (var r = new BinaryReader(new MemoryStream(data, 0, length)))
            {
                if (r.ReadUInt16() != Protocol.DatagramMagic) return null;
                var p = new ServerPacket { MatchId = r.ReadUInt32(), ClockFrame = r.ReadInt32(), Echo = r.ReadInt32(), HashFrame = r.ReadInt32(), Hash = r.ReadUInt32(), FirstFrame = r.ReadInt32() };
                int n = r.ReadByte();
                if (n > MaxFrames || length != 27 + n * 16) return null;
                p.Frames = new InputFrame[n][];
                for (int f = 0; f < n; f++)
                {
                    p.Frames[f] = new InputFrame[MatchConfig.PlayerSlots];
                    for (int i = 0; i < MatchConfig.PlayerSlots; i++) p.Frames[f][i] = InputFrame.Unpack(r.ReadUInt32());
                }
                return p;
            }
        }
    }
}
