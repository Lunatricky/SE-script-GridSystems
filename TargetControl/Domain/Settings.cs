using System.Collections.Generic;
using System.Text;
using System;
using VRage.Game.ModAPI.Ingame.Utilities;
using VRage.Game.ModAPI.Ingame;
using VRageMath;

namespace IngameScript
{
    partial class Program
    {
        const string SEC = "TargetControl", MotherSec = "Mother", MissileSec = "Missile";
        const double DeadZone = 0.1, InputLockTicks = 10;

        // ---- settings ----
        string tag, fcName, grpTag, motherName, desTag;
        double scanRange, targetTimeout, oldAfter, stationSpeed;
        bool useTurrets, useCtcs, useSensors, useFlightAi;

        // ---- clock ----
        double t;
        int scanTick, inputLock;
        bool locked;

        readonly MyIni ini = new MyIni();
        string msg = "";

        void Load()
        {
            ini.Clear();
            ini.TryParse(Me.CustomData);
            tag = Str("IgcTag", "MSL");
            fcName = Str("FireControlGroup", "Fire Control");
            desTag = Str("DesignatorTag", "[TC_cam]");
            grpTag = Str("MissileGroupTag", "Missile");
            motherName = Str("MotherName", "");
            scanRange = Math.Max(1, D("ScanRange", 10000));
            targetTimeout = Math.Max(1, D("TargetTimeout", 600));
            oldAfter = Math.Max(1, D("OldAfter", 60));
            stationSpeed = Math.Max(0, D("StationSpeed", 0.5));
            useTurrets = ini.Get(SEC, "UseTurrets").ToBoolean(true); ini.Set(SEC, "UseTurrets", useTurrets);
            useCtcs = ini.Get(SEC, "UseCtcs").ToBoolean(true); ini.Set(SEC, "UseCtcs", useCtcs);
            useSensors = ini.Get(SEC, "UseSensors").ToBoolean(true); ini.Set(SEC, "UseSensors", useSensors);
            useFlightAi = ini.Get(SEC, "UseFlightAi").ToBoolean(true); ini.Set(SEC, "UseFlightAi", useFlightAi);
            string s = ini.ToString();
            if (s != Me.CustomData) Me.CustomData = s;
        }
        double D(string k, double d) { d = ini.Get(SEC, k).ToDouble(d); ini.Set(SEC, k, d); return d; }
        string Str(string k, string d) { d = ini.Get(SEC, k).ToString(d); ini.Set(SEC, k, d); return d; }

        // ---- Storage: tally + target store, so combat data can be inspected after a recompile ----
        // Line 1: hits=N;launches=N;hitids=id,id,...
        // Target lines: T|id|station|age|px|py|pz|vx|vy|vz|hasVel|type|rel|sources|name
        readonly List<long> hitIds = new List<long>();
        const int MaxHitIds = 64;

        void LoadStorage()
        {
            string[] lines = (Storage ?? "").Replace("\r", "").Split('\n');
            foreach (var kv in lines[0].Split(';'))
            {
                var p = kv.Split('=');
                if (p.Length != 2) continue;
                int n;
                if (p[0] == "hits" && int.TryParse(p[1], out n)) hits = n;
                else if (p[0] == "launches" && int.TryParse(p[1], out n)) launches = n;
                else if (p[0] == "hitids")
                    foreach (var s in p[1].Split(',')) { long id; if (long.TryParse(s, out id) && !hitIds.Contains(id)) hitIds.Add(id); }
            }
            for (int i = 1; i < lines.Length; i++) { LoadTargetLine(lines[i]); hold.Load(lines[i]); LoadSnapLine(lines[i]); }
        }

        string savedStorage = "";
        void SaveStore()
        {
            var sb = new StringBuilder();
            sb.Append("hits=").Append(hits).Append(";launches=").Append(launches).Append(";hitids=");
            for (int i = 0; i < hitIds.Count; i++) { if (i > 0) sb.Append(','); sb.Append(hitIds[i]); }
            foreach (var g in store.Values)
            {
                sb.Append('\n').Append("T|").Append(g.Id).Append('|').Append(g.Station ? 1 : 0).Append('|').Append(F(Math.Max(0, t - g.LastSeen)));
                sb.Append('|').Append(F(g.Pos.X)).Append('|').Append(F(g.Pos.Y)).Append('|').Append(F(g.Pos.Z));
                sb.Append('|').Append(F(g.Vel.X)).Append('|').Append(F(g.Vel.Y)).Append('|').Append(F(g.Vel.Z));
                sb.Append('|').Append(g.HasVel ? 1 : 0).Append('|').Append((int)g.Type).Append('|').Append((int)g.Rel).Append('|').Append(g.Sources);
                sb.Append('|').Append((g.Name ?? "").Replace('|', '/').Replace('\n', ' '));
            }
            hold.Save(sb);
            hold.Changed = false;
            SaveSnaps(sb);
            string s = sb.ToString();
            if (s != savedStorage) { Storage = s; savedStorage = s; }
        }

        // Invariant-culture text without System.Globalization: '.' decimal separator.
        static string F(double d) { return d.ToString("R").Replace(',', '.'); }
        static bool Num(string s, out double d)
        {
            s = (s ?? "").Trim();
            string sep = 1.5.ToString();
            char dec = sep.Length >= 3 ? sep[1] : '.';
            s = s.Replace('.', dec).Replace(',', dec);
            return double.TryParse(s, out d);
        }
    }
}
