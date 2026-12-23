using System;
using System.Collections.Generic;
using Sandbox.ModAPI.Ingame;
using VRage.Game.ModAPI.Ingame;

namespace IngameScript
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
            for (int i = 0; i < blocks.Drills.Count; i++)
            {
                IMyShipDrill d = blocks.Drills[i];
                if (d == null || d.Closed || !d.IsFunctional) continue;
                IMyInventory inv = d.GetInventory(0);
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
            for (int i = 0; i < blocks.Drills.Count; i++) AddVol(blocks.Drills[i], ref cur, ref max);
            for (int i = 0; i < blocks.Cargo.Count; i++) AddVol(blocks.Cargo[i], ref cur, ref max);
            return max > 0.0001 ? (cur / max) : 0.0;
        }

        // Drill + cargo fill ignoring Stone (resume check after unloading)
        public double GetResumeFillRatio(WorkerBlocks blocks)
        {
            double cur = 0, max = 0;
            for (int i = 0; i < blocks.Drills.Count; i++) AddNonStoneVol(blocks.Drills[i], ref cur, ref max);
            for (int i = 0; i < blocks.Cargo.Count; i++) AddNonStoneVol(blocks.Cargo[i], ref cur, ref max);
            return max > 0.0001 ? (cur / max) : 0.0;
        }

        void AddNonStoneVol(IMyTerminalBlock b, ref double cur, ref double max)
        {
            if (b == null || b.Closed || !b.IsFunctional || b.InventoryCount == 0) return;
            IMyInventory inv = b.GetInventory(0);
            if (inv == null) return;
            double v = (double)inv.CurrentVolume;
            _items.Clear();
            inv.GetItems(_items);
            for (int i = 0; i < _items.Count; i++)
            {
                MyItemType t = _items[i].Type;
                if (t.TypeId == "MyObjectBuilder_Ore" && t.SubtypeId == "Stone")
                    v -= (double)_items[i].Amount * t.GetItemInfo().Volume;
            }
            cur += v > 0 ? v : 0;
            max += (double)inv.MaxVolume;
        }

        static void AddVol(IMyTerminalBlock b, ref double cur, ref double max)
        {
            if (b == null || b.Closed || !b.IsFunctional || b.InventoryCount == 0) return;
            IMyInventory inv = b.GetInventory(0);
            if (inv == null) return;
            cur += (double)inv.CurrentVolume;
            max += (double)inv.MaxVolume;
        }

        // Sums non-stone Ore, ship Stone (drills+cargo+dock), and ejector Stone separately
        // so mined stone deltas are captured even when ejectors actively throw out stone.
        public void GetOreAndStoneAmounts(WorkerBlocks blocks, out double nonStoneOre, out double shipStone, out double ejectorStone)
        {
            nonStoneOre = 0;
            shipStone = 0;
            ejectorStone = 0;
            for (int i = 0; i < blocks.Drills.Count; i++)
                AddOreAndStone(blocks.Drills[i], ref nonStoneOre, ref shipStone, true);
            for (int i = 0; i < blocks.Cargo.Count; i++)
                AddOreAndStone(blocks.Cargo[i], ref nonStoneOre, ref shipStone, true);
            if (blocks.DockConnector != null)
                AddOreAndStone(blocks.DockConnector, ref nonStoneOre, ref shipStone, true);
            for (int i = 0; i < blocks.EjectConnectors.Count; i++)
                AddOreAndStone(blocks.EjectConnectors[i], ref nonStoneOre, ref ejectorStone, false);
        }

        void AddOreAndStone(IMyTerminalBlock b, ref double nonStoneOre, ref double stone, bool countNonStone)
        {
            if (b == null || b.Closed || b.InventoryCount == 0) return;
            IMyInventory inv = b.GetInventory(0);
            if (inv == null) return;
            _items.Clear();
            inv.GetItems(_items);
            for (int i = 0; i < _items.Count; i++)
            {
                MyItemType t = _items[i].Type;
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
            for (int i = 0; i < blocks.EjectConnectors.Count; i++)
            {
                IMyShipConnector c = blocks.EjectConnectors[i];
                if (c == null || c.Closed || c.InventoryCount == 0) continue;
                IMyInventory inv = c.GetInventory(0);
                if (inv != null) vol += (double)inv.CurrentVolume;
            }
            return vol;
        }

        // Updates consecutive empty-tick counter and PAM-style stall guard
        public void TickEjectorState(WorkerBlocks blocks)
        {
            double vol = GetEjectorVolume(blocks);
            if (vol <= 0.0001)
            {
                EjectorEmptyTicks++;
                EjectorStallTicks = 0;
            }
            else
            {
                EjectorEmptyTicks = 0;
                if (Math.Abs(vol - LastEjectorVol) < 0.0001)
                    EjectorStallTicks++;
                else
                    EjectorStallTicks = 0;
            }
            LastEjectorVol = vol;
        }

        public int GetBatteryPct(WorkerBlocks blocks)
        {
            if (blocks.Batteries.Count == 0) return 100;
            double cur = 0, max = 0;
            for (int i = 0; i < blocks.Batteries.Count; i++)
            {
                IMyBatteryBlock b = blocks.Batteries[i];
                if (b == null || b.Closed || !b.IsFunctional) continue;
                cur += b.CurrentStoredPower;
                max += b.MaxStoredPower;
            }
            return max > 0.0001 ? (int)Math.Round((cur / max) * 100.0) : 0;
        }

        public int GetH2Pct(WorkerBlocks blocks)
        {
            if (blocks.H2Tanks.Count == 0) return -1;
            double sum = 0;
            int cnt = 0;
            for (int i = 0; i < blocks.H2Tanks.Count; i++)
            {
                IMyGasTank t = blocks.H2Tanks[i];
                if (t == null || t.Closed || !t.IsFunctional) continue;
                sum += t.FilledRatio;
                cnt++;
            }
            return cnt > 0 ? (int)Math.Round((sum / cnt) * 100.0) : 0;
        }

        // Ores mined this job. The first call after a reset only records what is already aboard.
        int _foundMask;
        bool _oreReady;
        readonly double[] _oreKg = new double[AmsProtocol.OreCount];
        readonly double[] _oreNow = new double[AmsProtocol.OreCount];

        public void ResetFoundOre()
        {
            _foundMask = 0;
            _oreReady = false;
            for (int i = 0; i < AmsProtocol.OreCount; i++)
                _oreKg[i] = 0;
        }

        public int NoteFoundOre(WorkerBlocks blocks)
        {
            for (int i = 0; i < AmsProtocol.OreCount; i++)
                _oreNow[i] = 0;
            for (int i = 0; i < blocks.Drills.Count; i++)
                AddFound(blocks.Drills[i]);
            for (int i = 0; i < blocks.Cargo.Count; i++)
                AddFound(blocks.Cargo[i]);
            if (blocks.DockConnector != null)
                AddFound(blocks.DockConnector);
            for (int i = 0; i < blocks.EjectConnectors.Count; i++)
                AddFound(blocks.EjectConnectors[i]);

            if (!_oreReady)
            {
                for (int i = 0; i < AmsProtocol.OreCount; i++)
                    _oreKg[i] = _oreNow[i];
                _oreReady = true;
                return _foundMask;
            }

            for (int i = 0; i < AmsProtocol.OreCount; i++)
            {
                if (_oreNow[i] > _oreKg[i] + 0.5)
                    _foundMask |= (1 << i);
                _oreKg[i] = _oreNow[i];
            }
            return _foundMask;
        }

        void AddFound(IMyTerminalBlock b)
        {
            if (b == null || b.Closed || b.InventoryCount == 0) return;
            IMyInventory inv = b.GetInventory(0);
            if (inv == null) return;
            _items.Clear();
            inv.GetItems(_items);
            for (int i = 0; i < _items.Count; i++)
            {
                MyItemType t = _items[i].Type;
                if (t.TypeId != "MyObjectBuilder_Ore") continue;
                int idx = AmsProtocol.OreIndex(t.SubtypeId.ToString());
                if (idx < 0) continue;
                _oreNow[idx] += (double)_items[i].Amount;
            }
        }
    }
}
