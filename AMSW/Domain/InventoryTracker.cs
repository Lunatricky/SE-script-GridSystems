using System;
using System.Collections.Generic;
using Sandbox.ModAPI.Ingame;
using VRage.Game.ModAPI.Ingame;

namespace IngameScript
{
    partial class Program
    {
        sealed class InventoryTracker
        {
            readonly List<MyInventoryItem> _items = new List<MyInventoryItem>(32);

            public double LastEjectorVol;
            public int EjectorEmptyTicks;
            public int EjectorStallTicks;

            public void ResetEjectorCounters()
            {
                LastEjectorVol = 0;
                EjectorEmptyTicks = 0;
                EjectorStallTicks = 0;
            }

            // Only need to check drills for full-of-ore since drills fill last
            public double GetDrillFillRatio(WorkerBlocks blocks)
            {
                double cur = 0, max = 0;
                for (var i = 0; i < blocks.Drills.Cnt(); i++)
                {
                    var d = blocks.Drills[i];
                    if (d == null || d.Cls() || !d.IsFunctional) continue;
                    var inv = d.GetInventory(0);
                    if (inv == null) continue;
                    cur += (double)inv.CurrentVolume;
                    max += (double)inv.MaxVolume;
                }
                return max > 0.0001 ? (cur / max) : 0.0;
            }

            // Combined drill + cargo fill (used to detect the mothership's sorters finished unloading)
            public double GetCargoFillRatio(WorkerBlocks blocks)
            {
                double cur = 0, max = 0;
                for (var i = 0; i < blocks.Drills.Cnt(); i++) AddVol(blocks.Drills[i], ref cur, ref max);
                for (var i = 0; i < blocks.Cargo.Cnt(); i++) AddVol(blocks.Cargo[i], ref cur, ref max);
                return max > 0.0001 ? (cur / max) : 0.0;
            }

            // Drill + cargo fill ignoring Stone (resume check after unloading)
            public double GetResumeFillRatio(WorkerBlocks blocks)
            {
                double cur = 0, max = 0;
                for (var i = 0; i < blocks.Drills.Cnt(); i++) AddNonStoneVol(blocks.Drills[i], ref cur, ref max);
                for (var i = 0; i < blocks.Cargo.Cnt(); i++) AddNonStoneVol(blocks.Cargo[i], ref cur, ref max);
                return max > 0.0001 ? (cur / max) : 0.0;
            }

            void AddNonStoneVol(IMyTerminalBlock b, ref double cur, ref double max)
            {
                if (b == null || b.Cls() || !b.IsFunctional || b.InventoryCount == 0) return;
                var inv = b.GetInventory(0);
                if (inv == null) return;
                var v = (double)inv.CurrentVolume;
                _items.Clear();
                inv.GetItems(_items);
                for (var i = 0; i < _items.Cnt(); i++)
                {
                    var t = _items[i].Type;
                    if (t.TypeId == "MyObjectBuilder_Ore" && t.SubtypeId == "Stone")
                        v -= (double)_items[i].Amount * t.GetItemInfo().Volume;
                }
                cur += v > 0 ? v : 0;
                max += (double)inv.MaxVolume;
            }

            static void AddVol(IMyTerminalBlock b, ref double cur, ref double max)
            {
                if (b == null || b.Cls() || !b.IsFunctional || b.InventoryCount == 0) return;
                var inv = b.GetInventory(0);
                if (inv == null) return;
                cur += (double)inv.CurrentVolume;
                max += (double)inv.MaxVolume;
            }

            // Per-drill ore/stone amounts from the last GetOreAndStoneAmounts call (first 16 drills).
            public readonly double[] DOre = new double[16], DStone = new double[16];
            public readonly bool[] DOk = new bool[16];
            public int DCnt;

            // Sums non-stone Ore, ship Stone (drills+cargo+dock), and ejector Stone separately
            // so mined stone deltas are captured even when ejectors actively throw out stone.
            public void GetOreAndStoneAmounts(WorkerBlocks blocks, out double nonStoneOre, out double shipStone, out double ejectorStone)
            {
                nonStoneOre = 0;
                shipStone = 0;
                ejectorStone = 0;
                DCnt = 0;
                for (var i = 0; i < blocks.Drills.Cnt(); i++)
                {
                    var d = blocks.Drills[i];
                    double o = 0, s = 0;
                    AddOreAndStone(d, ref o, ref s, true);
                    nonStoneOre += o;
                    shipStone += s;
                    if (DCnt < 16) { DOre[DCnt] = o; DStone[DCnt] = s; DOk[DCnt] = d != null && !d.Cls() && d.IsFunctional; DCnt++; }
                }
                for (var i = 0; i < blocks.Cargo.Cnt(); i++)
                    AddOreAndStone(blocks.Cargo[i], ref nonStoneOre, ref shipStone, true);
                if (blocks.DockConnector != null)
                    AddOreAndStone(blocks.DockConnector, ref nonStoneOre, ref shipStone, true);
                for (var i = 0; i < blocks.EjectConnectors.Cnt(); i++)
                    AddOreAndStone(blocks.EjectConnectors[i], ref nonStoneOre, ref ejectorStone, false);
            }

