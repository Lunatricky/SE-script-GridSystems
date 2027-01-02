using System;
using VRageMath;

namespace IngameScript
{
    partial class Program
    {
        // Mission states (explicit label map, no enum text).
        const int MsUnbound = 0, MsPatrol = 1, MsIntercept = 2, MsEngage = 3, MsLost = 4, MsDocking = 5, MsNoCtl = 6;
        static readonly string[] MsNames = { "Unbound", "Patrol", "Intercept", "Engage", "To last known", "Docking", "No controller" };
        int _ms, _tick, _dt, _supAt, _dockRetryAt;

        string MsName() { return _ms >= 0 && _ms < MsNames.Length ? MsNames[_ms] : "?"; }

        // Ticks follow game time, so timeouts hold while the PB runs at Update10.
        void AdvanceClock()
        {
            _dt = (int)Math.Round(Runtime.TimeSinceLastRun.TotalSeconds * 60.0);
            if (_dt < 0) _dt = 0;
            if (_dt > 120) _dt = 120;
            _tick += _dt;
        }

        // Storage: "I|<PB id>" stamp, "B|carrier PB|carrier grid|last known x|y|z", optional "H|1" while Dock Pilot flies.
        string SaveState()
        {
            return StampLine() + "\nB|" + _mPb + "|" + _mGrid + "|" + _lastKnown.X.ToString("R") + "|" + _lastKnown.Y.ToString("R") + "|" + _lastKnown.Z.ToString("R") + "\n"
                + (_handed ? "H|1\n" : "");
        }

        void LoadState()
        {
            if (CopiedStorage()) { Storage = ""; return; }
            foreach (var line in (Storage ?? "").Split('\n'))
            {
                var p = line.Trim().Split('|');
                if (p.Length < 6 || p[0] != "B") continue;
                _mPb = DockMsg.L(p, 1);
                _mGrid = DockMsg.L(p, 2);
                _lastKnown = DockMsg.V(p, 3);
            }
            foreach (var line in (Storage ?? "").Split('\n'))
            {
                var p = line.Trim().Split('|');
                if (p.Length >= 2 && p[0] == "H" && p[1] == "1") _handed = true;
            }
        }

        void Command(string arg)
        {
            var a = arg.Trim().ToLowerInvariant();
            if (a == "dock" || a == "recall") { GoDock(); return; }
            if (a.StartsWith("launched"))
            {
                long id;
                if (a.Length > 9 && long.TryParse(a.Substring(9).Trim(), out id) && id != _mPb) { _mPb = 0; Bind(id, 0); }
                _recall = No;
                _dockRetryAt = _tick + 600;
                _coast = No;
            }
            if (a == "patrol") { _recall = No; _dockRetryAt = _tick + 600; Note("Patrol"); }
            else if (a == "forget") { _mPb = 0; _mGrid = 0; _hasM = No; _hasBox = No; _hasPref = No; Note("Unbound"); }
            else if (a == "scan") { ScanBlocks(); Note("Rescanned"); }
            else HandoffCommand(a);
        }

        void GoDock()
        {
            FlightAi(No);
            ClearAllOverrides();
            LookOff();
            _ms = MsDocking;
            _dockRetryAt = _tick + 1800;
            HandoffCommand("dock");
        }
    }
}
