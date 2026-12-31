using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Sockets;
using System.Threading;
using Ledgefall.Netcode;
using Ledgefall.Server;
using Ledgefall.Simulation;
using NUnit.Framework;

namespace Ledgefall.Tests
{
    /// <summary>A hand-written client that can break every rule of the protocol.</summary>
    internal sealed class HostileClient : IDisposable
    {
        public readonly Socket Tcp = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
        public readonly Socket Udp = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
        public readonly List<byte[]> Inbox = new List<byte[]>();
        public ulong Token;
        private readonly NetLab _lab;
        private readonly MemoryStream _in = new MemoryStream();

        public HostileClient(NetLab lab, string name = "Mallory", ulong token = 0, bool greet = true)
        {
            _lab = lab;
            Tcp.Connect("127.0.0.1", lab.Server.Port);
            Tcp.Blocking = false;
            Udp.Connect("127.0.0.1", lab.Server.Port);
            if (!greet) return;
            Send(Msg.Hello, w => { w.Write(Protocol.Version); w.Write(Protocol.Fingerprint); w.Write(name); w.Write(token); });
            lab.Until(() => { Pump(); return Has(Msg.Welcome) || Closed; });
            var hello = Inbox.FirstOrDefault(m => m[0] == (byte)Msg.Welcome);
            if (hello != null) Token = BitConverter.ToUInt64(hello, 1);
        }

        public bool Closed { get; private set; }
        public bool Has(Msg m) => Inbox.Any(x => x[0] == (byte)m);

        public bool Send(Msg type, Action<BinaryWriter> body = null) => Raw(Protocol.Message(type, body));
        public bool Raw(byte[] message)
        {
            var framed = BitConverter.GetBytes(message.Length).Concat(message).ToArray();
            int n = Tcp.Send(framed, 0, framed.Length, SocketFlags.None, out var e);
            if (e != SocketError.Success && e != SocketError.WouldBlock) Closed = true;
            return n == framed.Length;
        }

        public void Pump()
        {
            var b = new byte[65536];
            while (true)
            {
                int n = Tcp.Receive(b, 0, b.Length, SocketFlags.None, out var e);
                if (e == SocketError.WouldBlock) break;
                if (n == 0 || e != SocketError.Success) { Closed = true; break; }
                _in.Write(b, 0, n);
            }
            var all = _in.ToArray();
            int p = 0;
            while (all.Length - p >= 4 && all.Length - p - 4 >= BitConverter.ToInt32(all, p)) { int len = BitConverter.ToInt32(all, p); Inbox.Add(all.Skip(p + 4).Take(len).ToArray()); p += 4 + len; }
            _in.SetLength(0);
            _in.Write(all, p, all.Length - p);
        }

        public void Dispose() { Tcp.Close(); Udp.Close(); }
    }

    /// <summary>Attacks on a real server over real sockets. Every one must leave honest players unaffected.</summary>
    public class AttackTests
    {
        private static void StillServes(NetLab lab)
        {
            var a = lab.Add("Honest" + lab.Clients.Count);
            a.CreateRoom(new MatchConfig(), false, 0);
            Assert.IsTrue(lab.Until(() => a.Room != null), "server stopped serving honest players");
        }

        [Test] public void MalformedMessagesNeverStopTheServer()
        {
            using var lab = new NetLab();
            var random = new Random(11);
            for (int round = 0; round < 150; round++)
            {
                using var m = new HostileClient(lab);
                for (int i = 0; i < 12; i++)
                {
                    var body = new byte[random.Next(0, 220)];
                    random.NextBytes(body);
                    var types = new[] { Msg.CreateRoom, Msg.JoinRoom, Msg.QuickMatch, Msg.LeaveRoom, Msg.SetPick, Msg.SetReady, Msg.SetRules, Msg.NeedSnapshot, Msg.Ping, Msg.Datagram, Msg.Hello, (Msg)random.Next(256) };
                    m.Raw(new[] { (byte)types[random.Next(types.Length)] }.Concat(body).ToArray());
                }
                lab.Ms(3);
            }
            StillServes(lab);
        }

