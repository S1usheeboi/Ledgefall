using System;
using Ledgefall.Netcode;
using Ledgefall.Simulation;
using NUnit.Framework;

namespace Ledgefall.Tests
{
    public class RollbackTests
    {
        private static MatchConfig Duel()
        {
            var c = new MatchConfig { Stage = 0, Seed = 5 };
            c.Slots[0] = new SlotConfig { Active = true, Fighter = 0, Team = 0 };
            c.Slots[1] = new SlotConfig { Active = true, Fighter = 2, Team = 1 };
            return c;
        }

        private static InputFrame Noise(Random r) =>
            new InputFrame(r.Next(-1, 2) * 100, r.Next(-1, 2) * 100, (Buttons)(1 << r.Next(0, 6)));

        [Test] public void LateInputsConvergeOnTheTrueMatch()
        {
            const int frames = 1500, lag = 11;
            var random = new Random(3);
            var truth = new World(Duel());
            var session = new RollbackSession(Duel(), 0);
            var history = new InputFrame[frames + 50][];
            InputFrame mine = default, theirs = default;
            for (int f = 1; f <= frames; f++)
            {
                if (f % 7 == 0) { mine = Noise(random); theirs = Noise(random); }
                var local = new InputFrame[4];
                local[0] = mine;
                session.Tick(local);
                Assert.AreEqual(f, session.World.Frame);
                history[f] = new[] { session.LocalInput(f), theirs, default, default };
                if (f > lag) session.Confirm(f - lag, history[f - lag]);
            }
            for (int f = frames - lag + 1; f <= frames; f++) session.Confirm(f, history[f]);
            for (int f = 1; f <= frames; f++) truth.Step(history[f]);
            session.Tick(new InputFrame[4]); // Applies the last corrections, then moves one frame on.
            history[frames + 1] = new[] { session.LocalInput(frames + 1), theirs, default, default };
            truth.Step(history[frames + 1]);
            Assert.AreEqual(truth.Hash(), session.World.Hash());
            Assert.Greater(session.Rollbacks, 50);
        }

        [Test] public void StallsInsteadOfPredictingForever()
        {
            var s = new RollbackSession(Duel(), 0);
            for (int i = 0; i < 200; i++) s.Tick(new InputFrame[4]);
            Assert.IsTrue(s.Stalled);
            Assert.AreEqual(RollbackSession.MaxPrediction, s.World.Frame);
        }

        [Test] public void WrongHashIsDetectedAndSnapshotRepairs()
        {
            var s = new RollbackSession(Duel(), 0);
            for (int f = 1; f <= 10; f++) { s.Tick(new InputFrame[4]); s.Confirm(f, new InputFrame[4]); }
            s.CheckHash(5, 12345);
            s.Tick(new InputFrame[4]);
            Assert.IsTrue(s.Desynced);
            var w = new World(Duel());
            for (int f = 1; f <= 10; f++) w.Step(new InputFrame[4]);
            s.ApplySnapshot(10, w.Save());
            Assert.IsFalse(s.Desynced);
            Assert.AreEqual(w.Hash(), s.World.Hash());
        }

        [Test] public void PacketsRoundTripAndRejectGarbage()
        {
            var p = new ClientPacket { Token = 99, MatchId = 4, AckFrame = 7, SentAt = 1000, FirstFrame = 8, Inputs = new uint[] { 1, 2, 3 } };
            var bytes = p.ToBytes();
            var q = ClientPacket.Parse(bytes, bytes.Length);
            Assert.AreEqual(3, q.Inputs.Length);
            Assert.AreEqual(99UL, q.Token);
            Assert.IsNull(ClientPacket.Parse(bytes, bytes.Length - 1));
            var random = new Random(1);
            for (int i = 0; i < 2000; i++)
            {
                var junk = new byte[random.Next(0, 200)];
                random.NextBytes(junk);
                if (junk.Length > 2) { junk[0] = 0x46; junk[1] = 0x4C; }
                ClientPacket.Parse(junk, junk.Length);
                ServerPacket.Parse(junk, junk.Length);
            }
        }
    }
}
