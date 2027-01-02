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
                sb.Append("- ").Append(ShipLabel(s)).Append(": ").Append(DockMsg.State(s.State));
                if (s.Cleared) sb.Append(" (cleared)");
                else if (Docking(s) && s.Slot > 0) sb.Append(" (spot ").Append(s.Slot).Append(')');
                if (s.WantLaunch) sb.Append(" (launch queued)");
                sb.Append('\n');
            }
            foreach (var e in _esc) sb.Append("* ").Append(EscortLabel(e)).Append(": ").Append(e.Intent).Append(e.Recall ? " (recall)" : "").Append(" fuel ").Append(e.Fuel.F0()).Append("% ammo ").Append(e.Ammo.F0()).Append("%\n");
            if (_note.Length > 0) sb.Append(_note).Append('\n');
            _rs.Append(sb);
            _echo = sb.ToString();
        }

        string ShipLabel(Ship s)
        {
            var name = s.Name.Length > 0 ? s.Name : s.Pb.ToString();
            var dup = No;
            foreach (var o in _ships) if (o.Bound && o != s && o.Name == s.Name && s.Name.Length > 0) { dup = Yes; break; }
            return DockRules.DisplayName(name, s.Grid, dup, ShipSuffix(s.Grid));
        }

        string EscortLabel(Escort e)
        {
            var dup = No;
            foreach (var o in _esc) if (o != e && o.Name == e.Name && e.Name.Length > 0) { dup = Yes; break; }
            return DockRules.DisplayName(e.Name, e.Grid, dup, EscortSuffix(e.Grid));
        }

        string ShipSuffix(long grid)
        {
            var digits = 4;
            var clash = Yes;
            while (clash && digits < 18)
            {
                clash = No;
                foreach (var o in _ships)
                    if (o.Bound && DockRules.SuffixClash(grid, o.Grid, digits)) { clash = Yes; break; }
                if (clash) digits++;
            }
            return DockRules.SuffixDigits(grid, digits);
        }

        string EscortSuffix(long grid)
        {
            var digits = 4;
            var clash = Yes;
            while (clash && digits < 18)
            {
                clash = No;
                foreach (var o in _esc)
                    if (DockRules.SuffixClash(grid, o.Grid, digits)) { clash = Yes; break; }
                if (clash) digits++;
            }
            return DockRules.SuffixDigits(grid, digits);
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
