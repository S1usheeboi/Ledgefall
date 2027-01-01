using Ledgefall.Simulation;

namespace Ledgefall.Client
{
    public enum Build { Duelist, Golem, Spark, Keeper, Kite, Champion, Harpooner, Beekeeper, Skater, Knight, Moth, Drummer, Badger, Sculptor, Robot, Inker, Drone, Hauler, Warden }

    /// <summary>
    /// How a fighter looks. Purely visual: changing anything here can never affect gameplay.
    /// Proportions are fractions of the fighter's height.
    /// </summary>
    public sealed class Skin
    {
        public Build Build;
        public float HeadR = 0.13f, TorsoW = 0.2f, TorsoH = 0.32f, LegL = 0.42f, ArmL = 0.36f, Limb = 0.045f, Hand = 0.055f, Foot = 0.06f;
        /// <summary>Width of the hips compared with the shoulders.</summary>
        public float Taper = 0.72f;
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
            new Skin { Build = Build.Harpooner, Flag = 7, HeadR = 0.115f, TorsoW = 0.2f, LegL = 0.43f, Limb = 0.046f,
                Palettes = new[] { P(0x1E4E79, 0xE9E4D4, 0xE8A33D, 0xB9784F), P(0x7C2E3B, 0x2B2F3A, 0xF2D79B, 0xF0C29B), P(0x2E6B57, 0xF1E9D2, 0xE8412F, 0x6E452E), P(0x3A3F47, 0xFFC629, 0xF6F4EC, 0xE2A97E) } },
            new Skin { Build = Build.Beekeeper, Flag = 8, HeadR = 0.14f, TorsoW = 0.32f, TorsoH = 0.34f, LegL = 0.3f, ArmL = 0.36f, Limb = 0.06f, Hand = 0.07f, Foot = 0.085f, Taper = 1.08f,
                Palettes = new[] { P(0xF2E6C4, 0xB98B4E, 0xFFB21A, 0xE9BE9A), P(0xA9C6B0, 0x50705A, 0xFFC629, 0x9A6340), P(0xE7B7A0, 0x8C4B3C, 0xFF7A3D, 0xF0C29B), P(0x6F7FA6, 0x3A4568, 0xFFD64D, 0x7A4E35) } },
            new Skin { Build = Build.Skater, Flag = 9, HeadR = 0.15f, TorsoW = 0.18f, TorsoH = 0.3f, LegL = 0.42f, ArmL = 0.34f, Limb = 0.044f, Hand = 0.055f, Foot = 0.075f,
                Palettes = new[] { P(0x6C3FD1, 0xF3F0FF, 0x4DF0E0, 0xA86B47), P(0xFF5C8A, 0x2A2140, 0xFFE95C, 0xEAB993), P(0x1F8FE0, 0xF6F4EC, 0xFF8A3D, 0x6E452E), P(0x23262F, 0xB9F23C, 0xFF4D6D, 0xD9A074) } },
            new Skin { Build = Build.Knight, Flag = 10, HeadR = 0.12f, TorsoW = 0.28f, TorsoH = 0.35f, LegL = 0.39f, ArmL = 0.37f, Limb = 0.058f, Hand = 0.068f, Foot = 0.078f, Taper = 0.8f,
                Palettes = new[] { P(0xAEB8C2, 0x3E7D4B, 0xB15BD1, 0x8C97A3), P(0xC99A4B, 0x6B2F3A, 0xF6F4EC, 0xA97F38), P(0x5B6678, 0x2F5FA8, 0xFFC629, 0x4A5464), P(0xE6E9EE, 0xD0473C, 0x49C5B6, 0xC3CAD3) } },
            new Skin { Build = Build.Moth, Flag = 11, HeadR = 0.135f, TorsoW = 0.19f, TorsoH = 0.28f, LegL = 0.42f, ArmL = 0.34f, Limb = 0.036f, Hand = 0.042f,
                Palettes = new[] { P(0xEDE3D0, 0x8B6FA8, 0xFFD27A, 0x5A4A6E), P(0x54698C, 0xC9D8F0, 0x8CF5FF, 0x2F3D58), P(0xC9785F, 0xF7DDB0, 0xFFF0A0, 0x6B352A), P(0x4B5A46, 0xB7D18A, 0xFF9BD0, 0x2D382B) } },
            new Skin { Build = Build.Drummer, Flag = 12, HeadR = 0.12f, TorsoW = 0.29f, TorsoH = 0.35f, LegL = 0.39f, ArmL = 0.38f, Limb = 0.055f, Hand = 0.072f, Foot = 0.07f, Taper = 0.85f,
                Palettes = new[] { P(0xE8772E, 0x7A2C1E, 0xF7D560, 0x9A6340), P(0x3F8F8A, 0x1E4648, 0xFFE3A0, 0xD9A074), P(0xB23A5E, 0x4E1830, 0xF6F4EC, 0x6E452E), P(0xF1EDE0, 0x4A5A6A, 0xE8412F, 0xEAB993) } },
            new Skin { Build = Build.Badger, Flag = 13, HeadR = 0.15f, TorsoW = 0.33f, TorsoH = 0.33f, LegL = 0.27f, ArmL = 0.41f, Limb = 0.066f, Hand = 0.085f, Foot = 0.085f, Taper = 1f,
                Palettes = new[] { P(0x6F7680, 0x2F343B, 0xFFC629, 0xF3F0E6), P(0x9A6A42, 0x4A2F1E, 0x4DE1FF, 0xF7E6C8), P(0x4E5B7A, 0x232A3F, 0xFF7A3D, 0xDCE4F2), P(0xC9C4B8, 0x6E5B4A, 0x45C46F, 0xFFFFFF) } },
            new Skin { Build = Build.Sculptor, Flag = 14, HeadR = 0.125f, TorsoW = 0.26f, TorsoH = 0.33f, LegL = 0.38f, ArmL = 0.37f, Limb = 0.056f, Hand = 0.065f, Foot = 0.075f, Taper = 0.95f,
                Palettes = new[] { P(0x3FA7D6, 0xF4FAFF, 0xA8F0FF, 0xE6B48D), P(0xD65A7C, 0xFFF1F4, 0xC8B8FF, 0x8D5A3C), P(0x3B4A6B, 0xDDE6F5, 0x7CFFD4, 0xF2C7A0), P(0xE8A33D, 0xFFF8E8, 0x9BE8FF, 0x5B3A28) } },
            new Skin { Build = Build.Robot, Flag = 15, HeadR = 0.14f, TorsoW = 0.34f, TorsoH = 0.37f, LegL = 0.33f, ArmL = 0.42f, Limb = 0.045f, Hand = 0.095f, Foot = 0.095f, Taper = 0.92f,
                Palettes = new[] { P(0xD65A3A, 0xC9D2DC, 0x6BF0FF, 0x7D8894), P(0x3C7FB8, 0xE5D9B8, 0xFFD64D, 0x8A7F66), P(0x5FA05A, 0xDCE4E0, 0xFF9B3D, 0x6F7C74), P(0xE8E3D2, 0xB0543C, 0x7CFF9B, 0x8C8676) } },
            new Skin { Build = Build.Inker, Flag = 16, HeadR = 0.125f, TorsoW = 0.19f, TorsoH = 0.31f, LegL = 0.42f, ArmL = 0.37f, Limb = 0.042f, Hand = 0.05f,
                Palettes = new[] { P(0x2C2F5E, 0xE8DCC0, 0x3CC6B8, 0xF0C29B), P(0x6B2346, 0xF3E3D0, 0xFFB21A, 0x7A4E35), P(0x1F4F46, 0xEFE8D2, 0xFF6F91, 0xC98D63), P(0xEAE4D6, 0x3A3A4A, 0x7A5CFF, 0xD9A074) } },
            new Skin { Build = Build.Drone, Flag = 6, Palettes = new[] { P(0x6F7C86, 0x434D55, 0xFF7A3D, 0x59656E) } },
            new Skin { Build = Build.Hauler, Flag = 6, HeadR = 0.1f, TorsoW = 0.42f, TorsoH = 0.42f, LegL = 0.3f, ArmL = 0.48f, Limb = 0.07f, Hand = 0.11f, Foot = 0.1f, Palettes = new[] { P(0x7D6A52, 0x4F4334, 0xFF7A3D, 0x65553F) } },
            new Skin { Build = Build.Warden, Flag = 6, HeadR = 0.1f, TorsoW = 0.34f, TorsoH = 0.42f, LegL = 0.32f, ArmL = 0.5f, Limb = 0.05f, Hand = 0.09f, Foot = 0.07f, Palettes = new[] { P(0x2B2440, 0x15102A, 0x9BFFD6, 0x453A66) } }
        };

        public static Skin For(int fighter) => All[fighter];
        public Col[] Colors(int palette) => Palettes[palette % Palettes.Length];
    }
}
