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

            var anyDocked = false;
            for (var i = 0; i < _blocks.Connectors.Cnt() && !anyDocked; i++)
            {
                var c = _blocks.Connectors[i];
                if (IsDockedRegisteredWorker(c)) anyDocked = true;
            }
            if (!anyDocked)
            {
                SetMotherCargoFull(false);
                return;
            }

            _unloadScan.Clear();
            GridTerminalSystem.GetBlocksOfType<IMyTerminalBlock>(_unloadScan);

            var budget = UnloadMaxTransfers;
            var blocked = false;
            for (var i = 0; i < _blocks.Connectors.Cnt(); i++)
            {
                var c = _blocks.Connectors[i];
                if (!IsDockedRegisteredWorker(c)) continue;
                if (UnloadWorker(c.OtherConnector, ref budget)) blocked = true;
            }
            // Out of budget with ore left is not "full": the next pulse continues.
            if (budget > 0 || blocked) SetMotherCargoFull(blocked);
        }

        bool IsDockedRegisteredWorker(IMyShipConnector c)
        {
            if (c == null || c.Cls() || c.NotConn()) return false;
            var other = c.OtherConnector;
            if (other == null || other.CubeGrid == null) return false;
            var gridId = other.CubeGrid.EntityId;
            for (var i = 0; i < _registry.Workers.Cnt(); i++)
            {
                var w = _registry.Workers[i];
                if (w.WorkerGridId != 0 && w.WorkerGridId == gridId) return true;
            }
            return false;
        }

        // Returns true when the worker still holds ore that no mother cargo container could take.
        bool UnloadWorker(IMyShipConnector workerConn, ref int budget)
        {
            _unloadSrc.Clear();
            if (workerConn.HasInventory) _unloadSrc.Add(workerConn);
            var grid = workerConn.CubeGrid;
            for (var i = 0; i < _unloadScan.Cnt(); i++)
            {
                var b = _unloadScan[i];
                if (b == null || b.Cls() || b.CubeGrid != grid || b == workerConn || !b.HasInventory) continue;
                if (b is IMyCargoContainer || b is IMyShipDrill) _unloadSrc.Add(b);
            }

            var blocked = false;
            for (var s = 0; s < _unloadSrc.Cnt(); s++)
            {
                var src = _unloadSrc[s].GetInventory(0);
                if (src == null) continue;
                var guard = 0;
                while (guard++ < 64)
                {
                    if (budget <= 0) return blocked;
                    _unloadItems.Clear();
                    src.GetItems(_unloadItems);
                    var oreAt = -1;
                    for (var k = 0; k < _unloadItems.Cnt(); k++)
                    {
                        if (_unloadItems[k].Type.TypeId == "MyObjectBuilder_Ore") { oreAt = k; break; }
                    }
                    if (oreAt < 0) break;
                    var item = _unloadItems[oreAt];
                    var moved = false;
                    for (var d = 0; d < _blocks.MotherCargo.Cnt() && !moved; d++)
                    {
                        var box = _blocks.MotherCargo[d];
                        if (box == null || box.Cls() || !box.HasInventory) continue;
                        var dst = box.GetInventory(0);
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
