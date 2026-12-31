using System;
using System.Collections.Generic;
using Ledgefall.Simulation;

namespace Ledgefall.Client
{
    /// <summary>
    /// Physical buttons. Pad names follow position, so Xbox, PlayStation and generic pads share one layout.
    /// Keyboard names match UnityEngine.InputSystem.Key, which lets the host translate them by name.
    /// </summary>
    public enum Code
    {
        None = 0,
        PadSouth, PadEast, PadWest, PadNorth, PadL1, PadR1, PadL2, PadR2, PadL3, PadR3, PadStart, PadSelect, PadUp, PadDown, PadLeft, PadRight,
        MouseLeft = 24, MouseRight, MouseMiddle,
        A = 32, B, C, D, E, F, G, H, I, J, K, L, M, N, O, P, Q, R, S, T, U, V, W, X, Y, Z,
        Digit0, Digit1, Digit2, Digit3, Digit4, Digit5, Digit6, Digit7, Digit8, Digit9,
        UpArrow, DownArrow, LeftArrow, RightArrow, Space, Enter, Escape, Backspace, Tab,
        LeftShift, RightShift, LeftCtrl, RightCtrl, LeftAlt, RightAlt,
        Comma, Period, Slash, Semicolon, Quote, LeftBracket, RightBracket, Minus, Equals,
        Numpad0, Numpad1, Numpad2, Numpad3, Numpad4, Numpad5, Numpad6, Numpad7, Numpad8, Numpad9, NumpadEnter, NumpadPlus, NumpadMinus, NumpadPeriod, NumpadMultiply, NumpadDivide,
        Count
    }

    public enum DeviceKind { Pad, KeysLeft, KeysRight }

    public enum GameAction { Up, Down, Left, Right, Jump, Light, Heavy, Special, Shield, Grab, Taunt, Pause, Count }

    /// <summary>Raw state of one device, filled in by the host each tick.</summary>
    public sealed class DeviceState
    {
        public int Id;
        public DeviceKind Kind;
        public string Name = "";
        /// <summary>"xbox", "playstation" or "" — only affects button labels.</summary>
        public string Family = "";
        public readonly bool[] Down = new bool[(int)Code.Count];
        public float LX, LY, RX, RY;
        private readonly bool[] _held = new bool[(int)Code.Count], _tapped = new bool[(int)Code.Count];

        /// <summary>
        /// Call every rendered frame. Remembers presses until the next game tick, because on fast monitors a quick
        /// tap can start and end between two ticks.
        /// </summary>
        public void Sample(Code code, bool held, bool pressedNow)
        {
            _held[(int)code] = held;
            if (pressedNow) _tapped[(int)code] = true;
        }

        /// <summary>Call once per game tick, before the tick reads <see cref="Down"/>.</summary>
        public void Commit()
        {
            for (int i = 0; i < Down.Length; i++) { Down[i] = _held[i] || _tapped[i]; _tapped[i] = false; }
        }
    }

    public sealed class Bindings
    {
        public readonly Code[,] Codes = new Code[3, (int)GameAction.Count];

        public Bindings() { for (int k = 0; k < 3; k++) Reset((DeviceKind)k); }

        public void Reset(DeviceKind kind)
        {
            Code[] d = kind == DeviceKind.Pad
                ? new[] { Code.PadUp, Code.PadDown, Code.PadLeft, Code.PadRight, Code.PadSouth, Code.PadWest, Code.PadNorth, Code.PadEast, Code.PadR1, Code.PadL1, Code.PadSelect, Code.PadStart }
                : kind == DeviceKind.KeysLeft
                    ? new[] { Code.W, Code.S, Code.A, Code.D, Code.Space, Code.F, Code.G, Code.H, Code.LeftShift, Code.R, Code.T, Code.Escape }
                    : new[] { Code.UpArrow, Code.DownArrow, Code.LeftArrow, Code.RightArrow, Code.Numpad0, Code.Numpad1, Code.Numpad2, Code.Numpad3, Code.NumpadEnter, Code.NumpadPeriod, Code.Numpad5, Code.NumpadPlus };
            for (int i = 0; i < d.Length; i++) Codes[(int)kind, i] = d[i];
        }