        [Test] public void MutatedValidMessagesNeverStopTheServer()
        {
            using var lab = new NetLab();
            var random = new Random(12);
            var rules = new MatchConfig().ToBytes();
            for (int round = 0; round < 200; round++)
            {
                using var m = new HostileClient(lab);
                var create = Protocol.Message(Msg.CreateRoom, w => { w.Write(true); w.Write((byte)9); Protocol.WriteBlob(w, rules); });
                for (int k = 0; k < 1 + round % 6; k++) create[random.Next(1, create.Length)] = (byte)random.Next(256);
                m.Raw(create);
                m.Send(Msg.SetPick, w => { w.Write((byte)random.Next(256)); w.Write((byte)random.Next(256)); w.Write((byte)random.Next(256)); });
                m.Send(Msg.SetReady, w => w.Write(true));
                lab.Ms(40);
            }
            lab.Ms(35000); // Seats held for the attacker's dropped matches expire.
            Assert.IsFalse(lab.Log.Any(l => l.Contains("error") || l.Contains("rejected message")), string.Join("\n", lab.Log.Where(l => l.Contains("error") || l.Contains("rejected")).Take(3)));
            StillServes(lab);
        }

        [Test] public void ConnectAndResetFloodIsSurvived()
        {
            using var lab = new NetLab();
            for (int i = 0; i < 300; i++)
            {
                var s = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp) { LingerState = new LingerOption(true, 0) };
                s.Connect("127.0.0.1", lab.Server.Port);
                s.Close(); // Reset before the server gets to accept it.
                if (i % 10 == 0) lab.Ms(1);
            }
            lab.Ms(15000);
            StillServes(lab);
        }

        [Test] public void OneFloodingClientCannotStarveOthers()
        {
            using var lab = new NetLab();
            var honest = lab.Add("Honest");
            using var m = new HostileClient(lab);
            bool stop = false;
            var ping = Protocol.Message(Msg.Ping, w => w.Write(1));
            var burst = Enumerable.Range(0, 2000).SelectMany(_ => BitConverter.GetBytes(ping.Length).Concat(ping)).ToArray();
            var flood = new Thread(() => { m.Tcp.Blocking = true; try { while (!Volatile.Read(ref stop)) { m.Tcp.Send(burst); if (m.Tcp.Available > 0) m.Tcp.Receive(new byte[65536]); } } catch (SocketException) { } catch (ObjectDisposedException) { } });
            flood.Start();
            long worst = 0;
            try
            {
                for (int i = 0; i < 300; i++)
                {
                    var t = System.Diagnostics.Stopwatch.StartNew();
                    lab.Now += 5;
                    lab.Server.Poll();
                    worst = Math.Max(worst, t.ElapsedMilliseconds);
                }
            }
            finally { Volatile.Write(ref stop, true); m.Dispose(); flood.Join(2000); }
            Console.WriteLine($"        worst server pause {worst} ms");
            Assert.Less(worst, 100L, "one client held the whole server");
            Assert.AreEqual(NetState.Online, honest.State);
        }

        [Test] public void ForgedAndReplayedPacketsChangeNothing()
        {
            using var lab = new NetLab();
            lab.Add("A"); lab.Add("B");
            lab.StartPrivate(new MatchConfig { Stocks = 9 });
            lab.Ms(3500);
            using var m = new HostileClient(lab);
            var random = new Random(3);
            for (int i = 0; i < 2000; i++)
            {
                // Guessed token, then the attacker's own valid token, which owns no seat.
                var p = new ClientPacket { Token = i % 2 == 0 ? (ulong)random.Next() | 1 : m.Token, MatchId = (uint)(i % 50), AckFrame = random.Next(-9, 99999), FirstFrame = random.Next(), Inputs = new uint[] { 0xFFFFFFFF, 0xFFFFFFFF } };
                m.Udp.Send(p.ToBytes(), SocketFlags.None, out _);
                if (i % 50 == 0) { lab.Ms(20); lab.AssertHealthy(); }
            }
            Assert.IsTrue(lab.Clients.All(c => c.Match.World.Fighters.Take(2).All(f => f.DamageDealt == 0)), "a forged input reached the match");
        }

        [Test] public void CheatingInputsAreBoundByTheRules()
        {
            // A modified client may send any input bits it likes. The server's simulation decides what they do.
            using var lab = new NetLab();
            lab.Add("A"); lab.Add("Cheat");
            var random = new Random(7);
            lab.Input[1] = _ => InputFrame.Unpack((uint)random.Next() * 2);
            lab.StartPrivate(new MatchConfig { Stocks = 9, Stage = 1 });
            int lastX = int.MinValue;
            for (int i = 0; i < 800; i++)
            {
                lab.Ms(17);
                lab.AssertHealthy();
                var f = lab.Clients[0].Match.World.Fighters[1];
                Assert.IsFalse(f.Prev.Has(Buttons.CpuTakeover), "a client set the server-only bit");
                Assert.IsTrue(f.JumpsLeft <= f.Def.AirJumps + 1, "extra jumps");
                lastX = f.X;
            }
        }

