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
        void Command(string arg)
        {
            int gi = arg.IndexOf("GPS:", StringComparison.OrdinalIgnoreCase);
            string head = gi >= 0 ? arg.Substring(0, gi) : arg, gpsStr = gi >= 0 ? arg.Substring(gi).Trim() : null;
            string[] raw = head.Trim().Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            string[] w = head.Trim().ToLowerInvariant().Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            Cmd cmd = ParseCmd(w);
            Vector3D g;
            int a;
            if (gpsStr != null && !ParseGps(gpsStr, out g)) { msg = "bad GPS"; return; }
            if (cmd == Cmd.State)
            {
                // from a docked missile: state <N> <Printing|Fueling|Ready>
                if (w.Length >= 3 && int.TryParse(w[1], out a))
                {
                    string st = raw[2];
                    string reason = "";
                    long id = 0;
                    for (int i = 3; i < raw.Length; i++)
                    {
                        if (raw[i].StartsWith("id:") || raw[i].StartsWith("ID:")) { long.TryParse(raw[i].Substring(3), out id); continue; }
                        reason += (reason == "" ? "" : " ") + raw[i];
                    }
                    if (st == "Fired") st = "Launched";
                    else if (st == "Reloading") st = "Printing";
                    gstate[a] = st;
                    if (reason != "") greason[a] = reason; else greason.Remove(a);
                    if (id == 0)
                    {
                        var gs = new List<IMyBlockGroup>();
                        GridTerminalSystem.GetBlockGroups(gs, x => GroupNumber(x) == a);
                        if (gs.Count > 0) { gs[0].GetBlocksOfType(pbs, MissilePb); if (pbs.Count > 0) id = pbs[0].EntityId; }
                    }
                    if (id != 0) pbId[a] = id;
                    lcdDirty = true;
                }
                return;
            }
            if (cmd == Cmd.FireOn || cmd == Cmd.FireOff)
            {
                fireOn = w[1] == "on";
                ini.Set(SEC, "AutoFire", fireOn);
                Me.CustomData = ini.ToString();
                lcdDirty = true;
                msg = "auto fire " + (fireOn ? "ON" : "OFF");
                return;
            }
            if (cmd == Cmd.Paint || cmd == Cmd.PaintClear)
            {
                if (w.Length > 1 && (w[1] == "clear" || w[1] == "drop")) ClearTarget();
                else Paint();
                return;
            }
            if (cmd == Cmd.Fire)
            {
                // Direct: fire 3 / fire all, or LAMP: fire --count 4 --range 1 8
                int n = ParseCount(w, 1, false);
                if (gpsStr != null && ParseGps(gpsStr, out g)) SetTarget(g);
                QueueLaunch(n, false);
                // TargetControl designator, no GPS: fire 2 DIR:x:y:z: (world unit direction). The DIR token goes to each
                // missile in place of the GPS; the mother's own target is left as it is.
                string dir = gpsStr == null ? DirToken(raw) : null;
                if (dir != null) { queueGps = dir; msg = "firing " + (n >= 999 ? "all" : n.ToString()) + " on designated direction"; }
            }
            else if (cmd == Cmd.Salvo)
            {
                int n = ParseCount(w, 1, true);
                if (n < 0) { msg = "salvo needs a count"; return; }
                if (gpsStr != null && ParseGps(gpsStr, out g)) SetTarget(g);
                if (!hasTgt) { msg = "salvo: no target"; return; }
                QueueLaunch(n, true);
            }
            else if (cmd == Cmd.Gps && gpsStr != null && ParseGps(gpsStr, out g))
            {
                SetTarget(g);
                Tx("GPS|" + F(g.X) + "|" + F(g.Y) + "|" + F(g.Z));
                msg = "GPS sent";
            }
            else if (cmd == Cmd.Abort) { CancelWave(); txMsgs.Clear(); Tx("ABORT"); msg = "abort sent"; }
            else if (cmd == Cmd.Learn) msg = Learn(w.Length > 1 && int.TryParse(w[1], out a) ? a : -1);
            else if (cmd == Cmd.Go)
            {
                // Manual GO: release the current wave now, even if the ETA estimate is not met.
                if (!spread || waveLaunched == 0) { msg = "go: no active salvo wave"; return; }
                waveGo = true; SendGo(); lcdDirty = true; Save();
                msg = "salvo GO (manual) " + WaveReported() + "/" + salvoCount;
            }
            else if (cmd == Cmd.Reload) { Load(); msg = "settings reloaded"; }
            else msg = "unknown: " + arg;
        }


        // DIR:x:y:z: word from the fire command, rebuilt as a unit vector, or null.
        static string DirToken(string[] raw)
        {
            foreach (var s in raw)
            {
                if (!s.StartsWith("DIR:", StringComparison.OrdinalIgnoreCase)) continue;
                string[] p = s.Split(':');
                Vector3D d;
                if (p.Length < 4 || !Num(p[1], out d.X) || !Num(p[2], out d.Y) || !Num(p[3], out d.Z) || d.LengthSquared() < 1e-6) return null;
                d = Vector3D.Normalize(d);
                return "DIR:" + F(d.X) + ":" + F(d.Y) + ":" + F(d.Z) + ":";
            }
            return null;
        }
    }
}
