using System;
using System.Collections.Generic;
using Sandbox.ModAPI.Ingame;

namespace IngameScript
{
    partial class Program
    {
        // Launch: Dock Control turns the docked ship's Dock Pilot PB on through the connector and runs it with "launch".
        // A launch waits while its corridor is locked and holds the lock until Dock Pilot reports clear (or LaunchLockSec).
        const string PilotHeader = "[Dock Pilot:";
        readonly List<IMyProgrammableBlock> _pbs = new List<IMyProgrammableBlock>();
        readonly List<IMyBatteryBlock> _bats = new List<IMyBatteryBlock>();
        readonly List<IMyGasTank> _tanks = new List<IMyGasTank>();

        IMyProgrammableBlock FindPilot(IMyShipConnector other)
        {
            _pbs.Clear();
            GridTerminalSystem.GetBlocksOfType(_pbs, b => b.IsSameConstructAs(other) && b.CustomData.StartsWith(PilotHeader));
            return _pbs.Count > 0 ? _pbs[0] : null;
        }

        // Marks docked ships (name contains who, or all when empty) for launch. Docked ships unknown to the registry are added.
        int CmdLaunch(string who)
        {
            var n = 0;
            foreach (var c in _conns)
            {
                if (c.Cls() || c.NotConn() || c.OtherConnector == null) continue;
                var oc = c.OtherConnector;
                var pb = FindPilot(oc);
                if (pb == null) { _note = oc.CubeGrid.CustomName + ": no Dock Pilot"; continue; }
                if (!oc.CubeGrid.CustomName.Has(who)) continue;
                var s = GetShipMsg(pb.EntityId, oc.CubeGrid.EntityId);
                s.Bound = Yes;
                s.Grid = oc.CubeGrid.EntityId;
                s.Name = oc.CubeGrid.CustomName;
                if (s.Conn != c.EntityId) { s.Frame = No; s.Conn = c.EntityId; }
                if (s.Launching || s.WantLaunch) continue;
                s.State = DockMsg.StDocked;
                s.WantLaunch = Yes;
                EscortLaunched(s.Grid);
                n++;
            }
            _note = n > 0 ? "Launch: " + n + " ship(s)" : (_note.Length > 0 ? _note : "Nothing to launch");
            return n;
        }

        void TickLaunches()
        {
            foreach (var s in _ships)
            {
                if (s.WantLaunch && !s.Launching)
                {
                    var c = FindConn(s.Conn);
                    if (c == null || c.NotConn() || c.OtherConnector == null) { s.WantLaunch = No; continue; }
                    if (ApproachBusy(c, s)) continue;
                    var pb = FindPilot(c.OtherConnector);
                    if (pb == null) { s.WantLaunch = No; continue; }
                    if (!pb.Enabled) pb.Enabled = Yes;
                    CaptureFrame(s, c);
                    s.WantLaunch = No;
                    s.Launching = Yes;
                    s.Started = No;
                    s.LaunchAt = _tick;
                    s.State = DockMsg.StLaunch;
                    s.Seen = _tick;
                    _echoAt = 0;
                }
                if (!s.Launching) continue;
                if (!s.Started)
                {
                    var pb = GridTerminalSystem.GetBlockWithId(s.Pb) as IMyProgrammableBlock;
                    if (pb != null && pb.Enabled && pb.TryRun("launch")) s.Started = Yes;
                    else if (_tick - s.LaunchAt > 180)
                    {
                        s.Launching = No;
                        s.State = DockMsg.StDocked;
                        _note = s.Name + ": Dock Pilot did not start";
                    }
                }
                if (s.Launching && _tick - s.LaunchAt > _cfg.LaunchLock * 60) { s.Launching = No; s.State = DockMsg.StIdle; _echoAt = 0; }
            }
        }

        // Connector sharing for refuel: a waiting ship needs fuel, ships have waited 5 s and no connector is free
        // -> launch the fullest docked ship at or above ReadyPct (one at a time, by that ship's own entry).
        void TickShare()
        {
            if (_tick % 60 != 0) return;
            var waiting = No;
            var needFuel = No;
            foreach (var s in _ships)
            {
                if (DockRules.ShareBlockedByLaunch(s.Launching, s.WantLaunch)) return;
                if (Docking(s) && !s.Cleared && s.Queue >= 0 && _tick - s.Queue > 300)
                {
                    waiting = Yes;
                    var e = FindEscortGrid(s.Grid);
                    if (e != null && DockRules.NeedsFuel(e.Fuel, _cfg.FuelPct, Yes)) needFuel = Yes;
                }
            }
            if (!waiting || !DockRules.ShareAllowed(needFuel, FreeConnectors(), _cfg.Share)) return;
            IMyShipConnector best = null;
            var bestFill = _cfg.ReadyPct / 100.0;
            foreach (var c in _conns)
            {
                if (c.Cls() || c.NotConn() || c.OtherConnector == null || FindPilot(c.OtherConnector) == null) continue;
                var f = Fill(c.OtherConnector);
                if (f >= bestFill) { bestFill = f; best = c; }
            }
            if (best != null && LaunchOne(best) > 0) _note = "Sharing: " + _note;
        }

        // Launch one docked ship by its connector, not by a name match.
        int LaunchOne(IMyShipConnector c)
        {
            if (c == null || c.Cls() || c.NotConn() || c.OtherConnector == null) return 0;
            var oc = c.OtherConnector;
            var pb = FindPilot(oc);
            if (pb == null) { _note = oc.CubeGrid.CustomName + ": no Dock Pilot"; return 0; }
            var s = GetShipMsg(pb.EntityId, oc.CubeGrid.EntityId);
            s.Bound = Yes;
            s.Grid = oc.CubeGrid.EntityId;
            s.Name = oc.CubeGrid.CustomName;
            if (s.Conn != c.EntityId) { s.Frame = No; s.Conn = c.EntityId; }
            if (s.Launching || s.WantLaunch) return 0;
            s.State = DockMsg.StDocked;
            s.WantLaunch = Yes;
            EscortLaunched(s.Grid);
            _note = "Launch: 1 ship(s)";
            return 1;
        }

        // Lowest of battery charge and hydrogen fill on the docked ship (1 when it has neither).
        double Fill(IMyShipConnector other)
        {
            _bats.Clear();
            GridTerminalSystem.GetBlocksOfType(_bats, b => b.IsSameConstructAs(other));
            double cur = 0, max = 0, h = 0;
            foreach (var b in _bats) { cur += b.CurrentStoredPower; max += b.MaxStoredPower; }
            var fill = max > 0 ? cur / max : 1.0;
            _tanks.Clear();
            GridTerminalSystem.GetBlocksOfType(_tanks, t => t.IsSameConstructAs(other) && t.BlockDefinition.SubtypeName.Contains("Hydrogen"));
            foreach (var t in _tanks) h += t.FilledRatio;
            if (_tanks.Count > 0) fill = Math.Min(fill, h / _tanks.Count);
            _bats.Clear();
            _tanks.Clear();
            return fill;
        }
    }
}
