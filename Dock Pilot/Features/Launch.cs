using Sandbox.ModAPI.Ingame;
using VRageMath;

namespace IngameScript
{
    partial class Program
    {
        // Launch, ported from AMSW BeginUndock / BeginUndockTrack / UpdateUndockFrame / TickUndocking: leave power mode,
        // disconnect after a 10-tick warm-up, back straight out along the connector axis to max(UndockDist, her box extent
        // + radius + HoverClearance), then hand the ship back. The undock frame (dock point, axis, our facing) is stored in
        // her dock frame and carried with her velocity and turn rate, corrected by every beacon for the dock just left,
        // so a turning carrier swings the exit path with her.
        bool _undockTrack, _undockWasConn, _uoHasCenter;
        int _uoBcnTick, _uoTick;
        Vector3D _uoVel, _uoAng, _uoCenter, _uoMUp, _uoAnchor, _uoStart, _uoAxis, _uoFwd, _uoUp, _lObbF = VFw, _lObbU = VUp, _lObbH;

        bool UndockDockConnected(IMyShipConnector c) { return c != null && !c.Cls() && c.IsConn() && c.OtherConnector != null; }

        // Her box while we are still connected (her construct via the connector).
        void SampleMotherBox()
        {
            var wc = _blocks.DockConnector;
            if (!UndockDockConnected(wc)) return;
            var mg = wc.OtherConnector.CubeGrid;
            double r;
            GridGeom.ConstructBox(GridTerminalSystem, mg, mg, out _uoCenter, out _lObbH, out r);
            _lObbF = mg.WorldMatrix.Forward;
            _lObbU = mg.WorldMatrix.Up;
            _uoHasCenter = Yes;
            _motherGridId = mg.EntityId;
        }

        void BeginUndock()
        {
            var ctrl = _blocks.Controller;
            var wc = _blocks.DockConnector;
            if (ctrl == null || wc == null) { _note = "Launch: missing " + _blocks.Missing; return; }
            if (OverrideOwn.ClearOnLaunch()) ClearConstructOverrides();
            _flight.ExitDockedPowerMode(_blocks);
            CaptureDockFrame();
            _undockFwd = ctrl.Wm().Forward;
            _undockUp = ctrl.Wm().Up;
            _undockStart = ctrl.Pos();
            _undockAxis = -GetDockOutwardDir();
            _uoHasCenter = No;
            SampleMotherBox();
            _undockDist = _cfg.UndockDist;
            if (_uoHasCenter) _undockDist = Max(_undockDist, BoxExtentAlong(_undockStart, _undockAxis, _uoCenter, _lObbF, _lObbU, _lObbH) + _blocks.ConnFront() + _cfg.HoverClearance);
            BeginUndockTrack();
            _undockWarm = 10;
            _note = "Launching";
            SetState(DockMsg.StLaunch);
        }

        // Her up perpendicular to the undock axis: from her docked connector when known, else our own up.
        Vector3D UndockMotherUp()
        {
            var up = _undockUp;
            var wc = _blocks.DockConnector;
            if (_hasDockFrame && UndockDockConnected(wc))
            {
                var mc = wc.OtherConnector;
                up = GetCardinalAxis(mc.Wm(), SnapToPerpCardinalAxis(mc.Wm(), GetDockAlignMatrix().Up, SnapToCardinalAxis(mc.Wm(), _undockAxis)));
            }
            up = up - _undockAxis * Dot(up, _undockAxis);
            if (up.Lsq() < 1e-4) up = _undockFwd - _undockAxis * Dot(_undockFwd, _undockAxis);
            if (up.Lsq() < 1e-4) up = Crs(_undockAxis, Vector3D.Right);
            if (up.Lsq() < 1e-4) up = Crs(_undockAxis, VUp);
            return Nrm(up);
        }

