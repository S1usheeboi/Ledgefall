using System;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using Ledgefall.Client;
using Ledgefall.Server;
using UnityEngine;
using UnityEngine.InputSystem;
using Camera = UnityEngine.Camera;
using Screen = UnityEngine.Screen;

namespace Ledgefall.UnityHost
{
    /// <summary>
    /// The bridge between Unity and the game. It starts itself in any scene, feeds input in, ticks the game at a
    /// fixed 60 Hz and draws the result. Game rules never live here.
    /// </summary>
    public sealed class GameHost : MonoBehaviour, IPlatform
    {
        private const float Step = 1f / 60;
        private App _app;
        private ShapeRenderer _renderer;
        private DeviceReader _devices;
        private AudioOut _audio;
        private Camera _camera;
        private readonly DrawList _list = new DrawList();
        private float _owed;
        private Vector2 _lastPointer;
        private GameServer _server;
        private Thread _serverThread;
        private volatile bool _serverStop;
        private Resolution _desktop;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Boot()
        {
            if (UpdateRunner.RunIfRequested() || Application.isBatchMode) return;
            var go = new GameObject("Ledgefall");
            DontDestroyOnLoad(go);
            go.AddComponent<GameHost>();
        }

        private void Awake()
        {
            Application.runInBackground = true;
            _desktop = Screen.currentResolution;
            var info = (Resources.Load<TextAsset>("BuildInfo")?.text ?? "").Split('\n');
            Version = info[0].Trim().Length > 0 ? info[0].Trim() : Application.version;
            Repository = info.Length > 1 ? info[1].Trim() : "";
            UserFolder = Application.persistentDataPath;

            foreach (var other in Camera.allCameras) other.gameObject.SetActive(false); // Whatever the open scene had.
            MakeCamera("Bars", -10, Color.black, 0);
            _camera = MakeCamera("View", 0, new Color(0.04f, 0.18f, 0.23f), ~0);
            gameObject.AddComponent<AudioListener>();

            var canvas = new GameObject("Canvas").transform;
            canvas.SetParent(transform, false);
            _renderer = new ShapeRenderer(canvas);
            _devices = new DeviceReader();
            _audio = new AudioOut(gameObject);
            _app = new App(this);
            string failed = UpdateRunner.Option("--update-failed");
            if (failed != null) _app.Toast("Update not installed: " + failed);
            else if (UpdateRunner.Option("--updated") != null) _app.Toast("Updated to version " + Version);
        }

        private Camera MakeCamera(string label, float depth, Color color, int mask)
        {
            var go = new GameObject(label);
            go.transform.SetParent(transform, false);
            go.transform.localPosition = new Vector3(0, 0, -10);
            var c = go.AddComponent<Camera>();
            c.orthographic = true;
            c.orthographicSize = DrawList.Height * 0.005f;
            c.clearFlags = CameraClearFlags.SolidColor;
            c.backgroundColor = color;
            c.cullingMask = mask;
            c.nearClipPlane = 0.1f;
            c.farClipPlane = 120;
            c.allowMSAA = true;
            c.depth = depth;
            return c;
        }

        private void Update()
        {
            FitWindow();
            MeasurePerformance();
            ReadPointer();
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.1f);
            if (Mathf.Abs(dt - Step) < 0.0025f) dt = Step; // On a 60 Hz screen this gives exactly one tick per picture.
            _owed += dt;
            _devices.Sample();
            while (_owed >= Step - 0.0001f)
            {
                _owed -= Step;
                _app.Typed = _devices.TakeTyped();
                _app.Tick(_devices.Commit());
            }
            long began = System.Diagnostics.Stopwatch.GetTimestamp();
            _app.Draw(_list);
            long built = System.Diagnostics.Stopwatch.GetTimestamp();
            _renderer.Draw(_list, _camera.pixelHeight / DrawList.Height);
            _buildTicks += built - began;
            _sendTicks += System.Diagnostics.Stopwatch.GetTimestamp() - built;
            _audio.Update();
        }

        /// <summary>Keeps a 16:9 picture on any screen, with bars where needed.</summary>
        private void FitWindow()
        {
            float window = Screen.width / (float)Mathf.Max(1, Screen.height), want = DrawList.Width / DrawList.Height;
            if (window > want) { float w = want / window; _camera.rect = new Rect((1 - w) / 2, 0, w, 1); }
            else { float h = window / want; _camera.rect = new Rect(0, (1 - h) / 2, 1, h); }
        }

