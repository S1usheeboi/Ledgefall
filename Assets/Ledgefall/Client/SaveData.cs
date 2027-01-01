using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace Ledgefall.Client
{
    /// <summary>
    /// Settings and records, stored as readable "key=value" lines. Unknown keys are kept, so going back to an
    /// older version never destroys data written by a newer one.
    /// </summary>
    public sealed class SaveData
    {
        public const int FormatVersion = 2;

        public string PlayerName = "Player", ServerAddress = "127.0.0.1", SkippedVersion = "";
        public int ServerPort = Netcode.Protocol.DefaultPort;
        public int MasterVolume = 80, MusicVolume = 60, SfxVolume = 85;
        public bool Fullscreen = true, VSync = true, ScreenShake = true, CheckUpdates = true, ShowPerformance;
        public int ResolutionIndex = -1;
        public int BestWaveSolo, BestWaveCoop;
        public int Points;
        /// <summary>Ids of bought fighters. Kept even if this version does not know them.</summary>
        public readonly HashSet<string> Owned = new HashSet<string>();
        public readonly HashSet<string> Cleared = new HashSet<string>();
        public readonly Bindings Bindings = new Bindings();
        private readonly Dictionary<string, string> _unknown = new Dictionary<string, string>();

        public string Serialize()
        {
            var sb = new StringBuilder();
            void W(string k, object v) => sb.Append(k).Append('=').Append(Convert.ToString(v, CultureInfo.InvariantCulture).Replace("\r", "").Replace("\n", " ")).Append('\n');
            W("format", FormatVersion);
            W("name", PlayerName); W("server", ServerAddress); W("port", ServerPort); W("skippedVersion", SkippedVersion);
            W("volume.master", MasterVolume); W("volume.music", MusicVolume); W("volume.sfx", SfxVolume);
            W("fullscreen", Fullscreen); W("vsync", VSync); W("shake", ScreenShake); W("checkUpdates", CheckUpdates); W("performance", ShowPerformance); W("resolution", ResolutionIndex);
            W("best.solo", BestWaveSolo); W("best.coop", BestWaveCoop);
            W("points", Points);
            foreach (string o in Owned) W("owned." + o, 1);
            foreach (string c in Cleared) W("cleared." + c, 1);
            for (int k = 0; k < 3; k++)
                for (int a = 0; a < (int)GameAction.Count; a++) W("bind." + (DeviceKind)k + "." + (GameAction)a, Bindings.Codes[k, a]);
            foreach (var p in _unknown) W(p.Key, p.Value);
            return sb.ToString();
        }

        public static SaveData Parse(string text)
        {
            var s = new SaveData();
            int format = 1;
            foreach (string raw in (text ?? "").Split('\n'))
            {
                int eq = raw.IndexOf('=');
                if (eq <= 0) continue;
                string k = raw.Substring(0, eq).Trim(), v = raw.Substring(eq + 1).Trim();
                int Int(int fallback, int min, int max) => int.TryParse(v, NumberStyles.Integer, CultureInfo.InvariantCulture, out int n) ? Math.Max(min, Math.Min(max, n)) : fallback;
                bool Bool(bool fallback) => bool.TryParse(v, out bool b) ? b : fallback;
                switch (k)
                {
                    case "format": format = Int(1, 1, 9999); break;
                    case "points": s.Points = Int(0, 0, Wallet.Most); break;
                    case "name": s.PlayerName = Netcode.Protocol.CleanName(v); break;
                    case "server": s.ServerAddress = v; break;
                    case "port": s.ServerPort = Int(s.ServerPort, 1, 65535); break;
                    case "skippedVersion": s.SkippedVersion = v; break;
                    case "volume.master": s.MasterVolume = Int(80, 0, 100); break;
                    case "volume.music": s.MusicVolume = Int(60, 0, 100); break;
                    case "volume.sfx": s.SfxVolume = Int(85, 0, 100); break;
                    case "fullscreen": s.Fullscreen = Bool(true); break;
                    case "vsync": s.VSync = Bool(true); break;
                    case "shake": s.ScreenShake = Bool(true); break;
                    case "checkUpdates": s.CheckUpdates = Bool(true); break;
                    case "performance": s.ShowPerformance = Bool(false); break;
                    case "resolution": s.ResolutionIndex = Int(-1, -1, 200); break;
                    case "best.solo": s.BestWaveSolo = Int(0, 0, 9999); break;
                    case "best.coop": s.BestWaveCoop = Int(0, 0, 9999); break;
                    default:
                        if (k.StartsWith("owned.")) { s.Owned.Add(k.Substring(6)); break; }
                        if (k.StartsWith("cleared.")) { s.Cleared.Add(k.Substring(8)); break; }
                        var parts = k.Split('.');
                        if (parts.Length == 3 && parts[0] == "bind" && Enum.TryParse(parts[1], out DeviceKind kind) && Enum.TryParse(parts[2], out GameAction action) && action < GameAction.Count && Enum.TryParse(v, out Code code) && code > Code.None && code < Code.Count)
                            s.Bindings.Codes[(int)kind, (int)action] = code;
                        else s._unknown[k] = v;
                        break;
                }
            }
            // Before format 2 the D-pad was the default way to move. Anyone still on that default gets the stick.
            var pad = s.Bindings;
            bool dpad = pad.Get(DeviceKind.Pad, GameAction.Up) == Code.PadUp && pad.Get(DeviceKind.Pad, GameAction.Down) == Code.PadDown && pad.Get(DeviceKind.Pad, GameAction.Left) == Code.PadLeft && pad.Get(DeviceKind.Pad, GameAction.Right) == Code.PadRight;
            if (format < 2 && dpad)
                for (int i = 0; i < 4; i++) pad.Codes[(int)DeviceKind.Pad, i] = Code.StickUp + i;
            return s;
        }

        /// <summary>Writes to a temporary file first, then swaps, keeping the last good copy as a backup.</summary>
        public void Save(string path)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            string temp = path + ".tmp";
            File.WriteAllText(temp, Serialize());
            if (File.Exists(path)) File.Replace(temp, path, path + ".bak");
            else File.Move(temp, path);
        }

        public static SaveData Load(string path)
        {
            foreach (string p in new[] { path, path + ".bak" })
            {
                try
                {
                    if (!File.Exists(p) || new FileInfo(p).Length > 1024 * 1024) continue; // Real saves are a few kilobytes.
                    string text = File.ReadAllText(p);
                    if (text.Contains("format=")) return Parse(text);
                }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
            return new SaveData();
        }
    }
}