        void BeginUndockTrack()
        {
            _undockTrack = Yes;
            _uoBcnTick = _tick;
            _uoTick = _tick;
            _uoVel = _uoAng = Zero;
            var ctrl = _blocks.Controller;
            if (ctrl != null && !ctrl.Cls()) { var v = ctrl.GetShipVelocities(); _uoVel = v.LinearVelocity; _uoAng = v.AngularVelocity; }
            _undockWasConn = UndockDockConnected(_blocks.DockConnector);
            _uoMUp = UndockMotherUp();
            if (_undockWasConn) SampleDockedUndockFrame();
            else
            {
                _uoAnchor = _blocks.DockConnector != null && !_blocks.DockConnector.Cls() ? _blocks.DockConnector.Pos() : _undockStart;
                StoreUndockLocal();
            }
        }

        // Still docked: we move with her, so read the frame straight from the dock.
        void SampleDockedUndockFrame()
        {
            var wc = _blocks.DockConnector;
            var ctrl = _blocks.Controller;
            _undockStart = ctrl != null ? ctrl.Pos() : Me.Pos();
            _undockAxis = -GetDockOutwardDir();
            if (ctrl != null)
            {
                _undockFwd = ctrl.Wm().Forward;
                _undockUp = ctrl.Wm().Up;
                var v = ctrl.GetShipVelocities();
                _uoVel = v.LinearVelocity;
                _uoAng = v.AngularVelocity;
            }
            _uoMUp = UndockMotherUp();
            _uoAnchor = wc.Pos();
            if (_hasBeacon && _bcnHasMotherBounds && _bcnTick > _uoBcnTick) { _uoCenter = EstimateMotherCenter(); _uoHasCenter = Yes; }
            else SampleMotherBox();
            _uoTick = _tick;
        }

        void StoreUndockLocal()
        {
            var inv = MatrixD.Transpose(MatrixD.CreateWorld(Zero, _undockAxis, _uoMUp));
            _uoStart = Vector3D.TransformNormal(_undockStart - _uoAnchor, inv);
            _uoAxis = Vector3D.TransformNormal(_undockAxis, inv);
            _uoFwd = Vector3D.TransformNormal(_undockFwd, inv);
            _uoUp = Vector3D.TransformNormal(_undockUp, inv);
            _uoTick = _tick;
        }

        Vector3D RotateByAngVel(Vector3D v, Vector3D angVel, double dt)
        {
            var w = angVel.Len();
            if (w < 1e-6 || dt <= 0.0) return v;
            return Vector3D.TransformNormal(v, MatrixD.CreateFromAxisAngle(angVel / w, w * dt));
        }

        // Released: carry the dock point and axes with her velocity and turn, corrected by each new beacon.
        void UpdateUndockFrame()
        {
            if (!_undockTrack) return;
            if (UndockDockConnected(_blocks.DockConnector)) { _undockWasConn = Yes; SampleDockedUndockFrame(); return; }
            if (_undockWasConn)
            {
                _undockWasConn = No;
                if (_uoMUp.Lsq() < 0.5) _uoMUp = UndockMotherUp();
                StoreUndockLocal();
            }
            var dt = (_tick - _uoTick) / 60.0;
            if (dt > 0.0)
            {
                var anchorVel = _uoVel;
                if (_uoHasCenter) anchorVel += Crs(_uoAng, _uoAnchor - _uoCenter);
                _uoAnchor += anchorVel * dt;
                if (_uoHasCenter) _uoCenter += _uoVel * dt;
                _undockAxis = Nrm(RotateByAngVel(_undockAxis, _uoAng, dt));
                _uoMUp = RotateByAngVel(_uoMUp, _uoAng, dt);
                _uoMUp = Nrm(_uoMUp - _undockAxis * Dot(_uoMUp, _undockAxis));
                _uoTick = _tick;
                RebuildUndockWorld();
            }
            if (_hasBeacon && _bcnTick > _uoBcnTick && (_tick - _bcnTick) < 180)
            {
                _uoBcnTick = _bcnTick;
                var age = Clamp((_tick - _bcnTick) / 60.0, 0.0, 2.5);
                var anc = EstimateMotherConnPos();
                if (_bcnHasMotherBounds)
                {
                    var c = EstimateMotherCenter();
                    anc = c + RotateByAngVel(_bcnPos - _bcnMotherCenter, _uoAng, age);
                    _uoCenter = c;
                    _uoHasCenter = Yes;
                }
                // Only a beacon for the dock just left may move the path (she may already offer that connector to someone else).
                var sameDock = Dist(anc, _uoAnchor) < 4.0 && Dot(_bcnFwd, _undockAxis) > 0.9;
                if (sameDock) _uoAnchor = anc;
                _uoVel = _bcnVel;
                if (_bcnAngSpeed < 1e-3) _uoAng = Zero;
                else if (_uoAng.Len() > 1e-4) _uoAng = Nrm(_uoAng) * _bcnAngSpeed;
                if (sameDock && _bcnFwd.Lsq() > 0.5 && _bcnUp.Lsq() > 0.5)
                {
                    var nf = Nrm(_bcnFwd);
                    var nu = _bcnUp - nf * Dot(_bcnUp, nf);
                    if (nu.Lsq() > 1e-4) { _undockAxis = nf; _uoMUp = Nrm(nu); }
                }
                RebuildUndockWorld();
            }
        }

