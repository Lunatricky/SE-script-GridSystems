using Sandbox.Game.EntityComponents;
using Sandbox.ModAPI.Ingame;
using Sandbox.ModAPI.Interfaces;
using SpaceEngineers.Game.ModAPI.Ingame;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Text;
using VRage;
using VRage.Collections;
using VRage.Game;
using VRage.Game.Components;
using VRage.Game.GUI.TextPanel;
using VRage.Game.ModAPI.Ingame;
using VRage.Game.ModAPI.Ingame.Utilities;
using VRage.Game.ObjectBuilders.Definitions;
using VRageMath;

namespace IngameScript
{
    partial class Program : MyGridProgram
    {
        // ================= CONFIG =================
        MyIni ini = new MyIni();

        // Reactor
        double MIN_RESERVE = 50;
        int SMALL_TARGET = 10;
        int LARGE_TARGET = 200;
        double CRIT_BAT = 10;

        // O2
        string AIRLOCK_TAG = "[AIRLOCK]";
        string BUFFER_TAG = "[O2-BUFFER]";
        string MAIN_TAG = "[O2-MAIN]";
        double H2_CRIT = 20;
        int PRE_DELAY = 200;

        // LCD
        string LCD_NAME = "Main LCD";

        // ================= STATE =================
        List<IMyReactor> reactors = new List<IMyReactor>();
        List<IMyBatteryBlock> batteries = new List<IMyBatteryBlock>();

        List<IMyAirVent> airlocks = new List<IMyAirVent>();
        List<IMyGasTank> bufferTanks = new List<IMyGasTank>();
        List<IMyGasTank> mainTanks = new List<IMyGasTank>();
        List<IMyGasTank> h2Tanks = new List<IMyGasTank>();
        List<IMyGasGenerator> generators = new List<IMyGasGenerator>();

        IMyTextPanel lcd;

        int tick = 0;

        // Fuel stats
        double lastUranium = 0;
        double smoothedRate = 0;
        const double ALPHA = 0.1;

        // Airlock state
        bool systemLocked = false;
        int preTimer = 0;

        // ================= INIT =================
        public Program()
        {
            Runtime.UpdateFrequency = UpdateFrequency.Update10 | UpdateFrequency.Update100;
            LoadConfig();
            Refresh();
        }

        // ================= MAIN =================
        public void Main(string arg, UpdateType src)
        {
            Echo(GsStamp);
            if ((src & UpdateType.Update100) != 0)
            {
                tick += 100;

                if (tick % 10000 == 0)
                {
                    LoadConfig();
                    Refresh();
                }

                if (tick % 1000 == 0)
                {
                    double ur = GetUraniumTotal();
                    UpdateFuelStats(ur);
                    ManageFuel(ur);
                }

                UpdateLCD();
            }

            if ((src & UpdateType.Update10) != 0)
            {
                HandleAirlocks();
            }
        }

        // ================= CONFIG =================
        void LoadConfig()
        {
            ini.TryParse(Me.CustomData);

            MIN_RESERVE = ini.Get("ReactorFuel", "MinReserveKg").ToDouble(MIN_RESERVE);
            SMALL_TARGET = ini.Get("ReactorFuel", "SmallReactorTarget").ToInt32(SMALL_TARGET);
            LARGE_TARGET = ini.Get("ReactorFuel", "LargeReactorTarget").ToInt32(LARGE_TARGET);
            CRIT_BAT = ini.Get("ReactorFuel", "CriticalBatteryPercent").ToDouble(CRIT_BAT);

            AIRLOCK_TAG = ini.Get("O2Manager", "AirlockTag").ToString(AIRLOCK_TAG);
            BUFFER_TAG = ini.Get("O2Manager", "BufferTankTag").ToString(BUFFER_TAG);
            MAIN_TAG = ini.Get("O2Manager", "MainTankTag").ToString(MAIN_TAG);
            H2_CRIT = ini.Get("O2Manager", "H2CriticalPercent").ToDouble(H2_CRIT);
            PRE_DELAY = ini.Get("O2Manager", "PreCycleDelayTicks").ToInt32(PRE_DELAY);

            LCD_NAME = ini.Get("Display", "LCDName").ToString(LCD_NAME);

            Me.CustomData = ini.ToString();
        }

        // ================= REFRESH =================
        void Refresh()
        {
            reactors.Clear();
            batteries.Clear();
            airlocks.Clear();
            bufferTanks.Clear();
            mainTanks.Clear();
            h2Tanks.Clear();
            generators.Clear();

            GridTerminalSystem.GetBlocksOfType(reactors);
            GridTerminalSystem.GetBlocksOfType(batteries);

            GridTerminalSystem.GetBlocksOfType(airlocks, v => v.CustomName.Contains(AIRLOCK_TAG));
            GridTerminalSystem.GetBlocksOfType(bufferTanks, t => t.CustomName.Contains(BUFFER_TAG) && t.DefinitionDisplayNameText.Contains("Oxygen"));
            GridTerminalSystem.GetBlocksOfType(mainTanks, t => t.CustomName.Contains(MAIN_TAG) && t.DefinitionDisplayNameText.Contains("Oxygen"));
            GridTerminalSystem.GetBlocksOfType(h2Tanks, t => t.DefinitionDisplayNameText.Contains("Hydrogen"));
            GridTerminalSystem.GetBlocksOfType(generators);

            lcd = GridTerminalSystem.GetBlockWithName(LCD_NAME) as IMyTextPanel;

            reactors.Sort((a, b) =>
                b.BlockDefinition.SubtypeName.Contains("Large")
                .CompareTo(a.BlockDefinition.SubtypeName.Contains("Large")));
        }

