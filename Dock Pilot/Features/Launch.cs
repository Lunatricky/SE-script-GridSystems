using VRageMath;

namespace IngameScript
{
    partial class Program
    {
        // Launch (adapted from AMSW BeginUndock / TickUndocking): leave power mode, disconnect after a short warm-up,
        // back straight out along the connector axis past her box + hover clearance, then hand the ship back.
        // With a fresh beacon the axis and speed follow her connector; without one, her velocity at undock is carried on.
        void BeginUndock()
        {
            var ctrl = _blocks.Controller;
            var wc = _blocks.DockConnector;
            if (ctrl == null || wc == null) { _note = "Launch: missing " + _blocks.Missing; return; }
            _flight.ExitDockedPowerMode(_blocks);
            CaptureDockFrame();
            _undockFwd = ctrl.Wm().Forward;
            _undockUp = ctrl.Wm().Up;
            _undockStart = ctrl.Pos();
            _undockAxis = -GetDockOutwardDir();
            _uoVel = ctrl.Lv();
            _undockDist = _cfg.UndockDist;
            if (wc.IsConn() && wc.OtherConnector != null)
            {
                var mg = wc.OtherConnector.CubeGrid;
                Vector3D c, h;
                double r;
                GridGeom.ConstructBox(GridTerminalSystem, mg, mg, out c, out h, out r);
                _motherGridId = mg.EntityId;
                _undockDist = Max(_undockDist, BoxExtentAlong(_undockStart, _undockAxis, c, mg.WorldMatrix.Forward, mg.WorldMatrix.Up, h) + _blocks.Radius + _cfg.HoverClearance);
            }
            _undockWarm = 10;
            _note = "Launching";
            SetState(DockMsg.StLaunch);
        }

        void TickLaunch()
        {
            var ctrl = _blocks.Controller;
            var wc = _blocks.DockConnector;
            if (_undockWarm > 0)
            {
                _undockWarm--;
                if (_undockWarm == 0 && wc != null && wc.IsConn()) wc.Disconnect();
                return;
            }
            if (ctrl == null) { HandBack("launched", "L"); return; }
            var pos = ctrl.Pos();
            Vector3D origin, axis, vel;
            if (BeaconFresh(120) && _bcnConn != 0 && wc != null && !wc.Cls())
            {
                // Her dock point and our connector start together: measure and fly our connector.
                pos = wc.Pos();
                origin = EstimateMotherConnPos();
                axis = _bcnFwd;
                vel = ConnVel();
            }
            else
            {
                vel = _uoVel;
                origin = _undockStart + vel * ((_tick - _stTick - 10) / 60.0);
                axis = _undockAxis;
            }
            var backed = Dot(pos - origin, axis);
            var target = origin + axis * _undockDist;
            var cap = Dist(pos, target) + _blocks.Radius;
            ArmTravelSensor(axis, Min(50.0, cap));
            var blk = FindTravelObstacle(axis, cap);
            if (blk != null)
            {
                // Clear of the connector with rock ahead: the drone script steers around it.
                if (blk == TxVoxel && backed >= 4.0) { HandBack("launched", "L"); return; }
                _flight.FlyPointTo(_blocks, pos, pos, vel, 1.0, ctrl.Wm(), _undockFwd, _undockUp, Yes, 1.0, 2.0);
                _note = TxPathBlocked + blk + ")";
                return;
            }
            var spd = backed > 6.0 ? 6.5 : _cfg.InsideObbMaxSpeed;
            _flight.FlyPointTo(_blocks, pos, target, vel, spd, ctrl.Wm(), _undockFwd, _undockUp, Yes, 1.0, 2.0);
            _note = "Launching " + backed.F0() + "/" + _undockDist.F0() + " m";
            if (backed >= _undockDist - 2.0 || _tick - _stTick > 3600) HandBack("launched", "L");
        }
    }
}
