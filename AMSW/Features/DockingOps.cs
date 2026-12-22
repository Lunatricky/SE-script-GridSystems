using System;
using Sandbox.ModAPI.Ingame;
using VRageMath;

namespace IngameScript
{
    partial class Program
    {
        bool _hasBeacon;
        Vector3D _bcnPos;
        Vector3D _bcnFwd;
        Vector3D _bcnUp;
        Vector3D _bcnVel;
        double _bcnAngSpeed;
        int _bcnReady;
        int _bcnTick;

        bool _bcnHasMotherBounds;
        Vector3D _bcnMotherCenter;
        double _bcnMotherRadius;
        double _bcnClearDist;
        bool _bcnHasObb;
        Vector3D _bcnObbF, _bcnObbU, _bcnObbH;

        double _motherLinAccel;
        double _beaconJumpErr;
        int _dockStableTicks;
        int _lastDockReqTick;
        string _dockNote = "";

        bool _hasWorkerDockFrame;
        int _workerDockAxis;
        int _workerDockUpAxis = 2;

        bool CaptureWorkerDockFrame()
        {
            IMyShipConnector wc = _blocks.DockConnector;
            if (wc == null || wc.Closed) return false;
            if (wc.Status != MyShipConnectorStatus.Connected || wc.OtherConnector == null) return false;

            IMyShipConnector mc = wc.OtherConnector;
            Vector3D toMother = mc.GetPosition() - wc.GetPosition();
            if (toMother.LengthSquared() < 0.0025) return false;

            int wAxis = AmsProtocol.SnapToCardinalAxis(wc.WorldMatrix, toMother);
            int mAxis = AmsProtocol.SnapToCardinalAxis(mc.WorldMatrix, -toMother);
            int mUpAxis = AmsProtocol.GetPerpCardinalAxisIndex(mAxis);
            Vector3D mUpWorld = AmsProtocol.GetCardinalAxis(mc.WorldMatrix, mUpAxis);
            int wUpAxis = AmsProtocol.SnapToPerpCardinalAxis(wc.WorldMatrix, mUpWorld, wAxis);

            bool changed = !_hasWorkerDockFrame || _workerDockAxis != wAxis || _workerDockUpAxis != wUpAxis;
            _hasWorkerDockFrame = true;
            _workerDockAxis = wAxis;
            _workerDockUpAxis = wUpAxis;
            return changed;
        }

        Vector3D GetWorkerDockOutwardDir()
        {
            IMyShipConnector wc = _blocks.DockConnector;
            if (wc == null || wc.Closed) return Vector3D.Forward;
            int axis = _hasWorkerDockFrame ? _workerDockAxis : AmsProtocol.GuessDefaultConnectorAxis(wc);
            return AmsProtocol.GetCardinalAxis(wc.WorldMatrix, axis);
        }

        MatrixD GetWorkerDockAlignMatrix()
        {
            IMyShipConnector wc = _blocks.DockConnector;
            if (wc == null || wc.Closed) return _blocks.Controller.WorldMatrix;
            int axis = _hasWorkerDockFrame ? _workerDockAxis : AmsProtocol.GuessDefaultConnectorAxis(wc);
            int upAxis = _hasWorkerDockFrame ? _workerDockUpAxis : AmsProtocol.GetPerpCardinalAxisIndex(axis);
            return AmsProtocol.BuildAlignedMatrix(wc.WorldMatrix, axis, upAxis);
        }

        void BeginRequestDock()
        {
            _hasBeacon = false;
            _dockStableTicks = 0;
            _lastDockReqTick = -9999;
            _dockNote = "Requesting connector beacon";
            SetState(MinerState.RequestingDock);
        }

        void OnDockBeaconReceived(
            Vector3D pos, Vector3D fwd, Vector3D up, Vector3D vel, double angSpeed, int ready,
            bool hasBounds, Vector3D motherCenter, double motherRadius, double clearDist,
            bool hasObb, Vector3D obbF, Vector3D obbU, Vector3D obbH)
        {
            if (_hasBeacon)
            {
                double dt = (_tick - _bcnTick) / 60.0;
                if (dt > 0.05 && dt < 10.0)
                {
                    Vector3D predPos = _bcnPos + _bcnVel * dt;
                    _beaconJumpErr = Vector3D.Distance(pos, predPos);
                    _motherLinAccel = Vector3D.Distance(vel, _bcnVel) / dt;
                }
            }
            else
            {
                _beaconJumpErr = 0;
                _motherLinAccel = 0;
            }

            _bcnPos = pos;
            _bcnFwd = fwd.LengthSquared() > 0.01 ? Vector3D.Normalize(fwd) : Vector3D.Forward;
            _bcnUp = up.LengthSquared() > 0.01 ? Vector3D.Normalize(up) : Vector3D.Up;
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
            _hasBeacon = true;
        }

        Vector3D EstimateMotherConnPos()
        {
            double dt = FlightMath.Clamp((_tick - _bcnTick) / 60.0, 0.0, 2.5);
            return _bcnPos + _bcnVel * dt;
        }

