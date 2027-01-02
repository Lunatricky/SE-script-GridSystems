using System.Text;

namespace IngameScript
{
    partial class Program
    {
        // Cached Echo: rebuilt once a second, echoed on every run, so the PB's Detailed Info does not jump.
        readonly StringBuilder _echoSb = new StringBuilder();
        string _echo = "";

        void BuildStatus()
        {
            var sb = _echoSb;
            sb.Clear();
            sb.Append("Combat Drone (Escort)\nState: ").Append(MsName()).Append(_ms == MsPatrol && _onStation ? " (on station, coasting)" : "").Append('\n');
            sb.Append(_handed ? "Dock Pilot flies\n" : "Combat Drone flies\n");
            if (_mPb == 0) sb.Append("Carrier: none (waiting for a call)\n");
            else
            {
                sb.Append("Carrier: ").Append(_mPb);
                if (_hasM && _ctl != null) sb.Append(", ").Append(Dist(_ctl.GetPosition(), _mPos).F0()).Append(" m, slot ").Append(_slot + 1).Append('/').Append(_slots);
                if (_recall) sb.Append(" (recall)");
                sb.Append('\n');
            }
            sb.Append("Fuel ").Append(_fuel.F0()).Append("%  Ammo ").Append(_hasAmmo ? _ammo.F0() + "%" : "n/a").Append('\n');
            sb.Append("Targets ").Append(_tg.Count).Append(AiDrone() ? "  (grid AI flies in combat)\n" : "  (turrets only: no combat flight)\n");
            if (_cams.Count == 0) sb.Append("No forward camera: look-ahead off\n");
            else sb.Append("Look-ahead: ").Append(_cams.Count).Append(" cam, clear ").Append(_clear.F0()).Append(" m, rocks ").Append(_rocks.Count).Append('\n');
            sb.Append("Mother routing uses the carrier box\n");
            if (_waitBox) sb.Append("Waiting for carrier box\n");
            if (_ctl != null) { var wm = _ctl.WorldMatrix; sb.Append("Hull box ").Append((2 * Half(wm.Right)).F1()).Append(" x ").Append((2 * Half(wm.Up)).F1()).Append(" x ").Append((2 * Half(wm.Forward)).F1()).Append(" m (W x H x L)\n"); }
            if (_handNote.Length > 0) sb.Append(_handNote).Append('\n');
            _rs.Append(sb);
            _echo = sb.ToString();
        }

        void EchoStatus()
        {
            Echo(_echo);
        }
    }
}