        void RebuildUndockWorld()
        {
            var basis = MatrixD.CreateWorld(Zero, _undockAxis, _uoMUp);
            _undockStart = _uoAnchor + Vector3D.TransformNormal(_uoStart, basis);
            _undockAxis = Nrm(Vector3D.TransformNormal(_uoAxis, basis));
            _undockFwd = Nrm(Vector3D.TransformNormal(_uoFwd, basis));
            _undockUp = Nrm(Vector3D.TransformNormal(_uoUp, basis));
        }

        // Velocity of a point fixed to her at world position p.
        Vector3D UndockMotherVelAt(Vector3D p)
        {
            if (!_undockTrack) return Zero;
            var v = _uoVel;
            if (_uoHasCenter) v += Crs(_uoAng, p - _uoCenter);
            return v;
        }

        void TickLaunch()
        {
            var ctrl = _blocks.Controller;
            var wc = _blocks.DockConnector;
            if (_undockWarm > 0)
            {
                _undockWarm--;
                if (_undockWarm == 0 && wc != null && wc.IsConn()) wc.Disconnect();
                UpdateUndockFrame();
                return;
            }
            if (ctrl == null) { HandBack("launched", "L"); return; }
            UpdateUndockFrame();
            var target = _undockStart + _undockAxis * _undockDist;
            var pos = ctrl.Pos();
            var backed = Dot(pos - _undockStart, _undockAxis);
            var cap = Dist(pos, target) + _blocks.Half(target - pos);
            ArmTravelSensor(_undockAxis, Min(50.0, cap));
            var blk = FindTravelObstacle(_undockAxis, cap);
            if (blk != null)
            {
                if (blk == TxVoxel) _lastClusterRockTick = _tick;
                // Clear of the connector with rock ahead: the drone script steers around it.
                if (blk == TxVoxel && backed >= 4.0) { _undockTrack = No; HandBack("launched", "L"); return; }
                _flight.FlyPointTo(_blocks, pos, pos, UndockMotherVelAt(pos), 1.0, ctrl.Wm(), _undockFwd, _undockUp, Yes, 1.0, 2.0);
                _note = TxPathBlocked + blk + ")";
                return;
            }
            var spd = backed > 6.0 ? 6.5 : _cfg.InsideObbMaxSpeed;
            var inBox = _bcnHasObb && BeaconFresh(180)
                ? IsInsideMotherObb(pos, EstimateMotherCenter(), Yes, _bcnObbF, _bcnObbU, _bcnObbH)
                : IsInsideMotherObb(pos, _uoCenter, _uoHasCenter, _lObbF, _lObbU, _lObbH);
            if (inBox) spd = Min(spd, _cfg.InsideObbMaxSpeed);
            _flight.FlyPointTo(_blocks, pos, target, UndockMotherVelAt(target), spd, ctrl.Wm(), _undockFwd, _undockUp, Yes, 1.0, 2.0);
            _note = "Launching " + backed.F0() + "/" + _undockDist.F0() + " m";
            if (Dist(pos, target) < 2.0 || _tick - _stTick > 3600) { _undockTrack = No; HandBack("launched", "L"); }
        }
    }
}
