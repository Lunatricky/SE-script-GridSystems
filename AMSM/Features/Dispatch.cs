using System;
using Sandbox.ModAPI.Ingame;
using VRageMath;

namespace IngameScript
{
    partial class Program
    {
        int _jobCounter = 1;

        void ReloadBlocks()
        {
            _cfg.SyncCustomData(Me);
            _alert = _blocks.Scan(GridTerminalSystem, Me, _cfg);
            _lastAction = "Blocks reloaded";
            Save();
            _displayDirty = true;
        }

        void ResetJobWorkers()
        {
            _lidar.Clear();
            _registry.Clear();
            CancelJob();
            _lastAction = "Target & worker list reset";
            Save();
            _displayDirty = true;
        }

        // mine, hover and recall end emergency mode (replaces the old 'emergency off' argument).
        void ClearEmergencyForNewOrder()
        {
            if (_emergency) _emergency = false;
        }
        string _lastAction = "Ready";

        void HandleCommand(string rawArg)
        {
            string arg = (rawArg ?? "").Trim();
            if (arg.Length == 0) return;

            string[] parts = arg.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length == 0) return;
            string cmd = parts[0].ToLowerInvariant();

            if (cmd == "scan")
            {
                if (JobBlocksNewTarget())
                {
                    _lastAction = "Job running. recall or stop first.";
                    _displayDirty = true;
                    return;
                }
                double r = 0;
                if (parts.Length >= 2) AmsProtocol.TryParseDouble(parts[1], out r);
                _lidar.Scan(_blocks, _cfg, r);
                _lastAction = _lidar.LastScanStatus;
                Save();
                _displayDirty = true;
                return;
            }


            if (cmd == "mine")
            {
                ClearEmergencyForNewOrder();
                bool setDepth = false;
                double depth = 0;
                if (parts.Length >= 2)
                {
                    if (!AmsProtocol.TryParseDouble(parts[1], out depth) || depth < 5.0 || depth > 500.0)
                    {
                        _lastAction = "Invalid depth. Usage: mine [depth]";
                        _displayDirty = true;
                        return;
                    }
                    setDepth = true;
                }
                TryMine(setDepth, depth);
                _displayDirty = true;
                return;
            }

            if (cmd == "recall")
            {
                ClearEmergencyForNewOrder();
                int seq = _tx.NextSeq();
                string payload = AmsProtocol.EncodeCmd(AmsProtocol.MsgRecall, seq, 0);
                _tx.EnqueueBroadcast("RCL", _cfg.ChannelTag, payload, _cfg.TxTicks);
                CancelJob();
                Save();
                _lastAction = "Recall sent to all workers";
                _displayDirty = true;
                return;
            }

            if (cmd == "stop")
            {
                int seq = _tx.NextSeq();
                string payload = AmsProtocol.EncodeCmd(AmsProtocol.MsgStop, seq, 0);
                _tx.EnqueueBroadcast("STP", _cfg.ChannelTag, payload, _cfg.TxTicks);
                CancelJob();
                Save();
                _lastAction = "Stop sent to all workers";
                _displayDirty = true;
                return;
            }

            if (cmd == "hover")
            {
                ClearEmergencyForNewOrder();
                string filter = parts.Length >= 2 ? arg.Substring(parts[0].Length).Trim() : "";
                CommandHover(filter);
                _displayDirty = true;
                return;
            }

            if (cmd == "emergency")
            {
                // Idempotent: always turns emergency mode on, so repeated calls (e.g. Combat Systems) are safe.
                TryEmergency();
                _displayDirty = true;
                return;
            }

            if (cmd == "skip")
            {
                string filter = parts.Length >= 2 ? arg.Substring(parts[0].Length).Trim() : "";
                int sent = 0;
                string lastName = "";
                WorkerEntry nameMatch = null;
                for (int i = 0; i < _registry.Workers.Count; i++)
                {
                    WorkerEntry w = _registry.Workers[i];
                    if (filter.Length > 0 && w.Name.IndexOf(filter, StringComparison.OrdinalIgnoreCase) < 0)
                        continue;
                    if (filter.Length > 0 && nameMatch == null) nameMatch = w;
                    if (w.StateCode >= AmsProtocol.StTransit && w.StateCode <= AmsProtocol.StEjecting)
                    {
                        int seq = _tx.NextSeq();
                        string payload = AmsProtocol.EncodeCmd(AmsProtocol.MsgSkip, seq, w.WorkerPbId);
                        _tx.EnqueueUnicast("SKP_" + w.WorkerPbId, w.WorkerPbId, _cfg.ChannelTag, payload, _cfg.TxTicks);
                        sent++;
                        lastName = w.Name;
                    }
                }
                if (sent == 1) _lastAction = "Skip sent to " + lastName;
                else if (sent > 1) _lastAction = "Skip sent to " + sent + " workers";
                else if (filter.Length > 0 && nameMatch != null) _lastAction = nameMatch.Name + " not mining (" + AmsProtocol.StateCodeLabel(nameMatch.StateCode) + ")";
                else if (filter.Length > 0) _lastAction = "Worker not found: " + filter;
                else _lastAction = "No active mining worker to skip";
                _displayDirty = true;
                return;
            }


            if (cmd == "menu")
            {
                ToggleMenu();
                return;
            }


            _lastAction = "Unknown cmd: " + cmd;
            _displayDirty = true;
        }
    }
}
