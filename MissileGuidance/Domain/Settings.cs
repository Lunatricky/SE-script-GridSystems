using System;
using System.Collections.Generic;
using System.Text;
using Sandbox.ModAPI.Ingame;
using Sandbox.ModAPI.Interfaces;
using SpaceEngineers.Game.ModAPI.Ingame;
using VRage;
using VRage.Game;
using VRage.Game.ModAPI.Ingame;
using VRage.Game.ModAPI.Ingame.Utilities;
using VRageMath;

namespace IngameScript
{
    partial class Program
    {
        const string SEC = "Missile";

        // ---- settings (Custom Data INI) ----
        string tag, grpTag, detachTag;
        const string IgcFire = "IGC_MSL_FIRE_MSG", IgcHoming = "IGC_MSL_HOM_MSG", MSEC = "Mother";

        bool autoSetup;
        double readyPct, wakeHold, fuelLowPct, selfGoMargin, selfEta = -1;
        bool randomAim;
        double lidarRange, termRange, aimBoxScale, lidarPeriod;
        int hitPulseTicks;

        int aimRetries;
        double boostTime, maxRange, navN, armDist, armRange, proxDist, fuseRange, lostLockTime, stopSpeed, kp, maxRot, flipTime, speedLimit;
        int steerTicks, sampleTicks, trackTicks, detachTicks;


        // ---- state ----
        readonly MyIni ini = new MyIni();

        string namePrefix = "(Missile {N})";


        // ---------- persistence ----------
        public void Save()
        {
            var s = new MyIni(); const string k = "S";
            s.Set(k, "st", (int)st); s.Set(k, "parked", parked); s.Set(k, "reported", reported); s.Set(k, "motherPb", motherPb);
            if (st != S.Idle && st != S.Detach)
            {
                s.Set(k, "motherId", motherId); s.Set(k, "motherGrid", motherGrid); s.Set(k, "launchGrid", launchGrid);
                s.Set(k, "launchPos", V(launchPos)); s.Set(k, "cruiseDir", V(cruiseDir)); s.Set(k, "gps", V(gps));
                s.Set(k, "hasDir", hasDir); s.Set(k, "desDir", V(desDir));
                s.Set(k, "useGps", useGps); s.Set(k, "hold", hold); s.Set(k, "launchAge", F(launchT < 0 ? -1 : t - launchT));
                if (hasT) { s.Set(k, "tPos", V(tPos)); s.Set(k, "tVel", V(tVel)); s.Set(k, "tAge", F(t - tT)); s.Set(k, "hasVel", hasVel); }
                s.Set(k, "spread", spread); s.Set(k, "go", go); s.Set(k, "following", following);
                s.Set(k, "slot", slot); s.Set(k, "slots", slots); s.Set(k, "selfEta", F(selfEta));
                s.Set(k, "ringDist", ringDist); s.Set(k, "engageDist", engageDist); s.Set(k, "followDist", followDist);
                s.Set(k, "hasRing", hasRing); s.Set(k, "ringCenter", V(ringCenter));
                s.Set(k, "hasSalvoTgt", hasSalvoTgt); s.Set(k, "salvoTgt", V(salvoTgt)); s.Set(k, "salvoVel", V(salvoVel));
            }
            Storage = s.ToString();
        }


