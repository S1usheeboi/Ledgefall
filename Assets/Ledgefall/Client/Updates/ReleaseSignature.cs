using System;
using System.Security.Cryptography;

namespace Ledgefall.Client
{
    /// <summary>RSA signatures (PKCS#1 v1.5, SHA-256) over a release's checksum list.</summary>
    public static class ReleaseSignature
    {
        public const int MinimumBits = 2048;

        public static bool Verify(byte[] data, string signature, string modulus, string exponent)
        {
            if (string.IsNullOrEmpty(modulus) || string.IsNullOrEmpty(signature)) return false;
            try
            {
                var key = Convert.FromBase64String(modulus);
                if (key.Length * 8 < MinimumBits) return false;
                using (var rsa = RSA.Create())
                {
                    rsa.ImportParameters(new RSAParameters { Modulus = key, Exponent = Convert.FromBase64String(exponent) });
                    return rsa.VerifyData(data, Convert.FromBase64String(signature.Trim()), HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
                }
            }
            catch (FormatException) { return false; }
            catch (CryptographicException) { return false; }
        }

        public static string Sign(byte[] data, RSAParameters privateKey)
        {
            using (var rsa = RSA.Create())
            {
                rsa.ImportParameters(privateKey);
                return Convert.ToBase64String(rsa.SignData(data, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1));
            }
        }
    }
}
