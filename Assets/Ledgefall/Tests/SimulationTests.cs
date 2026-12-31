using System.Linq;
using Ledgefall.Simulation;
using NUnit.Framework;

namespace Ledgefall.Tests
{
    /// <summary>Drives a World frame by frame with scripted inputs.</summary>
    public sealed class Arena
    {
        public readonly World W;
        public readonly InputFrame[] In = new InputFrame[4];
        public Fighter A => W.Fighters[0];
        public Fighter B => W.Fighters[1];

        public Arena(string a = "kestra", string b = "kestra", int stage = 1, MatchMode mode = MatchMode.Stock, int stocks = 3, bool friendly = false, int teamB = 1)
        {
            var c = new MatchConfig { Stage = stage, Mode = mode, Stocks = stocks, FriendlyFire = friendly };
            c.Slots[0] = new SlotConfig { Active = true, Fighter = Content.FighterIndex(a), Team = 0 };
            c.Slots[1] = new SlotConfig { Active = true, Fighter = Content.FighterIndex(b), Team = teamB };
            W = new World(c);
            Run(World.IntroFrames);
        }

        public void Run(int frames) { for (int i = 0; i < frames; i++) W.Step(In); }

        public void Press(int slot, Buttons b, int x = 0, int y = 0)
        {
            In[slot] = new InputFrame(x, y, b);
            Run(1);
            In[slot] = new InputFrame(x, y, Buttons.None);
        }

        public void Place(Fighter f, int x, int facing)
        {
            f.X = x; f.Y = 0; f.VX = f.VY = 0; f.Facing = facing; f.OnPlatform = 0; f.Set(FState.Ground);
        }

        public void Lift(Fighter f, int x, int y) { f.X = x; f.Y = y; f.VX = f.VY = 0; f.OnPlatform = -1; f.Set(FState.Air); f.RefreshAirOptions(); }

        /// <summary>Stands B in front of A at jab range.</summary>
        public void FaceOff(int gap = 1100) { Place(A, 0, 1); Place(B, gap, -1); }

        public bool RunUntil(System.Func<bool> done, int limit = 600)
        {
            for (int i = 0; i < limit; i++) { if (done()) return true; Run(1); }
            return done();
        }
    }

    public class MovementTests
    {
        [Test] public void NothingMovesDuringCountdown()
        {
            var c = new MatchConfig();
            c.Slots[0] = new SlotConfig { Active = true };
            c.Slots[1] = new SlotConfig { Active = true, Team = 1 };
            var w = new World(c);
            int x = w.Fighters[0].X;
            for (int i = 0; i < World.IntroFrames - 1; i++) w.Step(new[] { new InputFrame(100, 0, Buttons.Jump) });
            Assert.AreEqual(x, w.Fighters[0].X);
        }

        [Test] public void RunsAtTopSpeedAndStops()
        {
            var t = new Arena();
            t.Place(t.A, -6000, 1);
            t.In[0] = new InputFrame(100, 0, Buttons.None);
            t.Run(30);
            Assert.AreEqual(t.A.Def.RunSpeed, t.A.VX);
            t.In[0] = default;
            t.Run(30);
            Assert.AreEqual(0, t.A.VX);
        }

        [Test] public void HalfTiltWalksSlower()
        {
            var t = new Arena();
            t.In[0] = new InputFrame(50, 0, Buttons.None);
            t.Run(30);
            Assert.AreEqual(t.A.Def.RunSpeed / 2, t.A.VX);
        }

        private static int Apex(Arena t) { int top = 0; t.RunUntil(() => { top = System.Math.Max(top, t.A.Y); return t.A.State == FState.Air && t.A.VY < 0; }); return top; }

        [Test] public void ShortHopIsLowerThanFullHop()
        {
            var t = new Arena();
            t.Press(0, Buttons.Jump);
            int low = Apex(t);
            var u = new Arena();
            u.In[0] = new InputFrame(0, 0, Buttons.Jump);
            int high = Apex(u);
            Assert.Greater(low, 800);
            Assert.Greater(high, low * 2);
        }

        [TestCase("kestra", 1)] [TestCase("nimba", 3)]
        public void AirJumpsAreLimited(string id, int expected)
        {
            var t = new Arena(id);
            t.Lift(t.A, 0, 9000);
            int jumps = 0;
            for (int i = 0; i < 6; i++)
            {
                t.Press(0, Buttons.Jump);
                if (t.W.Events.Any(e => e.Type == SimEventType.DoubleJump)) jumps++;
                t.Run(8);
            }
            Assert.AreEqual(expected, jumps);
        }

