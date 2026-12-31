using System;
using System.Diagnostics;
using System.IO;
using System.Threading;
using Ledgefall.Client;
using UnityEditor;
using Debug = UnityEngine.Debug;
using MenuItem = UnityEditor.MenuItem;

namespace Ledgefall.Editor
{
    /// <summary>Checks that need real Windows programs and cannot run in the headless tests.</summary>
    public static class QaTools
    {
        /// <summary>
        /// Runs the finished build as a real updater: a pretend old install is replaced by the new version while a stand-in
        /// for the old game is still closing. Works entirely inside the project's Temp folder.
        /// </summary>
        [MenuItem("Ledgefall/QA/Test Update Hand-over")]
        public static void TestUpdateHandover()
        {
            string build = Path.GetFullPath(Path.GetDirectoryName(BuildTools.Output)), root = Path.GetFullPath("Temp/UpdateTest");
            if (!File.Exists(Path.Combine(build, UpdateInstaller.Marker))) { Debug.LogError("QA hand-over: BLOCKED, build Windows first."); return; }
            if (Directory.Exists(root)) Directory.Delete(root, true);
            string staged = Path.Combine(root, "staged"), install = Path.Combine(root, "my game"), backup = Path.Combine(root, "previous");
            Copy(build, staged);
            Directory.CreateDirectory(install);
            File.WriteAllText(Path.Combine(install, "old-file.txt"), "old");
            UpdateInstaller.WriteManifest(install);
            File.WriteAllText(Path.Combine(install, "players-own.txt"), "mine");

            // Something that is still running for two seconds, as the closing game would be.
            var closing = Process.Start(new ProcessStartInfo("ping", "-n 3 127.0.0.1") { CreateNoWindow = true, UseShellExecute = false });
            var clock = Stopwatch.StartNew();
            Process.Start(new ProcessStartInfo
            {
                FileName = Path.Combine(staged, "Ledgefall.exe"), WorkingDirectory = staged, UseShellExecute = false,
                Arguments = $"-batchmode -nographics -logFile \"{Path.Combine(root, "install.log")}\" --apply-update \"{install}\" --backup \"{backup}\" --wait {closing.Id}"
            });
            string result = null;
            Process game = null;
            while (clock.Elapsed.TotalSeconds < 45 && game == null)
            {
                Thread.Sleep(500);
                foreach (var p in Process.GetProcessesByName("Ledgefall"))
                    try { if (p.MainModule.FileName.StartsWith(install, StringComparison.OrdinalIgnoreCase)) game = p; } catch (Exception) { }
            }
            if (game == null) result = "the updated game did not start";
            else if (UpdateInstaller.Verify(install).Count > 0) result = "installed files do not match the manifest";
            else if (File.Exists(Path.Combine(install, "old-file.txt"))) result = "a dropped file was left behind";
            else if (!File.Exists(Path.Combine(install, "players-own.txt"))) result = "a player's own file was lost";
            else if (!File.Exists(Path.Combine(backup, "old-file.txt"))) result = "no backup was kept";
            if (game != null) { Thread.Sleep(4000); if (game.HasExited) result = result ?? "the updated game closed by itself"; else game.Kill(); }
            if (result == null) Debug.Log($"QA hand-over: PASSED in {clock.Elapsed.TotalSeconds:0} s");
            else Debug.LogError("QA hand-over: FAILED, " + result);
        }

        private static void Copy(string from, string to)
        {
            foreach (string f in Directory.GetFiles(from, "*", SearchOption.AllDirectories))
            {
                string target = Path.Combine(to, f.Substring(from.Length + 1));
                Directory.CreateDirectory(Path.GetDirectoryName(target));
                File.Copy(f, target);
            }
        }
    }
}
