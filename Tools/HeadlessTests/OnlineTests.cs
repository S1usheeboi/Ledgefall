using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Sockets;
using System.Threading;
using Ledgefall.Netcode;
using Ledgefall.Server;
using Ledgefall.Simulation;
using NUnit.Framework;

namespace Ledgefall.Tests
{
    /// <summary>Real server, real clients, real sockets on localhost. Time is virtual so matches run faster than life.</summary>
    internal sealed class NetLab : IDisposable
    {
        public long Now = 1000;
        public readonly GameServer Server;
        public readonly List<NetClient> Clients = new List<NetClient>();
        public readonly List<Func<int, InputFrame>> Input = new List<Func<int, InputFrame>>();
        private double _nextTick = 1000;

        /// <param name="strict">Use the limits a real server ships with. Off, because tests are one very busy address.</param>
        public NetLab(bool strict = false)
        {
            var o = new ServerOptions { Port = 0, Clock = () => Now, Log = Log.Add };
            if (!strict) { o.MaxPerAddress = 50; o.MaxConnectsPerWindow = 100000; }
            Server = new GameServer(o);
        }
        public readonly List<string> Log = new List<string>();

        public NetClient Add(string name, bool connect = true)
        {
            var c = new NetClient(() => Now);
            Clients.Add(c);
            Input.Add(_ => default);
            if (connect) { c.Connect("127.0.0.1", Server.Port, name); Assert.IsTrue(Until(() => c.State == NetState.Online), "connect: " + c.ErrorText); }
            return c;
        }

        public void Ms(int ms)
        {
            for (int i = 0; i < ms; i++)
            {
                Now++;
                Server.Poll();
                if (Now < _nextTick) continue;
                _nextTick += 1000.0 / 60;
                for (int c = 0; c < Clients.Count; c++) Clients[c].Update(Input[c](Clients[c].Match?.World.Frame ?? 0));
                if (Clients.Any(c => c.State == NetState.Connecting || c.State == NetState.Reconnecting)) Thread.Sleep(1);
            }
        }

        public bool Until(Func<bool> done, int ms = 6000)
        {
            for (int i = 0; i < ms / 5; i++) { if (done()) return true; Ms(5); }
            return done();
        }

        public void StartPrivate(MatchConfig rules, int fill = 0)
        {
            Clients[0].CreateRoom(rules, false, fill);
            Assert.IsTrue(Until(() => Clients[0].Room != null));
            foreach (var c in Clients.Skip(1)) { c.JoinRoom(Clients[0].Room.Code); Assert.IsTrue(Until(() => c.Room != null)); }
            foreach (var c in Clients) c.SetReady(true);
            Assert.IsTrue(Until(() => Clients.All(c => c.Match != null)), "match start");
        }

        /// <summary>Checks that all clients agree on a frame everybody has confirmed.</summary>
        public void AssertHealthy()
        {
            foreach (var c in Clients)
            {
                Assert.IsNotNull(c.Match);
                Assert.IsFalse(c.Match.Desynced, "desync");
            }
        }

        public static Func<int, InputFrame> Masher(int seed) => frame =>
        {
            var r = new Random(seed * 1000 + frame / 9);
            return new InputFrame(r.Next(-1, 2) * 100, r.Next(-1, 2) * 100, frame % 9 < 5 ? (Buttons)(1 << r.Next(0, 6)) : Buttons.None);
        };

        public void Dispose() { foreach (var c in Clients) c.Dispose(); Server.Dispose(); }
    }

    public class OnlineTests
    {
        [Test] public void RoomCodesJoinFriends()
        {
            using var lab = new NetLab();
            var a = lab.Add("Ana");
            var b = lab.Add("Bo");
            a.CreateRoom(new MatchConfig { Stocks = 5 }, false, 0);
            Assert.IsTrue(lab.Until(() => a.Room != null));
            Assert.AreEqual(5, a.Room.Code.Length);
            b.JoinRoom(a.Room.Code.ToLowerInvariant());
            Assert.IsTrue(lab.Until(() => b.Room != null && a.Room.Members.Count(m => m.Present) == 2));
            Assert.AreEqual("Bo", a.Room.Members[1].Name);
            Assert.AreEqual(5, b.Room.Rules.Stocks);
            b.SetPick(3, 1, 1);
            Assert.IsTrue(lab.Until(() => a.Room.Members[1].Fighter == 3));
        }

