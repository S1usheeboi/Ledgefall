using System;
using System.Collections.Generic;
using System.IO;
using Ledgefall.Client;

namespace Ledgefall.Tests
{
    /// <summary>Stand-in for the engine: records what the game asks for.</summary>
    public sealed class FakePlatform : IPlatform, IDisposable
    {
        public string Version => "1.0.0";
        public string Repository => "";
        public string UserFolder { get; } = Path.Combine(Path.GetTempPath(), "ledgefall-test-" + Guid.NewGuid().ToString("N"));
        public string[] Resolutions => new[] { "1280 x 720", "1920 x 1080" };
        public readonly List<Sfx> Sounds = new List<Sfx>();
        public Music? Playing;
        public bool QuitCalled;
        public Func<int, string> HostStarter;
        public void PlaySound(Sfx sound, float volume, float pitch) => Sounds.Add(sound);
        public void PlayMusic(Music music, float volume) => Playing = music;
        public void ApplyGraphics(SaveData save) { }
        public void OpenUrl(string url) { }
        public void CopyText(string text) { }
        public void Quit() => QuitCalled = true;
        public string StartHost(int port) { Hosting = true; return HostStarter?.Invoke(port); }
        public void StopHost() => Hosting = false;
        public bool Hosting { get; private set; }
        public string LanAddress => "192.168.1.20";
        public string InstallFolder { get; set; }
        public bool CanSelfUpdate => true;
        public string Performance => "60 fps";
        public void InstallUpdate(UpdateService update) { }
        public void Dispose() { if (Directory.Exists(UserFolder)) Directory.Delete(UserFolder, true); }
    }

    /// <summary>Plays the real menus and matches by pressing buttons on pretend devices.</summary>
    public sealed class AppDriver : IDisposable
    {
        public readonly FakePlatform Platform = new FakePlatform();
        public readonly App App;
        public readonly List<DeviceState> Devices = new List<DeviceState>();
        public readonly DrawList Frame = new DrawList();

        public AppDriver(int pads = 1, bool keyboard = true)
        {
            if (keyboard)
            {
                Devices.Add(new DeviceState { Id = 1, Kind = DeviceKind.KeysLeft, Name = "Keyboard (left)" });
                Devices.Add(new DeviceState { Id = 2, Kind = DeviceKind.KeysRight, Name = "Keyboard (right)" });
            }
            for (int i = 0; i < pads; i++) AddPad(10 + i);
            App = new App(Platform);
            Run(2);
        }

        public DeviceState AddPad(int id, string family = "xbox") { var d = new DeviceState { Id = id, Kind = DeviceKind.Pad, Name = "Controller " + (id - 9), Family = family }; Devices.Add(d); return d; }
        public DeviceState Dev(int id) => Devices.Find(d => d.Id == id);
        public void Run(int ticks) { for (int i = 0; i < ticks; i++) App.Tick(Devices); }

        public void Tap(int id, params Code[] codes)
        {
            foreach (var c in codes) { Dev(id).Down[(int)c] = true; Run(2); Dev(id).Down[(int)c] = false; Run(2); }
        }

        public DrawList Draw() { App.Draw(Frame); return Frame; }
        public bool Shows(string text) { foreach (var c in Draw().Commands) if (c.Text != null && c.Text.Contains(text)) return true; return false; }
        public void Dispose() { App.Shutdown(); Platform.Dispose(); }
    }
}
