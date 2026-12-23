using System;
using Sandbox.ModAPI.Ingame;

namespace IngameScript
{
    partial class Program
    {
        void ReleaseCoordHold()
        {
            _awaitShaft = false;
            _hoverHold = false;
            _hoverCommand = false;
            RejectCommandedHover();
            _endStayDock = -1;
            _shaftQueued = false;
            _wantDock = false;
        }

        void DoRecall(bool inside)
        {
            bool queued = _shaftQueued;
            ReleaseCoordHold();
            bool docked = _state == MinerState.Docked
                || (_blocks.DockConnector != null && _blocks.DockConnector.Status == MyShipConnectorStatus.Connected);
            if (docked)
            {
                _sresPending = false;
                if (_state != MinerState.Docked)
                {
                    _flight.StopAllMotion(_blocks);
                    _flight.EnterDockedPowerMode(_blocks);
                    SetState(MinerState.Docked);
                }
                Save();
                return;
            }
            // A shaft handed over during backout must not be reported as finished.
            _shaftQueued = queued;
            TriggerRtb(RtbReason.Recalled, inside);
        }

        void HandleCommand(string rawArg)
        {
            string arg = (rawArg ?? "").Trim().ToLowerInvariant();
            if (arg.Length == 0) return;

            if (arg == "stop" || arg == "recall" || arg == "dock" || arg == "reset")
                CancelResume();

            if (arg == "stop")
            {
                bool queued = _shaftQueued;
                ReleaseCoordHold();
                if (!queued && _vein.HasShaft && !_resultSentForShaft) CaptureShaftResult();
                _flight.StopAllMotion(_blocks);
                SetState(MinerState.Stopped);
                Save();
                SendStatus();
                return;
            }

            if (arg == "skip")
            {
                SkipCurrentShaft();
                return;
            }

            if (arg == "recall")
            {
                DoRecall(ShouldBackoutOnRecall());
                return;
            }

            if (arg == "dock")
            {
                TriggerRtb(RtbReason.ManualDock, ShouldBackoutOnRecall());
                return;
            }

            if (arg == "reload")
            {
                _cfg.SyncCustomData(Me);
                _blocks.Scan(GridTerminalSystem, Me, _cfg);
                _displayDirty = true;
                return;
            }

            if (arg == "reset")
            {
                bool queued = _shaftQueued;
                if (!queued && _vein.HasShaft && !_resultSentForShaft) CaptureShaftResult();
                bool keepResult = _sresPending;
                _flight.StopAllMotion(_blocks);
                ClearSavedJob();
                if (keepResult) _sresPending = true;
                _wantDock = false;
                _rtb = RtbReason.None;
                _hasBeacon = false;
                _motherPbId = 0;
                _motherGridId = 0;
                if (_blocks.DockConnector != null && _blocks.DockConnector.Status == MyShipConnectorStatus.Connected)
                {
                    _flight.EnterDockedPowerMode(_blocks);
                    SetState(MinerState.Docked);
                }
                else
                {
                    SetState(MinerState.Idle);
                }
                SendRegistration();
                Save();
                return;
            }

            if (arg == "status")
            {
                _displayDirty = true;
            }
        }
    }
}
