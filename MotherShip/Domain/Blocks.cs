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
        static readonly string[] Keys = { "Gyro", "Thrust", "Warhead", "Battery", "Tank", "Reactor", "Remote", "FlightAI", "OffensiveAI", "Camera", "Antenna", "Beacon", "PB", "Sensor", "Timer", "Mass" };

        readonly List<IMyTerminalBlock> tmp = new List<IMyTerminalBlock>();
        readonly List<IMyProgrammableBlock> pbs = new List<IMyProgrammableBlock>();
        readonly List<IMyBlockGroup> groups = new List<IMyBlockGroup>();
        readonly List<IMyBlockGroup> allMissileGroups = new List<IMyBlockGroup>();

        readonly Dictionary<int, string> gstate = new Dictionary<int, string>();       // group number -> last reported state
        readonly Dictionary<int, string> greason = new Dictionary<int, string>();      // optional reason / fuel %
        readonly Dictionary<int, long> pbId = new Dictionary<int, long>();             // group number -> missile PB that last reported (Ready acknowledgement)
        readonly Dictionary<int, double> pbSeen = new Dictionary<int, double>();       // group number -> last time a functional missile PB was visible
        readonly HashSet<long> kicked = new HashSet<long>();                            // on PBs we already TryRun("setup")'d
        readonly HashSet<int> liveSlots = new HashSet<int>();
        readonly List<int> slotIds = new List<int>();
        const double MissingPbDebounce = 2;
        readonly List<IMyRadioAntenna> ants = new List<IMyRadioAntenna>();
        readonly HashSet<long> missileAnt = new HashSet<long>();
        string txWarn = "";

        int wakeTick, lcdPage;

        readonly List<IMyTerminalBlock> gblocks = new List<IMyTerminalBlock>();
        readonly List<IMyShipController> ctrls = new List<IMyShipController>();
        IMyBlockGroup fc;


        // ---------- group mode (WHAM/LAMP layout) ----------
        int GroupNumber(IMyBlockGroup g)
        {
            int n;
            return g.Name.StartsWith(grpTag + " ") && int.TryParse(g.Name.Substring(grpTag.Length + 1), out n) ? n : -1;
        }


        bool MissilePb(IMyProgrammableBlock b) { return b != Me && b.IsFunctional && !b.CustomData.Contains("[" + SEC + "]"); }


        // All missile groups that hold a functional missile PB (on or off), sorted by number. Returns the count.
        int Groups()
        {
            GridTerminalSystem.GetBlockGroups(groups, g =>
            {
                if (GroupNumber(g) < 0) return false;
                g.GetBlocksOfType(pbs, MissilePb);
                return pbs.Count > 0;
            });
            groups.Sort((a, b) => GroupNumber(a).CompareTo(GroupNumber(b)));
            return groups.Count;
        }


        // Keep slot reports unless the PB has been missing for MissingPbDebounce seconds while the slot
        // was Ready/Fired, or FireGroup already recorded a launch. Printing/Fueling is never overwritten
        // just because the PB is not visible this tick (a newly printed PB can flicker).
        void RefreshSlots()
        {
            Groups();
            allMissileGroups.Clear();
            GridTerminalSystem.GetBlockGroups(allMissileGroups, g => GroupNumber(g) >= 0);
            liveSlots.Clear();
            for (int i = 0; i < allMissileGroups.Count; i++)
            {
                var g = allMissileGroups[i];
                int n = GroupNumber(g);
                liveSlots.Add(n);
                g.GetBlocksOfType(pbs, MissilePb);
                if (pbs.Count > 0) pbSeen[n] = t;
                if (!gstate.ContainsKey(n))
                {
                    string s0 = State(g);
                    if (s0 != "Empty") gstate[n] = s0;
                }
            }
            slotIds.Clear();
            foreach (var k in gstate.Keys) slotIds.Add(k);
            for (int i = 0; i < slotIds.Count; i++)
            {
                int k = slotIds[i];
                string st;
                if (!gstate.TryGetValue(k, out st)) continue;
                st = SlotNorm(st);
                if (st == "Launched" || st == "Printing" || st == "Fueling") continue;
                if (st != "Ready" && st != "Fired") continue;
                double seen;
                bool recently = pbSeen.TryGetValue(k, out seen) && t - seen <= MissingPbDebounce;
                if (recently) continue;
                // No PB for more than the debounce (or never seen) while Ready/Fired: treat as launched.
                gstate[k] = "Launched";
                greason.Remove(k);
                lcdDirty = true;
            }
        }


        // Wake printed (or reprinted) missile PBs that are off or have never run, so they can report Ready.
        // Never re-wake a PB that already reported Ready and switched itself off, unless it's a new EntityId (a reprint).
        bool ReadyAck(long id)
        {
            foreach (var kv in pbId) if (kv.Value == id) { string st; return gstate.TryGetValue(kv.Key, out st) && st == "Ready"; }
            return false;
        }


        void WakeMissiles()
        {
            if (++wakeTick < 10) return; // mother runs at Update10: 10 runs ~ 100 ticks
            wakeTick = 0;
            foreach (var g in groups)
            {
                int n = GroupNumber(g);
                g.GetBlocksOfType(pbs, MissilePb);
                foreach (var pb in pbs)
                {
                    if (fired.ContainsKey(pb.EntityId) || pending.ContainsKey(pb.EntityId)) continue;
                    bool retrying = false;
                    foreach (var r in retry) if (r.Item1 == pb) { retrying = true; break; }
                    if (retrying) continue;
                    long id;
                    string st;
                    // same PB that already reported Ready: leave it parked
                    if (gstate.TryGetValue(n, out st) && st == "Ready" && pbId.TryGetValue(n, out id) && id == pb.EntityId) continue;
                    if (!pb.Enabled)
                    {
                        pb.Enabled = true;
                        if (!pb.TryRun("setup")) retry.Add(new MyTuple<IMyProgrammableBlock, string, double>(pb, "setup", t + fireRetry));
                        kicked.Add(pb.EntityId);
                        msg = "woke " + g.Name;
                    }
                    else if (!kicked.Contains(pb.EntityId) && (!gstate.TryGetValue(n, out st) || st == "Unknown" || st == "Off" || st == "Launched" || st == "Fired"))
                    {
                        // printed already on but never run / never reported
                        kicked.Add(pb.EntityId);
                        if (!pb.TryRun("setup")) retry.Add(new MyTuple<IMyProgrammableBlock, string, double>(pb, "setup", t + fireRetry));
                    }
                }
            }
        }


        // Last reported state. "Unknown" = PB on but never reported (plain WHAM missile).
        // Known slots stay in gstate after the PB leaves (Launched until a reprint reports).
        string State(IMyBlockGroup g)
        {
            int n = GroupNumber(g); string s;
            g.GetBlocksOfType(pbs, MissilePb);
            if (pbs.Count == 0) return gstate.TryGetValue(n, out s) ? SlotNorm(s) : "Empty";
            if (gstate.TryGetValue(n, out s)) return SlotNorm(s);
            foreach (var p in pbs) if (p.IsWorking && !fired.ContainsKey(p.EntityId)) return "Unknown";
            return "Off";
        }


        static string SlotNorm(string st)
        {
            if (st == "Fired") return "Launched";
            if (st == "Reloading") return "Printing";
            return st;
        }


        string SlotState(int n)
        {
            string st, why;
            if (!gstate.TryGetValue(n, out st)) return "Launched";
            st = SlotNorm(st);
            if (st != "Launched" && greason.TryGetValue(n, out why) && why != "") return st + " " + why;
            return st;
        }


        // Same block keys as MissileGuidance. Mother-side blocks (projector, welders, merge/connector/rotor bases) are not counted.
        static string Key(IMyTerminalBlock b)
        {
            if (b is IMyGyro) return "Gyro";
            if (b is IMyThrust) return "Thrust";
            if (b is IMyWarhead) return "Warhead";
            if (b is IMyBatteryBlock) return "Battery";
            if (b is IMyGasTank) return "Tank";
            if (b is IMyReactor) return "Reactor";
            if (b is IMyRemoteControl) return "Remote";
            if (b is IMyFlightMovementBlock) return "FlightAI";
            if (b is IMyOffensiveCombatBlock) return "OffensiveAI";
            if (b is IMyCameraBlock) return "Camera";
            if (b is IMyRadioAntenna) return "Antenna";
            if (b is IMyBeacon) return "Beacon";
            if (b is IMyProgrammableBlock) return b.CustomData.Contains("[" + SEC + "]") ? null : "PB";
            if (b is IMySensorBlock) return "Sensor";
            if (b is IMyTimerBlock) return "Timer";
            if (b is IMyVirtualMass) return "Mass";
            return null;
        }


        // Docked missiles (connector/merge) are the same construct: never treat their antennas as the mother's.
        void CollectMissileAntennaIds()
        {
            missileAnt.Clear();
            allMissileGroups.Clear();
            GridTerminalSystem.GetBlockGroups(allMissileGroups, g => GroupNumber(g) >= 0);
            for (int i = 0; i < allMissileGroups.Count; i++)
            {
                allMissileGroups[i].GetBlocks(gblocks);
                for (int j = 0; j < gblocks.Count; j++)
                    if (gblocks[j] is IMyRadioAntenna) missileAnt.Add(gblocks[j].EntityId);
            }
        }


        // The mother is the only transmitter: before a broadcast, make sure one of its own antennas is on,
        // broadcasting, and reaches past the far side of the ring (+1 km). Without this GO never left the ship.
        void TxReady()
        {
            CollectMissileAntennaIds();
            ants.Clear();
            GridTerminalSystem.GetBlocksOfType(ants, a => a.IsSameConstructAs(Me) && a.IsFunctional && !missileAnt.Contains(a.EntityId));
            if (ants.Count == 0) { txWarn = "no antenna: GO/GPS/abort cannot reach the missiles"; return; }
            double need = (hasRing ? Vector3D.Distance(Me.GetPosition(), ringCenter) : 0) + ringDist + 1000;
            foreach (var a in ants)
            {
                if (!a.Enabled) a.Enabled = true;
                if (!a.EnableBroadcasting) a.EnableBroadcasting = true;
                if (a.Radius < need) a.Radius = (float)need; // the game clamps to the block's maximum
            }
            txWarn = ants[0].Radius + 1 < need ? "antenna range " + ants[0].Radius.ToString("0") + " m < " + need.ToString("0") + " m" : "";
        }


        // After the IGC burst, leave the mother's antenna powered (so it can still receive HIT) but not broadcasting.
        void TxIdle()
        {
            for (int i = 0; i < ants.Count; i++)
                if (ants[i].EnableBroadcasting) ants[i].EnableBroadcasting = false;
        }


        bool MotherGravity()
        {
            ctrls.Clear();
            GridTerminalSystem.GetBlocksOfType(ctrls, c => c.IsSameConstructAs(Me));
            foreach (var c in ctrls) if (c.GetNaturalGravity().LengthSquared() > 0.01) return true;
            return false;
        }
    }
}
