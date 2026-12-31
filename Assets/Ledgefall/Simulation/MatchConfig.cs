namespace Ledgefall.Simulation
{
    public enum MatchMode { Stock, Timed, Training, Survival, Challenge }

    public enum DummyBehavior { Stand, Jump, Shield, Fight }

    public struct SlotConfig
    {
        public bool Active, Cpu;
        public int Fighter, Team, CpuLevel, Palette;
    }

    /// <summary>Everything needed to start a match. The same config and inputs always give the same match.</summary>
    public sealed class MatchConfig
    {
        /// <summary>Slots 0-3 are players, 4-7 are enemies spawned by co-op modes.</summary>
        public const int PlayerSlots = 4, TotalSlots = 8, EnemyTeam = 9;

        public MatchMode Mode = MatchMode.Stock;
        public int Stocks = 3, TimeFrames = 60 * 60 * 7, Stage, Challenge;
        /// <summary>Percent multiplier for launch power, 50-200.</summary>
        public int LaunchRate = 100;
        public bool FriendlyFire;
        public DummyBehavior Dummy;
        public uint Seed = 1;
        public SlotConfig[] Slots = new SlotConfig[PlayerSlots];

        public bool IsCoop => Mode == MatchMode.Survival || Mode == MatchMode.Challenge;

        public void Sync(StateIO io)
        {
            int mode = (int)Mode, dummy = (int)Dummy;
            io.I(ref mode); io.I(ref Stocks); io.I(ref TimeFrames); io.I(ref Stage); io.I(ref Challenge);
            io.I(ref LaunchRate); io.B(ref FriendlyFire); io.I(ref dummy); io.U(ref Seed);
            Mode = (MatchMode)mode;
            Dummy = (DummyBehavior)dummy;
            for (int i = 0; i < PlayerSlots; i++)
            {
                io.B(ref Slots[i].Active); io.B(ref Slots[i].Cpu); io.I(ref Slots[i].Fighter);
                io.I(ref Slots[i].Team); io.I(ref Slots[i].CpuLevel); io.I(ref Slots[i].Palette);
            }
        }

        public byte[] ToBytes() { var io = StateIO.Writer(); Sync(io); return io.ToArray(); }

        public static MatchConfig FromBytes(byte[] data)
        {
            var c = new MatchConfig();
            c.Sync(StateIO.Reader(data));
            c.Sanitize();
            return c;
        }

        /// <summary>Clamps every value to a legal range. The server runs this on anything a client sends.</summary>
        public void Sanitize()
        {
            Mode = (MatchMode)SimMath.Clamp((int)Mode, 0, 4);
            Dummy = (DummyBehavior)SimMath.Clamp((int)Dummy, 0, 3);
            Stocks = SimMath.Clamp(Stocks, 1, 9);
            TimeFrames = SimMath.Clamp(TimeFrames, 60 * 30, 60 * 60 * 15);
            Stage = SimMath.Clamp(Stage, 0, Content.Stages.Count - 1);
            Challenge = SimMath.Clamp(Challenge, 0, Content.Challenges.Count - 1);
            LaunchRate = SimMath.Clamp(LaunchRate, 50, 200);
            if (Seed == 0) Seed = 1;
            for (int i = 0; i < PlayerSlots; i++)
            {
                Slots[i].Fighter = SimMath.Clamp(Slots[i].Fighter, 0, Content.PlayableCount - 1);
                Slots[i].Team = SimMath.Clamp(Slots[i].Team, 0, 7);
                Slots[i].CpuLevel = SimMath.Clamp(Slots[i].CpuLevel, 1, 9);
                Slots[i].Palette = SimMath.Clamp(Slots[i].Palette, 0, 3);
            }
        }
    }
}
