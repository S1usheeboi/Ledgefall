using System;

namespace Ledgefall.Simulation
{
    /// <summary>
    /// One routine per type both saves and loads it, so a field can never be written but not read.
    /// Used for rollback snapshots, reconnect snapshots and desync hashes.
    /// </summary>
    public sealed class StateIO
    {
        private byte[] _buffer;
        private int _pos;
        private readonly bool _reading;

        private StateIO(byte[] buffer, bool reading)
        {
            _buffer = buffer;
            _reading = reading;
        }

        public bool Reading => _reading;

        public static StateIO Writer() => new StateIO(new byte[2048], false);
        public static StateIO Reader(byte[] data) => new StateIO(data, true);

        public byte[] ToArray()
        {
            var result = new byte[_pos];
            Buffer.BlockCopy(_buffer, 0, result, 0, _pos);
            return result;
        }

        public void I(ref int v)
        {
            if (_reading)
            {
                if (_pos + 4 > _buffer.Length) throw new FormatException("Snapshot is truncated.");
                v = _buffer[_pos] | _buffer[_pos + 1] << 8 | _buffer[_pos + 2] << 16 | _buffer[_pos + 3] << 24;
            }
            else
            {
                if (_pos + 4 > _buffer.Length) Array.Resize(ref _buffer, _buffer.Length * 2);
                _buffer[_pos] = (byte)v;
                _buffer[_pos + 1] = (byte)(v >> 8);
                _buffer[_pos + 2] = (byte)(v >> 16);
                _buffer[_pos + 3] = (byte)(v >> 24);
            }
            _pos += 4;
        }

        public void U(ref uint v)
        {
            int i = unchecked((int)v);
            I(ref i);
            v = unchecked((uint)i);
        }

        public void B(ref bool v)
        {
            int i = v ? 1 : 0;
            I(ref i);
            v = i != 0;
        }

        /// <summary>FNV-1a hash of a snapshot.</summary>
        public static uint Hash(byte[] data)
        {
            uint h = 2166136261;
            foreach (byte b in data) h = unchecked((h ^ b) * 16777619);
            return h;
        }
    }
}
