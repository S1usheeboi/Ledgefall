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
        public const string Output = "Builds/Windows/Ledgefall.exe", MacOutput = "Builds/Mac/Ledgefall.app";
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

        /// <summary>Builds Windows and Mac, then writes the four files that a GitHub release needs to Builds/Release.</summary>
        [MenuItem("Ledgefall/Build Release Package")]
        public static void BuildReleasePackage()
        {
            string to = "Builds/Release";
            if (Directory.Exists(to)) Directory.Delete(to, true);
            if (!BuildMac()) { Debug.LogError("No release package: every release needs the Mac download too."); return; }
            BuildWindows(); // Last, so the editor ends up set to Windows again.
            string from = Path.GetDirectoryName(Output);
            if (!File.Exists(Path.Combine(from, UpdateInstaller.Marker))) return; // The build failed and said why.
            Directory.CreateDirectory(to);
            string version = "v" + File.ReadAllText("VERSION").Trim() + ".zip", windows = UpdateService.AssetPrefix + version, mac = UpdateService.MacAssetPrefix + version;
            System.IO.Compression.ZipFile.CreateFromDirectory(from, Path.Combine(to, windows));
            MacPackage.Zip(MacOutput, Path.Combine(to, mac));
            string list = "";
            foreach (string name in new[] { windows, mac }) list += UpdateInstaller.Sha256(Path.Combine(to, name)) + "  " + name + "\n";
            var sums = System.Text.Encoding.UTF8.GetBytes(list);
            File.WriteAllBytes(Path.Combine(to, UpdateService.SumsAsset), sums);
            string signature = SigningKey.Sign(sums);
            if (signature == null) { Debug.LogError("Package built but NOT signed, so games will refuse to install it."); return; }
            File.WriteAllText(Path.Combine(to, UpdateService.SignatureAsset), signature + "\n");
            Debug.Log("Release package (Windows and Mac): " + Path.GetFullPath(to));
        }

        /// <summary>Builds one app for both Apple silicon and Intel Macs. Needs Unity's "Mac Build Support (Mono)" module.</summary>
        [MenuItem("Ledgefall/Build Mac")]
        public static void BuildMacMenu() => BuildMac();

        public static bool BuildMac()
        {
            if (!BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.Standalone, BuildTarget.StandaloneOSX)) { Debug.LogError("Mac Build Support is missing. Add it in Unity Hub > Installs > Manage > Add modules."); return false; }
            Prepare();
            EditorUserBuildSettings.SetPlatformSettings("Standalone", "OSXUniversal", "Architecture", "x64ARM64");
            string folder = Path.GetDirectoryName(MacOutput);
            if (Directory.Exists(folder)) Directory.Delete(folder, true);
            bool ok = Build(MacOutput, BuildTarget.StandaloneOSX);
            if (Application.isBatchMode && !ok) EditorApplication.Exit(1);
            return ok;
        }

        /// <summary>Command line: Unity -batchmode -quit -projectPath . -executeMethod Ledgefall.Editor.BuildTools.BuildWindows</summary>
        [MenuItem("Ledgefall/Build Windows")]
        public static void BuildWindows()
        {
            Prepare();
            string folder = Path.GetDirectoryName(Output);
            if (Directory.Exists(folder)) Directory.Delete(folder, true);
            bool ok = Build(Output, BuildTarget.StandaloneWindows64);
            if (ok) UpdateInstaller.WriteManifest(folder);
            if (Application.isBatchMode && !ok) EditorApplication.Exit(1);
        }

        private static void Prepare()
        {
            ProjectSetup.Ensure();
            string version = File.ReadAllText("VERSION").Trim();
            string repo = Environment.GetEnvironmentVariable("GITHUB_REPOSITORY") ?? Environment.GetEnvironmentVariable("LEDGEFALL_REPOSITORY") ?? DefaultRepository;
            Directory.CreateDirectory("Assets/Resources");
            File.WriteAllText("Assets/Resources/BuildInfo.txt", version + "\n" + repo + "\n");
            AssetDatabase.Refresh();
        }

        private static bool Build(string output, BuildTarget target)
        {
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions { scenes = new[] { ProjectSetup.ScenePath }, locationPathName = output, target = target, options = BuildOptions.None });
            if (report.summary.result != BuildResult.Succeeded) { Debug.LogError("Build of " + output + " failed with " + report.summary.totalErrors + " errors."); return false; }
            foreach (string junk in Directory.GetDirectories(Path.GetDirectoryName(output), "*DoNotShip*")) Directory.Delete(junk, true);
            Debug.Log("Built " + output + " version " + File.ReadAllText("VERSION").Trim());
            return true;
        }
    }
}
