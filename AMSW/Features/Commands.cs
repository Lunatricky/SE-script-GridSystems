using System;
using Sandbox.ModAPI.Ingame;

namespace IngameScript
{
    partial class Program
    {
        void ReleaseCoordHold()
        {
            _awaitShaft = No;
            _hoverHold = No;
            _hoverCommand = No;
            RejectCommandedHover();
            _endStayDock = -1;
            _shaftQueued = No;
            _wantDock = No;
        }

        void DoRecall(bool inside)
        {
            var queued = _shaftQueued;
            ReleaseCoordHold();
            var docked = _state == MinerState.Docked
                || (_blocks.DockConnector != null && _blocks.DockConnector.IsConn());
            if (docked)
            {
                _sresPending = No;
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
            var arg = (rawArg ?? "").Trim().ToLowerInvariant();
            if (arg.Length == 0) return;
            ClearStuckAlarm();

            if (arg == "stop" || arg == "dock" || arg == "reset")
                CancelResume();

            if (arg == "stop")
            {
                var queued = _shaftQueued;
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

            if (arg == "dock")
            {
                DoRecall(ShouldBackoutOnRecall());
                return;
            }

            if (arg == "reload")
            {
                _cfg.SyncCustomData(Me);
                _blocks.Scan(GridTerminalSystem, Me, _cfg);
                _displayDirty = Yes;
                return;
            }

            if (arg == "reset")
            {
                var queued = _shaftQueued;
                if (!queued && _vein.HasShaft && !_resultSentForShaft) CaptureShaftResult();
                var keepResult = _sresPending;
                _flight.StopAllMotion(_blocks);
                ClearSavedJob();
                _stkRec = "";
                if (keepResult) _sresPending = Yes;
                _wantDock = No;
                _rtb = RtbReason.None;
                _hasBeacon = No;
                _motherPbId = 0;
                _motherGridId = 0;
                if (_blocks.DockConnector != null && _blocks.DockConnector.IsConn())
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
                _displayDirty = Yes;
            }
        }
    }
}
