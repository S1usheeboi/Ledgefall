using Ledgefall.Simulation;

namespace Ledgefall.Client
{
    public enum Build { Duelist, Golem, Spark, Keeper, Kite, Champion, Drone, Hauler, Warden }

    /// <summary>
    /// How a fighter looks. Purely visual: changing anything here can never affect gameplay.
    /// Proportions are fractions of the fighter's height.
    /// </summary>
    public sealed class Skin
    {
        public Build Build;
        public float HeadR = 0.13f, TorsoW = 0.2f, TorsoH = 0.32f, LegL = 0.42f, ArmL = 0.36f, Limb = 0.045f, Hand = 0.055f, Foot = 0.06f;
        /// <summary>Four palettes of main, second, accent and skin colour.</summary>
        public Col[][] Palettes;
        /// <summary>Signal flag emblem: pattern id drawn by <see cref="FighterArt.Flag"/>.</summary>
        public int Flag;

        private static Col[] P(uint main, uint second, uint accent, uint skin) => new[] { Col.Hex(main), Col.Hex(second), Col.Hex(accent), Col.Hex(skin) };

        private static readonly Skin[] All =
        {
            new Skin { Build = Build.Duelist, Flag = 0, TorsoW = 0.17f, LegL = 0.45f, Limb = 0.04f,
                Palettes = new[] { P(0xD8433B, 0x2A2F4A, 0xF7D560, 0xF0C29B), P(0x2E8C8A, 0x1F2B3D, 0xF3F0E6, 0xC98D63), P(0x6B4FA8, 0x231B3A, 0xF29E4C, 0x8D5A3C), P(0xF0EDE2, 0x39424E, 0xE8412F, 0xE6B48D) } },
            new Skin { Build = Build.Golem, Flag = 1, HeadR = 0.1f, TorsoW = 0.4f, TorsoH = 0.42f, LegL = 0.32f, ArmL = 0.46f, Limb = 0.075f, Hand = 0.12f, Foot = 0.1f,
                Palettes = new[] { P(0x8A8F98, 0x5C626E, 0x37D3C4, 0x737985), P(0xB07A4F, 0x7C5233, 0xFFC629, 0x96663F), P(0x4C5A78, 0x323C54, 0xFF6F91, 0x414D67), P(0x6E8F62, 0x4B6643, 0xF6F4EC, 0x5D7A53) } },
            new Skin { Build = Build.Spark, Flag = 2, HeadR = 0.21f, TorsoW = 0.21f, TorsoH = 0.26f, LegL = 0.32f, ArmL = 0.32f, Limb = 0.05f, Hand = 0.085f, Foot = 0.085f,
                Palettes = new[] { P(0xFFC629, 0x2B3A67, 0x4DE1FF, 0xE8A878), P(0xFF6FA3, 0x3B2A54, 0xFFF27A, 0x9A6340), P(0x45C46F, 0x1E3B33, 0xFFFFFF, 0xF2C7A0), P(0xF2F2F2, 0xC23B32, 0x4DE1FF, 0x6E452E) } },
            new Skin { Build = Build.Keeper, Flag = 3, HeadR = 0.115f, TorsoW = 0.2f, LegL = 0.4f,
                Palettes = new[] { P(0x1F5FA8, 0x123A6B, 0xFFD98A, 0x7A4E35), P(0x2F7F6B, 0x1B5044, 0xFFB3C7, 0xE9BE9A), P(0x7A3E57, 0x4E2538, 0x9BE8FF, 0xC9936B), P(0xE9E4D4, 0x9AA5AE, 0xFFC629, 0x5B3A28) } },
            new Skin { Build = Build.Kite, Flag = 4, HeadR = 0.14f, TorsoW = 0.2f, TorsoH = 0.3f, LegL = 0.36f, ArmL = 0.46f, Limb = 0.038f, Hand = 0.04f,
                Palettes = new[] { P(0xF4F1E6, 0xF27B35, 0x2BA6A0, 0xF27B35), P(0x3E4A7A, 0x9AD0F5, 0xFFC629, 0xFFC629), P(0xE0506B, 0xFFD9A0, 0x3B2A54, 0xFFB347), P(0x3A3F47, 0xB9D94C, 0xE8412F, 0xFFC629) } },
            new Skin { Build = Build.Champion, Flag = 5, HeadR = 0.12f, TorsoW = 0.34f, TorsoH = 0.36f, LegL = 0.38f, ArmL = 0.39f, Limb = 0.065f, Hand = 0.075f, Foot = 0.075f,
                Palettes = new[] { P(0x3A2A5C, 0xE94F8A, 0xF9E04B, 0xB87850), P(0x1F1F24, 0xE8412F, 0xF6F4EC, 0xEAB993), P(0x0F6B5C, 0xF9E04B, 0xF6F4EC, 0x7A4B31), P(0xB3541E, 0x2F2A4A, 0x4DE1FF, 0xD9A074) } },
            new Skin { Build = Build.Drone, Flag = 6, Palettes = new[] { P(0x6F7C86, 0x434D55, 0xFF7A3D, 0x59656E) } },
            new Skin { Build = Build.Hauler, Flag = 6, HeadR = 0.1f, TorsoW = 0.42f, TorsoH = 0.42f, LegL = 0.3f, ArmL = 0.48f, Limb = 0.07f, Hand = 0.11f, Foot = 0.1f, Palettes = new[] { P(0x7D6A52, 0x4F4334, 0xFF7A3D, 0x65553F) } },
            new Skin { Build = Build.Warden, Flag = 6, HeadR = 0.1f, TorsoW = 0.34f, TorsoH = 0.42f, LegL = 0.32f, ArmL = 0.5f, Limb = 0.05f, Hand = 0.09f, Foot = 0.07f, Palettes = new[] { P(0x2B2440, 0x15102A, 0x9BFFD6, 0x453A66) } }
        };

        public static Skin For(int fighter) => All[fighter];
        public Col[] Colors(int palette) => Palettes[palette % Palettes.Length];
        public static string PartKey(int fighter, string part) => Content.Fighters[fighter].Id + "/" + part;
    }
}