        Vector3D EstimateMotherCenter()
        {
            double dt = FlightMath.Clamp((_tick - _bcnTick) / 60.0, 0.0, 2.5);
            return _bcnMotherCenter + _bcnVel * dt;
        }

        double HullInflate()
        {
            return _blocks.MinerRadius + _cfg.MotherSafetyMargin;
        }

        // Hover distance straight out along the connector axis: HoverDist (default 50 m),
        // only pushed further if the mothership's own OBB reaches past the connector along that axis.
        double ComputeHoverDist(Vector3D conn, Vector3D axis, Vector3D center, bool hasObb, Vector3D f, Vector3D u, Vector3D h)
        {
            double d = Math.Max(_cfg.ApproachDist, _blocks.MinerRadius + 15.0);
            if (hasObb)
                d = Math.Max(d, FlightMath.BoxExtentAlong(conn, axis, center, f, u, h) + HullInflate() + 2.0);
            return d;
        }

        // Straight to goal unless that segment clips the mothership OBB + (miner radius + HullMargin).
        Vector3D RouteAroundMother(Vector3D pos, Vector3D goal, Vector3D center, bool hasObb, Vector3D f, Vector3D u, Vector3D h, out bool isDetour)
        {
            isDetour = false;
            if (!hasObb) return goal;
            return FlightMath.ComputeBoxAvoidWaypoint(pos, goal, center, f, u, h + new Vector3D(HullInflate()), out isDetour);
        }

        // Hover point directly above the live (velocity-predicted) mother connector along its captured outward axis.
        Vector3D ComputeHighApproachPoint(Vector3D estConn, Vector3D estMotherCenter)
        {
            return estConn + _bcnFwd * ComputeHoverDist(estConn, _bcnFwd, estMotherCenter, _bcnHasObb, _bcnObbF, _bcnObbU, _bcnObbH);
        }

        bool IsMotherStableForFinalDock(out string whyNot)
        {
            whyNot = "";
            double ageSec = (_tick - _bcnTick) / 60.0;
            if (!_hasBeacon || ageSec > 3.2) { whyNot = "Beacon stale"; return false; }
            if (_bcnReady == 0) { whyNot = "Connector busy"; return false; }
            if (_bcnVel.Length() > _cfg.MaxDockMotherSpeed) { whyNot = "Mother too fast"; return false; }
            if (_bcnAngSpeed > _cfg.MaxDockMotherAngSpeed) { whyNot = "Mother turning"; return false; }
            if (_motherLinAccel > _cfg.MaxDockMotherAccel) { whyNot = "Mother accelerating"; return false; }
            if (_beaconJumpErr > _cfg.MaxBeaconJump) { whyNot = "Mother maneuvered"; return false; }
            return true;
        }

        void TickRequestingDock()
        {
            if (_blocks.Controller != null)
                _flight.StopAllMotion(_blocks);

            if (_tick - _lastDockReqTick >= 150)
            {
                SendDockRequest();
                _lastDockReqTick = _tick;
            }

            if (_hasBeacon && (_tick - _bcnTick) < 180)
                SetState(MinerState.TransitToMother);
        }

        void TickTransitToMother()
        {
            if (_blocks.Controller == null || _blocks.DockConnector == null) { SetState(MinerState.Stopped); return; }

            if (_tick - _bcnTick > 240 && _tick - _lastDockReqTick >= 150)
            {
                SendDockRequest();
                _lastDockReqTick = _tick;
            }

            Vector3D estConn = EstimateMotherConnPos();
            Vector3D estCenter = EstimateMotherCenter();
            Vector3D highApproach = ComputeHighApproachPoint(estConn, estCenter);
            Vector3D pos = _blocks.DockConnector.GetPosition();
            double safeSpeed = _flight.ComputeSafeTransitSpeed(_blocks, _cfg);

            bool isDetour = false;
            Vector3D navTarget = RouteAroundMother(pos, highApproach, estCenter, _bcnHasObb, _bcnObbF, _bcnObbU, _bcnObbH, out isDetour);

            Vector3D toNav = navTarget - pos;
            double navDist = toNav.Length();
            double goalDist = Vector3D.Distance(pos, highApproach);
            Vector3D travelDir = navDist > 0.5 ? (toNav / navDist) : -_bcnFwd;

            if (_avoid.TickAvoid(_blocks, _flight, _blocks.Controller.GetPosition(), travelDir, safeSpeed,
                Me.CubeGrid.EntityId, _motherGridId,
                estCenter, _bcnHasMotherBounds ? _bcnMotherRadius : 0.0,
                Vector3D.Zero, false))
            {
                _dockNote = _avoid.StatusNote;
                return;
            }

            _dockNote = isDetour ? "Routing around mother" : "To high approach";

            bool finalAlign = !isDetour && goalDist <= 25.0;
            Vector3D desFwd = finalAlign ? -_bcnFwd : travelDir;
            MatrixD alignRef = finalAlign ? GetWorkerDockAlignMatrix() : _blocks.Controller.WorldMatrix;

            _flight.FlyPointTo(_blocks, pos, navTarget, _bcnVel, safeSpeed,
                alignRef, desFwd, _bcnUp, finalAlign, 0.85, 1.8);

            if (!isDetour && goalDist < 6.0)
            {
                _dockStableTicks = 0;
                SetState(MinerState.ApproachingConnector);
            }
        }

