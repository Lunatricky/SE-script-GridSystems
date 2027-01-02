using System.Collections.Generic;
using Sandbox.ModAPI.Ingame;

namespace IngameScript
{
    partial class Program
    {
        // Hand-off to Dock Pilot (same ship). "dock": turn Dock Pilot on and run it with "dock"; it flies until it hands
        // the ship back with "launched" (after a launch) or "dockfail", or turns this PB off once docked.
        // Watchdog: while Dock Pilot holds the ship its heartbeat (DPHB unicast) must arrive; 10 s quiet -> take the ship
        // back (Dock Pilot off, overrides cleared, dampeners on).
        const string PilotHeader = "[Dock Pilot:";
        const double PilotQuietSec = 10;
        readonly List<IMyProgrammableBlock> _pbs = new List<IMyProgrammableBlock>();
        readonly List<IMyThrust> _thr = new List<IMyThrust>();
        readonly List<IMyGyro> _gyr = new List<IMyGyro>();
        readonly List<IMyShipController> _sc = new List<IMyShipController>();
        IMyProgrammableBlock _pilot;
        bool _handed, _started, _yieldCleared;
        double _quiet;
        string _handNote = "";

        IMyProgrammableBlock FindPilot()
        {
            _pbs.Clear();
            GridTerminalSystem.GetBlocksOfType(_pbs, b => b != Me && b.IsSameConstructAs(Me) && b.CustomData.StartsWith(PilotHeader));
            var p = _pbs.Count > 0 ? _pbs[0] : null;
            _pbs.Clear();
            return p;
        }

        void HandoffCommand(string arg)
        {
            var a = arg.Trim().ToLowerInvariant();
            if (a == "dock")
            {
                _pilot = FindPilot();
                if (_pilot == null) { Note("No Dock Pilot PB on this ship"); return; }
                if (!_pilot.Enabled) _pilot.Enabled = true;
                _handed = true;
                _started = false;
                _quiet = 0;
                _yieldCleared = false;
                ClearAllOverrides();
                _yieldCleared = true;
                Note("Docking: Dock Pilot flies");
            }
            else if (a.StartsWith("launched"))
            {
                _handed = false;
                _pilotDocking = false;
                if (ReturnClear.OnLaunched(a)) ClearAllOverrides();
                Note("Launched: back in control");
            }
            else if (a == "dockfail")
            {
                _handed = false;
                _pilotDocking = false;
                if (ReturnClear.OnDockfail(a)) ClearAllOverrides();
                Note("Dock failed: back in control");
            }
        }

        void TickHandoff(bool timed)
        {
            if (!_handed && _pilotDocking)
            {
                if (_pilot == null) _pilot = FindPilot();
                if (_pilot != null && !_pilot.Closed && _pilot.Enabled)
                {
                    _handed = true;
                    _started = true;
                    _quiet = 0;
                    _yieldCleared = false;
                    Note("Docking: Dock Pilot flies");
                }
            }
            if (!_handed) return;
            if (!_yieldCleared) { ClearAllOverrides(); FlightAi(No); _yieldCleared = true; }
            if (!_started && _pilot != null && !_pilot.Closed && _pilot.Enabled && _pilot.TryRun("dock")) _started = true;
            // Capped: after this PB was off (docked), the first run must not count the whole off time.
            if (timed) _quiet += System.Math.Min(Runtime.TimeSinceLastRun.TotalSeconds, 2.0);
            if (_quiet > PilotQuietSec || _pilot == null || _pilot.Closed) TakeBack();
        }

        // Dock Pilot heartbeat (DPHB unicast, read in Comms).
        void PilotHeard() { _quiet = 0; _started = true; }

        void TakeBack()
        {
            _handed = false;
            _pilotDocking = false;
            _yieldCleared = false;
            if (_pilot != null && !_pilot.Closed && _pilot.Enabled) _pilot.Enabled = false;
            GridTerminalSystem.GetBlocksOfType(_thr, b => b.IsSameConstructAs(Me));
            foreach (var t in _thr) if (t.ThrustOverride > 0) t.ThrustOverride = 0;
            GridTerminalSystem.GetBlocksOfType(_gyr, b => b.IsSameConstructAs(Me));
            foreach (var g in _gyr) if (g.GyroOverride) g.GyroOverride = false;
            GridTerminalSystem.GetBlocksOfType(_sc, b => b.IsSameConstructAs(Me) && b.CanControlShip);
            foreach (var c in _sc) if (!c.DampenersOverride) c.DampenersOverride = true;
            _thr.Clear(); _gyr.Clear(); _sc.Clear();
            Note("Dock Pilot quiet: back in control");
        }

        void Note(string s)
        {
            _handNote = s;
        }
    }
}
