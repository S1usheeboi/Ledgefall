using System;
using System.Collections.Generic;
using System.IO;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;

namespace Ledgefall.Client
{
    public enum UpdateState { Off, Checking, UpToDate, Available, Downloading, Ready, Failed }

    /// <summary>
    /// Looks for a newer stable GitHub release, downloads it when asked, and checks its SHA-256 before it may be
    /// installed. Never installs by itself.
    /// </summary>
    public sealed class UpdateService
    {
        public const string AssetPrefix = "Ledgefall-Windows-x64-", MacAssetPrefix = "Ledgefall-macOS-", SumsAsset = "SHA256SUMS.txt", SignatureAsset = "SHA256SUMS.txt.sig";
        private const long MaxDownload = 1024L * 1024 * 1024;
        private readonly HttpClient _http;
        private readonly string _repo, _folder;
        private readonly SemVer _installed;
        private readonly string _modulus, _exponent;
        private string _zipUrl, _zipName, _sumsUrl, _signatureUrl;

        /// <summary>False where the game cannot replace itself, as on a Mac. Players are then sent to the release page.</summary>
        public bool SelfInstall = true;

        public volatile UpdateState State;
        public string Message { get; private set; } = "";
        public string LatestVersion { get; private set; } = "";
        public string Notes { get; private set; } = "";
        public string PageUrl { get; private set; } = "";
        public float Progress { get; private set; }
        public string StagedFolder => Path.Combine(_folder, "staged");
        public string BackupFolder => Path.Combine(_folder, "previous");

        /// <param name="repo">"owner/name". Empty turns updates off, as in a build that was never published.</param>
        /// <param name="folder">Working folder in the user profile, on no account the install folder.</param>
        public UpdateService(string repo, string installedVersion, string folder, HttpMessageHandler handler = null, string modulus = ReleaseKey.Modulus, string exponent = ReleaseKey.Exponent)
        {
            _modulus = modulus;
            _exponent = exponent;
            _repo = (repo ?? "").Trim();
            _folder = folder;
            SemVer.TryParse(installedVersion, out _installed);
            _http = handler == null ? new HttpClient() : new HttpClient(handler);
            _http.Timeout = TimeSpan.FromMinutes(20);
            _http.MaxResponseContentBufferSize = 4 * 1024 * 1024; // Only the zip is large, and that is streamed.
            _http.DefaultRequestHeaders.UserAgent.ParseAdd("Ledgefall/" + _installed);
            _http.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");
            State = UpdateState.Off;
        }

        public Task CheckAsync() => Guard(async () =>
        {
            if (_repo.Length == 0) { Message = "This build is not connected to a release page."; State = UpdateState.Off; return; }
            State = UpdateState.Checking;
            using (var timeout = new CancellationTokenSource(10000))
            using (var reply = await _http.GetAsync("https://api.github.com/repos/" + _repo + "/releases/latest", timeout.Token).ConfigureAwait(false))
            {
                if ((int)reply.StatusCode == 404) { Message = "No releases yet."; State = UpdateState.UpToDate; return; }
                reply.EnsureSuccessStatusCode();
                Read(await reply.Content.ReadAsStringAsync().ConfigureAwait(false));
            }
        }, "Could not check for updates");

