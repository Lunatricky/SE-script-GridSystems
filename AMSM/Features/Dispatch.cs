using System;
using Sandbox.ModAPI.Ingame;
using VRageMath;

namespace IngameScript
{
    partial class Program
    {
        int _jobCounter = 1;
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

            if (cmd == "depth")
            {
                double d;
                if (parts.Length >= 2 && AmsProtocol.TryParseDouble(parts[1], out d) && d >= 5.0 && d <= 500.0)
                {
                    _cfg.MaxDepth = d;
                    if (_plan.Active) _plan.MaxDepth = d;
                    _lastAction = "Max bore depth set to " + d.ToString("0.0") + "m";
                    Save();
                }
                else
                {
                    _lastAction = "Usage: depth <meters> (5-500)";
                }
                _displayDirty = true;
                return;
            }

            if (cmd == "mine")
            {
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
                string filter = parts.Length >= 2 ? arg.Substring(parts[0].Length).Trim() : "";
                CommandHover(filter);
                _displayDirty = true;
                return;
            }

            if (cmd == "emergency")
            {
                if (parts.Length == 1)
                    TryEmergency();
                else if (parts.Length == 2 && string.Equals(parts[1], "off", StringComparison.OrdinalIgnoreCase))
                    ClearEmergency();
                else
                    _lastAction = "Usage: emergency | emergency off";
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
                    if (w.StateCode >= 3 && w.StateCode <= 7)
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

            if (cmd == "reload")
            {
                _cfg.SyncCustomData(Me);
                _alert = _blocks.Scan(GridTerminalSystem, Me, _cfg);
                _lastAction = "Blocks reloaded";
                Save();
                _displayDirty = true;
                return;
            }

            if (cmd == "reset")
            {
                _lidar.Clear();
                _registry.Clear();
                CancelJob();
                _lastAction = "Target & worker list reset";
                Save();
                _displayDirty = true;
                return;
            }

            if (cmd == "status")
            {
                _displayDirty = true;
                return;
            }

            if (cmd == "menu")
            {
                ToggleMenu();
                return;
            }

            if (cmd == "text")
            {
                ToggleTextPanels();
                return;
            }

            if (cmd == "up" || cmd == "down" || cmd == "left" || cmd == "right" || cmd == "apply" || cmd == "back" || cmd == "page")
            {
                MenuCommand(cmd);
                return;
            }

            _lastAction = "Unknown cmd: " + cmd;
            _displayDirty = true;
        }
    }
}
