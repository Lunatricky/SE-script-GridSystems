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
        IMyBroadcastListener lsn, homLsn;


        // ---------- commands ----------
        void Command(string arg)
        {
            int gi = arg.IndexOf("GPS:", StringComparison.OrdinalIgnoreCase);
            string head = gi >= 0 ? arg.Substring(0, gi) : arg;
            Vector3D g;
            bool hasG = gi >= 0 && ParseGps(arg.Substring(gi), out g) && SetGps(g);
            string[] w = head.Trim().ToLowerInvariant().Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            Cmd cmd = ParseCmd(w.Length > 0 ? w[0] : "");
            if (cmd == Cmd.Fire && st == S.Idle)
            {
                motherId = 0; parked = false;
                spread = false; go = false; following = false; slot = 0; slots = 1; selfEta = -1; hasDir = false;
                foreach (var x in w)
                {
                    if (x.StartsWith("id:")) long.TryParse(x.Substring(3), out motherId);
                    else if (x == "spread") spread = true;
                    else if (x == "direct") spread = false;
                    else if (x.StartsWith("slot:")) int.TryParse(x.Substring(5), out slot);
                    else if (x.StartsWith("slots:")) int.TryParse(x.Substring(6), out slots);
                    else if (x.StartsWith("ring:")) Num(x.Substring(5), out ringDist);
                    else if (x.StartsWith("engage:")) Num(x.Substring(7), out engageDist);
                    else if (x.StartsWith("follow:")) Num(x.Substring(7), out followDist);
                    else if (x.StartsWith("eta:") && !Num(x.Substring(4), out selfEta)) selfEta = -1;
                    else if (x.StartsWith("dir:") && !hasG) hasDir = ParseDir(x, out desDir);
                }
                if (slots < 1) slots = 1;
                useGps = hasG; hold = false; armed = false; hasT = false; extT = -99; ClearAim();
                hasSalvoTgt = hasG; if (hasG) { salvoTgt = gps; salvoVel = Vector3D.Zero; }
                hasRing = hasG; if (hasG) ringCenter = gps;
                launchPos = Me.GetPosition(); pos = launchPos; launchT = -1; Arm(false); Cams(false);
                launchGrid = Me.CubeGrid.EntityId; var mb = motherId != 0 ? GridTerminalSystem.GetBlockWithId(motherId) : null; motherGrid = mb != null ? mb.CubeGrid.EntityId : launchGrid;
                grp = FindGroup(); if (grp != null) groupN = GroupNumber(grp.Name);
                if (grp != null) { string err = Scan(); if (err != null) { Stop(err); return; } Launch(); }
                Go(S.Detach);
            }
            else if (cmd == Cmd.Gps && hasG && st != S.Idle)
            {
                salvoTgt = gps; hasSalvoTgt = true;
                if (!hasRing) { ringCenter = gps; hasRing = true; }
                if (!(spread && !go)) Retarget();
            }
            else if (cmd == Cmd.Abort) Abort();
            else if (cmd == Cmd.Setup && st == S.Idle)
            {
                // Mother status-wake (or a manual run): start the idle setup loop. Not a fire wake, so WakeHold is cleared; if already Ready we may park again at once.
                parked = false; wakeT = -99; Idle();
                if (autoSetup) Setup();
                if (grp == null) grp = FindGroup();
                string info = grp == null ? "no '" + grpTag + " #' group: blocks are found after detach" : (Scan() ?? "OK") + "\nGroup '" + grp.Name + "': " + gyros.Count + " gyro, " + mains.Count + "/" + thrusts.Count + " main/all thr, " + warheads.Count + " warhead, " + cams.Count + " cam, AI " + (flight != null && combat != null ? "yes" : "no");
                msg = (setupSt != "Setup" && setupSt != "" ? setupSt + "\n" : "") + info;
            }
            else if (cmd == Cmd.Reset) { Arm(false); Cams(false); Release(); st = S.Idle; Load(); Idle(); reported = ""; msg = "reset"; }
        }


        void Igc(MyIGCMessage m)
        {
            if (st == S.Idle || (motherId != 0 && m.Source != motherId)) return;
            string d = m.Data as string;
            if (d == null) return;
            string[] p = d.Split('|');
            Vector3D g;
            if (p[0] == "GPS" && p.Length >= 4 && Num(p[1], out g.X) && Num(p[2], out g.Y) && Num(p[3], out g.Z) && SetGps(g))
            {
                salvoTgt = g; hasSalvoTgt = true;
                if (!hasRing) { ringCenter = g; hasRing = true; }
                if (!(spread && !go)) Retarget();
            }
            else if (p[0] == "ABORT") Abort();
            else if (p[0] == "SALVO" && p.Length >= 2)
            {
                if (p[1] == "GO") { go = true; msg = "salvo go"; }
                else if (p[1] == "TGT" && p.Length >= 5 && Num(p[2], out g.X) && Num(p[3], out g.Y) && Num(p[4], out g.Z))
                {
                    salvoTgt = g; hasSalvoTgt = true;
                    if (p.Length >= 8 && Num(p[5], out g.X) && Num(p[6], out g.Y) && Num(p[7], out g.Z)) salvoVel = g;
                    if (!hasRing) { ringCenter = salvoTgt; hasRing = true; }
                }
            }
        }


        // LAMP homing message (as WHAM reads it): Item1.Col1 = target position, Item1.Col2 = target velocity.
        void Homing(MyIGCMessage m)
        {
            if (st == S.Idle || st == S.Detach || m.Source != motherId || motherId == 0 || !(m.Data is MyTuple<Matrix3x3, Matrix3x3, float, long, long>)) return;
            var d = (MyTuple<Matrix3x3, Matrix3x3, float, long, long>)m.Data;
            tPos = d.Item1.Col1; tVel = d.Item1.Col2; tT = t; hasT = hasVel = true; extT = t;
        }


        bool SetGps(Vector3D g) { gps = g; return true; }

        // dir:x:y:z: from the TargetControl designator (via the mother): world direction to fly when there is no GPS.
        static bool ParseDir(string s, out Vector3D d)
        {
            d = Vector3D.Zero;
            string[] p = s.Split(':');
            if (p.Length < 4 || !Num(p[1], out d.X) || !Num(p[2], out d.Y) || !Num(p[3], out d.Z) || d.LengthSquared() < 1e-6) return false;
            d = Vector3D.Normalize(d);
            return true;
        }

        void Retarget() { useGps = true; hold = false; if (st == S.Sleep || st == S.Brake || st == S.Cruise) { Fly(); Go(S.Cruise); } msg = "new GPS"; }


        void Abort()
        {
            hold = true; Arm(false); Cams(false); FlightAi(false); ClearAntennaHud();
            if (st == S.Detach) { Stop("aborted"); return; }
            if (st != S.Idle && st != S.Detach) { Go(S.Brake); BrakeMode(); }
            msg = "aborted";
        }


        // ---------- main state machine ----------
        void Go(S s) { st = s; stTick = tick; stT = t; if (s != S.Sleep) Runtime.UpdateFrequency = UpdateFrequency.Update1; }
    }
}
