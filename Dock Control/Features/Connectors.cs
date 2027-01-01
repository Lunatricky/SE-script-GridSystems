using System;
using System.Collections.Generic;
using Sandbox.ModAPI.Ingame;
using VRageMath;

namespace IngameScript
{
    partial class Program
    {
        // Connectors and corridor locks (adapted from AMSM MiningCoord.cs / DockBeacon.cs).
        readonly List<IMyShipConnector> _conns = new List<IMyShipConnector>();
        readonly List<IMyShipController> _ctrls = new List<IMyShipController>();
        IMyShipController _ctrl;
        int _scanAt;

        void ScanBlocks()
        {
            _conns.Clear();
            GridTerminalSystem.GetBlocksOfType(_conns, c => c.IsSameConstructAs(Me) && !c.ThrowOut
                && c.CustomName.IndexOf("[NoDock]", StringComparison.OrdinalIgnoreCase) < 0 && c.CustomName.Has(_cfg.ConnTag));
            _ctrls.Clear();
            GridTerminalSystem.GetBlocksOfType(_ctrls, c => c.IsSameConstructAs(Me) && c.CanControlShip);
            _ctrl = null;
            foreach (var c in _ctrls) if (_ctrl == null || c.IsMainCockpit) _ctrl = c;
            _ctrls.Clear();
            _boxAt = -1;
            _scanAt = _tick + 600;
        }

        IMyShipConnector FindConn(long id)
        {
            if (id == 0) return null;
            foreach (var c in _conns) if (c.EntityId == id && !c.Cls()) return c;
            return null;
        }

        // The mother connector holding this grid, or null.
        IMyShipConnector FindConnFor(long grid)
        {
            foreach (var c in _conns)
                if (!c.Cls() && c.IsConn() && c.OtherConnector != null && c.OtherConnector.CubeGrid.EntityId == grid) return c;
            return null;
        }

        Vector3D Approach(IMyShipConnector c, Ship s)
        {
            var axis = (s != null && s.Frame && s.Conn == c.EntityId) ? s.Axis : GuessDefaultConnectorAxis(c);
            return GetCardinalAxis(c.Wm(), axis);
        }

        bool ConnectorFree(IMyShipConnector c, Ship self)
        {
            if (c == null || c.Cls() || !c.IsWorking || c.ThrowOut || c.IsConn()) return No;
            foreach (var s in _ships)
                if (s != self && (s.Cleared || s.Launching) && s.Conn == c.EntityId) return No;
            return Yes;
        }

        // Corridor lock: a lane is busy while any other cleared (docking) or launching ship uses this connector or one
        // facing within ~44 degrees of it (AMSM ApproachBusy).
        bool ApproachBusy(IMyShipConnector c, Ship self)
        {
            var dir = Approach(c, null);
            foreach (var s in _ships)
            {
                if (s == self || !(s.Cleared || s.Launching)) continue;
                var o = FindConn(s.Conn);
                if (o == null) continue;
                if (o.EntityId == c.EntityId || Dot(dir, Approach(o, s)) > 0.72) return Yes;
            }
            return No;
        }

        // Another ship (last reported position, carried forward) inside this connector's approach corridor (AMSM ApproachPathBlocked).
        bool ApproachPathBlocked(IMyShipConnector c, Ship incoming)
        {
            if (c == null || c.Cls()) return No;
            var dir = Approach(c, null);
            var connPos = c.Pos();
            MotherBox();
            // Per axis: the incoming ship's full length along the connector axis, its width/height across the lane (roll
            // matched to the connector's up), and each other ship's half-size toward/along the lane.
            var ch = CH(incoming);
            var length = GridGeom.ClearAlong(_wm, _boxC, _boxH, connPos, dir, _cfg.Margin) + 2 * ch.Z + _cfg.Hover + 5.0;
            Vector3D dp, df, du;
            ResolvePose(incoming, c, out dp, out df, out du);
            var lr = Vector3D.Cross(dir, du);
            foreach (var o in _ships)
            {
                if (o == incoming || o.Grid == incoming.Grid || o.State == DockMsg.StDocked || _tick - o.Seen > 240) continue;
                var age = Math.Min(Math.Max((_tick - o.Seen) / 60.0, 0.0), 2.5);
                var rel = o.Pos + o.Vel * age - connPos;
                var along = Dot(rel, dir);
                var oh = ShipHalf(o, dir);
                if (along < -(oh + 2.0) || along > length + oh) continue;
                var lv = rel - dir * along;
                var ll = lv.Len();
                var inc = ll > 0.01 ? ch.X * Math.Abs(Dot(lv / ll, lr)) + ch.Y * Math.Abs(Dot(lv / ll, du)) : Math.Max(ch.X, ch.Y);
                if (ll < inc + ShipHalf(o, lv) + 3.0) return Yes;
            }
            return No;
        }

