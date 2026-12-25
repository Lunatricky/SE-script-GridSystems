using System.Collections.Generic;
using Sandbox.ModAPI.Ingame;
using VRage.Game.ModAPI.Ingame;

namespace IngameScript
{
    // Moves all ore (Ice and Stone included) out of registered workers docked on job
    // connectors into mother cargo containers. Runs about every 30 ticks, bounded per pulse.
    partial class Program
    {
        const int UnloadIntervalTicks = 30;
        const int UnloadMaxTransfers = 10;

        readonly List<IMyTerminalBlock> _unloadScan = new List<IMyTerminalBlock>(128);
        readonly List<IMyTerminalBlock> _unloadSrc = new List<IMyTerminalBlock>(16);
        readonly List<MyInventoryItem> _unloadItems = new List<MyInventoryItem>(32);
        int _lastUnloadTick = -1000;
        bool _motherCargoFull;

        void TickAutoUnload()
        {
            if (!_cfg.AutoUnload)
            {
                SetMotherCargoFull(false);
                return;
            }
            if (_tick - _lastUnloadTick < UnloadIntervalTicks) return;
            _lastUnloadTick = _tick;

            bool anyDocked = false;
            for (int i = 0; i < _blocks.Connectors.Count && !anyDocked; i++)
            {
                IMyShipConnector c = _blocks.Connectors[i];
                if (IsDockedRegisteredWorker(c)) anyDocked = true;
            }
            if (!anyDocked)
            {
                SetMotherCargoFull(false);
                return;
            }

            _unloadScan.Clear();
            GridTerminalSystem.GetBlocksOfType<IMyTerminalBlock>(_unloadScan);

            int budget = UnloadMaxTransfers;
            bool blocked = false;
            for (int i = 0; i < _blocks.Connectors.Count; i++)
            {
                IMyShipConnector c = _blocks.Connectors[i];
                if (!IsDockedRegisteredWorker(c)) continue;
                if (UnloadWorker(c.OtherConnector, ref budget)) blocked = true;
            }
            // Out of budget with ore left is not "full": the next pulse continues.
            if (budget > 0 || blocked) SetMotherCargoFull(blocked);
        }

        bool IsDockedRegisteredWorker(IMyShipConnector c)
        {
            if (c == null || c.Closed || c.Status != MyShipConnectorStatus.Connected) return false;
            IMyShipConnector other = c.OtherConnector;
            if (other == null || other.CubeGrid == null) return false;
            long gridId = other.CubeGrid.EntityId;
            for (int i = 0; i < _registry.Workers.Count; i++)
            {
                WorkerEntry w = _registry.Workers[i];
                if (w.WorkerGridId != 0 && w.WorkerGridId == gridId) return true;
            }
            return false;
        }

        // Returns true when the worker still holds ore that no mother cargo container could take.
        bool UnloadWorker(IMyShipConnector workerConn, ref int budget)
        {
            _unloadSrc.Clear();
            if (workerConn.HasInventory) _unloadSrc.Add(workerConn);
            IMyCubeGrid grid = workerConn.CubeGrid;
            for (int i = 0; i < _unloadScan.Count; i++)
            {
                IMyTerminalBlock b = _unloadScan[i];
                if (b == null || b.Closed || b.CubeGrid != grid || b == workerConn || !b.HasInventory) continue;
                if (b is IMyCargoContainer || b is IMyShipDrill) _unloadSrc.Add(b);
            }

            bool blocked = false;
            for (int s = 0; s < _unloadSrc.Count; s++)
            {
                IMyInventory src = _unloadSrc[s].GetInventory(0);
                if (src == null) continue;
                int guard = 0;
                while (guard++ < 64)
                {
                    if (budget <= 0) return blocked;
                    _unloadItems.Clear();
                    src.GetItems(_unloadItems);
                    int oreAt = -1;
                    for (int k = 0; k < _unloadItems.Count; k++)
                    {
                        if (_unloadItems[k].Type.TypeId == "MyObjectBuilder_Ore") { oreAt = k; break; }
                    }
                    if (oreAt < 0) break;
                    MyInventoryItem item = _unloadItems[oreAt];
                    bool moved = false;
                    for (int d = 0; d < _blocks.MotherCargo.Count && !moved; d++)
                    {
                        IMyCargoContainer box = _blocks.MotherCargo[d];
                        if (box == null || box.Closed || !box.HasInventory) continue;
                        IMyInventory dst = box.GetInventory(0);
                        if (dst == null || dst.CurrentVolume >= dst.MaxVolume) continue;
                        if (!src.IsConnectedTo(dst)) continue;
                        budget--;
                        moved = src.TransferItemTo(dst, item);
                        if (budget <= 0) break;
                    }
                    // Nothing took this ore: mother cargo full or not conveyor-connected. Stop on this source.
                    if (!moved) { blocked = true; break; }
                }
            }
            return blocked;
        }

        void SetMotherCargoFull(bool full)
        {
            if (_motherCargoFull == full) return;
            _motherCargoFull = full;
            _displayDirty = true;
        }
    }
}
