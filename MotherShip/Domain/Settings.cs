using System;
using System.Collections.Generic;
using Sandbox.ModAPI.Ingame;
using SpaceEngineers.Game.ModAPI.Ingame;
using VRage;
using VRage.Game;
using VRage.Game.ModAPI.Ingame;
using VRage.Game.ModAPI.Ingame.Utilities;
using VRage.Game.GUI.TextPanel;
using VRageMath;

namespace IngameScript
{
    partial class Program
    {
        const string SEC = "Mother", IgcFire = "IGC_MSL_FIRE_MSG";

        string tag, grpTag, fcName, lcdTag;
        double interval, clearDist, clearTimeout, fireRetry;
        bool perGroupWelders, toggleProj;

        double boostTime = 3, flipTime = 3, defAccel = 20, defBrake = 20, paintRange = 10000;


        readonly MyIni ini = new MyIni();

        double t, nextFire;
        string msg = "";


        public void Save()
        {
            string s = "";
            foreach (var kv in gstate)
            {
                long id; string r;
                s += (s == "" ? "" : ";") + kv.Key + "=" + kv.Value + (greason.TryGetValue(kv.Key, out r) ? " " + r : "") + (pbId.TryGetValue(kv.Key, out id) ? ":" + id : "");
            }
            if (hasTgt) s += (s == "" ? "" : ";") + "@tgt=" + V(tgt);
            if (hasRing) s += (s == "" ? "" : ";") + "@ring=" + V(ringCenter);
            if (spread && (waveWaitMore || waveLaunched > 0 || waveGo))
            {
                s += (s == "" ? "" : ";") + "@wave=" + (spread ? "1" : "0") + "," + salvoCount + "," + waveLaunched + "," + (waveGo ? "1" : "0") + "," + (waveWaitMore ? "1" : "0");
                if (waveEta.Count > 0)
                {
                    string es = "";
                    for (int i = 0; i < waveEta.Count; i++)
                    {
                        double rem = waveEta[i] - t;
                        if (rem < 0) rem = 0;
                        es += (es == "" ? "" : ",") + F(rem);
                    }
                    s += ";" + "@eta=" + es;
                }
            }
            Storage = s;
        }


        static string V(Vector3D v) { return F(v.X) + "," + F(v.Y) + "," + F(v.Z); }

        static Vector3D PV(string s)
        {
            var p = (s ?? "").Split(','); Vector3D v = Vector3D.Zero;
            if (p.Length == 3) { Num(p[0], out v.X); Num(p[1], out v.Y); Num(p[2], out v.Z); }
            return v;
        }


        void Load()
        {
            ini.Clear();
            ini.TryParse(Me.CustomData);
            ini.Delete(SEC, "LaunchMode");
            grpTag = Str("MissileGroupTag", "Missile");
            fcName = Str("FireControlGroup", "Fire Control");
            ini.Delete(SEC, "MissileTag");
            ini.Delete(SEC, "HardpointTag");
            tag = Str("IgcTag", "MSL");
            ini.Delete(SEC, "PairDistance");
            ini.Delete(SEC, "ReattachDelay");
            interval = D("SalvoInterval", 0.5);
            clearDist = D("ClearDistance", 50);
            clearTimeout = D("ClearTimeout", 5);
            fireRetry = D("FireRetryTime", 2);
            txTicks = Math.Max(1, (int)D("TxTicks", 12));
            silentGo = ini.Get(SEC, "SilentGo").ToBoolean(false); ini.Set(SEC, "SilentGo", silentGo);
            perGroupWelders = ini.Get(SEC, "PerGroupWelders").ToBoolean(false); ini.Set(SEC, "PerGroupWelders", perGroupWelders);
            toggleProj = ini.Get(SEC, "ToggleProjectors").ToBoolean(true); ini.Set(SEC, "ToggleProjectors", toggleProj);
            lcdTag = Str("LcdTag", "");
            lcdSurface = (int)D("LcdSurface", 0);
            fireOn = ini.Get(SEC, "AutoFire").ToBoolean(false); ini.Set(SEC, "AutoFire", fireOn);
            ini.Delete(SEC, "Approach");
            ini.Delete(SEC, "SalvoCount");
            ringDist = D("RingDistance", 4000);
            engageDist = D("EngageDistance", 2500);
            followDist = D("FollowDistance", 4500);
            ringSpeed = Math.Max(1, D("RingSpeed", 100));
            boostTime = Math.Max(0, D("BoostTime", 3));
            flipTime = Math.Max(0, D("FlipTime", 3));
            defAccel = Math.Max(0.1, D("DefaultAccel", 20));
            defBrake = Math.Max(0.1, D("DefaultBrakeAccel", 20));
            paintRange = Math.Max(1, D("PaintRange", 10000));
            string s = ini.ToString();
            if (s != Me.CustomData) Me.CustomData = s;
        }

        double D(string k, double d) { d = ini.Get(SEC, k).ToDouble(d); ini.Set(SEC, k, d); return d; }

        string Str(string k, string d) { d = ini.Get(SEC, k).ToString(d); ini.Set(SEC, k, d); return d; }


        // Invariant-culture text without System.Globalization: '.' decimal separator.
        static string F(double d) { return d.ToString("R").Replace(',', '.'); }

        static bool ParseGps(string s, out Vector3D v)
        {
            v = Vector3D.Zero;
            string[] p = s.Split(':');
            return p.Length >= 5 && Num(p[2], out v.X) && Num(p[3], out v.Y) && Num(p[4], out v.Z);
        }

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
