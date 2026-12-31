using System.Collections.Generic;

namespace Ledgefall.Simulation
{
    public enum Phase { Intro, Play, Finished }

    public enum SimEventType { Jump, DoubleJump, Land, Swing, Hit, Block, Parry, ShieldBreak, Ko, Respawn, Shoot, Teleport, LedgeGrab, Tech, Counter, ArmorHit, WaveStart, WaveClear, Go, Dodge, SuddenDeath }

    /// <summary>
    /// Something the presentation layer may want to show or play. Events are output only: they never
    /// feed back into the simulation and are not part of the saved state.
    /// </summary>
    public struct SimEvent
    {
        public SimEventType Type;
        public int Slot, Other, X, Y, Power, Angle;
    }

    /// <summary>
    /// The complete match. Step() advances exactly one frame and depends only on current state and inputs.
    /// Split across partial files: Movement, Combat, Rules and Ai.
    /// </summary>
    public sealed partial class World
    {
        public const int Fps = 60, IntroFrames = 150, MaxProjectiles = 24;

        public readonly MatchConfig Config;
        public readonly StageDef Stage;
        public readonly Fighter[] Fighters = new Fighter[MatchConfig.TotalSlots];
        public readonly Projectile[] Projectiles = new Projectile[MaxProjectiles];
        public readonly List<SimEvent> Events = new List<SimEvent>();

        public int Frame;
        public uint RngState;
        public Phase Phase;
        public int PhaseFrame, TimeLeft;
        /// <summary>Winning team, -1 while undecided or on a draw.</summary>
        public int WinnerTeam = -1;
        public bool SuddenDeath;
        public int Wave, WaveTimer, Score;

        private readonly InputFrame[] _inputs = new InputFrame[MatchConfig.TotalSlots];

        public World(MatchConfig config)
        {
            Config = config;
            Stage = Content.Stages[config.Stage];
            RngState = config.Seed == 0 ? 1 : config.Seed;
            for (int i = 0; i < Projectiles.Length; i++) Projectiles[i] = new Projectile();
            for (int i = 0; i < Fighters.Length; i++) Fighters[i] = new Fighter(i);
            for (int i = 0; i < MatchConfig.PlayerSlots; i++)
            {
                var s = config.Slots[i];
                if (!s.Active) continue;
                var f = Fighters[i];
                f.Active = true;
                f.Cpu = s.Cpu;
                f.DefId = s.Fighter;
                f.Team = config.IsCoop ? 0 : s.Team;
                f.CpuLevel = s.CpuLevel;
                f.Palette = s.Palette;
                f.Stocks = config.Mode == MatchMode.Challenge ? Content.Challenges[config.Challenge].Stocks : config.Stocks;
                f.X = Stage.SpawnX[i];
                f.Y = Stage.SpawnY[i];
                f.Facing = f.X > 0 ? -1 : 1;
                f.OnPlatform = FindFloor(f.X, f.Y);
                f.RefreshAirOptions();
            }
            TimeLeft = config.Mode == MatchMode.Challenge ? Content.Challenges[config.Challenge].TimeFrames : config.TimeFrames;
        }

        public void Step(InputFrame[] inputs)
        {
            Events.Clear();
            Frame++;
            PhaseFrame++;
            if (Phase == Phase.Finished) return;
            if (Phase == Phase.Intro)
            {
                if (PhaseFrame < IntroFrames) return;
                Phase = Phase.Play;
                PhaseFrame = 0;
                Emit(SimEventType.Go, -1);
            }

            // Every AI decision reads the same start-of-frame state, so slot order gives no advantage.
            for (int i = 0; i < Fighters.Length; i++)
            {
                var f = Fighters[i];
                if (!f.Active) continue;
                var given = inputs != null && i < inputs.Length ? inputs[i] : default;
                bool dummy = Config.Mode == MatchMode.Training && f.Cpu;
                _inputs[i] = dummy ? DummyInput(f) : f.Cpu || given.Has(Buttons.CpuTakeover) ? AiInput(f) : given;
            }

            CarryPlatforms();
            for (int i = 0; i < Fighters.Length; i++)
                if (Fighters[i].Active) StepFighter(Fighters[i], _inputs[i]);
            PushApart();
            StepProjectiles();
            ResolveCombat();
            CheckBlastZones();
            StepRules();
        }

