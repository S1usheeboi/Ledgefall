#pragma warning disable
using System;
using System.Collections.Generic;
namespace UnityEngine
{
    public class Object { public string name; public HideFlags hideFlags; public static void DontDestroyOnLoad(Object o) { } public static T[] FindObjectsByType<T>(FindObjectsInactive a, FindObjectsSortMode b) where T : Object => null; public static T FindAnyObjectByType<T>() where T : Object => null; }
    public enum HideFlags { HideAndDontSave } public enum FindObjectsInactive { Include } public enum FindObjectsSortMode { None }
    public class ScriptableObject : Object { }
    public class Component : Object { public Transform transform; public GameObject gameObject; public T GetComponent<T>() => default; }
    public class Behaviour : Component { public bool enabled; }
    public class MonoBehaviour : Behaviour { }
    public class Transform : Component { public Vector3 localPosition, localScale; public Quaternion localRotation; public void SetParent(Transform t, bool b) { } }
    public class GameObject : Object { public Transform transform; public GameObject(string n) { } public void SetActive(bool b) { } public T AddComponent<T>() where T : Component => default; public T GetComponent<T>() => default; }
    public struct Vector2 { public float x, y; public Vector2(float a, float b) { x = a; y = b; } public float sqrMagnitude => 0; public static Vector2 operator -(Vector2 a, Vector2 b) => a; }
    public struct Vector3 { public float x, y, z; public Vector3(float a, float b, float c) { x = a; y = b; z = c; } public static Vector3 zero; }
    public struct Quaternion { public static Quaternion Euler(float x, float y, float z) => default; }
    public struct Rect { public Rect(float x, float y, float w, float h) { } }
    public struct Color { public Color(float r, float g, float b) { } public Color(float r, float g, float b, float a) { } public static Color black; }
    public struct Color32 { public Color32(byte r, byte g, byte b, byte a) { } }
    public struct Bounds { public Vector3 size; public Bounds(Vector3 a, Vector3 b) { size = b; } }
    public class Renderer : Component { public Rendering.ShadowCastingMode shadowCastingMode; public bool receiveShadows; public Rendering.LightProbeUsage lightProbeUsage; public Rendering.ReflectionProbeUsage reflectionProbeUsage; public bool enabled; public int sortingOrder; public Material sharedMaterial; }
    public class MeshRenderer : Renderer { } public class SpriteRenderer : Renderer { public Sprite sprite; public Color color; }
    public class Material : Object { public Material(Shader s) { } } public class Shader : Object { public bool isSupported; public static Shader Find(string n) => null; } public class MeshFilter : Component { public Mesh sharedMesh; }
    public class Mesh : Object { public Rendering.IndexFormat indexFormat; public Bounds bounds; public int vertexCount, subMeshCount; public void MarkDynamic() { } public void SetVertexBufferParams(int n, params Rendering.VertexAttributeDescriptor[] a) { } public void SetVertexBufferData<T>(T[] d, int a, int b, int c, int s, Rendering.MeshUpdateFlags f) where T : struct { } public void SetIndexBufferParams(int n, Rendering.IndexFormat f) { } public void SetIndexBufferData<T>(T[] d, int a, int b, int c, Rendering.MeshUpdateFlags f) where T : struct { } public void SetSubMesh(int i, Rendering.SubMeshDescriptor d, Rendering.MeshUpdateFlags f) { } }
    public class Font : Object { public Material material; }
    public class TextMesh : Component { public Font font; public bool richText; public int fontSize; public float characterSize; public FontStyle fontStyle; public TextAnchor anchor; public Color color; public string text; }
    public enum FontStyle { Normal, Bold } public enum TextAnchor { MiddleLeft, MiddleRight, MiddleCenter }
    public class Texture2D : Object { public Texture2D(int w, int h, TextureFormat f, bool m) { } public TextureWrapMode wrapMode; public FilterMode filterMode; public void SetPixels32(Color32[] c) { } public void Apply(bool a, bool b) { } }
    public enum TextureFormat { RGBA32 } public enum TextureWrapMode { Clamp } public enum FilterMode { Bilinear } public enum SpriteMeshType { FullRect }
    public class Sprite : Object { public Bounds bounds; public static Sprite Create(Texture2D t, Rect r, Vector2 p, float ppu, uint e, SpriteMeshType m) => null; }
    public static class Mathf { public static float Sqrt(float a) => a; public static float Min(float a, float b) => a; public static float Max(float a, float b) => a; public static int Max(int a, int b) => a; public static float Abs(float a) => a; public static float Clamp01(float a) => a; public static int RoundToInt(float a) => 0; public static int NextPowerOfTwo(int a) => a; }
    public class Camera : Behaviour { public static Camera[] allCameras; public int pixelHeight; public bool orthographic; public float orthographicSize, depth, nearClipPlane, farClipPlane; public bool allowMSAA; public CameraClearFlags clearFlags; public Color backgroundColor; public int cullingMask; public Rect rect; public Vector3 ScreenToWorldPoint(Vector3 v) => v; }
    public enum CameraClearFlags { SolidColor } public class AudioListener : Behaviour { }
    public class AudioClip : Object { public static AudioClip Create(string n, int l, int c, int f, bool s) => null; public bool SetData(float[] d, int o) => true; }
    public class AudioSource : Behaviour { public bool playOnAwake, loop; public float volume, pitch; public AudioClip clip; public void Play() { } }
    public class TextAsset : Object { public string text; }
    public static class Resources { public static T Load<T>(string p) where T : Object => null; public static T GetBuiltinResource<T>(string p) where T : Object => null; }
    public static class Time { public static float unscaledTime, unscaledDeltaTime; }
    public struct Resolution { public int width, height; }
    public enum FullScreenMode { FullScreenWindow, Windowed }
    public static class Screen { public static int width, height; public static Resolution currentResolution; public static Resolution[] resolutions; public static void SetResolution(int w, int h, FullScreenMode m) { } }
    public static class QualitySettings { public static int vSyncCount, antiAliasing; }
    public static class GUIUtility { public static string systemCopyBuffer; }
    public enum RuntimePlatform { WindowsPlayer, WindowsEditor, OSXPlayer } public static class Application { public static RuntimePlatform platform; public static bool runInBackground, isFocused, isBatchMode, isEditor; public static string version, persistentDataPath, dataPath; public static int targetFrameRate; public static void Quit() { } public static void OpenURL(string s) { } }
    public static class Debug { public static void Log(object o) { } public static void LogError(object o) { } public static void LogWarning(object o) { } public static void LogException(Exception e) { } }
    public static class JsonUtility { public static string ToJson(object o) => null; public static T FromJson<T>(string s) => default; }
    public enum RuntimeInitializeLoadType { AfterSceneLoad }
    public class RuntimeInitializeOnLoadMethodAttribute : Attribute { public RuntimeInitializeOnLoadMethodAttribute(RuntimeInitializeLoadType t) { } }
    public class CreateAssetMenuAttribute : Attribute { public string menuName; } public class TooltipAttribute : Attribute { public TooltipAttribute(string s) { } }
}
namespace UnityEngine.Rendering
{
    [Flags] public enum MeshUpdateFlags { DontValidateIndices = 1, DontResetBoneBounds = 2, DontNotifyMeshUsers = 4, DontRecalculateBounds = 8 } public enum IndexFormat { UInt16, UInt32 }
    public enum VertexAttribute { Position, Normal, Tangent, Color, TexCoord0 } public enum VertexAttributeFormat { Float32 }
    public struct VertexAttributeDescriptor { public VertexAttributeDescriptor(VertexAttribute a, VertexAttributeFormat f, int n) { } } public struct SubMeshDescriptor { public SubMeshDescriptor(int a, int b) { } }
    public enum ShadowCastingMode { Off } public enum LightProbeUsage { Off } public enum ReflectionProbeUsage { Off }
}
namespace UnityEngine.Profiling { public static class Profiler { public static long GetTotalAllocatedMemoryLong() => 0; } }
namespace UnityEngine.InputSystem.Controls { public class ButtonControl : InputControl<float> { public bool isPressed, wasPressedThisFrame; } public class KeyControl : ButtonControl { } public class Vector2Control : InputControl<UnityEngine.Vector2> { } public class DpadControl : Vector2Control { public ButtonControl up, down, left, right; } public class StickControl : Vector2Control { } }
namespace UnityEngine.InputSystem
{
    using Controls;
    public class InputControl { public string layout; public InputControl parent; } public class InputControl<T> : InputControl { public T ReadValue() => default; public T ReadUnprocessedValue() => default; }
    public struct InputDeviceDescription { public string manufacturer, product; }
    public static class InputSystem { public static InputSettings settings; public static void EnableDevice(InputDevice d) { } } public class InputSettings { public BackgroundBehavior backgroundBehavior; public enum BackgroundBehavior { IgnoreFocus } }
    public class InputDevice : InputControl { public bool enabled; public int deviceId; public InputDeviceDescription description; public List<InputControl> allControls; }
    public enum Key { None, Space, Enter, A }
    public class Keyboard : InputDevice { public static Keyboard current; public event Action<char> onTextInput; public KeyControl this[Key k] => null; }
    public class Mouse : InputDevice { public static Mouse current; public ButtonControl leftButton, rightButton, middleButton; public InputControl<UnityEngine.Vector2> position; }
    public class Gamepad : InputDevice { public static List<Gamepad> all; public ButtonControl buttonSouth, buttonEast, buttonWest, buttonNorth, leftShoulder, rightShoulder, leftTrigger, rightTrigger, leftStickButton, rightStickButton, startButton, selectButton; public DpadControl dpad; public StickControl leftStick, rightStick; }
    public class Joystick : InputDevice { public static List<Joystick> all; public StickControl stick; public Vector2Control hatswitch; }
}
namespace UnityEditor
{
    public class InitializeOnLoadAttribute : Attribute { } public class MenuItem : Attribute { public MenuItem(string s) { } }
    public static class EditorApplication { public delegate void CallbackFunction(); public static CallbackFunction delayCall; public static bool isPlayingOrWillChangePlaymode, isPlaying; public static void Exit(int c) { } }
    public static class PlayerSettings { public static string productName, companyName, bundleVersion; }
    public static class AssetDatabase { public static UnityEngine.Object[] LoadAllAssetsAtPath(string p) => null; public static void SaveAssets() { } public static void Refresh() { } }
    public class SerializedObject { public SerializedObject(UnityEngine.Object o) { } public SerializedProperty FindProperty(string s) => null; public bool ApplyModifiedPropertiesWithoutUndo() => true; } public class SerializedProperty { public int intValue; }
    public class EditorBuildSettingsScene { public string path; public EditorBuildSettingsScene(string p, bool e) { } } public static class EditorBuildSettings { public static EditorBuildSettingsScene[] scenes; }
    public struct BuildPlayerOptions { public string[] scenes; public string locationPathName; public BuildTarget target; public BuildOptions options; } public enum BuildTarget { StandaloneWindows64, StandaloneOSX } public enum BuildTargetGroup { Standalone } public static class EditorUserBuildSettings { public static void SetPlatformSettings(string a, string b, string c, string d) { } } public enum BuildOptions { None }
    public static class BuildPipeline { public static bool IsBuildTargetSupported(BuildTargetGroup g, BuildTarget t) => true; public static Build.Reporting.BuildReport BuildPlayer(BuildPlayerOptions o) => null; }
}
namespace UnityEditor.Build.Reporting { public class BuildReport { public BuildSummary summary; } public struct BuildSummary { public BuildResult result; public int totalErrors; } public enum BuildResult { Succeeded } }
namespace UnityEditor.SceneManagement { public enum NewSceneSetup { EmptyScene } public enum NewSceneMode { Single, Additive } public static class EditorSceneManager { public static UnityEngine.SceneManagement.Scene GetActiveScene() => default; public static UnityEngine.SceneManagement.Scene NewScene(NewSceneSetup s, NewSceneMode m) => default; public static bool SaveScene(UnityEngine.SceneManagement.Scene s, string p) => true; public static bool CloseScene(UnityEngine.SceneManagement.Scene s, bool b) => true; } }
namespace UnityEngine.SceneManagement { public struct Scene { public string path; public bool isDirty; } }
