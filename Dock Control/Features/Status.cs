using System.Text;

namespace IngameScript
{
    partial class Program
    {
        // Cached Echo: rebuilt once a second or when something changes, echoed on every run.
        readonly StringBuilder _echoSb = new StringBuilder();
        string _echo = "", _note = "";
        int _echoAt;

        void BuildEcho()
        {
            _echoAt = _tick + 60;
            var sb = _echoSb;
            sb.Clear();
            sb.Append("Dock Control\nConnectors: ").Append(_conns.Count).Append(" (free ").Append(FreeConnectors()).Append(")\n");
            if (_ctrl == null) sb.Append("No ship controller: velocity estimated\n");
            foreach (var s in _ships)
            {
                if (!s.Bound) continue;
                sb.Append("- ").Append(s.Name.Length > 0 ? s.Name : s.Pb.ToString()).Append(": ").Append(DockMsg.State(s.State));
                if (s.Cleared) sb.Append(" (cleared)");
                else if (Docking(s) && s.Slot > 0) sb.Append(" (spot ").Append(s.Slot).Append(')');
                if (s.WantLaunch) sb.Append(" (launch queued)");
                sb.Append('\n');
            }
            foreach (var e in _esc) sb.Append("* ").Append(e.Name).Append(": ").Append(e.Intent).Append(e.Recall ? " (recall)" : "").Append(" fuel ").Append(e.Fuel.F0()).Append("% ammo ").Append(e.Ammo.F0()).Append("%\n");
            if (_note.Length > 0) sb.Append(_note).Append('\n');
            _rs.Append(sb);
            _echo = sb.ToString();
        }

        void Command(string arg)
        {
            var a = arg.Trim();
            var lo = a.ToLowerInvariant();
            if (lo == "launch" || lo.StartsWith("launch ")) CmdLaunch(a.Length > 7 ? a.Substring(7).Trim() : "");
            else if (lo == "call") CmdCall();
            else if (lo == "recall" || lo.StartsWith("recall ")) CmdEscorts(a.Length > 7 ? a.Substring(7).Trim() : "", Yes);
            else if (lo == "patrol" || lo.StartsWith("patrol ")) CmdEscorts(a.Length > 7 ? a.Substring(7).Trim() : "", No);
            else if (lo == "scan") { ScanBlocks(); _note = "Rescanned"; }
            else if (lo == "forget") { _ships.RemoveAll(s => s.State != DockMsg.StDocked && !s.Launching); _note = "Forgot ships not docked"; }
            _echoAt = 0;
        }
    }
}
