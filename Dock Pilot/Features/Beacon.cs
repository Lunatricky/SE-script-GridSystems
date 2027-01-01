using VRageMath;

namespace IngameScript
{
    partial class Program
    {
        // Beacon estimate and dock gates, copied from AMSW DockingOps.cs (same numbers, same lessons).
        void OnDockBeaconReceived(
            Vector3D pos, Vector3D fwd, Vector3D up, Vector3D vel, double angSpeed, int ready,
            bool hasBounds, Vector3D motherCenter, double motherRadius, double clearDist,
            bool hasObb, Vector3D obbF, Vector3D obbU, Vector3D obbH)
        {
            if (_hasBeacon)
            {
                var dt = (_tick - _bcnTick) / 60.0;
                if (dt > 0.05 && dt < 10.0)
                {
                    _beaconJumpErr = Dist(pos, EstimateMotherConnPos());
                    // Beacon velocity is the hull's (centre of mass). Connector accel = hull accel + w^2 r + dw/dt r, running average.
                    var r = hasBounds ? Dist(pos, motherCenter) : 0.0;
                    var aV = (vel - _bcnVel) / dt;
                    _mAcc = (_mAcc + aV.Len() + (angSpeed * angSpeed + Abs(angSpeed - _bcnAngSpeed) / dt) * r) * 0.5;
                    _mAccV = (_mAccV + aV) * 0.5;
                    // Rotation share of the connector velocity: measured travel minus the hull's, capped at |w| r.
                    var rv = (pos - _bcnPos) / dt - (vel + _bcnVel) * 0.5;
                    var rc = angSpeed * r * 1.2;
                    _bcnRotVel = rv.Len() > rc ? rv * (rc / rv.Len()) : rv;
                }
            }
            else
            {
                _beaconJumpErr = _mAcc = 0;
                _mAccV = _bcnRotVel = Zero;
            }
            _bcnPos = pos;
            _bcnFwd = fwd.Lsq() > 0.01 ? Nrm(fwd) : VFw;
            _bcnUp = up.Lsq() > 0.01 ? Nrm(up) : VUp;
            _bcnVel = vel;
            _bcnAngSpeed = angSpeed;
            _bcnReady = ready;
            _bcnHasMotherBounds = hasBounds;
            _bcnMotherCenter = hasBounds ? motherCenter : pos;
            _bcnMotherRadius = hasBounds ? motherRadius : 0.0;
            _bcnClearDist = clearDist;
            _bcnHasObb = hasObb;
            _bcnObbF = obbF;
            _bcnObbU = obbU;
            _bcnObbH = obbH;
            _bcnTick = _tick;
            _hasBeacon = Yes;
        }

        bool BeaconFresh(int ticks) { return _hasBeacon && _tick - _bcnTick < ticks; }

        Vector3D EstimateMotherConnPos()
        {
            var dt = BcnDt();
            return _bcnPos + (_bcnVel + _bcnRotVel + _mAccV * (Min(dt, 1.5) * 0.5)) * dt;
        }

        Vector3D EstimateMotherCenter()
        {
            var dt = BcnDt();
            return _bcnMotherCenter + (_bcnVel + _mAccV * (Min(dt, 1.5) * 0.5)) * dt;
        }

        Vector3D ConnVel() { return _bcnVel + _bcnRotVel + _mAccV * Min(BcnDt(), 1.5); }
        double BcnDt() { return Clamp((_tick - _bcnTick) / 60.0, 0.0, 2.5); }

        // 2 = retreat to the shadow point, 1 = hold station, 0 = go.
        int MotherDockState(out string why)
        {
            why = "";
            if (!_hasBeacon || _tick - _bcnTick > 192) { why = "Beacon stale"; return 2; }
            if (_bcnReady == 0) { why = "Connector busy"; return 2; }
            if (_bcnVel.Len() > _cfg.SpeedLimit - 5.0) { why = "Mother at top speed"; return 2; }
            var aOk = _flight.SafeBrakeAccel(_blocks) * _cfg.DockAccelPct * 0.01;
            if (_mAcc > aOk) { why = "Mother accelerating"; return 2; }
            if (_mAcc > aOk * 0.5 || _beaconJumpErr > _cfg.MaxBeaconJump) { why = "Mother maneuvering"; return 1; }
            return 0;
        }

