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

        /// <summary>Command line: Unity -batchmode -quit -projectPath . -executeMethod Ledgefall.Editor.BuildTools.BuildWindows</summary>
        [MenuItem("Ledgefall/Build Windows")]
        public static void BuildWindows()
        {
            ProjectSetup.Ensure();
            string version = File.ReadAllText("VERSION").Trim();
            string repo = Environment.GetEnvironmentVariable("GITHUB_REPOSITORY") ?? Environment.GetEnvironmentVariable("LEDGEFALL_REPOSITORY") ?? "";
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