        void Restore()
        {
            var s = new MyIni(); const string k = "S";
            if (string.IsNullOrEmpty(Storage) || !s.TryParse(Storage)) return;
            parked = s.Get(k, "parked").ToBoolean(); reported = s.Get(k, "reported").ToString(""); motherPb = s.Get(k, "motherPb").ToInt64();
            var ps = (S)s.Get(k, "st").ToInt32();
            if (ps == S.Idle || ps == S.Detach) return;
            motherId = s.Get(k, "motherId").ToInt64(); motherGrid = s.Get(k, "motherGrid").ToInt64(); launchGrid = s.Get(k, "launchGrid").ToInt64();
            launchPos = PV(s.Get(k, "launchPos").ToString("")); cruiseDir = PV(s.Get(k, "cruiseDir").ToString("")); gps = PV(s.Get(k, "gps").ToString(""));
            hasDir = s.Get(k, "hasDir").ToBoolean(); desDir = PV(s.Get(k, "desDir").ToString(""));
            useGps = s.Get(k, "useGps").ToBoolean(); hold = s.Get(k, "hold").ToBoolean();
            double a; launchT = Num(s.Get(k, "launchAge").ToString(), out a) && a >= 0 ? -a : -1;
            hasT = s.ContainsKey(k, "tPos");
            if (hasT) { tPos = PV(s.Get(k, "tPos").ToString("")); tVel = PV(s.Get(k, "tVel").ToString("")); tT = Num(s.Get(k, "tAge").ToString(), out a) ? -a : 0; hasVel = s.Get(k, "hasVel").ToBoolean(); }
            spread = s.Get(k, "spread").ToBoolean(); go = s.Get(k, "go").ToBoolean(); following = s.Get(k, "following").ToBoolean();
            slot = s.Get(k, "slot").ToInt32(); if (!Num(s.Get(k, "selfEta").ToString(""), out selfEta)) selfEta = -1; slots = Math.Max(1, s.Get(k, "slots").ToInt32(1));
            ringDist = s.Get(k, "ringDist").ToDouble(4000); engageDist = s.Get(k, "engageDist").ToDouble(2500); followDist = s.Get(k, "followDist").ToDouble(4500);
            hasRing = s.Get(k, "hasRing").ToBoolean(); ringCenter = PV(s.Get(k, "ringCenter").ToString(""));
            hasSalvoTgt = s.Get(k, "hasSalvoTgt").ToBoolean(); salvoTgt = PV(s.Get(k, "salvoTgt").ToString("")); salvoVel = PV(s.Get(k, "salvoVel").ToString(""));
            grp = FindGroup();
            string err = Scan();
            if (err != null) { msg = "restore failed: " + err; return; }
            SetupAi();
            if (ps == S.Sleep) EnterSleep();
            else { Go(ps); if (ps == S.Brake) BrakeMode(); else if (ps == S.Ring) { FlightAi(false); ClearAutoPilot(); } else Fly(); }
            lastLockT = t; parked = false;
            msg = "restored " + StateLabel(ps);
        }

        // Invariant-culture text without System.Globalization: '.' decimal separator.
        static string F(double d) { return d.ToString("R").Replace(',', '.'); }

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
            tag = Str("IgcTag", "MSL");
            grpTag = Str("MissileGroupTag", "Missile");
            namePrefix = Str("NamePrefix", "(Missile {N})");
            detachTag = Str("DetachThrusterTag", "Detach");
            boostTime = D("BoostTime", 3);
            maxRange = D("MaxRange", 10000);
            navN = D("NavConstant", 4);
            armDist = D("ArmDistance", 150);
            armRange = D("ArmRange", 50);
            proxDist = D("ProximityDistance", 3);
            fuseRange = D("CameraFuseRange", 6);
            lostLockTime = D("LostLockTime", 6);
            stopSpeed = D("StopSpeed", 1);
            kp = D("GyroGain", 6);
            maxRot = D("MaxRotation", 6.28);
            flipTime = D("FlipTime", 3);
            speedLimit = D("FlightAiSpeedLimit", 500);
            steerTicks = Math.Max(1, (int)D("SteerTicks", 1));
            sampleTicks = Math.Max(1, (int)D("SampleTicks", 10));
            trackTicks = Math.Max(1, (int)D("TrackTimeoutTicks", 20));
            detachTicks = Math.Max(1, (int)D("DetachTicks", 10));
            autoSetup = ini.Get(SEC, "AutoSetup").ToBoolean(true); ini.Set(SEC, "AutoSetup", autoSetup);
            readyPct = D("ReadyCharge", 95);
            fuelLowPct = D("FuelLowPct", 20);
            holdRadius = Math.Max(1, D("HoldRadius", 200));
            wakeHold = D("WakeHold", 5);
            selfGoMargin = Math.Max(0, D("SelfGoMargin", 5));
            randomAim = ini.Get(SEC, "RandomAim").ToBoolean(true); ini.Set(SEC, "RandomAim", randomAim);
            lidarRange = D("LidarRange", 800);
            termRange = D("TerminalRange", 150);
            aimBoxScale = D("AimBoxScale", 0.7);
            lidarPeriod = D("LidarPeriod", 0.5);
            hitPulseTicks = Math.Max(1, (int)D("HitPulseTicks", 6));
            aimRetries = Math.Max(1, (int)D("AimRetries", 3));
            string s = ini.ToString();
            if (s != Me.CustomData) Me.CustomData = s;
        }

        double D(string k, double d) { d = ini.Get(SEC, k).ToDouble(d); ini.Set(SEC, k, d); return d; }

        string Str(string k, string d) { d = ini.Get(SEC, k).ToString(d); ini.Set(SEC, k, d); return d; }


        // ---------- parsing ----------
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
