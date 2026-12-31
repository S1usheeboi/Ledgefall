using System;
using System.Collections.Generic;
using Ledgefall.Simulation;

namespace Ledgefall.Client
{
    /// <summary>Step-by-step lessons: shared basics first, then the chosen fighter's own special moves.</summary>
    public sealed class Tutorial
    {
        public sealed class Step
        {
            public string Title, Text;
            public Func<World, Fighter, bool> Done;
            public int Times = 1;
        }

        public readonly List<Step> Steps = new List<Step>();
        public int Index { get; private set; }
        public int Count { get; private set; }
        public bool Finished => Index >= Steps.Count;
        public Step Current => Finished ? null : Steps[Index];
        private bool _held;
        private int _pause = 40;

        public Tutorial(int fighter, Func<GameAction, string> key)
        {
            void Add(string title, string text, Func<World, Fighter, bool> done, int times = 1) => Steps.Add(new Step { Title = title, Text = text, Done = done, Times = times });
            bool Event(World w, SimEventType t, int slot) { foreach (var e in w.Events) if (e.Type == t && e.Slot == slot) return true; return false; }
            bool Using(Fighter f, MoveSlot s) => f.State == FState.Attack && f.Move == (int)s && f.StateFrame >= f.MoveDef.FirstActive;

            Add("Run", "Move left and right. Tilt gently to walk.", (w, f) => f.State == FState.Ground && Math.Abs(f.VX) > f.Def.RunSpeed * 8 / 10);
            Add("Jump", "Press " + key(GameAction.Jump) + ". Tap for a short hop, hold for a full jump.", (w, f) => Event(w, SimEventType.Jump, 0), 2);
            Add("Double jump", "Jump, then press " + key(GameAction.Jump) + " again in the air.", (w, f) => Event(w, SimEventType.DoubleJump, 0));
            Add("Light attack", "Get close and press " + key(GameAction.Light) + ". Add a direction for a different move.", (w, f) => Hit(w, f, false), 3);
            Add("Heavy attack", "Press " + key(GameAction.Heavy) + " with a direction. Hold it to charge.", (w, f) => Hit(w, f, true));
            Add("Percent", "Hits raise the target's percent. The higher it is, the further they fly. Knock them off the stage.", (w, f) => Event(w, SimEventType.Ko, 1));
            Add("Air attack", "Hit the partner while you are in the air.", (w, f) => !f.Grounded && Event(w, SimEventType.Hit, 1), 2);
            Add("Shield", "Hold " + key(GameAction.Shield) + " on the ground. It shrinks, so do not hold it forever.", (w, f) => f.State == FState.Shield && f.StateFrame > 25);
            Add("Roll and dodge", "While shielding, flick left or right to roll, or down to dodge on the spot.", (w, f) => f.State == FState.Roll || f.State == FState.SpotDodge, 2);
            Add("Grab", "Press " + key(GameAction.Grab) + " up close. Grabs go straight through shields.", (w, f) => Using(f, MoveSlot.Grab) && Event(w, SimEventType.Hit, 1));
            Add("Recover", "Run off the edge, then jump and use " + key(GameAction.Special) + " + up to grab the ledge.", (w, f) => f.State == FState.Ledge);

            var d = Content.Fighters[fighter];
            Add(d.Name + ": " + d[MoveSlot.NeutralSpecial].Name, "Press " + key(GameAction.Special) + " with no direction. " + Describe(d[MoveSlot.NeutralSpecial]), (w, f) => Using(f, MoveSlot.NeutralSpecial));
            Add(d.Name + ": " + d[MoveSlot.SideSpecial].Name, "Press " + key(GameAction.Special) + " + left or right. " + Describe(d[MoveSlot.SideSpecial]), (w, f) => Using(f, MoveSlot.SideSpecial));
            Add(d.Name + ": " + d[MoveSlot.UpSpecial].Name, "Press " + key(GameAction.Special) + " + up. " + Describe(d[MoveSlot.UpSpecial]), (w, f) => Using(f, MoveSlot.UpSpecial));
            Add(d.Name + ": " + d[MoveSlot.DownSpecial].Name, "Press " + key(GameAction.Special) + " + down. " + Describe(d[MoveSlot.DownSpecial]), (w, f) => Using(f, MoveSlot.DownSpecial));
        }

        private static bool Hit(World w, Fighter f, bool heavy)
        {
            bool isHeavy = f.Move >= (int)MoveSlot.SideHeavy && f.Move <= (int)MoveSlot.DownHeavy, isLight = f.Move <= (int)MoveSlot.DownLight;
            foreach (var e in w.Events) if (e.Type == SimEventType.Hit && e.Slot == 1 && (heavy ? isHeavy : isLight)) return true;
            return false;
        }

        private static string Describe(MoveDef m)
        {
            if (m.CounterStart > 0) return "Time it as an attack lands to strike back.";
            if (m.TeleportFrame > 0) return "Hold a direction to choose where you reappear.";
            if (m.Unblockable) return "It cannot be shielded.";
            if (m.ProjectileId >= 0)
            {
                var p = Content.Projectiles[m.ProjectileId];
                if (p.SpeedX == 0) return "It stays where you leave it until someone touches it.";
                if (p.Ground) return "It travels along the floor.";
                return p.Gravity > 0 ? "It flies in an arc." : "It keeps people at a distance.";
            }
            if (m.Helpless) return "It carries you upward, but you cannot act again until you land.";
            if (m.Anim == MoveAnim.Rise) return "It lifts you, and you can still act afterwards.";
            if (m.ArmorStart > 0) return "You will not flinch while it runs.";
            return m.Motions.Count > 0 ? "It covers ground fast." : "It hits all around you.";
        }

        /// <summary>Call after every simulated frame. Returns true when a step was just completed.</summary>
        public bool Watch(World w)
        {
            if (Finished) return false;
            if (_pause > 0) { _pause--; return false; }
            bool now = Current.Done(w, w.Fighters[0]);
            bool counted = now && !_held; // One long action counts once.
            _held = now;
            if (!counted || ++Count < Current.Times) return false;
            Index++;
            Count = 0;
            _held = false;
            _pause = 45;
            return true;
        }
    }
}
