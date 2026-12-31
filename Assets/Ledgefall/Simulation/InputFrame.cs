using System;

namespace Ledgefall.Simulation
{
    [Flags]
    public enum Buttons
    {
        None = 0,
        Jump = 1,
        Light = 2,
        Heavy = 4,
        Special = 8,
        Shield = 16,
        Grab = 32,
        Taunt = 64,
        /// <summary>Set by the server while a player is disconnected: the built-in AI plays their fighter.</summary>
        CpuTakeover = 1 << 15
    }

    /// <summary>One player's input for one frame. Packs into 32 bits for the network.</summary>
    public struct InputFrame : IEquatable<InputFrame>
    {
        /// <summary>Stick position, -100..100. Up is positive Y.</summary>
        public sbyte X, Y;
        public Buttons Buttons;

        public InputFrame(int x, int y, Buttons buttons)
        {
            X = (sbyte)SimMath.Clamp(x, -100, 100);
            Y = (sbyte)SimMath.Clamp(y, -100, 100);
            Buttons = buttons;
        }

        public bool Has(Buttons b) => (Buttons & b) != 0;

        public uint Pack() => (uint)(byte)X | (uint)(byte)Y << 8 | ((uint)Buttons & 0xFFFF) << 16;

        public static InputFrame Unpack(uint v) =>
            new InputFrame(unchecked((sbyte)(byte)v), unchecked((sbyte)(byte)(v >> 8)), (Buttons)(v >> 16));

        public bool Equals(InputFrame o) => X == o.X && Y == o.Y && Buttons == o.Buttons;
        public override bool Equals(object obj) => obj is InputFrame o && Equals(o);
        public override int GetHashCode() => unchecked((int)Pack());
    }
}