        private void ReadPointer()
        {
            var mouse = Mouse.current;
            if (mouse == null) return;
            Vector2 at = mouse.position.ReadValue();
            var world = _camera.ScreenToWorldPoint(new Vector3(at.x, at.y, 10));
            _app.Pointer.X = world.x * 100;
            _app.Pointer.Y = world.y * 100;
            _app.Pointer.Moved |= (at - _lastPointer).sqrMagnitude > 4;
            _app.Pointer.Clicked |= mouse.leftButton.wasPressedThisFrame;
            _app.Pointer.RightClicked |= mouse.rightButton.wasPressedThisFrame;
            if (_app.Pointer.Moved) _lastPointer = at;
        }

        private void OnDestroy()
        {
            _app?.Shutdown();
            _devices?.Dispose();
        }

        // ---- IPlatform ----
        public string Version { get; private set; }
        public string Repository { get; private set; }
        public string UserFolder { get; private set; }

        public string[] Resolutions
        {
            get
            {
                var all = Screen.resolutions;
                var names = new System.Collections.Generic.List<string>();
                foreach (var r in all) { string n = r.width + " x " + r.height; if (!names.Contains(n)) names.Add(n); }
                return names.ToArray();
            }
        }

        public void PlaySound(Sfx sound, float volume, float pitch) => _audio.Play(sound, volume, pitch);
        public void PlayMusic(Music music, float volume) => _audio.PlayMusic(music, volume);

        public void ApplyGraphics(SaveData save)
        {
            QualitySettings.vSyncCount = save.VSync ? 1 : 0;
            QualitySettings.antiAliasing = 4; // Flat shapes carry their own smooth edges; solids need this.
            Application.targetFrameRate = save.VSync ? -1 : 240;
            int w = _desktop.width, h = _desktop.height;
            var list = Resolutions;
            if (save.ResolutionIndex >= 0 && save.ResolutionIndex < list.Length)
            {
                var parts = list[save.ResolutionIndex].Split('x');
                w = int.Parse(parts[0].Trim());
                h = int.Parse(parts[1].Trim());
            }
            else if (!save.Fullscreen) { w = w * 3 / 4; h = h * 3 / 4; }
            Screen.SetResolution(w, h, save.Fullscreen ? FullScreenMode.FullScreenWindow : FullScreenMode.Windowed);
        }

        public void OpenUrl(string url) { if (url != null && url.StartsWith("https://")) Application.OpenURL(url); }
        public void CopyText(string text) => GUIUtility.systemCopyBuffer = text;

        public void Quit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        public bool Hosting => _server != null;

        public string StartHost(int port)
        {
            StopHost();
            try { _server = new GameServer(new ServerOptions { Port = port }); }
            catch (SocketException e) { return e.SocketErrorCode == SocketError.AddressAlreadyInUse ? "port " + port + " is already in use." : e.Message; }
            _serverStop = false;
            var server = _server;
            _serverThread = new Thread(() => { while (!_serverStop) { server.Poll(); Thread.Sleep(1); } }) { IsBackground = true, Name = "Ledgefall server" };
            _serverThread.Start();
            return null;
        }

        public void StopHost()
        {
            if (_server == null) return;
            _serverStop = true;
            _serverThread.Join(1000);
            _server.Dispose();
            _server = null;
        }

        public string LanAddress
        {
            get
            {
                // "Connecting" a UDP socket sends nothing, but makes the system pick the outgoing address.
                try { using (var s = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, 0)) { s.Connect("192.0.2.1", 9); return ((IPEndPoint)s.LocalEndPoint).Address.ToString(); } }
                catch (SocketException) { return "this PC's IP address"; }
            }
        }

        public bool CanSelfUpdate => Application.platform == RuntimePlatform.WindowsPlayer;
        public string InstallFolder => Application.platform != RuntimePlatform.WindowsPlayer ? null : Path.GetDirectoryName(Application.dataPath);
        public string Performance { get; private set; } = "";
        private int _perfFrames;
        private float _perfTime, _perfWorst;
        private long _buildTicks, _sendTicks;

        private double Each(long ticks) => ticks * 1000.0 / System.Diagnostics.Stopwatch.Frequency / _perfFrames;

        private void MeasurePerformance()
        {
            _perfFrames++;
            _perfTime += Time.unscaledDeltaTime;
            _perfWorst = Mathf.Max(_perfWorst, Time.unscaledDeltaTime);
            if (_perfTime < 1) return;
            Performance = $"{Mathf.RoundToInt(_perfFrames / _perfTime)} fps   slowest {_perfWorst * 1000:0.0} ms   build {Each(_buildTicks):0.0} + {Each(_sendTicks):0.0} ms   corners {_list.VertCount / 1000}k   memory {UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong() / 1048576} MB";
            _buildTicks = _sendTicks = 0;
            _perfFrames = 0;
            _perfTime = _perfWorst = 0;
        }

        public void InstallUpdate(UpdateService update)
        {
            try { UpdateRunner.Launch(update); }
            catch (Exception e) { _app.Toast("Could not start the installer: " + e.Message); }
        }
    }
}
