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
        // learn [N]: write each group's functional block counts to [Missile N] in its projector's Custom Data (mother PB as fallback).
        string Learn(int only)
        {
            var all = new List<IMyBlockGroup>();
            GridTerminalSystem.GetBlockGroups(all, x => GroupNumber(x) >= 0);
            var use = new Dictionary<long, int>();
            var pl = new List<IMyProjector>();
            foreach (var x in all) { x.GetBlocksOfType(pl); foreach (var p in pl) use[p.EntityId] = (use.ContainsKey(p.EntityId) ? use[p.EntityId] : 0) + 1; }
            var cnt = new Dictionary<string, int>();
            var pi = new MyIni();
            string done = "";
            foreach (var g in all)
            {
                int n = GroupNumber(g);
                if (only >= 0 && n != only) continue;
                g.GetBlocks(tmp); cnt.Clear();
                foreach (var b in tmp)
                {
                    if (b == Me || !b.IsFunctional) continue;
                    string k = Key(b);
                    if (k != null) cnt[k] = (cnt.ContainsKey(k) ? cnt[k] : 0) + 1;
                }
                g.GetBlocksOfType(pl);
                IMyTerminalBlock host = Me;
                MyIni target = ini;
                if (pl.Count > 0) { pi.Clear(); if (pi.TryParse(pl[0].CustomData)) { host = pl[0]; target = pi; } }
                string sec = g.Name;
                target.DeleteSection(sec);
                string sum = "";
                foreach (var k in Keys) if (cnt.ContainsKey(k)) { target.Set(sec, k, cnt[k]); sum += " " + cnt[k] + k; }
                target.Set(sec, "MotherPb", Me.EntityId);
                target.Set(sec, "SharedProjector", pl.Count > 0 && use[pl[0].EntityId] > 1);
                host.CustomData = target.ToString();
                done += "\n" + g.Name + " -> " + (host == Me ? "mother PB" : host.CustomName) + ":" + sum;
            }
            return done == "" ? "learn: no '" + grpTag + " #' group" + (only >= 0 ? " " + only : "") : "learned:" + done;
        }
    }
}