        // ================= REACTOR =================
        void ManageFuel(double total)
        {
            bool critical = GetBatteryPct() <= CRIT_BAT;
            double usable = critical ? total : total - MIN_RESERVE;
            if (usable <= 0) return;

            foreach (var r in reactors)
            {
                if (!r.IsWorking) continue;

                var inv = r.GetInventory();
                double cur = GetUranium(inv);

                int target = r.BlockDefinition.SubtypeName.Contains("Large") ? LARGE_TARGET : SMALL_TARGET;

                double need = target - cur;
                if (need <= 0) continue;

                double move = PullUranium(inv, Math.Min(need, usable));
                usable -= move;
                if (usable <= 0) break;
            }
        }

        // ================= FUEL STATS =================
        void UpdateFuelStats(double current)
        {
            if (lastUranium == 0) { lastUranium = current; return; }

            double delta = lastUranium - current;
            if (delta < 0) { lastUranium = current; return; }

            double rate = delta / (1000 / 60.0);
            smoothedRate = rate * ALPHA + smoothedRate * (1 - ALPHA);

            lastUranium = current;
        }

        // ================= AIRLOCK =================
        void HandleAirlocks()
        {
            bool active = false;

            foreach (var v in airlocks)
                if (v.Depressurize) active = true;

            if (active && !systemLocked)
            {
                systemLocked = true;
                preTimer = PRE_DELAY;

                SetMain(false);
                if (!IsH2Critical()) SetGen(false);
            }

            if (systemLocked && preTimer > 0)
            {
                preTimer -= 10;
                if (preTimer <= 0) SetBuffer(true);
                return;
            }

            if (systemLocked && !active)
            {
                systemLocked = false;

                SetBuffer(false);
                SetMain(true);
                if (!IsH2Critical()) SetGen(true);
            }

            if (!systemLocked)
            {
                SetMain(true);
                SetBuffer(false);
                if (!IsH2Critical()) SetGen(true);
            }
        }

        // ================= HELPERS =================
        bool IsH2Critical()
        {
            double fill = 0;
            foreach (var t in h2Tanks) fill += t.FilledRatio;
            fill /= Math.Max(1, h2Tanks.Count);
            return fill * 100 < H2_CRIT;
        }

        void SetGen(bool on) { foreach (var g in generators) g.Enabled = on; }
        void SetMain(bool on) { foreach (var t in mainTanks) t.Enabled = on; }
        void SetBuffer(bool on) { foreach (var t in bufferTanks) t.Enabled = on; }

        double GetBatteryPct()
        {
            double c = 0, m = 0;
            foreach (var b in batteries) { c += b.CurrentStoredPower; m += b.MaxStoredPower; }
            return m > 0 ? (c / m) * 100 : 100;
        }

        // ================= LCD =================
        void UpdateLCD()
        {
            if (lcd == null) return;

            double ur = GetUraniumTotal();
            double usable = Math.Max(0, ur - MIN_RESERVE);

            string t = "=== POWER ===\n";
            t += "Ur: " + ur.ToString("0.0") + "\n";
            t += "Use: " + smoothedRate.ToString("0.000") + " kg/s\n";
            t += "Time: " + TimeLeft(usable) + "\n\n";

            t += "=== AIRLOCKS ===\n";
            foreach (var v in airlocks)
            {
                t += v.CustomName + " ";
                t += (v.GetOxygenLevel() * 100).ToString("0") + "% ";
                t += v.Depressurize ? "DEP\n" : "OK\n";
            }

            t += "\nO2 Tanks: " + GetO2Pct().ToString("0") + "%";

            lcd.ContentType = ContentType.TEXT_AND_IMAGE;
            lcd.WriteText(t);
        }

        // ================= UTILS =================
        string TimeLeft(double usable)
        {
            if (smoothedRate < 0.00001) return "Idle";
            double s = usable / smoothedRate;
            int m = (int)(s / 60);
            int sec = (int)(s % 60);
            return m + "m " + sec + "s";
        }

        double GetO2Pct()
        {
            double f = 0, c = 0;
            foreach (var t in mainTanks) { f += t.FilledRatio; c++; }
            foreach (var t in bufferTanks) { f += t.FilledRatio; c++; }
            return c > 0 ? (f / c) * 100 : 0;
        }

        double GetUraniumTotal()
        {
            double total = 0;
            var blocks = new List<IMyTerminalBlock>();
            GridTerminalSystem.GetBlocksOfType(blocks, b => b.HasInventory);

            foreach (var b in blocks)
            {
                var items = new List<MyInventoryItem>();
                b.GetInventory().GetItems(items);
                foreach (var i in items)
                    if (i.Type.SubtypeId == "Uranium")
                        total += (double)i.Amount;
            }
            return total;
        }

        double GetUranium(IMyInventory inv)
        {
            double t = 0;
            var items = new List<MyInventoryItem>();
            inv.GetItems(items);
            foreach (var i in items)
                if (i.Type.SubtypeId == "Uranium")
                    t += (double)i.Amount;
            return t;
        }

        double PullUranium(IMyInventory target, double need)
        {
            double moved = 0;
            var srcs = new List<IMyTerminalBlock>();
            GridTerminalSystem.GetBlocksOfType(srcs, b => b.HasInventory);

            foreach (var s in srcs)
            {
                var inv = s.GetInventory();
                var items = new List<MyInventoryItem>();
                inv.GetItems(items);

                for (int i = 0; i < items.Count; i++)
                {
                    var it = items[i];
                    if (it.Type.SubtypeId != "Uranium") continue;

                    double avail = (double)it.Amount;
                    double take = Math.Min(avail, need - moved);

                    inv.TransferItemTo(target, i, null, true, (MyFixedPoint)take);
                    moved += take;

                    if (moved >= need) return moved;
                }
            }
            return moved;
        }
    }
}