        bool InDockCone(Vector3D connPos, Vector3D estConn)
        {
            var rel = connPos - estConn;
            var a = Dot(rel, _bcnFwd);
            return (rel - _bcnFwd * a).Len() <= 3.5 + Max(0.0, a) * 0.364;
        }

        bool TryDirectDock(Vector3D connPos, Vector3D estConn)
        {
            var al = Dot(connPos - estConn, _bcnFwd);
            if (!InDockCone(connPos, estConn) || al < 1.0 || al > 150.0
                || (_blocks.Controller.Lv() - ConnVel()).Len() > Max(3.0, al * 0.15) || _flight.LastAlignErrRad > 0.2) return No;
            var c = EstimateMotherCenter();
            var hp = ComputeHighApproachPoint(estConn, c);
            if (al > Dist(hp, estConn) + 5.0 && _bcnHasObb
                && SegmentHitsBox(connPos, hp, c, _bcnObbF, _bcnObbU, _bcnObbH + _blocks.Grow(_bcnObbF, _bcnObbU, 0))) return No;
            _note = "Direct dock";
            SetState(DockMsg.StFinal);
            return Yes;
        }

        // Her box grown per axis by our hull's half width/height/length along her axes, plus HullMargin.
        Vector3D HullInflate(Vector3D f, Vector3D u) { return _blocks.Grow(f, u, _cfg.HullMargin); }

        bool IsInsideMotherObb(Vector3D pos, Vector3D center, bool hasObb, Vector3D f, Vector3D u, Vector3D h)
        {
            return hasObb && IsInsideBox(pos, center, f, u, h + HullInflate(f, u));
        }

        double ComputeHoverDist(Vector3D conn, Vector3D axis, Vector3D center, bool hasObb, Vector3D f, Vector3D u, Vector3D h)
        {
            if (hasObb) return BoxExtentAlong(conn, axis, center, f, u, h) + _blocks.ConnFront() + _cfg.HoverClearance;
            return Max(_cfg.ApproachDist, _blocks.ConnFront() + 15.0);
        }

        Vector3D ComputeHighApproachPoint(Vector3D estConn, Vector3D estMotherCenter)
        {
            return estConn + _bcnFwd * ComputeHoverDist(estConn, _bcnFwd, estMotherCenter, _bcnHasObb, _bcnObbF, _bcnObbU, _bcnObbH);
        }

        // Retreat point: hover clearance plus our stopping distance at her speed plus her turn, clamped.
        Vector3D ComputeShadowApproachPoint(Vector3D estConn, Vector3D estMotherCenter, out double clearance)
        {
            var aMin = Max(0.5, _flight.SafeBrakeAccel(_blocks));
            var vMother = _bcnVel.Len();
            var stopMargin = (vMother * vMother) / (2.0 * aMin) + vMother * 1.5;
            var lever = _bcnHasMotherBounds ? Max(10.0, _bcnMotherRadius) : 30.0;
            var turnMargin = _bcnAngSpeed * lever * 2.5;
            clearance = Clamp(_cfg.HoverClearance + stopMargin + turnMargin, _cfg.ShadowMin, _cfg.ShadowMax);
            double dist;
            if (_bcnHasObb)
                dist = BoxExtentAlong(estConn, _bcnFwd, estMotherCenter, _bcnObbF, _bcnObbU, _bcnObbH) + _blocks.ConnFront() + clearance;
            else
                dist = Max(ComputeHoverDist(estConn, _bcnFwd, estMotherCenter, No, _bcnObbF, _bcnObbU, _bcnObbH), _blocks.ConnFront() + clearance);
            return estConn + _bcnFwd * dist;
        }
    }
}
