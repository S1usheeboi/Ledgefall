using System;
using System.IO;
using System.IO.Compression;

namespace Ledgefall.Client
{
    /// <summary>
    /// Zips a finished Mac app so that it starts after unpacking. macOS refuses programs without the "executable" mark,
    /// which Windows neither stores nor writes into zips, so it is added here. Used by the build script only.
    /// </summary>
    public static class MacPackage
    {
        public static void Zip(string app, string zip)
        {
            string root = Path.GetFullPath(app), name = Path.GetFileName(root);
            if (!name.EndsWith(".app", StringComparison.Ordinal)) throw new ArgumentException("Not a Mac app: " + app);
            var files = Directory.GetFiles(root, "*", SearchOption.AllDirectories);
            Array.Sort(files, StringComparer.Ordinal);
            if (File.Exists(zip)) File.Delete(zip);
            using (var archive = ZipFile.Open(zip, ZipArchiveMode.Create))
                foreach (string f in files)
                {
                    var e = archive.CreateEntry(name + "/" + f.Substring(root.Length + 1).Replace('\\', '/'), CompressionLevel.Optimal);
                    e.ExternalAttributes = unchecked((int)((IsProgram(f) ? 0x81EDu : 0x81A4u) << 16)); // -rwxr-xr-x or -rw-r--r--
                    using (var from = File.OpenRead(f))
                    using (var to = e.Open()) from.CopyTo(to);
                }
            MarkAsUnix(zip);
        }

        /// <summary>True for Mac machine code, whether for one processor or several.</summary>
        public static bool IsProgram(string file)
        {
            var b = new byte[4];
            using (var f = File.OpenRead(file)) if (f.Read(b, 0, 4) < 4) return false;
            uint magic = (uint)(b[0] << 24 | b[1] << 16 | b[2] << 8 | b[3]);
            return magic == 0xCAFEBABE || magic == 0xCAFEBABF || magic == 0xCFFAEDFE || magic == 0xCEFAEDFE;
        }

        /// <summary>File modes only count when the zip says it came from a Unix system, so every directory entry is told to.</summary>
        private static void MarkAsUnix(string zip)
        {
            using (var f = File.Open(zip, FileMode.Open, FileAccess.ReadWrite))
            {
                var tail = new byte[22]; // We write no comment, so the end record has a fixed size.
                f.Seek(-22, SeekOrigin.End);
                Fill(f, tail);
                if (BitConverter.ToUInt32(tail, 0) != 0x06054b50) throw new InvalidDataException("Unexpected zip ending.");
                int count = BitConverter.ToUInt16(tail, 10);
                long at = BitConverter.ToUInt32(tail, 16);
                var head = new byte[46];
                for (int i = 0; i < count; i++)
                {
                    f.Position = at;
                    Fill(f, head);
                    if (BitConverter.ToUInt32(head, 0) != 0x02014b50) throw new InvalidDataException("Unexpected zip directory.");
                    f.Position = at + 5;
                    f.WriteByte(3); // Made on Unix
                    at += 46 + BitConverter.ToUInt16(head, 28) + BitConverter.ToUInt16(head, 30) + BitConverter.ToUInt16(head, 32);
                }
            }
        }

        private static void Fill(Stream s, byte[] b) { for (int n = 0; n < b.Length;) { int got = s.Read(b, n, b.Length - n); if (got <= 0) throw new EndOfStreamException(); n += got; } }
    }
}