        [Test] public void FastFallIsFaster()
        {
            var t = new Arena();
            t.Lift(t.A, 0, 9000);
            t.Run(3);
            t.In[0] = new InputFrame(0, -100, Buttons.None);
            t.Run(5);
            Assert.AreEqual(-t.A.Def.FastFall, t.A.VY);
        }

        [Test] public void SoftPlatformsCatchAndDrop()
        {
            var t = new Arena(stage: 0);
            t.Lift(t.A, 4000, 4000);
            Assert.IsTrue(t.RunUntil(() => t.A.Grounded));
            Assert.AreEqual(2700, t.A.Y);
            t.Run(10);
            t.In[0] = new InputFrame(0, -100, Buttons.None);
            t.Run(3);
            t.In[0] = default;
            Assert.IsTrue(t.RunUntil(() => t.A.Grounded));
            Assert.AreEqual(0, t.A.Y);
        }

        [Test] public void MovingPlatformCarriesFighter()
        {
            var t = new Arena(stage: 2);
            t.Lift(t.A, t.W.PlatformX1(1) + 1500, 3600);
            Assert.IsTrue(t.RunUntil(() => t.A.Grounded && t.A.State == FState.Ground));
            int offset = t.A.X - t.W.PlatformX1(1), x = t.A.X;
            t.Run(100);
            Assert.AreEqual(offset, t.A.X - t.W.PlatformX1(1));
            Assert.AreNotEqual(x, t.A.X);
        }

        [Test] public void CannotWalkThroughStageWalls()
        {
            var t = new Arena(stage: 3);
            t.Lift(t.A, 0, -2000);
            t.In[0] = new InputFrame(100, -100, Buttons.None);
            for (int i = 0; i < 40; i++) { t.Run(1); if (t.A.Y > -5900) Assert.IsTrue(t.A.X + t.A.Def.HalfWidth <= 2300); }
        }
    }

    public class RecoveryTests
    {
        [Test] public void GrabsLedgeAndClimbs()
        {
            var t = new Arena();
            t.Lift(t.A, 9700, -1200);
            Assert.IsTrue(t.RunUntil(() => t.A.State == FState.Ledge, 60));
            Assert.Greater(t.A.Invuln, 0);
            t.Run(15);
            t.In[0] = new InputFrame(0, 100, Buttons.None);
            Assert.IsTrue(t.RunUntil(() => t.A.Grounded, 60));
            Assert.IsTrue(t.A.X < 9000);
        }

        [Test] public void OnlyOneFighterPerLedge()
        {
            var t = new Arena();
            t.Lift(t.A, 9700, -1200);
            t.RunUntil(() => t.A.State == FState.Ledge, 60);
            t.Lift(t.B, 9700, -1200);
            t.Run(20);
            Assert.AreNotEqual(FState.Ledge, t.B.State);
        }

        [Test] public void RepeatedLedgeGrabsLoseProtection()
        {
            var t = new Arena();
            t.A.LedgeGrabs = 2;
            t.Lift(t.A, 9700, -1200);
            Assert.IsTrue(t.RunUntil(() => t.A.State == FState.Ledge, 60));
            Assert.AreEqual(0, t.A.Invuln);
        }

        [TestCase("kestra")] [TestCase("bram")] [TestCase("pip")] [TestCase("orla")] [TestCase("nimba")] [TestCase("sable")]
        public void EveryFighterCanRecover(string id)
        {
            foreach (int side in new[] { -1, 1 })
            {
                var c = new MatchConfig { Stage = 1 };
                c.Slots[0] = new SlotConfig { Active = true, Cpu = true, CpuLevel = 9, Fighter = Content.FighterIndex(id) };
                c.Slots[1] = new SlotConfig { Active = true, Team = 1 };
                var w = new World(c);
                for (int i = 0; i < World.IntroFrames; i++) w.Step(null);
                var f = w.Fighters[0];
                f.X = side * 13500; f.Y = 0; f.OnPlatform = -1; f.Set(FState.Air); f.RefreshAirOptions();
                for (int i = 0; i < 400 && !f.Grounded; i++) w.Step(null);
                Assert.AreEqual(0, f.Falls, id + " fell from side " + side);
                Assert.IsTrue(f.Grounded, id);
            }
        }

        [Test] public void UpSpecialOncePerAirtime()
        {
            var t = new Arena("nimba");
            t.Lift(t.A, 0, 9000);
            t.Press(0, Buttons.Special, 0, 100);
            Assert.AreEqual(FState.Attack, t.A.State);
            t.In[0] = default;
            t.RunUntil(() => t.A.State == FState.Air, 60);
            t.Press(0, Buttons.Special, 0, 100);
            Assert.AreEqual(FState.Air, t.A.State);
        }

