using System;
using System.IO;
using System.Security.Cryptography;
using Ledgefall.Client;
using UnityEditor;
using UnityEngine;
using MenuItem = UnityEditor.MenuItem;

namespace Ledgefall.Editor
{
    /// <summary>
    /// Keeps the private release key in the owner's user folder, outside the project, so it cannot be committed.
    /// Automated builds may supply it through the LEDGEFALL_SIGNING_KEY secret instead.
    /// </summary>
    public static class SigningKey
    {
        private const int Bits = 3072;
        private const string PublicFile = "Assets/Ledgefall/Client/Updates/ReleaseKey.cs";
        private static string PrivateFile => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Ledgefall signing key", "private-key.txt");
        [Serializable] private sealed class Stored { public string Modulus, Exponent, P, Q, DP, DQ, InverseQ, D; }

        [MenuItem("Ledgefall/Create Signing Key")]
        public static void Create()
        {
            if (File.Exists(PrivateFile) && Load().Modulus.Length * 8 < Bits)
            {
                // Keys this short can be broken. Set it aside so nothing is lost, then make a proper one.
                File.Move(PrivateFile, PrivateFile + ".too-weak-do-not-use-" + DateTime.Now.ToString("yyyyMMddHHmmss"));
            }
            else if (File.Exists(PrivateFile)) { Debug.LogWarning("A signing key already exists and was kept: " + PrivateFile); WritePublic(Load()); return; }
            else if (ReleaseKey.Modulus.Length > 0) { Debug.LogError("This project already has a public key, but its private half is not on this computer. Restore your backup to " + PrivateFile); return; }
            // Unity's RSA.Create() ignores KeySize and makes 1024-bit keys, so the size is passed here and then checked.
            using (var rsa = new RSACryptoServiceProvider(Bits))
            {
                rsa.PersistKeyInCsp = false;
                var k = rsa.ExportParameters(true);
                if (k.Modulus.Length * 8 != Bits) { Debug.LogError("The key came out with the wrong size and was thrown away."); return; }
                string B(byte[] b) => Convert.ToBase64String(b);
                Directory.CreateDirectory(Path.GetDirectoryName(PrivateFile));
                File.WriteAllText(PrivateFile, JsonUtility.ToJson(new Stored { Modulus = B(k.Modulus), Exponent = B(k.Exponent), P = B(k.P), Q = B(k.Q), DP = B(k.DP), DQ = B(k.DQ), InverseQ = B(k.InverseQ), D = B(k.D) }));
                WritePublic(k);
            }
            Debug.Log(Bits + "-bit signing key created. Back up this file somewhere private and never share it: " + PrivateFile);
        }

        private static void WritePublic(RSAParameters k)
        {
            string text = File.ReadAllText(PublicFile);
            text = System.Text.RegularExpressions.Regex.Replace(text, "Modulus = \"[^\"]*\"", "Modulus = \"" + Convert.ToBase64String(k.Modulus) + "\"");
            text = System.Text.RegularExpressions.Regex.Replace(text, "Exponent = \"[^\"]*\"", "Exponent = \"" + Convert.ToBase64String(k.Exponent) + "\"");
            File.WriteAllText(PublicFile, text);
            AssetDatabase.Refresh();
        }

        private static RSAParameters Load()
        {
            string json = Environment.GetEnvironmentVariable("LEDGEFALL_SIGNING_KEY");
            if (string.IsNullOrEmpty(json)) json = File.ReadAllText(PrivateFile);
            var s = JsonUtility.FromJson<Stored>(json);
            byte[] B(string t) => Convert.FromBase64String(t);
            return new RSAParameters { Modulus = B(s.Modulus), Exponent = B(s.Exponent), P = B(s.P), Q = B(s.Q), DP = B(s.DP), DQ = B(s.DQ), InverseQ = B(s.InverseQ), D = B(s.D) };
        }

        /// <summary>Signs with the owner's key and checks the result against the key built into the game. Null if impossible.</summary>
        public static string Sign(byte[] data)
        {
            if (!File.Exists(PrivateFile) && string.IsNullOrEmpty(Environment.GetEnvironmentVariable("LEDGEFALL_SIGNING_KEY"))) { Debug.LogError("No signing key. Use Ledgefall > Create Signing Key once."); return null; }
            string signature = ReleaseSignature.Sign(data, Load());
            if (ReleaseSignature.Verify(data, signature, ReleaseKey.Modulus, ReleaseKey.Exponent)) return signature;
            Debug.LogError("The private key does not belong to the public key in this project.");
            return null;
        }
    }
}