        /// <summary>Understands GitHub's "latest release" reply. Public so tests can feed it samples.</summary>
        public void Read(string json)
        {
            var o = (Dictionary<string, object>)MiniJson.Parse(json);
            string tag = o.TryGetValue("tag_name", out var t) ? t as string : null;
            bool unstable = o.TryGetValue("draft", out var d) && d is true || o.TryGetValue("prerelease", out var p) && p is true;
            if (!SemVer.TryParse(tag, out var latest) || unstable || !string.IsNullOrEmpty(latest.Pre) || latest.CompareTo(_installed) <= 0)
            {
                Message = "You have the latest version.";
                State = UpdateState.UpToDate;
                return;
            }
            LatestVersion = latest.ToString();
            Notes = o.TryGetValue("body", out var b) ? b as string ?? "" : "";
            PageUrl = "https://github.com/" + _repo + "/releases/latest"; // Built here, never taken from the reply.
            _zipUrl = _sumsUrl = _signatureUrl = null;
            _zipName = AssetPrefix + "v" + LatestVersion + ".zip"; // An older package under a newer tag does not match.
            if (o.TryGetValue("assets", out var assets) && assets is List<object> list)
                foreach (Dictionary<string, object> a in list)
                {
                    string name = a["name"] as string ?? "", url = a["browser_download_url"] as string ?? "";
                    if (!url.StartsWith("https://github.com/" + _repo + "/", StringComparison.OrdinalIgnoreCase)) continue;
                    if (name == SumsAsset) _sumsUrl = url;
                    else if (name == SignatureAsset) _signatureUrl = url;
                    else if (name == _zipName) _zipUrl = url;
                }
            // Without a signature nothing proves who made the release, so only the release page is offered.
            Message = !SelfInstall ? "Version " + LatestVersion + " is on the release page." : !CanInstall ? "Version " + LatestVersion + " must be downloaded from its release page." : "Version " + LatestVersion + " is available.";
            State = UpdateState.Available;
        }

        public bool CanInstall => SelfInstall && _zipUrl != null && _sumsUrl != null && _signatureUrl != null && _modulus.Length > 0;

        public Task DownloadAsync() => Guard(async () =>
        {
            State = UpdateState.Downloading;
            Progress = 0;
            Directory.CreateDirectory(_folder);
            string zip = Path.Combine(_folder, _zipName);
            var sums = await _http.GetByteArrayAsync(_sumsUrl).ConfigureAwait(false);
            string signature = await _http.GetStringAsync(_signatureUrl).ConfigureAwait(false);
            if (!ReleaseSignature.Verify(sums, signature, _modulus, _exponent)) throw new InvalidDataException("The release is not signed by the makers of this game. Nothing was downloaded.");
            string expected = UpdateInstaller.FindHash(System.Text.Encoding.UTF8.GetString(sums), _zipName);
            if (expected == null) throw new InvalidDataException("The release has no checksum for this file.");
            using (var reply = await _http.GetAsync(_zipUrl, HttpCompletionOption.ResponseHeadersRead).ConfigureAwait(false))
            {
                reply.EnsureSuccessStatusCode();
                long total = reply.Content.Headers.ContentLength ?? 0, done = 0;
                if (total > MaxDownload) throw new InvalidDataException("The download is too large.");
                using (var from = await reply.Content.ReadAsStreamAsync().ConfigureAwait(false))
                using (var to = File.Create(zip))
                {
                    var buffer = new byte[81920];
                    int n;
                    while ((n = await from.ReadAsync(buffer, 0, buffer.Length).ConfigureAwait(false)) > 0)
                    {
                        to.Write(buffer, 0, n);
                        done += n;
                        if (done > MaxDownload) throw new InvalidDataException("The download is too large.");
                        if (total > 0) Progress = done / (float)total;
                    }
                }
            }
            if (UpdateInstaller.Sha256(zip) != expected)
            {
                File.Delete(zip);
                throw new InvalidDataException("The download was damaged and has been deleted. Try again.");
            }
            UpdateInstaller.Extract(zip, StagedFolder);
            File.Delete(zip);
            Message = "Version " + LatestVersion + " is ready. The game restarts to finish.";
            State = UpdateState.Ready;
        }, "Update failed");

        private async Task Guard(Func<Task> work, string what)
        {
            try { await work().ConfigureAwait(false); }
            catch (Exception e)
            {
                bool offline = e is HttpRequestException || e is OperationCanceledException;
                Message = what + ": " + (offline ? "GitHub could not be reached." : e.Message);
                State = UpdateState.Failed;
            }
        }
    }
}
