using System;
using System.Collections.Generic;
using System.Text;
using Sandbox.ModAPI.Ingame;
using VRage.Game.ModAPI.Ingame;
using VRageMath;

namespace IngameScript
{
    // Short wrappers for the new Grid Systems scripts: the same names as AMS Domain/Minify.cs, so copy-adapted AMS code
    // and Shared/FlightMath.cs compile unchanged. MDK minify shortens the many call sites. AMS keeps its own copy.
    static class Mx
    {
        public static StringBuilder Ap(this StringBuilder sb, string s) { return sb.Append(s); }
        public static bool Sw(this string s, string v) { return s.StartsWith(v, StringComparison.Ordinal); }
        public static bool Has(this string s, string part) { return part.Length == 0 || s.IndexOf(part, StringComparison.OrdinalIgnoreCase) >= 0; }
        public static double Lsq(this Vector3D v) { return v.LengthSquared(); }
        public static double Len(this Vector3D v) { return v.Length(); }
        public static MatrixD Wm(this IMyTerminalBlock e) { return e.WorldMatrix; }
        public static MatrixD Wm(this IMyCubeGrid e) { return e.WorldMatrix; }
        public static bool Cls(this IMyTerminalBlock e) { return e.Closed; }
        public static Vector3D Pos(this IMyTerminalBlock e) { return e.GetPosition(); }
        public static bool IsConn(this IMyShipConnector c) { return c.Status == MyShipConnectorStatus.Connected; }
        public static bool NotConn(this IMyShipConnector c) { return c.Status != MyShipConnectorStatus.Connected; }
        public static int Cnt<T>(this ICollection<T> c) { return c.Count; }
        public static Vector3D Lv(this IMyShipController c) { return c.GetShipVelocities().LinearVelocity; }
        public static Vector3D Av(this IMyShipController c) { return c.GetShipVelocities().AngularVelocity; }
        public static long Gid(this IMyCubeBlock b) { return b.CubeGrid.EntityId; }
        public static bool Fn(this IMyCubeBlock b) { return b.IsFunctional; }
        public static string F1(this double v) { return v.ToString("0.0"); }
        public static string F0(this double v) { return v.ToString("0"); }
        public static bool IsLg(this IMyCubeBlock b) { return b.CubeGrid.GridSizeEnum == VRage.Game.MyCubeSize.Large; }
        public static void DampOn(this IMyShipController c) { if (!c.DampenersOverride) c.DampenersOverride = true; }
    }

    partial class Program
    {
        public static bool IsE(string s) { return string.IsNullOrEmpty(s); }
        public static double Dot(Vector3D a, Vector3D b) { return Vector3D.Dot(a, b); }
        public static Vector3D Crs(Vector3D a, Vector3D b) { return Vector3D.Cross(a, b); }
        public static Vector3D Nrm(Vector3D v) { return Vector3D.Normalize(v); }
        public static double Dist(Vector3D a, Vector3D b) { return Vector3D.Distance(a, b); }
        public static Vector3D V3(double x, double y, double z) { return new Vector3D(x, y, z); }
        public static Vector3D V3(double v) { return new Vector3D(v); }
        public static readonly Vector3D Zero = Vector3D.Zero;
        public static double Abs(double v) { return Math.Abs(v); }
        public static float Abs(float v) { return Math.Abs(v); }
        public static int Abs(int v) { return Math.Abs(v); }
        public static double Max(double a, double b) { return Math.Max(a, b); }
        public static int Max(int a, int b) { return Math.Max(a, b); }
        public static double Min(double a, double b) { return Math.Min(a, b); }
        public static int Min(int a, int b) { return Math.Min(a, b); }
        public static readonly double DMax = double.MaxValue;
        public static double Sqrt(double v) { return Math.Sqrt(v); }
        public static Vector3D Tf(Vector3D v, MatrixD m) { return Vector3D.Transform(v, m); }
        public static readonly Vector3D VUp = Vector3D.Up;
        public static readonly Vector3D VFw = Vector3D.Forward;
        static bool IsVox(MyDetectedEntityType t) { return t == MyDetectedEntityType.Asteroid || t == MyDetectedEntityType.Planet; }
    }
}
