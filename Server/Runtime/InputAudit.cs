using System;
using Ledgefall.Simulation;

namespace Ledgefall.Server
{
    /// <summary>
    /// Counts signs of automated play for one seat. It only writes a note for a person to read: nothing is blocked and
    /// nobody is banned, because every sign here also has innocent causes. Damage, speed and results need no detection,
    /// since the server computes them itself.
    /// </summary>
    public sealed class InputAudit
    {
        /// <summary>Fast human button mashing tops out around 12-15 presses a second.</summary>
        public const int MachinePressesPerSecond = 25, SustainedSeconds = 10, ParryMinimum = 12;

        private Buttons _held;
        private int _frames, _pressesThisSecond, _fastSeconds;
        public int Late, Parries, Blocks;

        public void Frame(InputFrame input)
        {
            int fresh = (int)(input.Buttons & ~_held);
            for (; fresh != 0; fresh &= fresh - 1) _pressesThisSecond++;
            _held = input.Buttons;
            if (++_frames % World.Fps != 0) return;
            if (_pressesThisSecond >= MachinePressesPerSecond) _fastSeconds++;
            _pressesThisSecond = 0;
        }

        public void Event(SimEventType type)
        {
            if (type == SimEventType.Parry) Parries++;
            else if (type == SimEventType.Block) Blocks++;
        }

        /// <summary>A note for a reviewer, or null when nothing stands out.</summary>
        public string Review()
        {
            string note = null;
            void Add(string s) => note = note == null ? s : note + "; " + s;
            if (_fastSeconds >= SustainedSeconds) Add($"machine-like pressing for {_fastSeconds} s");
            // The parry window is 4 frames. Hitting it almost every time is beyond people.
            if (Parries >= ParryMinimum && Parries * 100 >= (Parries + Blocks) * 90) Add($"{Parries} parries in {Parries + Blocks} blocked hits");
            if (_frames > 600 && Late * 100 > _frames * 25) Add($"{Late * 100 / _frames}% late inputs (bad connection or lag switch)");
            return note;
        }
    }
}
