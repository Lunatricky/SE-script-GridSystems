using System;
using System.Collections.Generic;
using System.Text;
using Sandbox.ModAPI.Ingame;
using VRage.Game.ModAPI.Ingame.Utilities;
using VRage.Game.ModAPI.Ingame;
using VRageMath;

namespace IngameScript
{
    // Thin wrappers around external API calls. MDK minify renames them to 1-char names,
    // which shortens the many call sites. Each one forwards to the original call unchanged.
    // Extension wrappers stay in this top-level static class (C# needs that for extension methods).
    static class Mx
    {
        public static StringBuilder Ap(this StringBuilder sb, string s) { return sb.Append(s); }
        public static StringBuilder Ap(this StringBuilder sb, char c) { return sb.Append(c); }
        public static StringBuilder Ap(this StringBuilder sb, long v) { return sb.Append(v); }
        public static int IxI(this string s, string v) { return s.IndexOf(v, StringComparison.OrdinalIgnoreCase); }
        public static bool Sw(this string s, string v) { return s.StartsWith(v, StringComparison.Ordinal); }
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

    // Plain static wrappers live on Program, so Program and its nested classes call them without a class prefix.
    partial class Program
    {
        public static bool EqI(string a, string b) { return string.Equals(a, b, StringComparison.OrdinalIgnoreCase); }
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
        public static float Max(float a, float b) { return Math.Max(a, b); }
        public static int Max(int a, int b) { return Math.Max(a, b); }
        public static double Min(double a, double b) { return Math.Min(a, b); }
        public static float Min(float a, float b) { return Math.Min(a, b); }
        public static int Min(int a, int b) { return Math.Min(a, b); }
        public static readonly double DMax = double.MaxValue;
        public static readonly double DMin = double.MinValue;
        public static double IniD(MyIni ini, string sec, string key, double def) { return ini.Get(sec, key).ToDouble(def); }
        public static string IniS(MyIni ini, string sec, string key, string def) { return ini.Get(sec, key).ToString(def).Trim(); }
        public static double Sqrt(double v) { return Math.Sqrt(v); }
        public static Vector3D Tn(Vector3D v, MatrixD m) { return Vector3D.TransformNormal(v, m); }
        public static Vector3D Tf(Vector3D v, MatrixD m) { return Vector3D.Transform(v, m); }
        public static readonly Vector3D VUp = Vector3D.Up;
        public static readonly Vector3D VFw = Vector3D.Forward;
        // Ratio 0..1 -> whole percent (rounded).
        public static int Pct(double r) { return (int)Math.Round(r * 100.0); }
        IMyCubeGrid MeGrid => Me.CubeGrid;
        static bool IsVox(MyDetectedEntityType t) { return t == MyDetectedEntityType.Asteroid || t == MyDetectedEntityType.Planet; }
        // Repeated string literals (MDK cannot shorten strings; a const name is 1-2 characters).
        const string TxNeedSensor = "Need Sensor";
        const string TxPathBlocked = "Path blocked (";
        const string TxHoldingHover = "Holding hover";
        const string TxMyObjectBuilderOre = "MyObjectBuilder_Ore";
        const string TxAsteroidClearDist = "AsteroidClearDist";
        const string TxNl = "\n";
        const string TxBlockedBehind = "Blocked behind";
        const string TxWaitingToTurnMiner = "Waiting to turn (miner near)";
        const string TxDockConnector = "DockConnector";
        const string TxVoxel = "voxel";
        const string TxShaftSpacing = "ShaftSpacing";
    }
}
