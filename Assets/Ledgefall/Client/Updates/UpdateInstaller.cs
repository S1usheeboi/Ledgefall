using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Security.Cryptography;

namespace Ledgefall.Client
{
    /// <summary>
    /// File work for updates: verify, unpack, swap, roll back. Player data lives in the user profile, outside the
    /// install folder, and nothing here ever opens it.
    /// </summary>
    public static class UpdateInstaller
    {
        public const string Marker = "ledgefall-files.txt", NewFolder = ".ledgefall-update";

        public static string Sha256(string file)
        {
            using (var sha = SHA256.Create())
            using (var f = File.OpenRead(file))
                return BitConverter.ToString(sha.ComputeHash(f)).Replace("-", "").ToLowerInvariant();
        }

        /// <summary>Finds a file's hash in sha256sum-style text ("hash  name").</summary>
        public static string FindHash(string sums, string fileName)
        {
            foreach (string line in sums.Split('\n'))
            {
                var parts = line.Trim().Split(new[] { ' ', '\t' }, 2, StringSplitOptions.RemoveEmptyEntries);
                if (parts.Length == 2 && parts[1].Trim().TrimStart('*') == fileName && parts[0].Length == 64) return parts[0].ToLowerInvariant();
            }
            return null;
        }

        /// <summary>
        /// Unpacks into an empty folder. Refuses paths that would land outside it, absurd sizes, and any file that the
        /// package's own manifest does not list with a matching hash, so nothing unexpected can ever be run.
        /// </summary>
        public static void Extract(string zip, string target)
        {
            try { Unpack(zip, target); }
            catch { if (Directory.Exists(target)) Directory.Delete(target, true); throw; }
        }

        private const long MaxUnpacked = 4L * 1024 * 1024 * 1024;
        private const int MaxFiles = 20000;

        private static void Unpack(string zip, string target)
        {
            if (Directory.Exists(target)) Directory.Delete(target, true);
            Directory.CreateDirectory(target);
            string root = Path.GetFullPath(target) + Path.DirectorySeparatorChar;
            long total = 0;
            int count = 0;
            using (var archive = ZipFile.OpenRead(zip))
                foreach (var e in archive.Entries)
                {
                    string path = Path.GetFullPath(Path.Combine(target, e.FullName));
                    total += e.Length;
                    if (total > MaxUnpacked || ++count > MaxFiles) throw new InvalidDataException("The update is too large.");
                    if (!path.StartsWith(root, StringComparison.Ordinal) || e.FullName.IndexOf(':') >= 0) throw new InvalidDataException("The update contains an unsafe path.");
                    if (e.FullName.EndsWith("/") || e.FullName.EndsWith("\\")) { Directory.CreateDirectory(path); continue; }
                    Directory.CreateDirectory(Path.GetDirectoryName(path));
                    e.ExtractToFile(path, false);
                }
            if (!File.Exists(Path.Combine(target, Marker))) throw new InvalidDataException("The update package is incomplete.");
            var listed = ReadManifest(target);
            if (count > 0 && Directory.GetFiles(target, "*", SearchOption.AllDirectories).Length != listed.Count) throw new InvalidDataException("The update contains files it does not list.");
            var wrong = Verify(target);
            if (wrong.Count > 0) throw new InvalidDataException("The update has a damaged file: " + wrong[0]);
        }

