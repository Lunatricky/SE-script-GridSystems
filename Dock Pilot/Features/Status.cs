using System.Text;

namespace IngameScript
{
    partial class Program
    {
        // Cached Echo: rebuilt twice a second or on a state change, echoed on every run.
        readonly StringBuilder _echoSb = new StringBuilder();
        string _echo = "";
        int _echoAt;

        void BuildEcho()
        {
            _echoAt = _tick + 30;
            var sb = _echoSb;
            sb.Clear();
            sb.Append("Dock Pilot\nState: ").Append(DockMsg.State(_st)).Append('\n');
            if (_note.Length > 0) sb.Append(_note).Append('\n');
            sb.Append("Carrier: ").Append(_dcId != 0 ? "bound" : "none");
            if (Active() && _st != DockMsg.StLaunch) sb.Append(_slot > 0 ? ", waiting spot " + _slot : (_slot == 0 ? ", cleared" : ""));
            sb.Append('\n');
            if (_blocks.Missing.Length > 0) sb.Append("Missing: ").Append(_blocks.Missing).Append('\n');
            sb.Append(_blocks.Drone != null ? "Drone script: " + _cfg.Drone : "No drone script (" + _cfg.Drone + ")").Append('\n');
            var hc = _blocks.ConnHalf();
            sb.Append("Hull box ").Append((hc.X * 2).F1()).Append(" x ").Append((hc.Y * 2).F1()).Append(" x ").Append((hc.Z * 2).F1()).Append(" m (W x H x L, connector axis)\n");
            if (_blocks.Sensor == null) sb.Append("No sensor: path not watched\n");
            _rs.Append(sb);
            _echo = sb.ToString();
        }
    }
}
