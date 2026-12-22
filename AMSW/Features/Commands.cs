using System;
using Sandbox.ModAPI.Ingame;

namespace IngameScript
{
    partial class Program
    {
        void DoRecall(bool inside)
        {
            if (_state == MinerState.Docked) return;
            if (_blocks.DockConnector != null && _blocks.DockConnector.Status == MyShipConnectorStatus.Connected)
            {
                _flight.StopAllMotion(_blocks);
                _flight.EnterDockedPowerMode(_blocks);
                SetState(MinerState.Docked);
                return;
            }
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
                _flight.StopAllMotion(_blocks);
                SetState(MinerState.Stopped);
                SendStatus();
                return;
            }

            if (arg == "recall")
            {
                bool inside = (_state == MinerState.BoringToOre || _state == MinerState.MiningOre || _state == MinerState.EjectingStone);
                DoRecall(inside);
                return;
            }

            if (arg == "dock")
            {
                bool inside = (_state == MinerState.BoringToOre || _state == MinerState.MiningOre || _state == MinerState.EjectingStone);
                TriggerRtb(RtbReason.ManualDock, inside);
                return;
            }

            if (arg == "reload")
            {
                string seeded = _cfg.LoadOrSeed(Me.CustomData); if (seeded != null) Me.CustomData = seeded;
                _blocks.Scan(GridTerminalSystem, Me, _cfg);
                _displayDirty = true;
                return;
            }

            if (arg == "reset")
            {
                _flight.StopAllMotion(_blocks);
                ClearSavedJob();
                _rtb = RtbReason.None;
                _hasBeacon = false;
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