            void AddOreAndStone(IMyTerminalBlock b, ref double nonStoneOre, ref double stone, bool countNonStone)
            {
                if (b == null || b.Cls() || b.InventoryCount == 0) return;
                var inv = b.GetInventory(0);
                if (inv == null) return;
                _items.Clear();
                inv.GetItems(_items);
                for (var i = 0; i < _items.Cnt(); i++)
                {
                    var t = _items[i].Type;
                    if (t.TypeId != "MyObjectBuilder_Ore") continue;
                    if (t.SubtypeId == "Stone")
                        stone += (double)_items[i].Amount;
                    else if (countNonStone)
                        nonStoneOre += (double)_items[i].Amount;
                }
            }

            public double GetEjectorVolume(WorkerBlocks blocks)
            {
                double vol = 0;
                for (var i = 0; i < blocks.EjectConnectors.Cnt(); i++)
                {
                    var c = blocks.EjectConnectors[i];
                    if (c == null || c.Cls() || c.InventoryCount == 0) continue;
                    var inv = c.GetInventory(0);
                    if (inv != null) vol += (double)inv.CurrentVolume;
                }
                return vol;
            }

            // Updates consecutive empty-tick counter and PAM-style stall guard
            public void TickEjectorState(WorkerBlocks blocks)
            {
                var vol = GetEjectorVolume(blocks);
                if (vol <= 0.0001)
                {
                    EjectorEmptyTicks++;
                    EjectorStallTicks = 0;
                }
                else
                {
                    EjectorEmptyTicks = 0;
                    if (Abs(vol - LastEjectorVol) < 0.0001)
                        EjectorStallTicks++;
                    else
                        EjectorStallTicks = 0;
                }
                LastEjectorVol = vol;
            }

            public int GetBatteryPct(WorkerBlocks blocks)
            {
                if (blocks.Batteries.Cnt() == 0) return 100;
                double cur = 0, max = 0;
                for (var i = 0; i < blocks.Batteries.Cnt(); i++)
                {
                    var b = blocks.Batteries[i];
                    if (b == null || b.Cls() || !b.IsFunctional) continue;
                    cur += b.CurrentStoredPower;
                    max += b.MaxStoredPower;
                }
                return max > 0.0001 ? (int)Math.Round((cur / max) * 100.0) : 0;
            }

            public int GetH2Pct(WorkerBlocks blocks)
            {
                if (blocks.H2Tanks.Cnt() == 0) return -1;
                double sum = 0;
                var cnt = 0;
                for (var i = 0; i < blocks.H2Tanks.Cnt(); i++)
                {
                    var t = blocks.H2Tanks[i];
                    if (t == null || t.Cls() || !t.IsFunctional) continue;
                    sum += t.FilledRatio;
                    cnt++;
                }
                return cnt > 0 ? (int)Math.Round((sum / cnt) * 100.0) : 0;
            }

            // Ores mined this job. The first call after a reset only records what is already aboard.
            int _foundMask;
            bool _oreReady;
            readonly double[] _oreKg = new double[OreCount];
            readonly double[] _oreNow = new double[OreCount];

            public void ResetFoundOre()
            {
                _foundMask = 0;
                _oreReady = false;
                for (var i = 0; i < OreCount; i++)
                    _oreKg[i] = 0;
            }

            public int NoteFoundOre(WorkerBlocks blocks)
            {
                for (var i = 0; i < OreCount; i++)
                    _oreNow[i] = 0;
                for (var i = 0; i < blocks.Drills.Cnt(); i++)
                    AddFound(blocks.Drills[i]);
                for (var i = 0; i < blocks.Cargo.Cnt(); i++)
                    AddFound(blocks.Cargo[i]);
                if (blocks.DockConnector != null)
                    AddFound(blocks.DockConnector);
                for (var i = 0; i < blocks.EjectConnectors.Cnt(); i++)
                    AddFound(blocks.EjectConnectors[i]);

                if (!_oreReady)
                {
                    for (var i = 0; i < OreCount; i++)
                        _oreKg[i] = _oreNow[i];
                    _oreReady = true;
                    return _foundMask;
                }

                for (var i = 0; i < OreCount; i++)
                {
                    if (_oreNow[i] > _oreKg[i] + 0.5)
                        _foundMask |= (1 << i);
                    _oreKg[i] = _oreNow[i];
                }
                return _foundMask;
            }

            void AddFound(IMyTerminalBlock b)
            {
                if (b == null || b.Cls() || b.InventoryCount == 0) return;
                var inv = b.GetInventory(0);
                if (inv == null) return;
                _items.Clear();
                inv.GetItems(_items);
                for (var i = 0; i < _items.Cnt(); i++)
                {
                    var t = _items[i].Type;
                    if (t.TypeId != "MyObjectBuilder_Ore") continue;
                    var idx = OreIndex(t.SubtypeId.ToString());
                    if (idx < 0) continue;
                    _oreNow[idx] += (double)_items[i].Amount;
                }
            }
        }
    }
}
