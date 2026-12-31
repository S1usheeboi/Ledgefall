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
        public const string Marker = "ledgefall-files.txt";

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

        /// <summary>Unpacks into an empty folder, refusing entries that would land outside it.</summary>
        public static void Extract(string zip, string target)
        {
            if (Directory.Exists(target)) Directory.Delete(target, true);
            Directory.CreateDirectory(target);
            string root = Path.GetFullPath(target) + Path.DirectorySeparatorChar;
            using (var archive = ZipFile.OpenRead(zip))
                foreach (var e in archive.Entries)
                {
                    string path = Path.GetFullPath(Path.Combine(target, e.FullName));
                    if (!path.StartsWith(root, StringComparison.Ordinal)) throw new InvalidDataException("The update contains an unsafe path.");
                    if (e.FullName.EndsWith("/") || e.FullName.EndsWith("\\")) { Directory.CreateDirectory(path); continue; }
                    Directory.CreateDirectory(Path.GetDirectoryName(path));
                    e.ExtractToFile(path, false);
                }
            if (!File.Exists(Path.Combine(target, Marker))) throw new InvalidDataException("The update package is incomplete.");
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
            try
            {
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
                    written.Add(f);
                    File.Copy(Path.Combine(staged, f), to, false);
                }
            }
            catch
            {
                foreach (string f in written) { string p = Path.Combine(install, f); if (File.Exists(p)) File.Delete(p); }
                foreach (string f in moved) File.Move(Path.Combine(backup, f), Path.Combine(install, f));
                throw;
            }
        }

        public static List<string> ReadManifest(string folder)
        {
            var list = new List<string>();
            string root = Path.GetFullPath(folder) + Path.DirectorySeparatorChar;
            foreach (string line in File.ReadAllLines(Path.Combine(folder, Marker)))
            {
                string f = line.Trim();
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
                if (rel != Marker) lines.Add(rel);
            }
            File.WriteAllLines(Path.Combine(root, Marker), lines);
        }
    }
}
