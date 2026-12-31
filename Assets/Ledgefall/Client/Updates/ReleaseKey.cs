namespace Ledgefall.Client
{
    /// <summary>
    /// The public half of the release signing key. Safe to publish: it can check signatures but not make them.
    /// Written by Ledgefall > Create Signing Key in Unity. The private half stays on the owner's computer.
    /// </summary>
    public static class ReleaseKey
    {
        public const string Modulus = "syGvtLNhEPNxmCxevhqvx1vrTQHuBenXNO/XFRX2Bs4DBS+rROPw9hWoMpzDt46fx25P7DQqtQW3izubFqddc5BosABS/S/kQ9mJ/D46P4TtaaYl4UZ32tckD4rzuJNar7hc0Sqt0S/jpkfppPNQDFp2j21R4jGyqOUoO41y6JluN95yg+BCbetURW9FigTtz8F0SePKgRUh4PpcQYjDhNjutsd4bT5W2fjuRAdXCwKszng47hG03E5+HOQ2uujUENcWKfI956S+IwAwZ0DMmVybVvwc7lzQBFa1dKSlQnq91MqsD/EAKqx645F5m+mT6Mb95lNjSGqmkYcxG/aRpK8Jurz18FtJAi3m1wm2YD9GMc2xBRXIHwZB4tzusfMdmdItTXSTMlw1nKCnPTlzVq8f0Oe06fkQs84Br5WkzTwrn1aX2AB88FTlS7gt29lHtN957EOd0Pb9EOVbg3CknZBnYkelVyGH1HOno9M9gDFPS6E24JEHToyPASJrHzcb";
        public const string Exponent = "AQAB";
    }
}
