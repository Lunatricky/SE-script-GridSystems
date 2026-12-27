using System;
using VRage.Game.ModAPI.Ingame;
using VRage.Game.ModAPI.Ingame.Utilities;
using Sandbox.ModAPI.Ingame;
using VRageMath;

namespace IngameScript
{
    // Short wrappers for calls that repeat dozens of times. Every call costs fewer characters after minify.
    static class Hlp
    {
        public const StringComparison OC = StringComparison.OrdinalIgnoreCase;

        public static bool E(string s) => string.IsNullOrEmpty(s);

        public static bool W(string s) => string.IsNullOrWhiteSpace(s);

        // null or closed block
        public static bool D(IMyEntity e) => e == null || e.Closed;

        // Case-insensitive tag check (block names and Custom Data). Read-only: never rewrites text.
        public static bool Has(string s, string t) => s != null && !string.IsNullOrEmpty(t) && s.IndexOf(t, OC) >= 0;

        // ini.Get(section, key).ToString(fallback)
        public static string G(MyIni ini, string section, string key, string fallback) => ini.Get(section, key).ToString(fallback);

        // block.CustomData ?? ""
        public static string Cd(IMyTerminalBlock b) => b.CustomData ?? "";

        public static Vector3D N(Vector3D v) => Vector3D.Normalize(v);

        public const double Inf = double.PositiveInfinity;

        // string.Equals(a, b, StringComparison.OrdinalIgnoreCase)
        public static bool Eq(string a, string b) => string.Equals(a, b, OC);

        // string.Format(fmt, a)
        public static string F(string fmt, object a) => string.Format(fmt, a);

        public const string Sep = "===============================";
    }
}