        [Test] public void TeleportStopsOnSolidGround()
        {
            var t = new Arena("pip");
            t.Lift(t.A, 0, 2000);
            t.Press(0, Buttons.Special, 0, -100);
            t.A.Set(FState.Attack); t.A.Move = (int)MoveSlot.UpSpecial;
            t.In[0] = new InputFrame(0, -100, Buttons.None);
            t.Run(30);
            Assert.IsTrue(t.A.Y >= 0);
        }
    }

    public class CombatTests
    {
        [Test] public void JabHitsOnceAndDamages()
        {
            var t = new Arena();
            t.FaceOff();
            t.Press(0, Buttons.Light);
            t.Run(25);
            Assert.AreEqual(40, t.B.Damage);
            Assert.AreEqual(40, t.A.DamageDealt);
        }

        [Test] public void OutOfRangeMisses()
        {
            var t = new Arena();
            t.FaceOff(3500);
            t.Press(0, Buttons.Light);
            t.Run(25);
            Assert.AreEqual(0, t.B.Damage);
        }

        [Test] public void LaunchGrowsWithPercentAndShrinksWithWeight()
        {
            int fresh = World.LaunchPower(200, 300, 0, 100, 100), hurt = World.LaunchPower(200, 300, 1000, 100, 100);
            Assert.AreEqual(200, fresh);
            Assert.Greater(hurt, fresh * 2);
            Assert.Less(World.LaunchPower(200, 300, 1000, 134, 100), hurt);
            Assert.AreEqual(hurt * 2, World.LaunchPower(200, 300, 1000, 100, 200));
        }

        [Test] public void HeavyKnocksOutOnlyAtHighPercent()
        {
            foreach (var (percent, dies) in new[] { (0, false), (1700, true) })
            {
                var t = new Arena();
                t.FaceOff(1300);
                t.B.Damage = percent;
                t.Press(0, Buttons.Heavy, 0);
                t.Run(200);
                Assert.AreEqual(dies ? 1 : 0, t.B.Falls, "at " + percent / 10 + "%");
            }
        }

        [Test] public void ChargingAddsDamage()
        {
            int Dealt(int hold)
            {
                var t = new Arena();
                t.FaceOff(1300);
                t.In[0] = new InputFrame(0, 0, Buttons.Heavy);
                t.Run(hold);
                t.In[0] = default;
                t.Run(120);
                return t.B.Damage;
            }
            Assert.AreEqual(140, Dealt(1));
            Assert.AreEqual(196, Dealt(100));
        }

        [Test] public void ShieldBlocksButGrabBeatsIt()
        {
            var t = new Arena();
            t.FaceOff();
            t.In[1] = new InputFrame(0, 0, Buttons.Shield);
            t.Run(10);
            t.Press(0, Buttons.Light);
            t.Run(30);
            Assert.AreEqual(0, t.B.Damage);
            Assert.Less(t.B.ShieldHp, Fighter.MaxShield);
            t.Place(t.A, t.B.X - 1000, 1);
            t.Press(0, Buttons.Grab);
            t.Run(20);
            Assert.AreEqual(90, t.B.Damage);
        }

        [Test] public void LateShieldParries()
        {
            var t = new Arena();
            t.FaceOff();
            t.Press(0, Buttons.Light);
            t.Run(1);
            t.In[1] = new InputFrame(0, 0, Buttons.Shield);
            bool parried = false;
            for (int i = 0; i < 10; i++) { t.Run(1); parried |= t.W.Events.Any(e => e.Type == SimEventType.Parry); }
            Assert.IsTrue(parried);
        }

        [Test] public void ShieldBreaksWhenDrained()
        {
            var t = new Arena();
            t.In[1] = new InputFrame(0, 0, Buttons.Shield);
            Assert.IsTrue(t.RunUntil(() => t.B.State == FState.ShieldBreak, 500));
        }

        [Test] public void SpotDodgeAvoidsHits()
        {
            var t = new Arena();
            t.FaceOff();
            t.In[1] = new InputFrame(0, 0, Buttons.Shield);
            t.Run(6);
            t.In[1] = new InputFrame(0, -100, Buttons.Shield);
            t.Press(0, Buttons.Light);
            t.In[1] = default;
            t.Run(12);
            Assert.AreEqual(0, t.B.Damage);
        }

        [Test] public void CounterReversesAnAttack()
        {
            var t = new Arena();
            t.FaceOff();
            t.Press(1, Buttons.Special, 0, -100);
            t.Run(6);
            t.Press(0, Buttons.Light);
            t.Run(50);
            Assert.AreEqual(0, t.B.Damage);
            Assert.Greater(t.A.Damage, 100);
        }