        public Code Get(DeviceKind kind, GameAction a) => Codes[(int)kind, (int)a];

        /// <summary>Assigns a button. If another action already used it, the two swap, so nothing ends up unbound.</summary>
        public void Set(DeviceKind kind, GameAction action, Code code)
        {
            var old = Get(kind, action);
            for (int i = 0; i < (int)GameAction.Count; i++)
                if (Codes[(int)kind, i] == code) Codes[(int)kind, i] = old;
            Codes[(int)kind, (int)action] = code;
        }

        public static string Label(Code c, string family = "")
        {
            bool ps = family == "playstation";
            switch (c)
            {
                case Code.PadSouth: return ps ? "Cross" : "A";
                case Code.PadEast: return ps ? "Circle" : "B";
                case Code.PadWest: return ps ? "Square" : "X";
                case Code.PadNorth: return ps ? "Triangle" : "Y";
                case Code.PadL1: return ps ? "L1" : "LB";
                case Code.PadR1: return ps ? "R1" : "RB";
                case Code.PadL2: return ps ? "L2" : "LT";
                case Code.PadR2: return ps ? "R2" : "RT";
                case Code.PadStart: return ps ? "Options" : "Menu";
                case Code.PadSelect: return ps ? "Create" : "View";
                case Code.PadUp: return "D-pad up";
                case Code.PadDown: return "D-pad down";
                case Code.PadLeft: return "D-pad left";
                case Code.PadRight: return "D-pad right";
                case Code.PadL3: return "Left stick click";
                case Code.PadR3: return "Right stick click";
            }
            string s = c.ToString();
            if (s.StartsWith("Digit")) return s.Substring(5);
            if (s.StartsWith("Numpad")) return "Num " + s.Substring(6);
            var words = new System.Text.StringBuilder();
            for (int i = 0; i < s.Length; i++) { if (i > 0 && char.IsUpper(s[i])) words.Append(' '); words.Append(i > 0 ? char.ToLower(s[i]) : s[i]); }
            return words.ToString();
        }
    }

    /// <summary>Menu actions from one device this tick, with auto-repeat on directions.</summary>
    public struct Nav
    {
        public int Device;
        public int X, Y;
        public bool Accept, Back, Start, Alt, Alt2, PrevTab, NextTab;
        public bool Any => X != 0 || Y != 0 || Accept || Back || Start || Alt || Alt2 || PrevTab || NextTab;
    }

    /// <summary>Tracks connected devices and turns raw buttons into game inputs and menu actions.</summary>
    public sealed class InputHub
    {
        private sealed class Track { public bool[] Prev = new bool[(int)Code.Count]; public bool[] Pressed = new bool[(int)Code.Count]; public int DirX, DirY, Hold; public Nav Nav; public bool Seen; }

        private const float Dead = 0.24f;
        private readonly Dictionary<int, Track> _tracks = new Dictionary<int, Track>();
        public readonly List<DeviceState> Devices = new List<DeviceState>();
        public readonly Bindings Bindings;
        public readonly List<Nav> Navs = new List<Nav>();
        /// <summary>Device used most recently, so prompts can show the right button names.</summary>
        public int LastDevice { get; private set; }

        public InputHub(Bindings bindings) { Bindings = bindings; }

        public DeviceState Find(int id) => Devices.Find(d => d.Id == id);
        public bool Connected(int id) => Find(id) != null;

