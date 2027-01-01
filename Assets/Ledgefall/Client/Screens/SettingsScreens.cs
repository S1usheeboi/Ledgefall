using System;

namespace Ledgefall.Client
{
    public sealed class SettingsScreen : ListScreen
    {
        protected override string Title => "SETTINGS";
        public override void Enter()
        {
            Add("CONTROLS", () => App.Push(new ControlsScreen(DeviceKind.Pad)), "Remap controllers and both keyboard layouts.");
            Add("AUDIO", () => App.Push(new AudioScreen()));
            Add("GRAPHICS", () => App.Push(new GraphicsScreen()));
            Add("PLAYER NAME", () => App.Push(new TextScreen("PLAYER NAME", "Shown to others online.", App.Save.PlayerName, 14, false, s => { App.Save.PlayerName = Netcode.Protocol.CleanName(s); App.SaveNow(); }))).Value = () => App.Save.PlayerName;
            Toggle("Check for updates", () => App.Save.CheckUpdates, v => App.Save.CheckUpdates = v, "Asks GitHub for a newer version when the game starts.");
            Items.Add(new MenuItem
            {
                Label = "Check now", Hint = "", Value = () => App.Updates.State == UpdateState.Checking ? "Checking" : App.Updates.State == UpdateState.UpToDate ? "Up to date" : App.Updates.State == UpdateState.Available ? App.Updates.LatestVersion : "",
                Act = () => { if (App.Updates.State == UpdateState.Available || App.Updates.State == UpdateState.Ready) App.Push(new UpdateScreen()); else if (App.Updates.State != UpdateState.Checking) App.Updates.CheckAsync().ContinueWith(_ => { if (App.Updates.State == UpdateState.Failed || App.Updates.State == UpdateState.Off) App.Toast(App.Updates.Message); }); }
            });
        }
        public override void Leave() => App.SaveNow();
    }

    public sealed class AudioScreen : ListScreen
    {
        protected override string Title => "AUDIO";
        public override void Enter()
        {
            void Volume(string label, Func<int> get, Action<int> set) => Add(label, () => get() + "%", d => { set(Math.Max(0, Math.Min(100, get() + d * 5))); App.PlayMusic(Music.Menu); });
            Volume("Master volume", () => App.Save.MasterVolume, v => App.Save.MasterVolume = v);
            Volume("Music volume", () => App.Save.MusicVolume, v => App.Save.MusicVolume = v);
            Volume("Effects volume", () => App.Save.SfxVolume, v => App.Save.SfxVolume = v);
        }
        public override void Leave() => App.SaveNow();
    }

    public sealed class GraphicsScreen : ListScreen
    {
        protected override string Title => "GRAPHICS";
        public override void Enter()
        {
            Toggle("Fullscreen", () => App.Save.Fullscreen, v => { App.Save.Fullscreen = v; App.Platform.ApplyGraphics(App.Save); });
            Add("Resolution", () => App.Save.ResolutionIndex < 0 || App.Save.ResolutionIndex >= App.Platform.Resolutions.Length ? "Desktop" : App.Platform.Resolutions[App.Save.ResolutionIndex],
                d => { App.Save.ResolutionIndex = RulesScreen.Cycle(App.Save.ResolutionIndex, d, -1, App.Platform.Resolutions.Length - 1); App.Platform.ApplyGraphics(App.Save); });
            Toggle("VSync", () => App.Save.VSync, v => { App.Save.VSync = v; App.Platform.ApplyGraphics(App.Save); }, "Prevents tearing. Turn off for the lowest input delay.");
            Toggle("Screen shake", () => App.Save.ScreenShake, v => App.Save.ScreenShake = v, "Camera movement on heavy hits.");
            Toggle("Performance display", () => App.Save.ShowPerformance, v => App.Save.ShowPerformance = v, "Frame rate, slowest recent frame and memory, top left.");
        }
        public override void Leave() => App.SaveNow();
    }

    public sealed class ControlsScreen : ListScreen
    {
        private DeviceKind _kind;
        private int _waiting = -1, _grace;
        public ControlsScreen(DeviceKind kind) { _kind = kind; }
        protected override string Title => "CONTROLS";
        protected override string Subtitle => _waiting >= 0 ? "Press the new button for " + Names[_waiting] + "." : "A button already in use swaps places with the old one.";
        protected override int VisibleRows => 9;
        private static readonly string[] Names = { "Up", "Down", "Left", "Right", "Jump", "Light attack", "Heavy attack", "Special", "Shield / dodge", "Grab", "Taunt", "Pause" };
        private static readonly string[] Kinds = { "Controller", "Keyboard, left hand", "Keyboard, right hand" };

