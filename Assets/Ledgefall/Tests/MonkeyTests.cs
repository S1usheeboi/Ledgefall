using System;
using System.Linq;
using Ledgefall.Client;
using Ledgefall.Simulation;
using NUnit.Framework;

namespace Ledgefall.Tests
{
    /// <summary>Random play for a long time, checking that the rules of the world always hold.</summary>
    public class MonkeyTests
    {
        [Test] public void RandomFightsNeverBreakTheRules()
        {
            var random = new Random(99);
            for (int match = 0; match < 60; match++)
            {
                var c = new MatchConfig { Stage = match % 5, Stocks = 3, Mode = (MatchMode)(match % 5), Challenge = match % 6, Seed = (uint)match + 1, FriendlyFire = match % 3 == 0, LaunchRate = 50 + match % 4 * 50 };
                for (int i = 0; i < 4; i++) c.Slots[i] = new SlotConfig { Active = i < 2 + match % 3, Fighter = random.Next(Content.PlayableCount), Team = match % 2 == 0 ? i : i % 2, Cpu = match % 4 == 0 && i > 1, CpuLevel = 9 };
                var w = new World(c);
                var inputs = new InputFrame[4];
                var stuck = new int[8];
                for (int t = 0; t < 5000 && w.Phase != Phase.Finished; t++)
                {
                    for (int i = 0; i < 4; i++) if (random.Next(5) == 0) inputs[i] = new InputFrame(random.Next(-1, 2) * 100, random.Next(-1, 2) * 100, (Buttons)random.Next(128));
                    w.Step(inputs);
                    foreach (var f in w.Fighters.Where(f => f.Active))
                    {
                        string who = f.Def.Name + " " + f.State + " match " + match + " frame " + t;
                        Assert.IsTrue(f.Damage >= 0 && f.Damage <= 9990, "damage " + who);
                        Assert.IsTrue(Math.Abs(f.VX) < 3000 && Math.Abs(f.VY) < 3000, "speed " + f.VX + "," + f.VY + " " + who);
                        Assert.IsTrue(f.JumpsLeft >= 0 && f.JumpsLeft <= Math.Max(1, f.Def.AirJumps), "jumps " + who);
                        Assert.IsTrue(f.Invuln <= 120 && f.Hitstun <= 70 && f.ShieldHp <= Fighter.MaxShield, "timers " + who);
                        bool resting = f.State == FState.Ground || f.State == FState.Out || f.State == FState.Dead || f.State == FState.Shield;
                        stuck[f.Slot] = resting || f.StateFrame <= 1 ? 0 : stuck[f.Slot] + 1;
                        Assert.Less(stuck[f.Slot], 900, "stuck: " + who);
                    }
                }
            }
        }

        [Test] public void OneFrameFitsItsTimeBudget()
        {
            // Four fighters, with drawing and a rollback save. A frame lasts 16.7 ms; this part should stay far below it.
            using (var a = new AppDriver(4))
            {
                var s = new MatchSetup { Stage = 2 };
                for (int i = 0; i < 4; i++) s.Seats[i] = new Seat { Device = 10 + i, Fighter = i, Team = i };
                var m = new MatchScreen(s);
                a.App.Push(m);
                foreach (var f in m.World.Fighters) if (f.Active) { f.Cpu = true; f.CpuLevel = 9; }
                a.Run(400);
                var clock = System.Diagnostics.Stopwatch.StartNew();
                for (int i = 0; i < 1200; i++) { a.Run(1); a.Draw(); m.World.Save(); }
                double ms = clock.Elapsed.TotalMilliseconds / 1200;
                Assert.Less(ms, 5.0, "ms per frame");
            }
        }

        [Test] public void RandomMenuUseNeverCrashes()
        {
            var random = new Random(5);
            for (int run = 0; run < 12; run++)
                using (var a = new AppDriver(3))
                {
                    var codes = new[] { Code.PadSouth, Code.PadSouth, Code.PadSouth, Code.PadEast, Code.PadWest, Code.PadNorth, Code.PadStart, Code.PadUp, Code.PadDown, Code.PadLeft, Code.PadRight, Code.PadL1, Code.PadR1, Code.PadR2 };
                    var keys = new[] { Code.Space, Code.W, Code.A, Code.S, Code.D, Code.F, Code.Escape, Code.Tab, Code.Enter, Code.UpArrow, Code.DownArrow, Code.Numpad1, Code.Backspace };
                    int next = 40;
                    for (int t = 0; t < 12000; t++)
                    {
                        foreach (var d in a.Devices)
                            if (random.Next(7) == 0) { var set = d.Kind == DeviceKind.Pad ? codes : keys; var c = set[random.Next(set.Length)]; d.Down[(int)c] = !d.Down[(int)c]; }
                        // Cables get pulled and pushed back in at any moment.
                        if (random.Next(400) == 0 && a.Devices.Count > 2) a.Devices.RemoveAt(a.Devices.Count - 1);
                        if (random.Next(300) == 0 && a.Devices.Count < 6) a.AddPad(next++);
                        if (random.Next(50) == 0) { a.App.Pointer.X = random.Next(-960, 960); a.App.Pointer.Y = random.Next(-540, 540); a.App.Pointer.Clicked = a.App.Pointer.Moved = true; }
                        if (random.Next(90) == 0) a.App.Typed = "aB3\b9\r";
                        a.Run(1);
                        if (t % 7 == 0) a.Draw();
                    }
                }
        }

        [Test] public void ManyMatchesInARowDoNotLeakScreens()
        {
            using (var a = new AppDriver(1))
            {
                var s = new MatchSetup { Stage = 1, Cpus = 1, CpuLevel = 9 };
                s.Rules.Stocks = 1;
                s.Seats[0] = new Seat { Device = 10 };
                a.App.Push(new MatchScreen(s));
                long baseline = 0;
                for (int m = 0; m < 25; m++)
                {
                    for (int i = 0; i < 60 * 200 && a.App.Top is MatchScreen; i++) a.Run(1);
                    Assert.IsTrue(a.App.Top is ResultsScreen, "match " + m);
                    a.Tap(10, Code.PadSouth);
                    if (m == 4) baseline = GC.GetTotalMemory(true);
                }
                Assert.Less(GC.GetTotalMemory(true) - baseline, 4000000L);
            }
        }
    }
}
