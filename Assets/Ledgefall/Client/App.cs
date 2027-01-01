using System;
using System.Collections.Generic;
using System.IO;
using Ledgefall.Netcode;
using Ledgefall.Simulation;

namespace Ledgefall.Client
{
    /// <summary>Everything the game needs from the engine. Unity implements this; tests use a stand-in.</summary>
    public interface IPlatform
    {
        string Version { get; }
        /// <summary>"owner/name" on GitHub, written into release builds. Empty otherwise.</summary>
        string Repository { get; }
        string UserFolder { get; }
        string[] Resolutions { get; }
        void PlaySound(Sfx sound, float volume, float pitch);
        void PlayMusic(Music music, float volume);
        void ApplyGraphics(SaveData save);
        void OpenUrl(string url);
        void CopyText(string text);
        void Quit();
        /// <summary>Runs a game server inside this process. Returns null on success or a reason on failure.</summary>
        string StartHost(int port);
        void StopHost();
        bool Hosting { get; }
        string LanAddress { get; }
        /// <summary>Folder of the installed game, or null when running in the editor.</summary>
        string InstallFolder { get; }
        /// <summary>True where the updater can replace the installed game. Only Windows, for now.</summary>
        bool CanSelfUpdate { get; }
        /// <summary>Frame rate and memory, for the optional performance display.</summary>
        string Performance { get; }
        void InstallUpdate(UpdateService update);
    }

    public struct Pointer { public float X, Y; public bool Moved, Clicked, RightClicked; }

    /// <summary>The running game: owns shared services and the stack of screens. Tick at 60 Hz, draw whenever.</summary>
    public sealed class App
    {
        public readonly IPlatform Platform;
        public readonly SaveData Save;
        public readonly InputHub Input;
        public readonly NetClient Net = new NetClient();
        public readonly UpdateService Updates;
        public readonly Random Random = new Random();
        private readonly List<Screen> _stack = new List<Screen>();
        private readonly string _savePath;
        private string _toast = "";
        private int _toastTime, _curtain;
        private System.Threading.Tasks.Task<List<string>> _integrity;
        /// <summary>True when game files differ from the ones that were shipped.</summary>
        public bool Modified { get; private set; }

        public int Ticks { get; private set; }
        public float Time => Ticks / 60f;
        public Pointer Pointer;
        /// <summary>Characters typed since the last tick.</summary>
        public string Typed = "";
        public Screen Top => _stack[_stack.Count - 1];

        public App(IPlatform platform)
        {
            Platform = platform;
            _savePath = Path.Combine(platform.UserFolder, "save.txt");
            Save = SaveData.Load(_savePath);
            Input = new InputHub(Save.Bindings);
            Updates = new UpdateService(platform.Repository, platform.Version, Path.Combine(platform.UserFolder, "updates")) { SelfInstall = platform.CanSelfUpdate };
            platform.ApplyGraphics(Save);
            Push(new TitleScreen());
            if (Save.CheckUpdates) _ = Updates.CheckAsync();
            string install = platform.InstallFolder;
            if (install != null && File.Exists(Path.Combine(install, UpdateInstaller.Marker))) _integrity = System.Threading.Tasks.Task.Run(() => UpdateInstaller.Verify(install));
        }

        public void Tick(List<DeviceState> devices)
        {
            Ticks++;
            if (_integrity != null && _integrity.IsCompleted)
            {
                Modified = _integrity.IsFaulted || _integrity.Result.Count > 0;
                if (Modified) Toast("Some game files were changed or damaged. Download the game again to repair it.");
                _integrity = null;
            }
            Input.Update(devices);
            if (Net.State != NetState.Offline && !(Top is MatchScreen m && m.DrivesNetwork)) Net.Update(default);
            if (_toastTime > 0) _toastTime--;
            if (_curtain > 0) _curtain--;
            Top.Tick();
            Typed = "";
            Pointer.Moved = Pointer.Clicked = Pointer.RightClicked = false;
        }