        public override void Enter()
        {
            Add("Device", () => Kinds[(int)_kind], d => _kind = (DeviceKind)RulesScreen.Cycle((int)_kind, d, 0, 2), "The left stick moves, and the D-pad works too. The right stick throws heavy attacks.");
            for (int i = 0; i < Names.Length; i++)
            {
                int n = i;
                Add(Names[i], () => { _waiting = n; _grace = 600; }).Value = () => _waiting == n ? "..." : Bindings.Label(App.Save.Bindings.Codes[(int)_kind, n], App.Input.Devices.Find(x => x.Kind == _kind)?.Family ?? "");
            }
            Add("RESET TO DEFAULTS", () => { App.Save.Bindings.Reset(_kind); App.Toast(Kinds[(int)_kind] + " controls reset."); });
        }

        public override void Tick()
        {
            if (_waiting < 0) { base.Tick(); return; }
            if (--_grace <= 0) { _waiting = -1; return; }
            if (_grace > 594) return; // Ignore the press that opened this prompt.
            var code = App.Input.AnyPressed(_kind);
            if (code == Code.None) return;
            App.Save.Bindings.Set(_kind, (GameAction)_waiting, code);
            App.Sound(Sfx.Select);
            _waiting = -1;
        }
        public override void Leave() => App.SaveNow();
    }

    /// <summary>Text entry that works from a real keyboard or an on-screen one.</summary>
    public sealed class TextScreen : Screen
    {
        private readonly string _title, _hint;
        private readonly int _max;
        private readonly bool _codes;
        private readonly Action<string> _done;
        private readonly string _keys;
        private string _text;
        private int _x, _y;
        private const int Cols = 10;

        public TextScreen(string title, string hint, string initial, int max, bool codes, Action<string> done)
        {
            _title = title; _hint = hint; _text = initial; _max = max; _codes = codes; _done = done;
            _keys = codes ? Netcode.Protocol.CodeAlphabet : "ABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789.-_ ";
        }

        private int Rows => (_keys.Length + Cols - 1) / Cols;

        public override void Tick()
        {
            bool typed = App.Typed.Length > 0;
            foreach (char raw in App.Typed)
            {
                char c = _codes ? char.ToUpperInvariant(raw) : raw;
                if (raw == '\b') Delete();
                else if (raw == '\r' || raw == '\n') { Finish(); return; }
                else if (_text.Length < _max && (_codes ? _keys.IndexOf(c) >= 0 : c >= ' ' && c < 127)) _text += c;
            }
            foreach (var n in App.Input.Navs.ToArray())
            {
                bool pad = App.Input.Find(n.Device)?.Kind == DeviceKind.Pad;
                // While someone types, letters must not also steer the on-screen keyboard.
                if (!pad) { if (App.Input.Find(n.Device).Down[(int)Code.Escape]) { App.Sound(Sfx.Back); App.Pop(); return; } continue; }
                if (typed) continue;
                if (n.X != 0) _x = (_x + n.X + Cols) % Cols;
                if (n.Y != 0) _y = (_y - n.Y + Rows) % Rows;
                if (n.X != 0 || n.Y != 0) App.Sound(Sfx.Move, 0.6f);
                int i = _y * Cols + _x;
                if (n.Accept && i < _keys.Length && _text.Length < _max) { _text += _keys[i]; App.Sound(Sfx.Select, 0.6f); }
                if (n.Alt) Delete();
                if (n.Start) { Finish(); return; }
                if (n.Back) { App.Sound(Sfx.Back); App.Pop(); return; }
            }
        }

        private void Delete() { if (_text.Length > 0) _text = _text.Substring(0, _text.Length - 1); }
        private void Finish() { App.Sound(Sfx.Select); App.Pop(); _done(_text.Trim()); }

        public override void Draw(DrawList d)
        {
            Ui.Backdrop(d, App.Time);
            Ui.Header(d, _title, _hint);
            d.Rect(-460, 250, 800, 92, Theme.Cloth);
            d.Text(_text + (App.Ticks % 60 < 30 ? "|" : ""), -835, 250, 54, Theme.Ink, Align.Left);
            for (int i = 0; i < _keys.Length; i++)
            {
                float x = -820 + i % Cols * 80, y = 130 - i / Cols * 80;
                bool on = i == _y * Cols + _x;
                d.Rect(x, y, 70, 70, on ? Theme.Yellow : Theme.Panel);
                d.Text(_keys[i] == ' ' ? "_" : _keys[i].ToString(), x, y, 34, on ? Theme.Ink : Theme.Cloth);
            }
            Ui.Footer(d, App, "Type, then Enter", App.Input.MenuPrompt("alt") + "  Delete (controller)", App.Input.MenuPrompt("start") + "  Done (controller)", App.Input.MenuPrompt("back") + "  Cancel");
        }
    }
}