        bool ConnectorReady(IMyShipConnector c, Ship s)
        {
            return ConnectorFree(c, s) && !ApproachBusy(c, s) && !ApproachPathBlocked(c, s);
        }

        IMyShipConnector PickFreeConnector(Ship s)
        {
            var prefer = FindConn(s.Conn);
            if (prefer != null && ConnectorReady(prefer, s)) return prefer;
            foreach (var c in _conns) if (ConnectorReady(c, s)) return c;
            return null;
        }

        int FreeConnectors()
        {
            var n = 0;
            foreach (var c in _conns) if (ConnectorFree(c, null)) n++;
            return n;
        }

        // Docked frame: the real approach axis and dock point offset in the connector's axes (AMSM CaptureMotherDockFrame).
        bool CaptureFrame(Ship s, IMyShipConnector conn)
        {
            if (conn.NotConn() || conn.OtherConnector == null) return No;
            var rawOut = conn.OtherConnector.Pos() - conn.Pos();
            if (rawOut.Lsq() < 0.0025) return No;
            var wm = conn.Wm();
            var axis = SnapToCardinalAxis(wm, rawOut);
            var lx = Dot(rawOut, wm.Right);
            var ly = Dot(rawOut, wm.Up);
            var lz = Dot(rawOut, wm.Backward);
            var changed = !s.Frame || s.Axis != axis || Math.Abs(s.OX - lx) > 0.02 || Math.Abs(s.OY - ly) > 0.02 || Math.Abs(s.OZ - lz) > 0.02;
            s.Frame = Yes; s.Axis = axis; s.OX = lx; s.OY = ly; s.OZ = lz;
            return changed;
        }

        void ResolvePose(Ship s, IMyShipConnector conn, out Vector3D dockPos, out Vector3D fwd, out Vector3D up)
        {
            if (conn.IsConn() && conn.OtherConnector != null && conn.OtherConnector.CubeGrid.EntityId == s.Grid) CaptureFrame(s, conn);
            var wm = conn.Wm();
            var frame = s.Frame && s.Conn == conn.EntityId;
            var axis = frame ? s.Axis : GuessDefaultConnectorAxis(conn);
            fwd = GetCardinalAxis(wm, axis);
            up = GetCardinalAxis(wm, GetPerpCardinalAxisIndex(axis));
            dockPos = frame ? conn.Pos() + wm.Right * s.OX + wm.Up * s.OY + wm.Backward * s.OZ : conn.Pos() + fwd * 0.30;
        }

        // Mother box (this ship and its mechanical subgrids, in this grid's axes); the local centre is refreshed every 5 s.
        Vector3D _boxC, _boxH, _boxLocal;
        double _boxR;
        MatrixD _wm;
        int _boxAt = -1, _boxTick = -1;

        void MotherBox()
        {
            if (_boxTick == _tick) return;
            _boxTick = _tick;
            _wm = Me.CubeGrid.WorldMatrix;
            if (_boxAt < 0 || _tick - _boxAt > 300)
            {
                _boxAt = _tick;
                GridGeom.ConstructBox(GridTerminalSystem, Me.CubeGrid, Me.CubeGrid, out _boxC, out _boxH, out _boxR);
                _boxLocal = Vector3D.TransformNormal(_boxC - _wm.Translation, MatrixD.Transpose(_wm));
            }
            _boxC = Vector3D.Transform(_boxLocal, _wm);
        }
    }
}