        public void Draw(DrawList d)
        {
            d.Clear();
            int first = _stack.Count - 1;
            while (first > 0 && _stack[first].Overlay) first--;
            for (int i = first; i < _stack.Count; i++) _stack[i].Draw(d);
            if (_toastTime > 0)
            {
                float a = Math.Min(1, _toastTime / 15f);
                d.Rect(0, 470, 1100, 64, Theme.Ink.Fade(0.92f * a));
                d.Rect(-541, 470, 18, 64, Theme.Yellow.Fade(a));
                d.Text(_toast, 0, 470, 30, Theme.Cloth.Fade(a));
            }
            DrawVersion(d);
            if (_curtain > 0)
            {
                // Two signal-flag bars sweep off when a new screen arrives.
                float t = _curtain / 12f;
                d.Rect(0, 540 - 270 * t * t, 1960, 545 * t * t, Theme.Yellow);
                d.Rect(0, -540 + 270 * t * t, 1960, 545 * t * t, Theme.Red);
            }
            d.Build();
        }

        /// <summary>Always on top in the bottom right corner, in menus and in matches.</summary>
        private void DrawVersion(DrawList d)
        {
            string text = "v" + Platform.Version + (Modified ? "  modified" : "");
            if (Save.ShowPerformance) { d.Rect(-575, 529, 770, 24, Theme.Ink.Fade(0.8f)); d.Text(Platform.Performance, -945, 529, 20, Theme.Yellow, Align.Left); }
            d.Text(text, 942, -519, 26, Theme.Ink.Fade(0.85f), Align.Right); // Shadow, for bright stages.
            d.Text(text, 940, -517, 26, Theme.Cloth, Align.Right);
        }

        public void Push(Screen s) { s.App = this; _stack.Add(s); if (!s.Overlay) _curtain = 12; s.Enter(); }
        public void Pop() { if (_stack.Count <= 1) return; bool overlay = Top.Overlay; Top.Leave(); _stack.RemoveAt(_stack.Count - 1); if (!overlay) _curtain = 12; Top.Resume(); }
        public void Replace(Screen s) { Top.Leave(); _stack.RemoveAt(_stack.Count - 1); Push(s); }
        /// <summary>Goes back to the nearest screen of a type, or the title.</summary>
        public void PopTo<T>() where T : Screen { while (_stack.Count > 1 && !(Top is T)) { Top.Leave(); _stack.RemoveAt(_stack.Count - 1); } _curtain = 12; Top.Resume(); }

        public void Toast(string text) { _toast = text; _toastTime = 200; }

        public void Sound(Sfx s, float volume = 1, float pitch = 1) => Platform.PlaySound(s, volume * Save.SfxVolume / 100f * Save.MasterVolume / 100f, pitch);
        public void PlayMusic(Music m) => Platform.PlayMusic(m, Save.MusicVolume / 100f * Save.MasterVolume / 100f);

        public void SaveNow()
        {
            try { Save.Save(_savePath); }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { Toast("Settings could not be saved: " + e.Message); }
        }

        public void Shutdown() { SaveNow(); Net.Dispose(); Platform.StopHost(); }

        /// <summary>One player's input when only one person is playing on this PC: every device works, and the strongest stick wins.</summary>
        public InputFrame AnyDeviceInput()
        {
            int x = 0, y = 0;
            var buttons = Buttons.None;
            foreach (var d in Input.Devices)
            {
                var i = Input.Game(d.Id);
                buttons |= i.Buttons;
                if (i.X * i.X + i.Y * i.Y > x * x + y * y) { x = i.X; y = i.Y; }
            }
            return new InputFrame(x, y, buttons);
        }
    }

    public abstract class Screen
    {
        public App App;
        /// <summary>Overlays leave the screen beneath visible.</summary>
        public virtual bool Overlay => false;
        public virtual void Enter() { }
        public virtual void Resume() { }
        public virtual void Leave() { }
        public abstract void Tick();
        public abstract void Draw(DrawList d);
    }
}
