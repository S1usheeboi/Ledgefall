using System;
using System.Collections.Generic;
using Ledgefall.Simulation;

namespace Ledgefall.Netcode
{
    /// <summary>
    /// The only thing gameplay screens know about networking. Local and online matches look the same
    /// from here, so the network layer can be replaced without touching the game.
    /// </summary>
    public interface IMatchSession
    {
        World World { get; }
        bool Online { get; }
        /// <summary>Events to show this tick. Never repeats an event, even when frames are re-simulated.</summary>
        List<SimEvent> FreshEvents { get; }
        void Tick(InputFrame[] localInputs);
    }

    public sealed class LocalSession : IMatchSession
    {
        public World World { get; }
        public bool Online => false;
        public List<SimEvent> FreshEvents => World.Events;
        public LocalSession(MatchConfig config) { World = new World(config); }
        public void Tick(InputFrame[] localInputs) => World.Step(localInputs);
    }

    /// <summary>
    /// Predicts remote inputs so the local player feels no network delay, then rewinds and replays when the
    /// server's confirmed inputs differ from the guess.
    /// </summary>
    public sealed class RollbackSession : IMatchSession
    {
        public const int InputDelay = 2, MaxPrediction = 28;
        private const int Ring = 256;

        private readonly byte[][] _states = new byte[Ring][];
        private readonly int[] _stateFrame = new int[Ring];
        private readonly InputFrame[][] _used = new InputFrame[Ring][];
        private readonly InputFrame[][] _confirmed = new InputFrame[Ring][];
        private readonly InputFrame[] _local = new InputFrame[Ring];
        private readonly int[] _localFrame = new int[Ring];
        private readonly InputFrame[] _lastConfirmed = new InputFrame[MatchConfig.PlayerSlots];
        private readonly HashSet<long> _seen = new HashSet<long>();
        private int _rollbackFrom = int.MaxValue;
        private int _checkFrame = -1;
        private uint _checkHash;

        public World World { get; }
        public bool Online => true;
        public int LocalSlot { get; }
        public List<SimEvent> FreshEvents { get; } = new List<SimEvent>();
        public int ConfirmedFrame { get; private set; }
        /// <summary>Set when our state disagrees with the server's. Cleared by <see cref="ApplySnapshot"/>.</summary>
        public bool Desynced { get; private set; }
        public int Rollbacks { get; private set; }
        public int LongestRollback { get; private set; }
        public bool Stalled { get; private set; }

        public RollbackSession(MatchConfig config, int localSlot)
        {
            World = new World(config);
            LocalSlot = localSlot;
            for (int i = 0; i < Ring; i++)
            {
                _used[i] = new InputFrame[MatchConfig.PlayerSlots];
                _confirmed[i] = new InputFrame[MatchConfig.PlayerSlots];
                _localFrame[i] = -1;
                _stateFrame[i] = -1;
            }
            Store(0, World.Save());
        }

        public InputFrame LocalInput(int frame) => _localFrame[frame % Ring] == frame ? _local[frame % Ring] : default;
        public int LatestLocalFrame => World.Frame + InputDelay;

        /// <summary>Feeds the server's final inputs for a frame. Frames must arrive in order; others are ignored.</summary>
        public void Confirm(int frame, InputFrame[] inputs)
        {
            if (frame != ConfirmedFrame + 1 || frame > World.Frame + Ring / 2) return;
            Array.Copy(inputs, _confirmed[frame % Ring], MatchConfig.PlayerSlots);
            Array.Copy(inputs, _lastConfirmed, MatchConfig.PlayerSlots);
            ConfirmedFrame = frame;
            if (frame > World.Frame) return;
            var used = _used[frame % Ring];
            for (int i = 0; i < MatchConfig.PlayerSlots; i++)
                if (!used[i].Equals(inputs[i])) { _rollbackFrom = Math.Min(_rollbackFrom, frame); return; }
        }

        public void CheckHash(int frame, uint hash)
        {
            _checkFrame = frame;
            _checkHash = hash;
        }

        public void ApplySnapshot(int frame, byte[] state)
        {
            World.LoadUntrusted(state);
            if (World.Frame != frame) throw new FormatException("Snapshot is for another frame.");
            ConfirmedFrame = frame;
            Store(frame, state);
            _rollbackFrom = int.MaxValue;
            _checkFrame = -1;
            Desynced = false;
        }

        public void Tick(InputFrame[] localInputs)
        {
            FreshEvents.Clear();
            ApplyCorrections();
            Stalled = World.Frame - ConfirmedFrame >= MaxPrediction;
            if (Stalled) return;
            int target = World.Frame + 1 + InputDelay;
            _local[target % Ring] = localInputs[LocalSlot];
            _localFrame[target % Ring] = target;
            StepOnce();
        }

        /// <summary>Replays from the earliest wrong guess up to the present.</summary>
        private void ApplyCorrections()
        {
            if (_rollbackFrom <= World.Frame)
            {
                int present = World.Frame;
                Rollbacks++;
                LongestRollback = Math.Max(LongestRollback, present - _rollbackFrom + 1);
                World.Load(_states[(_rollbackFrom - 1) % Ring]);
                _rollbackFrom = int.MaxValue;
                while (World.Frame < present) StepOnce();
            }
            if (_checkFrame < 0 || _checkFrame > ConfirmedFrame || _checkFrame > World.Frame) return;
            // Frames from before a snapshot were never simulated here, so there is nothing to compare.
            if (_stateFrame[_checkFrame % Ring] == _checkFrame && StateIO.Hash(_states[_checkFrame % Ring]) != _checkHash) Desynced = true;
            _checkFrame = -1;
        }

        private void Store(int frame, byte[] state)
        {
            _states[frame % Ring] = state;
            _stateFrame[frame % Ring] = frame;
        }

        private void StepOnce()
        {
            int frame = World.Frame + 1;
            var used = _used[frame % Ring];
            for (int i = 0; i < used.Length; i++)
                used[i] = frame <= ConfirmedFrame ? _confirmed[frame % Ring][i] : i == LocalSlot ? LocalInput(frame) : _lastConfirmed[i];
            World.Step(used);
            Store(frame, World.Save());
            foreach (var e in World.Events)
                if (_seen.Add((long)frame << 16 | (long)(e.Slot + 1) << 8 | (long)e.Type)) FreshEvents.Add(e);
            if (_seen.Count > 4000) _seen.RemoveWhere(k => k >> 16 < frame - 300);
        }
    }
}
