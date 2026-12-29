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
            _sb.Ap("=== AMSW (Mining Worker) ===\n");
            if (_cfg.BadCustomData)
                _sb.Ap("WARN: Bad custom data (using last good)\n");

            _sb.Ap("State: ").Ap(MinerLabels.StateLabel(_state)).Ap(_state == MinerState.Digging && !_aligned ? " (align)" : (!_digActive && _state == MinerState.Digging ? (_rockAheadSlowing ? " (braking)" : " (approach)") : (_clearingOverburden ? " (clearing)" : (_isLateralHop && _state == MinerState.TransitToStandoff ? " (hop)" : (_state == MinerState.Digging && _shaftFoundOre ? " (ore)" : ""))))).Ap("\n");
            AppendStuck(_sb);
            if (_rtb != RtbReason.None)
                _sb.Ap("RTB: ").Ap(MinerLabels.RtbLabel(_rtb)).Ap("\n");
            else if (_lastRtb != RtbReason.None && (_state == MinerState.Docked || _state == MinerState.Idle))
                _sb.Ap("Last return: ").Ap(MinerLabels.RtbLabel(_lastRtb)).Ap("\n");
            if (_motherDodgeActive && _motherDodgeNote.Length > 0)
                _sb.Ap("EVADE: ").Ap(_motherDodgeNote).Ap("\n");
            if (_avoid.IsAvoiding && _avoid.StatusNote.Length > 0)
                _sb.Ap("Avoid: ").Ap(_avoid.StatusNote).Ap("\n");
            if (_shaftNote.Length > 0 && (_state >= MinerState.Digging && _state <= MinerState.BackingOut))
                _sb.Ap("Shaft: ").Ap(_shaftNote).Ap("\n");
            if (_exitWhy.Length > 0 && _state >= MinerState.TransitToStandoff && _state <= MinerState.BackingOut)
                _sb.Ap("Last exit: ").Ap(_exitWhy).Ap("\n");
            if (_dockNote.Length > 0 && (_state == MinerState.Undocking || (_state >= MinerState.Returning && _state <= MinerState.FinalDocking)))
                _sb.Ap("Dock: ").Ap(_dockNote).Ap("\n");

            int drillPct = (int)(_inv.GetDrillFillRatio(_blocks) * 100.0);
            int battPct = _inv.GetBatteryPct(_blocks);
            int h2Pct = _inv.GetH2Pct(_blocks);

            _sb.Ap("Shaft: #").Ap(_vein.ShaftIndex)
               .Ap("  Depth: ").Ap(_currentDepth.ToString("0.0"))
               .Ap(" / ").Ap(_vein.EffectiveSearchDepth.ToString("0")).Ap(" m\n");
            _sb.Ap("Drills: ").Ap(drillPct).Ap("%")
               .Ap("  Ejector: ").Ap(_blocks.HasStoneEjector ? "YES" : "NO").Ap("\n");
            _sb.Ap("Batt: ").Ap(battPct).Ap("%");
            if (h2Pct >= 0) _sb.Ap("  H2: ").Ap(h2Pct).Ap("%");
            _sb.Ap("\n");
            _sb.Ap("Head: ").Ap(_blocks.IsHexDrillHead ? "Hex " : "Rect ")
               .Ap(_blocks.AutoSpacingX.ToString("0.0")).Ap("x").Ap(_blocks.AutoSpacingY.ToString("0.0")).Ap("m")
               .Ap(" D:").Ap(_blocks.Drills.Cnt())
               .Ap(" SBox:").Ap(_blocks.ApproachBoxCount).Ap("\n");
            if (_blocks.TrimPending)
                _sb.Ap("Hull: scanning ").Ap(_blocks.HullScanPct()).Ap("%\n");
            else
                _sb.Ap("Hull: ").Ap(_blocks.HullW.ToString("0.0")).Ap("x").Ap(_blocks.HullH.ToString("0.0")).Ap("m\n");
            if (_blocks.HasInShaft)
                _sb.Ap("In shaft: ").Ap((_blocks.InL + _blocks.InR).ToString("0.0")).Ap("x").Ap((_blocks.InD + _blocks.InU).ToString("0.0")).Ap("m")
                   .Ap(_blocks.WideB > _blocks.WideF ? " Wide: " + _blocks.WideF.ToString("0.0") + "-" + _blocks.WideB.ToString("0.0") + "m back" : " Wide: none").Ap("\n");
            IMySensorBlock sn = _blocks.AvoidSensor;
            if (sn == null || sn.Cls())
                _sb.Ap("Sensor: NONE - Need Sensor\n");
            else if (!sn.IsFunctional)
                _sb.Ap("Sensor: DAMAGED - Need Sensor\n");
            else if (!sn.Enabled)
                _sb.Ap(_state == MinerState.Docked ? "Sensor: OFF (docked)\n" : "Sensor: OFF\n");
            else if (_state == MinerState.TransitToStandoff && _isLateralHop)
            {
                _sb.Ap(_hopBacking ? "Hop: BACKING CLEAR\n" : "Hop: lateral [HULL CLEAR]\n");
            }
            else if (_state == MinerState.TransitToStandoff && _lastApproachLook > 0.1)
            {
                _sb.Ap("Transit: ").Ap(_lastApproachTargetSpeed.ToString("0.0")).Ap(" m/s  Look: ")
                   .Ap(_lastApproachLook.ToString("0.0")).Ap(_rockAheadSlowing ? "m (ROCK)" : "m (clear)").Ap(_pulseClearing ? " [PULSE]\n" : "\n");
            }
            else if (!_digActive && _state == MinerState.Digging && _aligned && _lastApproachLook > 0.1)
            {
                _sb.Ap("Approach: ").Ap(_lastApproachTargetSpeed.ToString("0.0")).Ap(" m/s  Look: ")
                   .Ap(_lastApproachLook.ToString("0.0")).Ap(_rockAheadSlowing ? "m (ROCK)" : "m (clear)").Ap(_pulseClearing ? " [PULSE]\n" : "\n");
            }
            else if (_digActive && _state == MinerState.Digging)
            {
                double digSpd = _clearingOverburden ? _cfg.ClearSpeed : _cfg.MineSpeed;
                _sb.Ap("Dig: ").Ap(digSpd.ToString("0.0")).Ap(" m/s ");
                if (_clearingOverburden)
                    if (!_vein.HasOreStartDepth || _currentDepth >= ClearStop()) _sb.Ap("[CLEAR PULSE]");
                    else _sb.Ap("[CLEAR < ").Ap(ClearStop().ToString("0.0")).Ap("m]");
                else if (_vein.HasOreStartDepth && _vein.HasOreEndDepth)
                    _sb.Ap("[Ore ").Ap(_vein.MinOreStartDepth.ToString("0.0")).Ap("..").Ap(_vein.MaxOreEndDepth.ToString("0.0")).Ap("m]");
                else if (_vein.HasOreStartDepth)
                    _sb.Ap("[MINE Ore@").Ap(_vein.MinOreStartDepth.ToString("0.0")).Ap("m]");
                else
                    _sb.Ap("[MINE Ore:?]");
                if (_liveStonePct >= 0.0 && !_clearingOverburden)
                    _sb.Ap(" St:").Ap(((int)System.Math.Round(_liveStonePct)).ToString()).Ap("%");
                if (!_clearingOverburden && !_shaftFoundOre && !_anyOre && _dN > 0)
                    _sb.Ap(" Dr:").Ap(_dStoneN).Ap("/").Ap(_dN);
                _sb.Ap("\n");
            }
            else
            {
                if (_flight.LastTransitSpeedCap > 0.1)
                {
                    _sb.Ap("Sensor: ON  Cap: ").Ap(_flight.LastTransitSpeedCap.ToString("0.0")).Ap(" m/s");
                    if (_transitSpeedNote.Length > 0) _sb.Ap(" [").Ap(_transitSpeedNote).Ap("]");
                    _sb.Ap("\n");
                }
                else
                {
                    _sb.Ap("Sensor: ON (ready)\n");
                }
            }
            if (_state == MinerState.Docked && _resumeJobPending)
            {
                _sb.Ap("Resume: ").Ap(_resumeWhy.Length > 0 ? _resumeWhy : "checking")
                   .Ap(" (Cargo ").Ap(_resumeCargo).Ap("%, Bat ").Ap(_resumeBatt).Ap("%");
                if (_resumeH2 >= 0) _sb.Ap(", H2 ").Ap(_resumeH2).Ap("%");
                _sb.Ap(")\n");
            }
            else if (_state == MinerState.Docked && IsResumableRtb(_lastRtb))
                _sb.Ap("Resume: none (no job to resume)\n");

            string text = _sb.ToString();
            Echo(text);

            if (text == _lastText) return;
            _lastText = text;

            WriteSurface(Me.GetSurface(0), text);
            for (int i = 0; i < _blocks.Lcds.Cnt(); i++)
            {
                IMyTextPanel lcd = _blocks.Lcds[i];
                if (lcd != null && !lcd.Cls())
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
