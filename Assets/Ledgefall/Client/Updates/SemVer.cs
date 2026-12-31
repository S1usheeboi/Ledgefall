using System;

namespace Ledgefall.Client
{
    /// <summary>Major.Minor.Patch. Pre-release versions such as 1.2.0-beta count as older than 1.2.0.</summary>
    public struct SemVer : IComparable<SemVer>
    {
        public int Major, Minor, Patch;
        public string Pre;

        public static bool TryParse(string text, out SemVer v)
        {
            v = default;
            text = (text ?? "").Trim();
            if (text.StartsWith("v", StringComparison.OrdinalIgnoreCase)) text = text.Substring(1);
            int plus = text.IndexOf('+');
            if (plus >= 0) text = text.Substring(0, plus);
            int dash = text.IndexOf('-');
            v.Pre = dash >= 0 ? text.Substring(dash + 1) : "";
            var parts = (dash >= 0 ? text.Substring(0, dash) : text).Split('.');
            return parts.Length == 3 && int.TryParse(parts[0], out v.Major) && int.TryParse(parts[1], out v.Minor) && int.TryParse(parts[2], out v.Patch) && v.Major >= 0 && v.Minor >= 0 && v.Patch >= 0;
        }

        public int CompareTo(SemVer o)
        {
            if (Major != o.Major) return Major.CompareTo(o.Major);
            if (Minor != o.Minor) return Minor.CompareTo(o.Minor);
            if (Patch != o.Patch) return Patch.CompareTo(o.Patch);
            bool a = string.IsNullOrEmpty(Pre), b = string.IsNullOrEmpty(o.Pre);
            return a != b ? (a ? 1 : -1) : string.CompareOrdinal(Pre ?? "", o.Pre ?? "");
        }

        public override string ToString() => Major + "." + Minor + "." + Patch + (string.IsNullOrEmpty(Pre) ? "" : "-" + Pre);
    }
}