        [Test] public void WrongCodeAndFullRoomAreExplained()
        {
            using var lab = new NetLab();
            var a = lab.Add("A");
            a.JoinRoom("ZZZZZ");
            Assert.IsTrue(lab.Until(() => a.LastError == NetError.RoomNotFound));
            a.CreateRoom(new MatchConfig(), false, 0);
            lab.Until(() => a.Room != null);
            for (int i = 0; i < 3; i++) { var c = lab.Add("P" + i); c.JoinRoom(a.Room.Code); Assert.IsTrue(lab.Until(() => c.Room != null)); }
            var extra = lab.Add("Extra");
            extra.JoinRoom(a.Room.Code);
            Assert.IsTrue(lab.Until(() => extra.LastError == NetError.RoomFull));
        }

        [Test] public void QuickMatchPairsStrangersByMode()
        {
            using var lab = new NetLab();
            var a = lab.Add("A"); var b = lab.Add("B"); var c = lab.Add("C");
            a.QuickMatch(new MatchConfig());
            lab.Until(() => a.Room != null);
            b.QuickMatch(new MatchConfig());
            c.QuickMatch(new MatchConfig { Mode = MatchMode.Survival });
            Assert.IsTrue(lab.Until(() => b.Room != null && c.Room != null));
            Assert.AreEqual(a.Room.Code, b.Room.Code);
            Assert.AreNotEqual(a.Room.Code, c.Room.Code);
        }

        [Test] public void OnlyHostChangesRulesAndHostMigrates()
        {
            using var lab = new NetLab();
            var a = lab.Add("A"); var b = lab.Add("B");
            a.CreateRoom(new MatchConfig(), false, 0);
            lab.Until(() => a.Room != null);
            b.JoinRoom(a.Room.Code);
            lab.Until(() => b.Room != null);
            b.SetRules(new MatchConfig { Stocks = 9 }, 0);
            lab.Ms(200);
            Assert.AreEqual(3, a.Room.Rules.Stocks);
            a.LeaveRoom();
            Assert.IsTrue(lab.Until(() => b.Room.Host == b.Room.YourSlot));
            b.SetRules(new MatchConfig { Stocks = 9 }, 0);
            Assert.IsTrue(lab.Until(() => b.Room.Rules.Stocks == 9));
        }

        [TestCase(0, 0, 0)] [TestCase(40, 10, 0)] [TestCase(75, 30, 5)] [TestCase(120, 40, 10)]
        public void DuelStaysInSync(int delay, int jitter, int loss)
        {
            using var lab = new NetLab();
            for (int i = 0; i < 2; i++)
            {
                var c = lab.Add("P" + i);
                c.SimulatedDelayMs = delay / 2; c.SimulatedJitterMs = jitter; c.SimulatedLossPercent = loss;
                lab.Input[i] = NetLab.Masher(i + 1);
            }
            lab.StartPrivate(new MatchConfig { Stocks = 9, Stage = 2 });
            int worstGap = 0;
            for (int i = 0; i < 200; i++)
            {
                lab.Ms(100);
                lab.AssertHealthy();
                if (i > 30) worstGap = Math.Max(worstGap, lab.Clients.Max(c => c.Match.World.Frame - c.Match.ConfirmedFrame));
            }
            Assert.Greater(lab.Clients[0].Match.World.Frame, 1100, "match should run at full speed");
            Console.WriteLine($"        ping {lab.Clients[0].PingMs} ms, worst prediction {worstGap} frames, longest rollback {lab.Clients.Max(c => c.Match.LongestRollback)}");
        }

        [Test] public void FourPlayersOnlineStayInSync()
        {
            using var lab = new NetLab();
            for (int i = 0; i < 4; i++) { var c = lab.Add("P" + i); c.SimulatedDelayMs = 20 + i * 15; c.SimulatedLossPercent = 2; lab.Input[i] = NetLab.Masher(i + 1); }
            lab.StartPrivate(new MatchConfig { Stocks = 9, Stage = 0 });
            for (int i = 0; i < 150; i++) { lab.Ms(100); lab.AssertHealthy(); }
            Assert.Greater(lab.Clients[3].Match.World.Frame, 800);
        }

