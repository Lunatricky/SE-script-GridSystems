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

        double _motherLinAccel;
        double _beaconJumpErr;
        int _dockStableTicks;
        int _lastDockReqTick;
        string _dockNote = "";

        void BeginRequestDock()
        {
            _hasBeacon = false;
            _dockStableTicks = 0;
            _lastDockReqTick = -9999;
            _dockNote = "Requesting connector beacon";
            SetState(MinerState.RequestingDock);
        }

        void OnDockBeaconReceived(Vector3D pos, Vector3D fwd, Vector3D up, Vector3D vel, double angSpeed, int ready)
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
            _bcnTick = _tick;
            _hasBeacon = true;
        }

        Vector3D EstimateMotherConnPos()
        {
            double dt = FlightMath.Clamp((_tick - _bcnTick) / 60.0, 0.0, 2.5);
            return _bcnPos + _bcnVel * dt;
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
            Vector3D approach = estConn + _bcnFwd * _cfg.ApproachDist;
            Vector3D pos = _blocks.DockConnector.GetPosition();
            Vector3D toApp = approach - pos;
            double dist = toApp.Length();

            Vector3D desFwd = dist > 25.0 ? (toApp / dist) : -_bcnFwd;
            MatrixD alignRef = dist > 25.0 ? _blocks.Controller.WorldMatrix : _blocks.DockConnector.WorldMatrix;

            _flight.FlyPointTo(_blocks, pos, approach, _bcnVel, _cfg.CruiseSpeed,
                alignRef, desFwd, _bcnUp, dist <= 25.0, 0.85, 1.8);

            if (dist < 6.0)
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
            Vector3D approach = estConn + _bcnFwd * _cfg.ApproachDist;
            Vector3D connPos = _blocks.DockConnector.GetPosition();

            double maxSpd = Math.Max(8.0, _bcnVel.Length() + 8.0);
            _flight.FlyPointTo(_blocks, connPos, approach, _bcnVel, maxSpd,
                _blocks.DockConnector.WorldMatrix, -_bcnFwd, _bcnUp, true, 1.1, 2.2);

            double distErr = Vector3D.Distance(connPos, approach);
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
                    _dockNote = "Final approach";
                    SetState(MinerState.FinalDocking);
                }
            }
            else
            {
                _dockStableTicks = 0;
                _dockNote = isShadowing ? "Shadowing approach" : "Aligning approach";
            }
        }

        void TickFinalDocking()
        {
            if (_blocks.Controller == null || _blocks.DockConnector == null) { SetState(MinerState.Stopped); return; }

            // Check if already connected or connectable!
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

            // Moving-mothership abort-to-standoff guard!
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

            // If lateral error blows up (mothership shifted unexpectedly), abort back to standoff
            if (latVec.Length() > 3.5 || along < -1.0)
            {
                _dockStableTicks = 0;
                _dockNote = "Aborted -> Shadowing (offset)";
                SetState(MinerState.ShadowingMother);
                return;
            }

            double closeSpeed = along > 4.0 ? 2.0 : (along > 1.5 ? 0.9 : 0.45);
            Vector3D target = estConn + _bcnFwd * 0.25;

            _flight.FlyPointTo(_blocks, connPos, target, _bcnVel, closeSpeed,
                _blocks.DockConnector.WorldMatrix, -_bcnFwd, _bcnUp, true, 1.3, 2.6);
        }

        void CompleteDocking()
        {
            _flight.EnterDockedPowerMode(_blocks);
            _hasBeacon = false;
            _dockNote = "Docked";
            SetState(MinerState.Docked);
            SendRegistration();
            Save();
        }
    }
}
