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
        // ---- auto setup ----
        string setupSt = "Setup", reported = "", recipeMsg = "", reportReason = "", gravWarn = "";
        bool parked;
        int beat, groupN = -1;
        long motherPb;
        double wakeT = -99;


        void Setup()
        {
            grp = FindGroup();
            if (grp == null) { setupSt = "NotSetup"; recipeMsg = "no group"; ReportDocked(-1, "NotSetup", "no group"); return; }
            int n = GroupNumber(grp.Name); groupN = n;
            LabelGroup(grp, n);
            // Turned on while parked: the mother is about to fire. Stay on for WakeHold s so the fire (TryRun or IGC) can't miss us.
            if (parked) { parked = false; wakeT = t; Runtime.UpdateFrequency = UpdateFrequency.Update10; msg = "woken"; }
            string err = Scan();
            var mom = Mother();
            ClearAntennaHud();
            if (mom != null)
                foreach (var b in all)
                {
                    // docked: charge and fill from the mother (Launch() switches back to Discharge / no stockpile)
                    var bat = b as IMyBatteryBlock; if (bat != null) bat.ChargeMode = ChargeMode.Recharge;
                    var gt = b as IMyGasTank; if (gt != null && Hydrogen(gt)) gt.Stockpile = true;
                }
            string s, reason = "";
            if (err != null) { s = "NotSetup"; reason = ShortWhy(err); recipeMsg = err; }
            else { s = Recipe(n, mom); if (s == "Printing") reason = recipeMsg; else if (s == null) { int pct; if (FuelPct(out pct)) { s = "Fueling"; reason = pct.ToString(); } else s = "Ready"; } }
            UpdateGravWarn();
            // Warning only: a Ready missile with low thrust-to-weight can still be fired.
            if (gravWarn != "" && s == "Ready") reason = "low thrust for gravity";
            setupSt = s; reportReason = reason;
            string line = s + (reason != "" ? " " + reason : "");
            if (mom != null && (line != reported || ++beat >= 10) && mom.TryRun("state " + n + " " + line + " id:" + Me.EntityId)) { reported = line; beat = 0; }
            if (s == "Ready" && reported.StartsWith("Ready") && t - wakeT > wakeHold)
            {
                parked = true; Runtime.UpdateFrequency = UpdateFrequency.Update100; msg = "parked"; Save();
                Me.Enabled = false;
            }
            else if (Runtime.UpdateFrequency == UpdateFrequency.Update10 && t - wakeT > wakeHold) Runtime.UpdateFrequency = UpdateFrequency.Update100;
        }


        void ReportDocked(int n, string s, string reason) { reportReason = reason; var mom = Mother(); if (mom != null) mom.TryRun("state " + n + " " + s + " " + reason + " id:" + Me.EntityId); }


        static string ShortWhy(string err)
        {
            if (err.IndexOf("controller", StringComparison.OrdinalIgnoreCase) >= 0) return "no RC";
            if (err.IndexOf("gyro", StringComparison.OrdinalIgnoreCase) >= 0) return "no gyro";
            if (err.IndexOf("forward thruster", StringComparison.OrdinalIgnoreCase) >= 0) return "no thruster";
            return err.Length > 24 ? err.Substring(0, 24) : err;
        }


        // Compare functional block counts with the learned recipe. "Printing" if anything is short, else null.
        string Recipe(int n, IMyProgrammableBlock mom)
        {
            var r = new MyIni(); string sec = grpTag + " " + n;
            var pl = new List<IMyProjector>();
            grp.GetBlocksOfType(pl);
            bool found = pl.Count > 0 && r.TryParse(pl[0].CustomData) && r.ContainsSection(sec);
            if (!found) { r.Clear(); found = mom != null && r.TryParse(mom.CustomData) && r.ContainsSection(sec); }
            if (!found) { recipeMsg = "no recipe: run 'learn' on the mother"; return null; }
            long id = r.Get(sec, "MotherPb").ToInt64(); if (id != 0 && GridTerminalSystem.GetBlockWithId(id) != null) motherPb = id;
            var cnt = new Dictionary<string, int>();
            foreach (var b in all) { if (!b.IsFunctional) continue; string k = Key(b); if (k != null) cnt[k] = (cnt.ContainsKey(k) ? cnt[k] : 0) + 1; }
            string miss = "";
            foreach (var k in Keys) { int e = r.Get(sec, k).ToInt32(0), h = cnt.ContainsKey(k) ? cnt[k] : 0; if (h < e) miss += " " + k + " " + h + "/" + e; }
            // one projector per group: its remaining blocks also mean the missile is still printing
            if (miss == "" && pl.Count > 0 && !r.Get(sec, "SharedProjector").ToBoolean() && pl[0].IsProjecting && pl[0].RemainingBlocks > 0) miss = " projector " + pl[0].RemainingBlocks + " left";
            recipeMsg = miss == "" ? "recipe OK" : "missing:" + miss;
            return miss == "" ? null : "Printing";
        }


        bool Fuel() { int p; return FuelPct(out p); }

        // True while batteries or H2 tanks are below ReadyCharge %. pct is the lower of battery % and H2 %.
        bool FuelPct(out int pct)
        {
            pct = FlightFuelPct();
            bool low = pct < readyPct;
            if (low) recipeMsg = "fueling " + pct + " %";
            return low;
        }


        // Lower of battery stored % and hydrogen FilledRatio %. 100 if the missile has neither (e.g. reactor only).
        int FlightFuelPct()
        {
            double cur = 0, max = 0; int pct = 100; bool any = false;
            foreach (var b in all)
            {
                var bat = b as IMyBatteryBlock;
                if (bat != null && bat.IsFunctional) { cur += bat.CurrentStoredPower; max += bat.MaxStoredPower; }
                var gt = b as IMyGasTank;
                if (gt != null && gt.IsFunctional && Hydrogen(gt)) { any = true; int fp = (int)(gt.FilledRatio * 100); if (fp < pct) pct = fp; }
            }
            if (max > 0) { any = true; int bp = (int)(cur / max * 100); if (bp < pct) pct = bp; }
            return any ? pct : 100;
        }


        bool FuelEmpty(int pct) { return pct <= 0; }

        static bool Hydrogen(IMyGasTank g) { return g.BlockDefinition.SubtypeId.Contains("Hydrogen"); }
    }
}