        [Test] public void ArmorTakesDamageWithoutFlinching()
        {
            var t = new Arena("kestra", "bram");
            t.FaceOff(1300);
            t.In[1] = new InputFrame(0, 0, Buttons.Heavy);
            t.Run(9);
            t.Press(0, Buttons.Light);
            t.Run(10);
            Assert.AreEqual(40, t.B.Damage);
            Assert.AreEqual(FState.Attack, t.B.State);
        }

        [Test] public void SameFrameHitsTrade()
        {
            var t = new Arena();
            t.FaceOff();
            t.In[0] = t.In[1] = new InputFrame(0, 0, Buttons.Light);
            t.Run(1);
            t.In[0] = t.In[1] = default;
            t.Run(20);
            Assert.AreEqual(40, t.A.Damage);
            Assert.AreEqual(40, t.B.Damage);
        }

        [Test] public void DirectionalInfluenceBendsLaunch()
        {
            int Height(int stick)
            {
                var t = new Arena();
                t.FaceOff(1300);
                t.B.Damage = 800;
                t.In[1] = new InputFrame(0, stick, Buttons.None);
                t.Press(0, Buttons.Heavy);
                t.RunUntil(() => t.B.State == FState.Hitstun && t.B.Hitlag == 0 && t.B.VY != 0, 80);
                return t.B.VY;
            }
            Assert.Greater(Height(100), Height(-100));
        }

        [Test] public void TeammatesAreSafeUnlessFriendlyFire()
        {
            foreach (bool friendly in new[] { false, true })
            {
                var t = new Arena(teamB: 0, friendly: friendly, mode: MatchMode.Training);
                t.FaceOff();
                t.Press(0, Buttons.Light);
                t.Run(20);
                Assert.AreEqual(friendly ? 40 : 0, t.B.Damage);
            }
        }

        [Test] public void ProjectilesHitAndExpire()
        {
            var t = new Arena();
            t.FaceOff(5000);
            t.Press(0, Buttons.Special);
            t.Run(60);
            Assert.AreEqual(60, t.B.Damage);
            t.Place(t.A, 0, -1);
            t.Press(0, Buttons.Special);
            t.Run(120);
            Assert.IsFalse(t.W.Projectiles.Any(p => p.Active));
        }

        [Test] public void EveryMoveOfEveryFighterCompletes()
        {
            for (int f = 0; f < Content.Fighters.Count; f++)
                for (int m = 0; m < (int)MoveSlot.CounterHit; m++)
                {
                    var t = new Arena();
                    t.A.DefId = f;
                    Assert.IsNotNull(t.A.Def.Moves[m], Content.Fighters[f].Name + " lacks " + (MoveSlot)m);
                    if (m >= (int)MoveSlot.NeutralAir && m <= (int)MoveSlot.DownAir) t.Lift(t.A, -6000, 7000);
                    else t.Place(t.A, -6000, 1); // Room to travel.
                    t.B.X = 7000;
                    t.A.Move = m;
                    t.A.Set(FState.Attack);
                    Assert.IsTrue(t.RunUntil(() => t.A.State == FState.Ground, 400), Content.Fighters[f].Name + " stuck in " + (MoveSlot)m);
                }
        }
    }

    public class MatchRuleTests
    {
        private static void Kill(Arena t, Fighter f) { t.Lift(f, 0, t.W.Stage.BlastBottom - 100); t.Run(1); }

        [Test] public void LastStockLossEndsMatch()
        {
            var t = new Arena(stocks: 2);
            Kill(t, t.B);
            Assert.AreEqual(1, t.B.Stocks);
            Assert.IsTrue(t.RunUntil(() => t.B.State == FState.Respawn));
            Assert.AreEqual(0, t.B.Damage);
            Kill(t, t.B); // Untouchable on the respawn platform.
            Kill(t, t.B);
            Assert.AreEqual(Phase.Finished, t.W.Phase);
            Assert.AreEqual(0, t.W.WinnerTeam);
        }

        [Test] public void KnockoutCreditsLastAttacker()
        {
            var t = new Arena();
            t.FaceOff();
            t.Press(0, Buttons.Light);
            t.Run(10);
            Kill(t, t.B);
            Assert.AreEqual(1, t.A.Kos);
        }

        [Test] public void TimedMatchCountsKnockouts()
        {
            var t = new Arena(mode: MatchMode.Timed);
            Kill(t, t.B);
            t.W.TimeLeft = 5;
            t.Run(10);
            Assert.AreEqual(Phase.Finished, t.W.Phase);
            Assert.AreEqual(0, t.W.WinnerTeam);
        }

