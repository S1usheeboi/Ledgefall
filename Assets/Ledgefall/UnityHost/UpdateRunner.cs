using System;
using System.Diagnostics;
using System.IO;
using Ledgefall.Client;
using UnityEngine;

namespace Ledgefall.UnityHost
{
    /// <summary>
    /// Windows cannot replace a running program, so the new version installs itself: the old game starts the
    /// downloaded copy with --apply-update and quits; the copy waits, swaps the files and starts the updated game.
    /// </summary>
    public static class UpdateRunner
    {
        public const string Exe = "Ledgefall.exe";
        private static string InstallFolder => Path.GetDirectoryName(Application.dataPath);

        public static string Option(string name)
        {
            var args = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(args, name);
            return i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
        }

        public static void Launch(UpdateService update)
        {
            string log = Path.Combine(Path.GetDirectoryName(update.StagedFolder), "install.log");
            Process.Start(new ProcessStartInfo
            {
                FileName = Path.Combine(update.StagedFolder, Exe), WorkingDirectory = update.StagedFolder, UseShellExecute = false,
                Arguments = $"-batchmode -nographics -logFile \"{log}\" --apply-update \"{InstallFolder}\" --backup \"{update.BackupFolder}\" --wait {Process.GetCurrentProcess().Id}"
            });
            Application.Quit();
        }

        /// <summary>Returns true when this process exists only to install an update.</summary>
        public static bool RunIfRequested()
        {
            string install = Option("--apply-update");
            if (install == null) return false;
            string failure = null;
            try
            {
                if (int.TryParse(Option("--wait"), out int pid))
                {
                    try { using (var old = Process.GetProcessById(pid)) if (!old.WaitForExit(30000)) throw new TimeoutException("The old version did not close."); }
                    catch (ArgumentException) { } // Already gone.
                }
                UpdateInstaller.Swap(InstallFolder, install, Option("--backup"));
            }
            catch (Exception e)
            {
                failure = e.Message;
                UnityEngine.Debug.LogException(e);
            }
            // After a failure this starts the previous version, which Swap has put back.
            Process.Start(new ProcessStartInfo
            {
                FileName = Path.Combine(install, Exe), WorkingDirectory = install, UseShellExecute = false,
                Arguments = failure == null ? "--updated 1" : "--update-failed \"" + failure.Replace('"', '\'').Replace('\\', '/') + "\""
            });
            Application.Quit();
            return true;
        }
    }
}
