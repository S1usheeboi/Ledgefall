namespace Ledgefall.Client
{
    /// <summary>
    /// The public half of the release signing key. Safe to publish: it can check signatures but not make them.
    /// Written by Ledgefall > Create Signing Key in Unity. The private half stays on the owner's computer.
    /// </summary>
    public static class ReleaseKey
    {
        public const string Modulus = "";
        public const string Exponent = "AQAB";
    }
}
