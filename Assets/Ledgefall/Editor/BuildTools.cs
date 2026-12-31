using System;
using System.IO;
using Ledgefall.Client;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;
using MenuItem = UnityEditor.MenuItem;

namespace Ledgefall.Editor
{
    public static class BuildTools
    {
        public const string Output = "Builds/Windows/Ledgefall.exe";
        /// <summary>Where installed games look for updates.</summary>
        public const string DefaultRepository = "S1usheeboi/Ledgefall";

        /// <summary>Builds, then puts a playable copy in a "Ledgefall" folder on the desktop.</summary>
        [MenuItem("Ledgefall/Build and Copy to Desktop")]
        public static void BuildToDesktop()
        {
            BuildWindows();
            string from = Path.GetFullPath(Path.GetDirectoryName(Output));
            if (!File.Exists(Path.Combine(from, UpdateInstaller.Marker))) return; // The build failed and said why.
            string to = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "Ledgefall");
            // Only ever replace a folder that is clearly an earlier copy of this game.
            if (Directory.Exists(to) && !File.Exists(Path.Combine(to, UpdateInstaller.Marker))) { Debug.LogError(to + " exists but is not a Ledgefall build, so it was left alone."); return; }
            UpdateInstaller.Swap(from, to, Path.GetFullPath("Temp/DesktopBackup"));
            Debug.Log("Playable copy: " + Path.Combine(to, "Ledgefall.exe"));
        }

        /// <summary>Builds, then writes the zip and checksum that a GitHub release needs to Builds/Release.</summary>
        [MenuItem("Ledgefall/Build Release Package")]
        public static void BuildReleasePackage()
        {
            BuildWindows();
            string from = Path.GetDirectoryName(Output), to = "Builds/Release";
            if (!File.Exists(Path.Combine(from, UpdateInstaller.Marker))) return; // The build failed and said why.
            if (Directory.Exists(to)) Directory.Delete(to, true);
            Directory.CreateDirectory(to);
            string name = UpdateService.AssetPrefix + "v" + File.ReadAllText("VERSION").Trim() + ".zip", zip = Path.Combine(to, name);
            System.IO.Compression.ZipFile.CreateFromDirectory(from, zip);
            var sums = System.Text.Encoding.UTF8.GetBytes(UpdateInstaller.Sha256(zip) + "  " + name + "\n");
            File.WriteAllBytes(Path.Combine(to, UpdateService.SumsAsset), sums);
            string signature = SigningKey.Sign(sums);
            if (signature == null) { Debug.LogError("Package built but NOT signed, so games will refuse to install it."); return; }
            File.WriteAllText(Path.Combine(to, UpdateService.SignatureAsset), signature + "\n");
            Debug.Log("Release package: " + Path.GetFullPath(zip));
        }

        /// <summary>Command line: Unity -batchmode -quit -projectPath . -executeMethod Ledgefall.Editor.BuildTools.BuildWindows</summary>
        [MenuItem("Ledgefall/Build Windows")]
        public static void BuildWindows()
        {
            ProjectSetup.Ensure();
            string version = File.ReadAllText("VERSION").Trim();
            string repo = Environment.GetEnvironmentVariable("GITHUB_REPOSITORY") ?? Environment.GetEnvironmentVariable("LEDGEFALL_REPOSITORY") ?? DefaultRepository;
            Directory.CreateDirectory("Assets/Resources");
            File.WriteAllText("Assets/Resources/BuildInfo.txt", version + "\n" + repo + "\n");
            AssetDatabase.Refresh();

            string folder = Path.GetDirectoryName(Output);
            if (Directory.Exists(folder)) Directory.Delete(folder, true);
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { ProjectSetup.ScenePath }, locationPathName = Output, target = BuildTarget.StandaloneWindows64, options = BuildOptions.None
            });
            bool ok = report.summary.result == BuildResult.Succeeded;
            if (ok)
            {
                foreach (string junk in Directory.GetDirectories(folder, "*DoNotShip*")) Directory.Delete(junk, true);
                UpdateInstaller.WriteManifest(folder);
                Debug.Log("Built " + Output + " version " + version);
            }
            else Debug.LogError("Build failed with " + report.summary.totalErrors + " errors.");
            if (Application.isBatchMode && !ok) EditorApplication.Exit(1);
        }
    }
}