        public void Update(List<DeviceState> current)
        {
            Devices.Clear();
            Devices.AddRange(current);
            Navs.Clear();
            foreach (var t in _tracks.Values) t.Seen = false;
            foreach (var d in Devices)
            {
                if (!_tracks.TryGetValue(d.Id, out var t))
                {
                    // A new device starts from its current state, so plugging in while holding a button does nothing.
                    t = _tracks[d.Id] = new Track();
                    Array.Copy(d.Down, t.Prev, d.Down.Length);
                }
                t.Seen = true;
                for (int i = 0; i < d.Down.Length; i++) { t.Pressed[i] = d.Down[i] && !t.Prev[i]; t.Prev[i] = d.Down[i]; }
                t.Nav = ReadNav(d, t);
                if (t.Nav.Any) { LastDevice = d.Id; Navs.Add(t.Nav); }
            }
            var gone = new List<int>();
            foreach (var p in _tracks) if (!p.Value.Seen) gone.Add(p.Key);
            foreach (int id in gone) _tracks.Remove(id);
        }

        private Nav ReadNav(DeviceState d, Track t)
        {
            bool Hit(Code c) => t.Pressed[(int)c];
            bool Act(GameAction a) => Hit(Bindings.Get(d.Kind, a));
            var n = new Nav { Device = d.Id };
            Move(d, out float mx, out float my);
            int dx = Math.Abs(mx) > 0.55f && Math.Abs(mx) >= Math.Abs(my) ? Math.Sign(mx) : 0, dy = Math.Abs(my) > 0.55f && dx == 0 ? Math.Sign(my) : 0;
            if (dx != t.DirX || dy != t.DirY) { t.DirX = dx; t.DirY = dy; t.Hold = 0; n.X = dx; n.Y = dy; }
            else if ((dx != 0 || dy != 0) && ++t.Hold > 22 && t.Hold % 6 == 0) { n.X = dx; n.Y = dy; }

            if (d.Kind == DeviceKind.Pad)
            {
                n.Accept = Hit(Code.PadSouth); n.Back = Hit(Code.PadEast); n.Alt = Hit(Code.PadWest); n.Alt2 = Hit(Code.PadNorth);
                n.Start = Hit(Code.PadStart); n.PrevTab = Hit(Code.PadL1); n.NextTab = Hit(Code.PadR1);
            }
            else if (d.Kind == DeviceKind.KeysLeft)
            {
                n.Accept = Hit(Code.Space) || Act(GameAction.Light); n.Back = Hit(Code.Escape) || Act(GameAction.Heavy); n.Alt = Act(GameAction.Special); n.Alt2 = Act(GameAction.Grab);
                n.Start = Hit(Code.Tab); n.PrevTab = Hit(Code.Q); n.NextTab = Hit(Code.E);
            }
            else
            {
                n.Accept = Hit(Code.Enter) || Hit(Code.NumpadEnter) || Act(GameAction.Light); n.Back = Hit(Code.Backspace) || Act(GameAction.Heavy); n.Alt = Act(GameAction.Special); n.Alt2 = Act(GameAction.Grab);
                n.Start = Act(GameAction.Pause); n.PrevTab = Hit(Code.Numpad7); n.NextTab = Hit(Code.Numpad9);
            }
            return n;
        }

        private void Move(DeviceState d, out float x, out float y)
        {
            bool On(GameAction a) => d.Down[(int)Bindings.Get(d.Kind, a)];
            x = (On(GameAction.Right) ? 1 : 0) - (On(GameAction.Left) ? 1 : 0);
            y = (On(GameAction.Up) ? 1 : 0) - (On(GameAction.Down) ? 1 : 0);
            if (d.Kind != DeviceKind.Pad || x != 0 || y != 0) return;
            float len = (float)Math.Sqrt(d.LX * d.LX + d.LY * d.LY);
            if (len < Dead) return;
            // Rescale past the dead zone so gentle tilts still walk, and reach full speed slightly before the rim.
            float scaled = Math.Min(1, (len - Dead) / (0.92f - Dead));
            x = d.LX / len * scaled;
            y = d.LY / len * scaled;
        }