        void TickApproachingOrShadowing(bool isShadowing)
        {
            if (_blocks.Controller == null || _blocks.DockConnector == null) { SetState(MinerState.Stopped); return; }

            if (_tick - _bcnTick > 240 && _tick - _lastDockReqTick >= 150)
            {
                SendDockRequest();
                _lastDockReqTick = _tick;
            }

            Vector3D estConn = EstimateMotherConnPos();
            Vector3D estCenter = EstimateMotherCenter();
            Vector3D highApproach = ComputeHighApproachPoint(estConn, estCenter);
            Vector3D connPos = _blocks.DockConnector.GetPosition();

            // Even while shadowing, never cut through the mothership hull if the mothership turned
            bool isDetour;
            Vector3D navTarget = RouteAroundMother(connPos, highApproach, estCenter, _bcnHasObb, _bcnObbF, _bcnObbU, _bcnObbH, out isDetour);

            double maxSpd = Math.Max(8.0, _bcnVel.Length() + 8.0);
            _flight.FlyPointTo(_blocks, connPos, navTarget, _bcnVel, maxSpd,
                GetWorkerDockAlignMatrix(), -_bcnFwd, _bcnUp, true, 1.1, 2.2);

            if (isDetour)
            {
                _dockStableTicks = 0;
                _dockNote = "Clearing mother hull";
                return;
            }

            double distErr = Vector3D.Distance(connPos, highApproach);
            double relVel = (_blocks.Controller.GetShipVelocities().LinearVelocity - _bcnVel).Length();

            string why;
            bool stable = IsMotherStableForFinalDock(out why);
            if (!stable)
            {
                _dockStableTicks = 0;
                _dockNote = "Shadowing: " + why;
                if (!isShadowing) SetState(MinerState.ShadowingMother);
                return;
            }

            if (distErr < 2.2 && _flight.LastAlignErrRad < 0.08 && relVel < 1.2)
            {
                _dockStableTicks++;
                _dockNote = "Settling " + _dockStableTicks + "/" + _cfg.DockSettleTicks;
                if (_dockStableTicks >= _cfg.DockSettleTicks)
                {
                    _dockNote = "Final descent";
                    SetState(MinerState.FinalDocking);
                }
            }
            else
            {
                _dockStableTicks = 0;
                _dockNote = isShadowing ? "Shadowing high approach" : "Aligning high approach";
            }
        }

        void TickFinalDocking()
        {
            if (_blocks.Controller == null || _blocks.DockConnector == null) { SetState(MinerState.Stopped); return; }

            if (_blocks.DockConnector.Status == MyShipConnectorStatus.Connected)
            {
                CompleteDocking();
                return;
            }
            if (_blocks.DockConnector.Status == MyShipConnectorStatus.Connectable)
            {
                _blocks.DockConnector.Connect();
                if (_blocks.DockConnector.Status == MyShipConnectorStatus.Connected)
                {
                    CompleteDocking();
                    return;
                }
            }

            string why;
            if (!IsMotherStableForFinalDock(out why))
            {
                _dockStableTicks = 0;
                _dockNote = "Aborted -> Shadowing (" + why + ")";
                SetState(MinerState.ShadowingMother);
                return;
            }

            Vector3D estConn = EstimateMotherConnPos();
            Vector3D connPos = _blocks.DockConnector.GetPosition();
            Vector3D rel = connPos - estConn;
            double along = Vector3D.Dot(rel, _bcnFwd);
            Vector3D latVec = rel - _bcnFwd * along;

            if (latVec.Length() > 3.5 || along < -1.0)
            {
                _dockStableTicks = 0;
                _dockNote = "Aborted -> Shadowing (offset)";
                SetState(MinerState.ShadowingMother);
                return;
            }

            double closeSpeed = along > 18.0 ? 5.5 : (along > 6.0 ? 2.5 : (along > 1.8 ? 1.0 : 0.45));
            Vector3D target = estConn - _bcnFwd * 0.05;

            _flight.FlyPointTo(_blocks, connPos, target, _bcnVel, closeSpeed,
                GetWorkerDockAlignMatrix(), -_bcnFwd, _bcnUp, true, 1.3, 2.6);
        }

        void CompleteDocking()
        {
            CaptureWorkerDockFrame();
            _flight.EnterDockedPowerMode(_blocks);
            _hasBeacon = false;
            _dockNote = "Docked";
            SetState(MinerState.Docked);
            SendRegistration();
            Save();
        }
    }
}
