using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Ledgefall.Editor
{
    /// <summary>Puts a fresh clone into a working state the first time it opens: input backend, scene, build list.</summary>
    [InitializeOnLoad]
    public static class ProjectSetup
    {
        public const string ScenePath = "Assets/Ledgefall/Scenes/Main.unity";
        static ProjectSetup() { EditorApplication.delayCall += Ensure; }

        [MenuItem("Ledgefall/Check Project Setup")]
        public static void Ensure()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            string version = File.ReadAllText("VERSION").Trim();
            if (PlayerSettings.productName != "Ledgefall") PlayerSettings.productName = "Ledgefall";
            if (PlayerSettings.companyName != "Ledgefall") PlayerSettings.companyName = "Ledgefall"; // Decides the save folder. Never change it.
            if (PlayerSettings.bundleVersion != version) PlayerSettings.bundleVersion = version;

            var settings = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/ProjectSettings.asset");
            if (settings.Length > 0)
            {
                var so = new SerializedObject(settings[0]);
                var input = so.FindProperty("activeInputHandler");
                if (input != null && input.intValue == 0)
                {
                    input.intValue = 1; // Input System package
                    so.ApplyModifiedPropertiesWithoutUndo();
                    Debug.LogWarning("Ledgefall: switched to the Input System. Restart the Unity Editor once so controllers work.");
                }
            }

            if (!File.Exists(ScenePath))
            {
                Directory.CreateDirectory(Path.GetDirectoryName(ScenePath));
                bool untouched = EditorSceneManager.GetActiveScene().path == "" && !EditorSceneManager.GetActiveScene().isDirty;
                var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, untouched ? NewSceneMode.Single : NewSceneMode.Additive);
                EditorSceneManager.SaveScene(scene, ScenePath);
                if (!untouched) EditorSceneManager.CloseScene(scene, true);
            }
            if (EditorBuildSettings.scenes.Length != 1 || EditorBuildSettings.scenes[0].path != ScenePath)
                EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
            AssetDatabase.SaveAssets();
        }
    }
}