        [Test] public void TiesGoToSuddenDeath()
        {
            var t = new Arena(mode: MatchMode.Timed);
            t.W.TimeLeft = 2;
            t.Run(5);
            Assert.IsTrue(t.W.SuddenDeath);
            Assert.AreEqual(1500, t.A.Damage);
            Kill(t, t.A); Kill(t, t.A);
            t.RunUntil(() => t.A.State != FState.Respawn);
            Kill(t, t.A);
            Assert.AreEqual(1, t.W.WinnerTeam);
        }

        private static World Coop(MatchMode mode, int challenge, int players, bool cpu)
        {
            var c = new MatchConfig { Mode = mode, Challenge = challenge, Stage = 0, Seed = 9 };
            for (int i = 0; i < players; i++) c.Slots[i] = new SlotConfig { Active = true, Cpu = cpu, CpuLevel = 9, Fighter = i };
            return new World(c);
        }

        [Test] public void SurvivalSendsBiggerWaves()
        {
            var w = Coop(MatchMode.Survival, 0, 2, true);
            int waves = 0;
            for (int i = 0; i < 60 * 60 * 10 && w.Phase != Phase.Finished; i++) { w.Step(null); waves = System.Math.Max(waves, w.Wave); }
            Assert.Greater(waves, 2);
            Assert.Greater(w.Score, 0);
        }

        [Test] public void IdlePlayersLoseChallenges()
        {
            var lose = Coop(MatchMode.Challenge, 0, 1, false);
            while (lose.Phase != Phase.Finished) lose.Step(null);
            Assert.AreEqual(MatchConfig.EnemyTeam, lose.WinnerTeam);
        }

        [Test] public void EveryChallengeIsBeatableByAPair()
        {
            for (int ch = 0; ch < Content.Challenges.Count; ch++)
            {
                bool beaten = false;
                for (uint seed = 1; seed < 25 && !beaten; seed++)
                {
                    var w = Coop(MatchMode.Challenge, ch, 2, true);
                    w.RngState = seed * 7919;
                    while (w.Phase != Phase.Finished) w.Step(null);
                    beaten = w.WinnerTeam == 0;
                }
                Assert.IsTrue(beaten, Content.Challenges[ch].Name);
            }
        }

        [Test] public void PartnersCannotHurtEachOther()
        {
            var w = Coop(MatchMode.Survival, 0, 2, false);
            Assert.AreEqual(w.Fighters[0].Team, w.Fighters[1].Team);
        }
    }

    public class DeterminismTests
    {
        private static MatchConfig FourCpus(int stage)
        {
            var c = new MatchConfig { Stage = stage, Seed = 1234 };
            for (int i = 0; i < 4; i++) c.Slots[i] = new SlotConfig { Active = true, Cpu = true, CpuLevel = 9, Fighter = i + 1, Team = i };
            return c;
        }

        [TestCase(0)] [TestCase(1)] [TestCase(2)] [TestCase(3)]
        public void SameInputsGiveSameMatch(int stage)
        {
            var a = new World(FourCpus(stage));
            var b = new World(FourCpus(stage));
            for (int i = 0; i < 6000; i++) { a.Step(null); b.Step(null); }
            Assert.AreEqual(a.Hash(), b.Hash());
        }

        [Test] public void SavedStateResumesExactly()
        {
            var a = new World(FourCpus(2));
            for (int i = 0; i < 1000; i++) a.Step(null);
            var saved = a.Save();
            var b = new World(FourCpus(2));
            b.Load(saved);
            for (int i = 0; i < 1000; i++) { a.Step(null); b.Step(null); Assert.AreEqual(a.Hash(), b.Hash(), "frame " + a.Frame); }
        }

        [Test] public void InputPacksLosslessly()
        {
            foreach (int x in new[] { -100, -1, 0, 57, 100 })
            {
                var i = new InputFrame(x, -x, Buttons.Shield | Buttons.CpuTakeover | Buttons.Jump);
                Assert.IsTrue(i.Equals(InputFrame.Unpack(i.Pack())));
            }
        }

        [Test] public void HostileConfigIsClamped()
        {
            var c = new MatchConfig { Stocks = 9999, Stage = -5, Mode = (MatchMode)77, LaunchRate = 100000 };
            c.Slots[0] = new SlotConfig { Active = true, Fighter = 9999, Team = -3 };
            var safe = MatchConfig.FromBytes(c.ToBytes());
            new World(safe).Step(null);
            Assert.AreEqual(9, safe.Stocks);
        }
    }
}
