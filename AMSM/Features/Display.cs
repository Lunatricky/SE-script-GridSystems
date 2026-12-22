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
            _sb.Append("=== AMSM (Mining Mother) ===\n");
            if (_cfg.BadCustomData)
                _sb.Append("WARN: Bad custom data (using last good)\n");
            if (_alert != MotherAlert.None)
                _sb.Append("ALERT: ").Append(MotherLabels.AlertLabel(_alert)).Append("\n");

            if (_blocks.LidarCamera != null && !_blocks.LidarCamera.Closed)
            {
                double avail = _blocks.LidarCamera.AvailableScanRange;
                _sb.Append("LIDAR: ").Append(avail.ToString("0")).Append(" / ").Append(_cfg.ScanRange.ToString("0")).Append(" m\n");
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
