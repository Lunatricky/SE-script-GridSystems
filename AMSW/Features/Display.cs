using System.Text;
using Sandbox.ModAPI.Ingame;
using VRage.Game.GUI.TextPanel;

namespace IngameScript
{
    partial class Program
    {
        readonly StringBuilder _sb = new StringBuilder(512);
        string _lastText = "";
        bool _displayDirty = true;

        void UpdateDisplay()
        {
            _sb.Clear();
            _sb.Append("=== AMSW (Mining Worker) ===\n");
            if (_cfg.BadCustomData)
                _sb.Append("WARN: Bad custom data (using last good)\n");

            _sb.Append("State: ").Append(MinerLabels.StateLabel(_state)).Append(_state == MinerState.Digging && !_aligned ? " (align)" : (!_digActive && _state == MinerState.Digging ? (_rockAheadSlowing ? " (braking)" : " (approach)") : (_clearingOverburden ? " (clearing)" : (_isLateralHop && _state == MinerState.TransitToStandoff ? " (hop)" : (_state == MinerState.Digging && _shaftFoundOre ? " (ore)" : ""))))).Append("\n");
            if (_rtb != RtbReason.None)
                _sb.Append("RTB: ").Append(MinerLabels.RtbLabel(_rtb)).Append("\n");
            else if (_lastRtb != RtbReason.None && (_state == MinerState.Docked || _state == MinerState.Idle))
                _sb.Append("Last return: ").Append(MinerLabels.RtbLabel(_lastRtb)).Append("\n");
            if (_motherDodgeActive && _motherDodgeNote.Length > 0)
                _sb.Append("EVADE: ").Append(_motherDodgeNote).Append("\n");
            if (_avoid.IsAvoiding && _avoid.StatusNote.Length > 0)
                _sb.Append("Avoid: ").Append(_avoid.StatusNote).Append("\n");
            if (_shaftNote.Length > 0 && (_state >= MinerState.Digging && _state <= MinerState.BackingOut))
                _sb.Append("Shaft: ").Append(_shaftNote).Append("\n");
            if (_dockNote.Length > 0 && (_state == MinerState.Undocking || (_state >= MinerState.Returning && _state <= MinerState.FinalDocking)))
                _sb.Append("Dock: ").Append(_dockNote).Append("\n");

            int drillPct = (int)(_inv.GetDrillFillRatio(_blocks) * 100.0);
            int battPct = _inv.GetBatteryPct(_blocks);
            int h2Pct = _inv.GetH2Pct(_blocks);

            _sb.Append("Shaft: #").Append(_vein.ShaftIndex)
               .Append("  Depth: ").Append(_currentDepth.ToString("0.0"))
               .Append(" / ").Append(_vein.EffectiveSearchDepth.ToString("0")).Append(" m\n");
            _sb.Append("Drills: ").Append(drillPct).Append("%")
               .Append("  Ejector: ").Append(_blocks.HasStoneEjector ? "YES" : "NO").Append("\n");
            _sb.Append("Batt: ").Append(battPct).Append("%");
            if (h2Pct >= 0) _sb.Append("  H2: ").Append(h2Pct).Append("%");
            _sb.Append("\n");
            _sb.Append("Head: ").Append(_blocks.IsHexDrillHead ? "Hex " : "Rect ")
               .Append(_blocks.AutoSpacingX.ToString("0.0")).Append("x").Append(_blocks.AutoSpacingY.ToString("0.0")).Append("m")
               .Append(" D:").Append(_blocks.Drills.Count)
               .Append(" SBox:").Append(_blocks.ApproachBoxCount).Append("\n");
            IMySensorBlock sn = _blocks.AvoidSensor;
            if (sn == null || sn.Closed)
                _sb.Append("Sensor: NONE - Need Sensor\n");
            else if (!sn.IsFunctional)
                _sb.Append("Sensor: DAMAGED - Need Sensor\n");
            else if (!sn.Enabled)
                _sb.Append(_state == MinerState.Docked ? "Sensor: OFF (docked)\n" : "Sensor: OFF\n");
            else if (_state == MinerState.TransitToStandoff && _isLateralHop)
            {
                _sb.Append(_hopBacking ? "Hop: BACKING CLEAR\n" : "Hop: lateral [HULL CLEAR]\n");
            }
            else if (_state == MinerState.TransitToStandoff && _lastApproachLook > 0.1)
            {
                _sb.Append("Transit: ").Append(_lastApproachTargetSpeed.ToString("0.0")).Append(" m/s  Look: ")
                   .Append(_lastApproachLook.ToString("0.0")).Append(_rockAheadSlowing ? "m (ROCK)" : "m (clear)").Append(_pulseClearing ? " [PULSE]\n" : "\n");
            }
            else if (!_digActive && _state == MinerState.Digging && _aligned && _lastApproachLook > 0.1)
            {
                _sb.Append("Approach: ").Append(_lastApproachTargetSpeed.ToString("0.0")).Append(" m/s  Look: ")
                   .Append(_lastApproachLook.ToString("0.0")).Append(_rockAheadSlowing ? "m (ROCK)" : "m (clear)").Append(_pulseClearing ? " [PULSE]\n" : "\n");
            }
            else if (_digActive && _state == MinerState.Digging)
            {
                double digSpd = _clearingOverburden ? _cfg.ClearSpeed : _cfg.MineSpeed;
                _sb.Append("Dig: ").Append(digSpd.ToString("0.0")).Append(" m/s ");
                if (_clearingOverburden)
                    if (_pulseClearing) _sb.Append("[CLEAR PULSE]");
                    else _sb.Append("[CLEAR < ").Append((_vein.MinOreStartDepth - EffectiveClearMargin()).ToString("0.0")).Append("m]");
                else if (_vein.HasOreStartDepth && _vein.HasOreEndDepth)
                    _sb.Append("[Ore ").Append(_vein.MinOreStartDepth.ToString("0.0")).Append("..").Append(_vein.MaxOreEndDepth.ToString("0.0")).Append("m]");
                else if (_vein.HasOreStartDepth)
                    _sb.Append("[MINE Ore@").Append(_vein.MinOreStartDepth.ToString("0.0")).Append("m]");
                else
                    _sb.Append("[MINE Ore:?]");
                if (_liveStonePct >= 0.0 && !_clearingOverburden)
                    _sb.Append(" St:").Append(((int)System.Math.Round(_liveStonePct)).ToString()).Append("%");
                _sb.Append("\n");
            }
            else
            {
                if (_flight.LastTransitSpeedCap > 0.1)
                {
                    _sb.Append("Sensor: ON  Cap: ").Append(_flight.LastTransitSpeedCap.ToString("0.0")).Append(" m/s");
                    if (_transitSpeedNote.Length > 0) _sb.Append(" [").Append(_transitSpeedNote).Append("]");
                    _sb.Append("\n");
                }
                else
                {
                    _sb.Append("Sensor: ON (ready)\n");
                }
            }
            if (_state == MinerState.Docked && _resumeJobPending)
            {
                _sb.Append("Resume: ").Append(_resumeWhy.Length > 0 ? _resumeWhy : "checking")
                   .Append(" (Cargo ").Append(_resumeCargo).Append("%, Bat ").Append(_resumeBatt).Append("%");
                if (_resumeH2 >= 0) _sb.Append(", H2 ").Append(_resumeH2).Append("%");
                _sb.Append(")\n");
            }
            else if (_state == MinerState.Docked && IsResumableRtb(_lastRtb))
                _sb.Append("Resume: none (no job to resume)\n");

            string text = _sb.ToString();
            Echo(text);

            if (text == _lastText) return;
            _lastText = text;

            WriteSurface(Me.GetSurface(0), text);
            for (int i = 0; i < _blocks.Lcds.Count; i++)
            {
                IMyTextPanel lcd = _blocks.Lcds[i];
                if (lcd != null && !lcd.Closed)
                    WriteSurface(lcd, text);
            }
        }

        static void WriteSurface(IMyTextSurface surf, string text)
        {
            if (surf == null) return;
            if (surf.ContentType != ContentType.TEXT_AND_IMAGE)
                surf.ContentType = ContentType.TEXT_AND_IMAGE;
            surf.WriteText(text, false);
        }
    }
}