        /// <summary>This device's fighter controls for the current tick.</summary>
        public InputFrame Game(int id)
        {
            var d = Find(id);
            if (d == null) return default;
            bool On(GameAction a) => d.Down[(int)Bindings.Get(d.Kind, a)];
            Move(d, out float x, out float y);
            var b = Buttons.None;
            if (On(GameAction.Jump)) b |= Buttons.Jump;
            if (On(GameAction.Light)) b |= Buttons.Light;
            if (On(GameAction.Heavy)) b |= Buttons.Heavy;
            if (On(GameAction.Special)) b |= Buttons.Special;
            if (On(GameAction.Shield)) b |= Buttons.Shield;
            if (On(GameAction.Grab)) b |= Buttons.Grab;
            if (On(GameAction.Taunt)) b |= Buttons.Taunt;
            if (d.Kind == DeviceKind.Pad)
            {
                if (d.Down[(int)Code.PadR2] && !Bound(d.Kind, Code.PadR2)) b |= Buttons.Shield;
                if (d.Down[(int)Code.PadL2] && !Bound(d.Kind, Code.PadL2)) b |= Buttons.Shield;
                // The right stick is a shortcut for aimed heavy attacks.
                if (Math.Abs(d.RX) > 0.6f || Math.Abs(d.RY) > 0.6f)
                {
                    b |= Buttons.Heavy;
                    x = Math.Abs(d.RX) >= Math.Abs(d.RY) ? Math.Sign(d.RX) : 0;
                    y = x == 0 ? Math.Sign(d.RY) : 0;
                }
            }
            return new InputFrame((int)(x * 100), (int)(y * 100), b);
        }

        private bool Bound(DeviceKind k, Code c) { for (int i = 0; i < (int)GameAction.Count; i++) if (Bindings.Codes[(int)k, i] == c) return true; return false; }

        public bool PausePressed(int id)
        {
            var d = Find(id);
            return d != null && _tracks[id].Pressed[(int)Bindings.Get(d.Kind, GameAction.Pause)];
        }

        /// <summary>First button newly pressed on any device of a kind. Used while rebinding.</summary>
        public Code AnyPressed(DeviceKind kind)
        {
            foreach (var d in Devices)
            {
                if (d.Kind != kind) continue;
                for (int i = 1; i < d.Down.Length; i++)
                    if (_tracks[d.Id].Pressed[i]) return (Code)i;
            }
            return Code.None;
        }

        public string Prompt(GameAction a) { var d = Find(LastDevice); return d == null ? "" : Bindings.Label(Bindings.Get(d.Kind, a), d.Family); }

        /// <summary>Label for a menu button on the device last used.</summary>
        public string MenuPrompt(string action)
        {
            var d = Find(LastDevice);
            var kind = d?.Kind ?? DeviceKind.KeysLeft;
            string fam = d?.Family ?? "";
            switch (action)
            {
                case "accept": return kind == DeviceKind.Pad ? Bindings.Label(Code.PadSouth, fam) : kind == DeviceKind.KeysLeft ? "Space" : "Enter";
                case "back": return kind == DeviceKind.Pad ? Bindings.Label(Code.PadEast, fam) : kind == DeviceKind.KeysLeft ? "Esc" : "Backspace";
                case "alt": return kind == DeviceKind.Pad ? Bindings.Label(Code.PadWest, fam) : Bindings.Label(Bindings.Get(kind, GameAction.Special));
                case "alt2": return kind == DeviceKind.Pad ? Bindings.Label(Code.PadNorth, fam) : Bindings.Label(Bindings.Get(kind, GameAction.Grab));
                case "tabs": return kind == DeviceKind.Pad ? Bindings.Label(Code.PadL1, fam) + " / " + Bindings.Label(Code.PadR1, fam) : kind == DeviceKind.KeysLeft ? "Q / E" : "Num 7 / 9";
                default: return kind == DeviceKind.Pad ? Bindings.Label(Code.PadStart, fam) : kind == DeviceKind.KeysLeft ? "Tab" : Bindings.Label(Bindings.Get(kind, GameAction.Pause));
            }
        }
    }
}
