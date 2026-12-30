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
    // Mother Ship missile launcher. v2 round 1
    // Program only wires things: construct, tick, commands (switch), Echo / LCD.
    //   Domain/Settings.cs    PB Custom Data [Mother], Storage, F/Num
    //   Domain/Blocks.cs      Missile N groups, welders wake, slot state
    //   Features/Commands.cs  fire / salvo / paint / gps / abort / learn / reload / state
    //   Features/Fire.cs      launch one or a queue, AutoFire, welder / projector clearance
    //   Features/Salvo.cs     ring wave batching, GO, arrival estimates
    //   Features/Paint.cs     Fire Control single-ray paint, target set / clear
    //   Features/Learn.cs     recipe counts into projector or mother Custom Data
    //   LCDInfo/Draw.cs       Fire Control sprite LCD
    //   Enums/Kinds.cs        Cmd and the argument map
    partial class Program : MyGridProgram
    {
        public Program()
        {
            Load();
            foreach (var kv in (Storage ?? "").Split(';'))
            {
                var p = kv.Split('='); int n; long id = 0;
                if (p.Length == 2 && p[0] == "@tgt")
                {
                    tgt = PV(p[1]); hasTgt = true; ringCenter = tgt; hasRing = true; continue;
                }
                if (p.Length == 2 && p[0] == "@ring")
                {
                    ringCenter = PV(p[1]); hasRing = true; continue;
                }
                if (p.Length == 2 && p[0] == "@wave")
                {
                    var w = p[1].Split(',');
                    if (w.Length >= 5)
                    {
                        spread = w[0] == "1";
                        int.TryParse(w[1], out salvoCount);
                        int.TryParse(w[2], out waveLaunched);
                        waveGo = w[3] == "1";
                        waveWaitMore = w[4] == "1";
                        if (salvoCount < 1) salvoCount = 1;
                    }
                    continue;
                }
                if (p.Length == 2 && p[0] == "@eta")
                {
                    waveEta.Clear();
                    foreach (var e in p[1].Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries))
                    {
                        double rem;
                        if (Num(e, out rem)) waveEta.Add(Math.Max(0, rem));
                    }
                    continue;
                }
                if (p.Length != 2 || !int.TryParse(p[0], out n)) continue;
                int c = p[1].LastIndexOf(':');
                string body = c > 0 && long.TryParse(p[1].Substring(c + 1), out id) ? p[1].Substring(0, c) : p[1];
                if (c > 0 && id != 0) pbId[n] = id;
                int sp = body.IndexOf(' ');
                if (sp > 0) { gstate[n] = body.Substring(0, sp); greason[n] = body.Substring(sp + 1); }
                else gstate[n] = body;
                if (gstate[n] == "Fired") gstate[n] = "Launched";
                else if (gstate[n] == "Reloading") gstate[n] = "Printing";
            }
            Runtime.UpdateFrequency = UpdateFrequency.Update10;
        }



        string lastEcho = "";


        public void Main(string arg, UpdateType ut)
        {
            Echo(GsStamp);
            t += Runtime.TimeSinceLastRun.TotalSeconds;
            // Update1-only tick during an IGC burst: resend and return (the full loop stays at Update10).
            if ((ut & ~(UpdateType.Update1 | UpdateType.Once)) == 0 && (ut & UpdateType.Update1) != 0) { TxTick(); Echo(lastEcho); return; }
            fc = GridTerminalSystem.GetBlockGroupWithName(fcName);
            if (fc != null)
            {
                fc.GetBlocksOfType(paintCams, c => c.IsFunctional);
                foreach (var c in paintCams) if (!c.EnableRaycast) c.EnableRaycast = true;
            }
            if ((ut & (UpdateType.Trigger | UpdateType.Terminal | UpdateType.Script)) != 0) Command(arg ?? "");
            // Welders come back on via ClearTimeout (missiles do not broadcast position; antenna stays off).
            // fire retries: the PB was just switched on and TryRun failed this tick; try again until it runs or the time is up
            for (int i = retry.Count - 1; i >= 0; i--)
            {
                var r = retry[i];
                if (t > r.Item3 || GridTerminalSystem.GetBlockWithId(r.Item1.EntityId) == null) { retry.RemoveAt(i); continue; }
                // a setup retry must not re-enable a PB that has since reported Ready and parked
                if (r.Item2 == "setup" && ReadyAck(r.Item1.EntityId)) { retry.RemoveAt(i); continue; }
                r.Item1.Enabled = true;
                if (r.Item1.TryRun(r.Item2)) retry.RemoveAt(i);
            }
            SalvoFill();
            if (queue > 0 && t >= nextFire)
            {
                bool salvoQ = spread;
                if (salvoQ) autoReadyOnly = true;
                if (FireOne(queueGps)) { queue--; nextFire = t + interval; Save(); }
                else
                {
                    queue = 0;
                    if (!(spread && waveWaitMore && waveLaunched < salvoCount && !waveGo)) msg = "no ready missile";
                }
                if (salvoQ) autoReadyOnly = false;
            }
            if (spread && MotherGravity() && waveLaunched >= salvoCount && queue == 0)
            {
                spread = false; waveWaitMore = false; waveGo = false; Save();
            }
            AutoFire();
            SalvoTick();
            var old = new List<long>();
            foreach (var kv in fired) if (t - kv.Value > 30) old.Add(kv.Key);
            foreach (var id in old) fired.Remove(id);
            old.Clear();
            foreach (var kv in pending) if (t - kv.Value.Item2 > clearTimeout) old.Add(kv.Key);
            foreach (var id in old) pending.Remove(id);
            if ((weldOff.Count > 0 || projOff.Count > 0) && queue == 0 && pending.Count == 0 && retry.Count == 0)
            {
                foreach (var w in weldOff) w.Enabled = true;
                foreach (var p in projOff) p.Enabled = true;
                weldOff.Clear(); projOff.Clear(); msg += "\nwelders and projectors back on";
            }

            string gl = "";
            int ready = 0;
            RefreshSlots();
            slotIds.Clear();
            foreach (var n in gstate.Keys) slotIds.Add(n);
            slotIds.Sort();
            foreach (var n in slotIds)
            {
                string s = SlotState(n);
                if (s.StartsWith("Ready")) ready++;
                gl += "\n  " + grpTag + " " + n + ": " + s;
            }
            WakeMissiles();
            TxTick();
            DrawLcds(ready);
            lastEcho = "Mother [" + tag + "] " + WaveLabel() + (gstate.Count == 0 ? " (no '" + grpTag + " #' groups found)" : "") + gl
                + "\nReady missiles: " + ready + "\nQueued: " + queue
                + (hasTgt ? "\nTarget " + Vector3D.Distance(Me.GetPosition(), tgt).ToString("0") + " m" : "")
                + (paintLine != "" ? "\n" + paintLine : "")
                + (weldOff.Count > 0 || projOff.Count > 0 ? "\nWelders off: " + weldOff.Count + "  Projectors off: " + projOff.Count : "")
                + (txWarn != "" ? "\n" + txWarn : "") + (fc == null ? "\nno '" + fcName + "' group" : "") + "\n" + msg;
            Echo(lastEcho);
        }
    }
}
