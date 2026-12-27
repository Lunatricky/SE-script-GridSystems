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
        bool fireOn, spread, hasTgt, hasRing, waveGo, waveWaitMore, autoReadyOnly;

        readonly List<IMyShipWelder> welders = new List<IMyShipWelder>(), wtmp = new List<IMyShipWelder>(), weldOff = new List<IMyShipWelder>();
        readonly List<IMyProjector> projs = new List<IMyProjector>(), ptmp = new List<IMyProjector>(), projOff = new List<IMyProjector>();
        readonly Dictionary<long, double> fired = new Dictionary<long, double>();      // missile PB id -> time fired

        readonly Dictionary<long, MyTuple<Vector3D, double>> pending = new Dictionary<long, MyTuple<Vector3D, double>>(); // launched, not clear yet
        readonly List<MyTuple<IMyProgrammableBlock, string, double>> retry = new List<MyTuple<IMyProgrammableBlock, string, double>>();

        int queue, rangeLo = int.MinValue, rangeHi = int.MaxValue;
        string queueGps;


        bool FireOne(string gpsStr) { return FireGroup(gpsStr); }


        bool FireGroup(string gpsStr)
        {
            Groups();
            foreach (var g in groups)
            {
                int n = GroupNumber(g);
                if (n < rangeLo || n > rangeHi) continue;
                string s = State(g);
                if (s != "Ready" && (autoReadyOnly || s != "Unknown")) continue;
                g.GetBlocksOfType(pbs, MissilePb);
                WeldersOff(g);
                string payload = SalvoPayload(gpsStr, g);
                string a = "fire id:" + Me.EntityId + (payload != "" ? " " + payload : "");
                foreach (var pb in pbs)
                {
                    // LAMP's unicast fire (WHAM reads it, ours too). Ours is off when Ready: switch it on and run it directly as well.
                    IGC.SendUnicastMessage(pb.EntityId, IgcFire, payload);
                    if (s == "Ready")
                    {
                        pb.Enabled = true;
                        if (!pb.TryRun(a)) retry.Add(new MyTuple<IMyProgrammableBlock, string, double>(pb, a, t + fireRetry));
                    }
                    fired[pb.EntityId] = t;
                    pending[pb.EntityId] = new MyTuple<Vector3D, double>(pb.GetPosition(), t);
                }
                gstate[n] = "Launched"; greason.Remove(n);
                NoteLaunch(g);
                lcdDirty = true;
                msg = "fired " + g.Name;
                return true;
            }
            return false;
        }


        // Safe default: every welder/projector in Fire Control and in all missile groups. PerGroupWelders: only the fired group's (plus its shared projector).
        // Only blocks the mother itself switches off are remembered and switched back on, so a projector the player left off stays off.
        void WeldersOff(IMyBlockGroup g)
        {
            welders.Clear();
            if (perGroupWelders && g != null) g.GetBlocksOfType(welders);
            if (welders.Count == 0)
            {
                if (fc != null) { fc.GetBlocksOfType(wtmp); welders.AddRange(wtmp); }
                var all = new List<IMyBlockGroup>();
                GridTerminalSystem.GetBlockGroups(all, x => GroupNumber(x) >= 0);
                foreach (var x in all) { x.GetBlocksOfType(wtmp); welders.AddRange(wtmp); }
            }
            foreach (var w in welders) if (w.Enabled && !weldOff.Contains(w)) { w.Enabled = false; weldOff.Add(w); }
            if (!toggleProj) return;
            projs.Clear();
            CollectProjectors(g);
            foreach (var p in projs) if (p.Enabled && !projOff.Contains(p)) { p.Enabled = false; projOff.Add(p); }
        }


        void CollectProjectors(IMyBlockGroup g)
        {
            if (perGroupWelders && g != null)
            {
                g.GetBlocksOfType(projs);
                // shared projector may only be in another Missile group or in Fire Control
                string sec = g.Name;
                if (fc != null) { fc.GetBlocksOfType(ptmp); AddProj(ptmp, sec, true); }
                var all = new List<IMyBlockGroup>();
                GridTerminalSystem.GetBlockGroups(all, x => GroupNumber(x) >= 0 && x != g);
                foreach (var x in all) { x.GetBlocksOfType(ptmp); AddProj(ptmp, sec, true); }
                return;
            }
            if (fc != null) { fc.GetBlocksOfType(ptmp); AddProj(ptmp, null, false); }
            var gs = new List<IMyBlockGroup>();
            GridTerminalSystem.GetBlockGroups(gs, x => GroupNumber(x) >= 0);
            foreach (var x in gs) { x.GetBlocksOfType(ptmp); AddProj(ptmp, null, false); }
        }


        // sharedOnly: add a projector if its Custom Data has this group's [Missile N] section (the shared projector learn recorded).
        void AddProj(List<IMyProjector> src, string sec, bool sharedOnly)
        {
            var r = new MyIni();
            foreach (var p in src)
            {
                if (projs.Contains(p)) continue;
                if (sharedOnly) { r.Clear(); if (!r.TryParse(p.CustomData) || !r.ContainsSection(sec)) continue; }
                projs.Add(p);
            }
        }


        int ParseCount(string[] w, int start, bool require)
        {
            int n = 1, a, b; bool seen = false;
            rangeLo = int.MinValue; rangeHi = int.MaxValue;
            for (int i = start; i < w.Length; i++)
            {
                if (w[i] == "all") { n = 999; seen = true; }
                else if (w[i] == "--count" && i + 1 < w.Length && int.TryParse(w[i + 1], out a)) { n = a; seen = true; i++; }
                else if (w[i] == "--range" && i + 2 < w.Length && int.TryParse(w[i + 1], out a) && int.TryParse(w[i + 2], out b)) { rangeLo = Math.Min(a, b); rangeHi = Math.Max(a, b); seen = true; i += 2; }
                else if (int.TryParse(w[i], out a)) { n = a; seen = true; }
            }
            if (require && !seen) return -1;
            return Math.Max(1, n);
        }


        int ReadyCount()
        {
            int n = 0;
            foreach (var kv in gstate) if (SlotState(kv.Key).StartsWith("Ready")) n++;
            return n;
        }


        void QueueLaunch(int n, bool asSalvo)
        {
            if (asSalvo)
            {
                if (n >= 999)
                {
                    int now = ReadyCount();
                    if (now < 1) { msg = "no ready missile"; return; }
                    ResetWave();
                    spread = true; waveWaitMore = false; salvoCount = now;
                    waveGo = false; waveLaunched = 0; waveEta.Clear();
                    queue = now; queueGps = TargetGps(); nextFire = t;
                    lcdDirty = true; Save();
                    msg = "salvo " + now + (MotherGravity() ? " (gravity: direct)" : "");
                }
                else
                {
                    ResetWave();
                    spread = true; waveWaitMore = true; salvoCount = n;
                    waveGo = false; waveLaunched = 0; waveEta.Clear();
                    queue = Math.Min(ReadyCount(), n); queueGps = TargetGps(); nextFire = t;
                    lcdDirty = true; Save();
                    msg = "salvo " + queue + "/" + n + (queue == 0 ? " waiting" : " launching") + (MotherGravity() ? " (gravity: direct)" : "");
                }
            }
            else
            {
                ResetWave();
                spread = false;
                queue = Math.Max(1, n); queueGps = hasTgt ? TargetGps() : null; nextFire = t;
                lcdDirty = true; Save();
                msg = "firing " + (n >= 999 ? "all" : n.ToString()) + (hasTgt ? " at target" : " forward");
            }
        }


        string TargetGps()
        {
            return hasTgt ? "GPS:T:" + F(tgt.X) + ":" + F(tgt.Y) + ":" + F(tgt.Z) + ":" : null;
        }


        void AutoFire()
        {
            if (!fireOn || queue > 0 || t < nextFire) return;
            if (!hasTgt) { msg = "auto fire: no target"; return; }
            if (spread && waveLaunched > 0) return;
            autoReadyOnly = true;
            bool ok = FireOne(null);
            autoReadyOnly = false;
            if (ok) nextFire = t + interval;
        }
    }
}
