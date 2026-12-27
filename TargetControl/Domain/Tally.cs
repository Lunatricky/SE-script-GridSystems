using System.Collections.Generic;
using System;
using Sandbox.ModAPI.Ingame;
using VRage.Game.ModAPI.Ingame.Utilities;
using VRage.Game.ModAPI.Ingame;

namespace IngameScript
{
    partial class Program
    {
        int hits, launches;
        readonly Dictionary<int, long> slotPb = new Dictionary<int, long>();   // Missile N slot -> missile PB id (0 = group empty)
        readonly MyIni missileIni = new MyIni();

        // HIT|kind|missilePbId. A missile repeats the broadcast for several ticks (Keen sends IGC over several ticks),
        // so one missile counts once, keyed by its PB id.
        void ReadHits()
        {
            while (hitLsn.HasPendingMessage)
            {
                var m = hitLsn.AcceptMessage();
                string d = m.Data as string;
                if (d == null || !(d == "HIT" || d.StartsWith("HIT|"))) continue;
                string[] p = d.Split('|');
                long id;
                if (p.Length >= 3 && long.TryParse(p[2], out id))
                {
                    if (hitIds.Contains(id)) continue;
                    hitIds.Add(id);
                    if (hitIds.Count > MaxHitIds) hitIds.RemoveAt(0);
                }
                hits++;
                SaveStore();
            }
        }

        int GroupNumber(IMyBlockGroup g)
        {
            int n;
            return g.Name.StartsWith(grpTag + " ") && int.TryParse(g.Name.Substring(grpTag.Length + 1), out n) ? n : -1;
        }
        bool MissilePb(IMyProgrammableBlock b) { return b != Me && b.IsFunctional && !b.CustomData.Contains("[" + MotherSec + "]") && !b.CustomData.Contains("[" + SEC + "]"); }

        // Every 10 ticks: a Missile N group that had a missile PB and no longer has one = one launch.
        // Also turn hit reports on for every missile PB in those groups (protocol key [Missile] ReportHit=true).
        void CountLaunches()
        {
            GridTerminalSystem.GetBlockGroups(groups, g => GroupNumber(g) >= 0);
            var seen = new HashSet<int>();
            bool changed = false;
            foreach (var g in groups)
            {
                int n = GroupNumber(g);
                if (!seen.Add(n)) continue;
                g.GetBlocksOfType(pbs, MissilePb);
                long id = pbs.Count > 0 ? pbs[0].EntityId : 0, prev;
                if (slotPb.TryGetValue(n, out prev) && prev != 0 && prev != id) { launches++; changed = true; }
                slotPb[n] = id;
                foreach (var pb in pbs) EnableReportHit(pb);
            }
            var gone = new List<int>();
            foreach (var kv in slotPb) if (!seen.Contains(kv.Key)) gone.Add(kv.Key);
            foreach (var k in gone) { if (slotPb[k] != 0) { launches++; changed = true; } slotPb.Remove(k); }
            if (changed) SaveStore();
        }

        void EnableReportHit(IMyProgrammableBlock pb)
        {
            missileIni.Clear();
            if (!missileIni.TryParse(pb.CustomData ?? "")) return;
            if (missileIni.Get(MissileSec, "ReportHit").ToBoolean(false)) return;
            missileIni.Set(MissileSec, "ReportHit", true);
            pb.CustomData = missileIni.ToString();
        }
    }
}