        public int Random(int maxExclusive)
        {
            uint x = RngState;
            x ^= x << 13;
            x ^= x >> 17;
            x ^= x << 5;
            RngState = x;
            return (int)(x % (uint)maxExclusive);
        }

        private void Emit(SimEventType type, int slot, int other = -1, int x = 0, int y = 0, int power = 0, int angle = 0) =>
            Events.Add(new SimEvent { Type = type, Slot = slot, Other = other, X = x, Y = y, Power = power, Angle = angle });

        private void Emit(SimEventType type, Fighter f, int power = 0) => Emit(type, f.Slot, -1, f.X, f.Y, power);

        public byte[] Save()
        {
            var io = StateIO.Writer();
            Sync(io);
            return io.ToArray();
        }

        public void Load(byte[] data)
        {
            Sync(StateIO.Reader(data));
            Events.Clear();
        }

        /// <summary>
        /// Loads a state that came from someone else. Throws FormatException, leaving this world unchanged, if any value
        /// could not have come from a real match and would crash the game later.
        /// </summary>
        public void LoadUntrusted(byte[] data)
        {
            var trial = new World(Config);
            trial.Load(data);
            trial.Validate();
            Load(data);
        }

        private void Validate()
        {
            void Check(bool ok) { if (!ok) throw new System.FormatException("Snapshot holds impossible values."); }
            int platforms = Stage.Platforms.Count;
            int waves = Config.Mode == MatchMode.Challenge ? Content.Challenges[Config.Challenge].Waves.Length : 100000;
            Check(Frame >= 0 && Phase >= Phase.Intro && Phase <= Phase.Finished && Wave >= 0 && Wave <= waves && WinnerTeam >= -1 && WinnerTeam <= MatchConfig.EnemyTeam);
            foreach (var f in Fighters)
            {
                if (!f.Active) continue;
                Check(f.DefId >= 0 && f.DefId < Content.Fighters.Count && f.State >= FState.Ground && f.State <= FState.Taunt);
                Check(f.Move >= 0 && f.Move < (int)MoveSlot.Count && (f.State != FState.Attack || f.MoveDef != null));
                Check(f.OnPlatform >= -1 && f.OnPlatform < platforms && f.LedgePlatform >= 0 && f.LedgePlatform < platforms && System.Math.Abs(f.LedgeSide) <= 1);
                Check(f.Team >= 0 && f.Team <= MatchConfig.EnemyTeam && f.LastHitBy >= -1 && f.LastHitBy < Fighters.Length && f.Palette >= 0 && f.Palette < 4);
                Check(System.Math.Abs((long)f.X) < 10000000 && System.Math.Abs((long)f.Y) < 10000000 && f.Damage >= 0 && f.Damage <= 9990 && f.Stocks >= 0 && f.Stocks <= 9);
                Check(f.Charge >= 0 && f.Charge <= MaxCharge && f.StateFrame >= 0 && f.Facing * f.Facing == 1);
            }
            foreach (var p in Projectiles)
                if (p.Active) Check(p.DefId >= 0 && p.DefId < Content.Projectiles.Count && p.Owner >= 0 && p.Owner < Fighters.Length && p.Team >= 0 && p.Team <= MatchConfig.EnemyTeam);
        }

        public uint Hash() => StateIO.Hash(Save());

        private void Sync(StateIO io)
        {
            int phase = (int)Phase;
            io.I(ref Frame); io.U(ref RngState); io.I(ref phase); io.I(ref PhaseFrame); io.I(ref TimeLeft);
            io.I(ref WinnerTeam); io.B(ref SuddenDeath); io.I(ref Wave); io.I(ref WaveTimer); io.I(ref Score);
            Phase = (Phase)phase;
            foreach (var f in Fighters) f.Sync(io);
            foreach (var p in Projectiles) p.Sync(io);
        }
    }
}