        [Test] public void CoopSurvivalOnline()
        {
            using var lab = new NetLab();
            for (int i = 0; i < 2; i++) { var c = lab.Add("P" + i); c.SimulatedDelayMs = 30; lab.Input[i] = NetLab.Masher(i + 1); }
            lab.StartPrivate(new MatchConfig { Mode = MatchMode.Survival, Stage = 0 });
            Assert.IsTrue(lab.Until(() => lab.Clients[0].Match == null || lab.Clients[0].Match.World.Wave >= 1, 20000));
            for (int i = 0; i < 100 && lab.Clients.All(c => c.Match != null); i++) { lab.Ms(100); if (lab.Clients.All(c => c.Match != null)) lab.AssertHealthy(); }
        }

        [Test] public void DisconnectHandsOverToAiThenReconnectResumes()
        {
            using var lab = new NetLab();
            lab.Add("A"); lab.Add("B");
            lab.StartPrivate(new MatchConfig { Stocks = 9 });
            lab.Ms(4000);
            lab.Clients[1].DropConnection();
            Assert.IsTrue(lab.Until(() => lab.Clients[1].State == NetState.Reconnecting));
            Assert.IsTrue(lab.Until(() => !lab.Clients[0].Room.Members[1].Connected));
            Assert.IsTrue(lab.Until(() => lab.Clients[1].State == NetState.Online, 20000), "reconnect");
            lab.Ms(3000);
            lab.AssertHealthy();
            int gap = Math.Abs(lab.Clients[0].Match.World.Frame - lab.Clients[1].Match.World.Frame);
            Assert.Less(gap, 8, "reconnected client should be caught up");
        }

        [Test] public void LeavingMidMatchLetsAiFinish()
        {
            using var lab = new NetLab();
            lab.Add("A"); lab.Add("B");
            lab.StartPrivate(new MatchConfig { Stocks = 1 });
            lab.Ms(3000);
            lab.Clients[1].LeaveRoom();
            var a = lab.Clients[0];
            Assert.IsTrue(lab.Until(() => a.MatchesFinished == 1, 300000), "AI should end the match against an idle player");
            Assert.IsNotNull(a.Room);
        }

        [Test] public void BlockedUdpFallsBackToTcp()
        {
            using var lab = new NetLab();
            for (int i = 0; i < 2; i++) { lab.Add("P" + i).BlockUdpForTesting = true; lab.Input[i] = NetLab.Masher(i + 1); }
            lab.StartPrivate(new MatchConfig { Stocks = 9 });
            lab.Ms(12000);
            lab.AssertHealthy();
            Assert.IsTrue(lab.Clients[0].UsingTcpFallback);
            Assert.Greater(lab.Clients[0].Match.World.Frame, 500);
        }

        [Test] public void FinishedMatchReturnsToLobby()
        {
            using var lab = new NetLab();
            lab.Add("A");
            lab.StartPrivate(new MatchConfig { Stocks = 1, Mode = MatchMode.Stock }, fill: 9);
            var a = lab.Clients[0];
            Assert.IsTrue(lab.Until(() => a.MatchesFinished == 1, 400000));
            Assert.IsTrue(lab.Until(() => a.Room != null && !a.Room.Members[0].Ready));
        }

        [Test] public void GarbageDoesNotHurtTheServer()
        {
            using var lab = new NetLab();
            var random = new Random(4);
            for (int i = 0; i < 40; i++)
            {
                using var s = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
                s.Connect("127.0.0.1", lab.Server.Port);
                var junk = new byte[random.Next(1, 300)];
                random.NextBytes(junk);
                if (i % 2 == 0 && junk.Length > 8) { junk[0] = (byte)(junk.Length - 4); junk[1] = junk[2] = junk[3] = 0; junk[4] = (byte)Msg.Hello; }
                s.Send(junk);
                lab.Ms(3);
            }
            var a = lab.Add("Survivor");
            a.CreateRoom(new MatchConfig(), false, 0);
            Assert.IsTrue(lab.Until(() => a.Room != null));
            lab.Ms(6000);
            Assert.AreEqual(1, lab.Server.SessionCount);
        }
    }
}
