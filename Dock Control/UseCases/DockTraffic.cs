using System;
using Sandbox.ModAPI.Ingame;
using VRageMath;

namespace IngameScript
{
    partial class Program
    {
        // Traffic loop: requests -> grants (connector + corridor lock, else a waiting spot) -> beacons -> launches.
        // Ticks follow game time (TimeSinceLastRun), so timeouts hold while the PB idles at None.
        int _tick;

        void AdvanceClock()
        {
            var d = (int)Math.Round(Runtime.TimeSinceLastRun.TotalSeconds * 60.0);
            if (d <= 0) return;
            var p = Me.CubeGrid.WorldMatrix.Translation;
            if (d < 120) _estVel = (p - _prevPos) / (d / 60.0);
            _prevPos = p;
            _tick += d;
        }

        bool Docking(Ship s)
        {
            return s.Bound && s.State >= DockMsg.StRequest && s.State <= DockMsg.StFinal && _tick - s.Seen < _cfg.ShipTimeout * 60;
        }

        void TickTraffic(bool upd)
        {
            if (_tick >= _scanAt) ScanBlocks();
            if (_tick % 30 == 0 || !upd) TrackDocked();
            Expire();
            TickGrants();
            TickLaunches();
            TickShare();
            TickBeacons();
            TickEscorts();
            if (upd) _tx.Tick(IGC);
            if (_tick >= _echoAt) BuildEcho();
            var busy = _tx.HasActive;
            foreach (var s in _ships) if (Docking(s) || s.Launching || s.WantLaunch) busy = Yes;
            Runtime.UpdateFrequency = busy ? UpdateFrequency.Update1 : (_esc.Count > 0 ? UpdateFrequency.Update10 : UpdateFrequency.None);
        }

        // Connector state is the truth for docked ships (also catches a dock by hand or a Dock Pilot that went quiet).
        void TrackDocked()
        {
            for (var i = _ships.Count - 1; i >= 0; i--)
            {
                var s = _ships[i];
                var c = FindConnFor(s.Grid);
                if (c != null)
                {
                    if (s.Conn != c.EntityId) { s.Frame = No; s.Conn = c.EntityId; }
                    CaptureFrame(s, c);
                    if (!s.Launching && s.State != DockMsg.StDocked) { s.State = DockMsg.StDocked; s.Cleared = No; s.Queue = -1; _echoAt = 0; }
                }
                else if (DockRules.RemoveUndocked(s.State == DockMsg.StDocked, false, s.Launching)) { _ships.RemoveAt(i); _echoAt = 0; }
                else if (s.State == DockMsg.StDocked && !s.Launching) { s.State = DockMsg.StIdle; _echoAt = 0; }
            }
        }

        // Unbound offers are dropped after 10 s; a flying ship silent for ShipTimeoutSec loses its request and corridor lock.
        // A bound ship that is not docked and silent for EntryExpireSec is removed (its booking goes with it).
        void Expire()
        {
            for (var i = _ships.Count - 1; i >= 0; i--)
            {
                var s = _ships[i];
                if (!s.Bound && DockRules.ExpireUnbound(_tick - s.Seen)) { _ships.RemoveAt(i); continue; }
                if (DockRules.ExpireBound(s.Bound, s.State == DockMsg.StDocked, _tick - s.Seen, (int)(_cfg.EntryExpire * 60)))
                {
                    _ships.RemoveAt(i);
                    _echoAt = 0;
                    continue;
                }
                if (s.State >= DockMsg.StRequest && s.State <= DockMsg.StFinal && !Docking(s))
                {
                    s.State = DockMsg.StIdle;
                    s.Cleared = No;
                    s.Queue = -1;
                    s.BestDist = -1;
                    _echoAt = 0;
                }
            }
        }

        // Adapted from AMSM TickDockGrants: first come first served; a cleared ship loses its clearance when its connector
        // is gone, busy with another grid, or another ship sits in the corridor, and gets a free one or a waiting spot.
        void TickGrants()
        {
            foreach (var s in _ships) if (s.DeferGrant && s.DeferAt < _tick) s.DeferGrant = No;
            foreach (var s in _ships)
            {
                if (!Docking(s)) { s.Cleared = No; if (s.State != DockMsg.StLaunch) s.Queue = -1; continue; }
                if (s.Queue < 0) s.Queue = _tick;
                if (!s.Cleared) continue;
                var c = FindConn(s.Conn);
                var stolen = c == null || !c.IsWorking || c.ThrowOut
                    || (c.IsConn() && (c.OtherConnector == null || c.OtherConnector.CubeGrid.EntityId != s.Grid));
                if (stolen || ApproachPathBlocked(c, s)) { s.Cleared = No; s.BestDist = -1; continue; }
                var dist = Dist(s.Pos, c.Pos());
                if (DockRules.Closer(dist, s.BestDist, 5)) { s.BestDist = dist; s.CloseAt = _tick; }
                else if (DockRules.StuckBooking(_tick - s.CloseAt, (int)(_cfg.ClearProgress * 60)))
                {
                    s.Cleared = No;
                    s.BestDist = -1;
                    s.DeferGrant = Yes;
                    s.DeferAt = _tick;
                    s.Queue = _tick;
                    _echoAt = 0;
                }
            }
            for (var pass = 0; pass <= _conns.Count; pass++)
            {
                Ship best = null;
                foreach (var s in _ships)
                    if (Docking(s) && !s.Cleared && !s.DeferGrant && (best == null || s.Queue < best.Queue)) best = s;
                if (best == null) break;
                var conn = PickFreeConnector(best);
                if (conn == null) break;
                if (best.Conn != conn.EntityId) best.Frame = No;
                best.Conn = conn.EntityId;
                best.Cleared = Yes;
                best.BestDist = -1;
                best.CloseAt = _tick;
                _echoAt = 0;
            }
            foreach (var s in _ships)
            {
                if (!Docking(s)) continue;
                var slot = 0;
                if (!s.Cleared)
                {
                    slot = 1;
                    foreach (var o in _ships)
                        if (o != s && Docking(o) && !o.Cleared && (o.Queue < s.Queue || (o.Queue == s.Queue && o.Pb < s.Pb))) slot++;
                }
                s.Slot = slot;
                var conn = s.Cleared ? s.Conn : 0;
                if (s.SentConn != conn || s.SentSlot != slot || _tick - s.LastGrant >= 120) SendGrant(s);
            }
        }
    }
}
