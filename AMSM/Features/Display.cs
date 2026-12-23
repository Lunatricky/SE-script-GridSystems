using System.Collections.Generic;
using System.Text;
using Sandbox.ModAPI.Ingame;
using VRage.Game.GUI.TextPanel;
using VRageMath;

namespace IngameScript
{
    partial class Program
    {
        readonly StringBuilder _sb = new StringBuilder(512);
        readonly Dictionary<long, Color> _savedLcdBg = new Dictionary<long, Color>(8);
        string _lastText = "";
        int _lastWarnDisplayed = -1;
        bool _displayDirty = true;

        void UpdateDisplay()
        {
            _sb.Clear();
            if (_warnLevel == 2)
            {
                _sb.Append("!!! COLLISION DANGER !!!\n")
                   .Append("  ").Append(_warnWorkerName)
                   .Append(" ").Append(_warnDist.ToString("0")).Append("m (Stop ")
                   .Append(_warnStopDist.ToString("0")).Append("m, ")
                   .Append(_warnCloseSpeed.ToString("0.0")).Append("m/s)\n");
            }
            else if (_warnLevel == 1)
            {
                _sb.Append("! COLLISION CAUTION !\n")
                   .Append("  ").Append(_warnWorkerName)
                   .Append(" ").Append(_warnDist.ToString("0")).Append("m (Stop ")
                   .Append(_warnStopDist.ToString("0")).Append("m, ")
                   .Append(_warnCloseSpeed.ToString("0.0")).Append("m/s)\n");
            }

            _sb.Append("=== AMSM (Mining Mother) ===\n");
            if (_cfg.BadCustomData)
                _sb.Append("WARN: Bad custom data (using last good)\n");
            if (_alert != MotherAlert.None)
                _sb.Append("ALERT: ").Append(MotherLabels.AlertLabel(_alert)).Append("\n");

            if (_blocks.LidarCamera != null && !_blocks.LidarCamera.Closed)
            {
                double avail = _blocks.LidarCamera.AvailableScanRange;
                double cap = MotherLidar.ChargeCap(_cfg);
                string camName = AmsProtocol.SanitizeName(_blocks.LidarCamera.CustomName);
                _sb.Append("LIDAR: ").Append(avail.ToString("0")).Append(" / ").Append(cap.ToString("0")).Append(avail >= cap ? " m (MAX) [" : " m [").Append(camName).Append(_blocks.LidarCamera.CubeGrid != Me.CubeGrid ? " *sub]" : "]").Append("\n");
            }
            else
            {
                _sb.Append("LIDAR: No camera\n");
            }

            if (_lidar.HasTarget)
            {
                _sb.Append("Surface Dist: ").Append(_lidar.SurfaceDistance.ToString("0.0")).Append(" m (").Append(_lidar.HitLabel).Append(")\n");
                _sb.Append("Max Bore Depth: ").Append(_cfg.MaxDepth.ToString("0.0")).Append(" m\n");
                _sb.Append("Tip: depth = OreDist - SurfaceDist\n");
            }
            else
            {
                _sb.Append("Surface Dist: -- (run: scan)\n");
                _sb.Append("Max Bore Depth: ").Append(_cfg.MaxDepth.ToString("0.0")).Append(" m\n");
            }

            _sb.Append("Last: ").Append(_lastAction).Append("\n");
            if (_plan.Active)
            {
                _sb.Append("Job #").Append(_plan.JobId)
                   .Append(" dug ").Append(_plan.VisitedCount)
                   .Append(" open ").Append(_plan.OpenCount)
                   .Append(ShareConnectors() ? " dock:shared\n" : " dock:keep\n");
            }
            else if (_jobClosing)
                _sb.Append("Job: finishing\n");
            _sb.Append("--- Workers (").Append(_registry.Workers.Count).Append(") ---\n");

            if (_registry.Workers.Count == 0)
            {
                _sb.Append("  None registered yet\n");
            }
            else
            {
                for (int i = 0; i < _registry.Workers.Count; i++)
                {
                    WorkerEntry w = _registry.Workers[i];
                    _sb.Append("  ").Append(w.Name)
                       .Append(" [").Append(AmsProtocol.StateCodeLabel(w.StateCode)).Append("]");
                    if (w.RtbCode != 0)
                        _sb.Append(" (").Append(AmsProtocol.RtbCodeLabel(w.RtbCode)).Append(")");
                    if (w.HeadExcluded) _sb.Append(" held");
                    _sb.Append("\n    S#").Append(w.ShaftIdx)
                       .Append(" D:").Append(w.DepthM.ToString("0")).Append("m")
                       .Append(" Ore:").Append(w.DrillPct).Append("%")
                       .Append(" Bat:").Append(w.BattPct).Append("%");
                    if (w.H2Pct >= 0)
                        _sb.Append(" H2:").Append(w.H2Pct).Append("%");
                    _sb.Append("\n");
                }
            }

            string text = _sb.ToString();
            Echo(text);

            bool changed = (text != _lastText) || (_warnLevel != _lastWarnDisplayed);
            if (!changed) return;
            _lastText = text;
            _lastWarnDisplayed = _warnLevel;

            WriteSurface(Me.GetSurface(0), text, Me.EntityId, _warnLevel);
            for (int i = 0; i < _blocks.Lcds.Count; i++)
            {
                IMyTextPanel lcd = _blocks.Lcds[i];
                if (lcd != null && !lcd.Closed)
                    WriteSurface(lcd, text, lcd.EntityId, _warnLevel);
            }
        }

        void WriteSurface(IMyTextSurface surf, string text, long id, int warnLevel)
        {
            if (surf == null) return;
            if (surf.ContentType != ContentType.TEXT_AND_IMAGE)
                surf.ContentType = ContentType.TEXT_AND_IMAGE;
            if (warnLevel > 0)
            {
                if (!_savedLcdBg.ContainsKey(id))
                    _savedLcdBg[id] = surf.BackgroundColor;
                Color bg = warnLevel == 2 ? Color.DarkRed : Color.DarkOrange;
                if (surf.BackgroundColor != bg)
                    surf.BackgroundColor = bg;
            }
            else
            {
                Color orig;
                if (_savedLcdBg.TryGetValue(id, out orig))
                {
                    if (surf.BackgroundColor != orig)
                        surf.BackgroundColor = orig;
                    _savedLcdBg.Remove(id);
                }
            }
            surf.WriteText(text, false);
        }
    }
}