        [Test] public void StolenSeatNeedsTheExactToken()
        {
            using var lab = new NetLab();
            lab.Add("A"); lab.Add("B");
            lab.StartPrivate(new MatchConfig());
            using var m = new HostileClient(lab, "B", 123456789);
            m.Pump();
            Assert.IsFalse(m.Has(Msg.MatchStart));
            Assert.IsFalse(m.Inbox.First(x => x[0] == (byte)Msg.Welcome)[9] != 0, "resumed with a wrong token");
        }

        [Test] public void NamesCannotBeImpersonatedInARoom()
        {
            using var lab = new NetLab();
            var a = lab.Add("Ana"); var b = lab.Add("Ana");
            a.CreateRoom(new MatchConfig(), false, 0);
            lab.Until(() => a.Room != null);
            b.JoinRoom(a.Room.Code);
            Assert.IsTrue(lab.Until(() => a.Room.Members[1].Present));
            Assert.AreNotEqual(a.Room.Members[0].Name, a.Room.Members[1].Name);
        }

        [Test] public void RoomCodesCannotBeGuessedQuickly()
        {
            using var lab = new NetLab(strict: true);
            int answered = 0;
            for (int c = 0; c < 60; c++) // Reconnecting must not buy fresh guesses.
            {
                HostileClient m;
                try { m = new HostileClient(lab, "G"); } catch (SocketException) { continue; }
                using (m)
                {
                    for (int i = 0; i < 40; i++) m.Send(Msg.JoinRoom, w => w.Write("ABCDE"));
                    lab.Ms(5);
                    m.Pump();
                    answered += m.Inbox.Count(x => x[0] == (byte)Msg.Error && x[1] == (byte)NetError.RoomNotFound);
                }
            }
            Console.WriteLine($"        {answered} guesses answered in {(lab.Now - 1000) / 1000.0:0.0} s");
            Assert.Less(answered, 40);
        }

        [Test] public void AuditNotesMachinesAndIgnoresPeople()
        {
            var bot = new InputAudit(); var masher = new InputAudit(); var parryBot = new InputAudit();
            for (int f = 0; f < 60 * 60; f++)
            {
                bot.Frame(new InputFrame(0, 0, f % 2 == 0 ? Buttons.Light : Buttons.None));            // 30 a second
                masher.Frame(new InputFrame(0, 0, f % 5 < 2 ? Buttons.Light : Buttons.None));          // 12 a second
                parryBot.Frame(default);
            }
            for (int i = 0; i < 30; i++) { parryBot.Event(SimEventType.Parry); masher.Event(i % 3 == 0 ? SimEventType.Parry : SimEventType.Block); }
            Assert.IsNotNull(bot.Review());
            Assert.IsNotNull(parryBot.Review());
            Assert.IsNull(masher.Review());
        }

        [Test] public void HostileServerCannotCrashTheClient()
        {
            var random = new Random(21);
            var config = new MatchConfig { Stage = 2 };
            for (int i = 0; i < 4; i++) config.Slots[i] = new SlotConfig { Active = true, Fighter = i, Team = i };
            var source = new World(config);
            for (int i = 0; i < 400; i++) source.Step(new[] { new InputFrame(100, 0, Buttons.Special), new InputFrame(-100, 0, Buttons.Heavy) });
            var good = source.Save();
            int refused = 0;
            for (int i = 0; i < 4000; i++)
            {
                var bad = (byte[])good.Clone();
                for (int k = 0; k < 1 + i % 5; k++) bad[random.Next(bad.Length)] = (byte)random.Next(256);
                var s = new RollbackSession(config, 0);
                try { s.ApplySnapshot(400, bad); }
                catch (FormatException) { refused++; continue; }
                var view = new Ledgefall.Client.DrawList();
                for (int t = 0; t < 20; t++) s.Tick(new InputFrame[4]);
            }
            Assert.Greater(refused, 100);
        }

        [Test] public void ServerStaysCleanAfterManySessions()
        {
            using var lab = new NetLab();
            for (int round = 0; round < 60; round++)
            {
                var a = lab.Add("A"); var b = lab.Add("B");
                a.CreateRoom(new MatchConfig { Stocks = 1 }, false, 0);
                lab.Until(() => a.Room != null);
                b.JoinRoom(a.Room.Code);
                lab.Until(() => b.Room != null);
                a.SetReady(true); b.SetReady(true);
                lab.Until(() => a.Match != null && b.Match != null);
                lab.Ms(300);
                a.Close(); b.Close();
                lab.Clients.Clear(); lab.Input.Clear();
                lab.Ms(1500);
            }
            lab.Ms(40000);
            Assert.AreEqual(0, lab.Server.SessionCount);
            Assert.AreEqual(0, lab.Server.RoomCount);
        }
    }
}
