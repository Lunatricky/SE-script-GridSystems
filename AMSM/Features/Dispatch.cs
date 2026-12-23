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
                if (parts.Length >= 2)
                {
                    double d;
                    if (AmsProtocol.TryParseDouble(parts[1], out d) && d >= 5.0 && d <= 500.0)
                        _cfg.MaxDepth = d;
                    else
                    {
                        _lastAction = "Invalid depth. Usage: mine [depth]";
                        _displayDirty = true;
                        return;
                    }
                }
                DispatchJob();
                _displayDirty = true;
                return;
            }

            if (cmd == "recall")
            {
                int seq = _tx.NextSeq();
                string payload = AmsProtocol.EncodeCmd(AmsProtocol.MsgRecall, seq, 0);
                _tx.EnqueueBroadcast("RCL", _cfg.ChannelTag, payload, _cfg.TxTicks);
                _lastAction = "Recall sent to all workers";
                _displayDirty = true;
                return;
            }

            if (cmd == "stop")
            {
                int seq = _tx.NextSeq();
                string payload = AmsProtocol.EncodeCmd(AmsProtocol.MsgStop, seq, 0);
                _tx.EnqueueBroadcast("STP", _cfg.ChannelTag, payload, _cfg.TxTicks);
                _lastAction = "Stop sent to all workers";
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
                string seeded = _cfg.LoadOrSeed(Me.CustomData); if (seeded != null) Me.CustomData = seeded;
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

            _lastAction = "Unknown cmd: " + cmd;
            _displayDirty = true;
        }

        void DispatchJob()
        {
            if (!_lidar.HasTarget)
            {
                _lastAction = "Run scan first";
                return;
            }

            WorkerEntry w = _registry.PickReadyWorker(_blocks, _tick);
            if (w == null)
            {
                _lastAction = "No ready worker registered";
                return;
            }

            IMyShipConnector conn = _blocks.FindConnectorForGrid(w.WorkerGridId);
            if (conn != null)
            {
                w.MotherConnId = conn.EntityId;
                CaptureMotherDockFrame(w, conn);
            }

            _jobCounter++;
            w.ActiveJobId = _jobCounter;
            w.WantsBeacon = false;

            Vector3D motherCenter, halfExt;
            double motherRadius;
            AmsProtocol.ComputeGridBounds(Me.CubeGrid, out motherCenter, out halfExt, out motherRadius);
            double clearDist = _cfg.MotherClearanceMargin;
            if (conn != null)
            {
                Vector3D dockPos, approachFwd, approachUp;
                ResolveMotherDockPose(w, conn, out dockPos, out approachFwd, out approachUp);
                clearDist = AmsProtocol.ComputeClearApproachDist(Me.CubeGrid, dockPos, approachFwd, _cfg.MotherClearanceMargin);
            }

            int seq = _tx.NextSeq();
            string payload = AmsProtocol.EncodeJob(
                seq,
                _jobCounter,
                Me.EntityId,
                _lidar.HitPos,
                _lidar.DigDir,
                _cfg.MaxDepth,
                _cfg.StandoffDist,
                w.MotherConnId,
                motherCenter,
                motherRadius,
                clearDist,
                Me.CubeGrid.EntityId,
                Me.CubeGrid.WorldMatrix,
                halfExt,
                _lidar.ScanUp.LengthSquared() > 0.01 ? _lidar.ScanUp : (_blocks.Controller != null && !_blocks.Controller.Closed ? _blocks.Controller.WorldMatrix.Up : Vector3D.Zero));

            _tx.EnqueueUnicast("JOB_" + w.WorkerPbId, w.WorkerPbId, _cfg.ChannelTag, payload, _cfg.TxTicks);
            _lastAction = "Dispatched " + w.Name + (conn == null ? " [idle]" : "") + " (depth " + _cfg.MaxDepth.ToString("0") + "m)";
            Save();
        }
    }
}