        /// <summary>
        /// Replaces the game's own files with the staged ones. Only files listed in a release manifest are touched, so
        /// anything the player put in the folder stays. If any step fails, the previous version is put back.
        /// </summary>
        public static void Swap(string staged, string install, string backup)
        {
            var incoming = ReadManifest(staged);
            foreach (string f in incoming) if (!File.Exists(Path.Combine(staged, f))) throw new InvalidDataException("Missing file in update: " + f);
            var outgoing = new HashSet<string>(File.Exists(Path.Combine(install, Marker)) ? ReadManifest(install) : new List<string>());
            foreach (string f in incoming) outgoing.Add(f);

            if (Directory.Exists(backup)) Directory.Delete(backup, true);
            var moved = new List<string>();
            var written = new List<string>();
            // Slow part first, beside the game and without touching it. Losing power here leaves the old version intact.
            string fresh = Path.Combine(install, NewFolder);
            if (Directory.Exists(fresh)) Directory.Delete(fresh, true);
            try
            {
                foreach (string f in incoming)
                {
                    string to = Path.Combine(fresh, f);
                    Directory.CreateDirectory(Path.GetDirectoryName(to));
                    File.Copy(Path.Combine(staged, f), to, false);
                }
                // From here on there are only renames, which take a moment.
                foreach (string f in outgoing)
                {
                    string from = Path.Combine(install, f);
                    if (!File.Exists(from)) continue;
                    string to = Path.Combine(backup, f);
                    Directory.CreateDirectory(Path.GetDirectoryName(to));
                    File.Move(from, to);
                    moved.Add(f);
                }
                foreach (string f in incoming)
                {
                    string to = Path.Combine(install, f);
                    Directory.CreateDirectory(Path.GetDirectoryName(to));
                    File.Move(Path.Combine(fresh, f), to);
                    written.Add(f);
                }
                Directory.Delete(fresh, true);
            }
            catch
            {
                foreach (string f in written) { string p = Path.Combine(install, f); if (File.Exists(p)) File.Delete(p); }
                foreach (string f in moved) File.Move(Path.Combine(backup, f), Path.Combine(install, f));
                if (Directory.Exists(fresh)) Directory.Delete(fresh, true);
                throw;
            }
        }

        /// <summary>Lines are "sha256  path". Version 0.1.x wrote only the path, which is still understood.</summary>
        private static void Split(string line, out string hash, out string file)
        {
            line = line.Trim();
            bool hashed = line.Length > 66 && line[64] == ' ' && line[65] == ' ';
            hash = hashed ? line.Substring(0, 64) : null;
            file = hashed ? line.Substring(66) : line;
        }

        /// <summary>Files that are missing or differ from the manifest. Empty means everything is as it was shipped.</summary>
        public static List<string> Verify(string folder)
        {
            var wrong = new List<string>();
            ReadManifest(folder); // Rejects unsafe paths.
            foreach (string line in File.ReadAllLines(Path.Combine(folder, Marker)))
            {
                Split(line, out string hash, out string file);
                if (hash == null) { if (file.Length > 0 && file != Marker) wrong.Add(file); continue; }
                string path = Path.Combine(folder, file);
                if (!File.Exists(path) || Sha256(path) != hash) wrong.Add(file);
            }
            return wrong;
        }

        public static List<string> ReadManifest(string folder)
        {
            var list = new List<string>();
            string root = Path.GetFullPath(folder) + Path.DirectorySeparatorChar;
            foreach (string line in File.ReadAllLines(Path.Combine(folder, Marker)))
            {
                Split(line, out _, out string f);
                if (f.Length == 0) continue;
                if (Path.IsPathRooted(f) || !Path.GetFullPath(Path.Combine(folder, f)).StartsWith(root, StringComparison.Ordinal)) throw new InvalidDataException("Unsafe path in manifest: " + f);
                list.Add(f.Replace('/', Path.DirectorySeparatorChar));
            }
            return list;
        }

        /// <summary>Lists every file of a finished build. Run by the build script.</summary>
        public static void WriteManifest(string folder)
        {
            string root = Path.GetFullPath(folder);
            var lines = new List<string> { Marker };
            foreach (string f in Directory.GetFiles(root, "*", SearchOption.AllDirectories))
            {
                string rel = f.Substring(root.Length + 1).Replace('\\', '/');
                if (rel != Marker) lines.Add(Sha256(f) + "  " + rel);
            }
            File.WriteAllLines(Path.Combine(root, Marker), lines);
        }
    }
}
