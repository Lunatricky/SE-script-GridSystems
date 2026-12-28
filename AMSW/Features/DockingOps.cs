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

        // Active asteroid reference point (entry/surface hit) for open-space recall speed
        bool _hasAsteroidPos;
        Vector3D _asteroidPos;
        string _transitSpeedNote = "";

        // Perpendicular dodge state when faster mothership closes on worker's corridor
        bool _motherDodgeActive;
        Vector3D _motherDodgeDir;
        string _motherDodgeNote = "";

        // Mother-OBB detour hysteresis: once routing around the mother, stay on the detour until the straight
        // line to the goal clearly clears the routing box; the chosen detour waypoint is kept (mother-local)
        // until it is reached or no longer valid. _motherTightTier holds the tight-box tier past the outer boundary.
        bool _motherDetourActive;
        bool _motherTightTier;
        bool _hasMotherDetourWp;
        bool _motherDetourWpTight;
        Vector3D _motherDetourWpLocal;
        const double MotherDetourPad = 4.0;       // detour waypoints sit this far outside the routing box face
        const double MotherDetourExitMargin = 2.0; // active detour ends early only when pos -> goal clears routing box + this
        const double MotherDetourReach = 3.0;     // distance at which the kept detour waypoint counts as reached
        const double MotherTierMargin = 2.5;      // tight tier is kept until pos and goal are this far outside the outer box

        // Return lane latch: once this return has come within 22 m of the lane point, the lane stays done,
        // so a detour that carries the worker back out past 22 m cannot send it to the lane again.
        bool _laneReached;

        bool CaptureWorkerDockFrame()
        {
            IMyShipConnector wc = _blocks.DockConnector;
            if (wc == null || wc.Cls()) return false;
            if (wc.NotConn() || wc.OtherConnector == null) return false;

            IMyShipConnector mc = wc.OtherConnector;
            Vector3D toMother = mc.Pos() - wc.Pos();
            if (toMother.Lsq() < 0.0025) return false;

            int wAxis = AmsProtocol.SnapToCardinalAxis(wc.Wm(), toMother);
            int mAxis = AmsProtocol.SnapToCardinalAxis(mc.Wm(), -toMother);
            int mUpAxis = AmsProtocol.GetPerpCardinalAxisIndex(mAxis);
            Vector3D mUpWorld = AmsProtocol.GetCardinalAxis(mc.Wm(), mUpAxis);
            int wUpAxis = AmsProtocol.SnapToPerpCardinalAxis(wc.Wm(), mUpWorld, wAxis);

            bool changed = !_hasWorkerDockFrame || _workerDockAxis != wAxis || _workerDockUpAxis != wUpAxis;
            _hasWorkerDockFrame = true;
            _workerDockAxis = wAxis;
            _workerDockUpAxis = wUpAxis;
            return changed;
        }

        Vector3D GetWorkerDockOutwardDir()
        {
            IMyShipConnector wc = _blocks.DockConnector;
            if (wc == null || wc.Cls()) return Vector3D.Forward;
            int axis = _hasWorkerDockFrame ? _workerDockAxis : AmsProtocol.GuessDefaultConnectorAxis(wc);
            return AmsProtocol.GetCardinalAxis(wc.Wm(), axis);
        }

        MatrixD GetWorkerDockAlignMatrix()
        {
            IMyShipConnector wc = _blocks.DockConnector;
            if (wc == null || wc.Cls()) return _blocks.Controller.Wm();
            int axis = _hasWorkerDockFrame ? _workerDockAxis : AmsProtocol.GuessDefaultConnectorAxis(wc);
            int upAxis = _hasWorkerDockFrame ? _workerDockUpAxis : AmsProtocol.GetPerpCardinalAxisIndex(axis);
            return AmsProtocol.BuildAlignedMatrix(wc.Wm(), axis, upAxis);
        }

        void BeginRequestDock()
        {
            _hasBeacon = false;
            _dockStableTicks = 0;
            _lastDockReqTick = -9999;
            _wantDock = true;
            _hoverHold = false;
            _hoverCommand = false;
            RejectCommandedHover();
            _dockNote = "Waiting for dock clearance";
            SetReturnTransit(false);
        }

        void EnterHoverHold()
        {
            _hoverHold = true;
            _wantDock = false;
            string note = _awaitShaft ? "Waiting for shaft" : "Holding hover";
            if (_dockNote != note) { _dockNote = note; _displayDirty = true; }
            if (!InShadowPhase())
                SetDockApproach(true);
        }

        void TickHoldHover()
        {
            if (_blocks.Controller == null) return;
            Vector3D pos = _blocks.Controller.Pos();
            bool fresh = _hasBeacon && (_tick - _bcnTick) < 180 && _bcnHasObb;
            Vector3D center;
            Vector3D f;
            Vector3D u;
            Vector3D h;
            bool hasObb;
            if (fresh)
            {
                center = EstimateMotherCenter();
                f = _bcnObbF;
                u = _bcnObbU;
                h = _bcnObbH;
                hasObb = true;
            }
            else if (_hasHoverFrame)
            {
                center = _hovCenter;
                f = _hovFrameF;
                u = _hovFrameU;
                h = _hovFrameH;
                hasObb = true;
            }
            else
            {
                center = _jobMotherCenter;
                f = _jobObbF;
                u = _jobObbU;
                h = _jobObbH;
                hasObb = _hasJobObb;
            }
            bool toLane;
            Vector3D goal = ApplyReturnLane(_blocks.Controller.Pos(), pos, out toLane);
            if (!toLane && _hasHover)
            {
                Vector3D gf = f.Lsq() > 0.25 ? f : Vector3D.Forward;
                Vector3D gu = u.Lsq() > 0.25 ? u : Vector3D.Up;
                goal = AmsProtocol.FromGridLocal(center, gf, gu, _hovR, _hovU, _hovB);
            }
            bool isDetour;
            Vector3D nav = RouteAroundMother(pos, goal, center, hasObb, f, u, h, out isDetour);
            double spd = ComputeTransitSpeed(pos, center, hasObb, f, u, h);
            Vector3D vel = fresh ? _bcnVel : Mx.Zero;
            Vector3D fwdAim = _vein.HasPlan ? _vein.DigDir : (f.Lsq() > 0.25 ? f : _blocks.Controller.Wm().Forward);
            Vector3D upAim = _vein.MotherUp.Lsq() > 0.01 ? _vein.MotherUp : (u.Lsq() > 0.25 ? u : _blocks.Controller.Wm().Up);
            _flight.FlyPointTo(_blocks, pos, nav, vel, spd, _blocks.Controller.Wm(), fwdAim, upAim, false, 0.9, 1.8);
            string note = toLane ? "Lane back" : (_awaitShaft ? "Waiting for shaft" : "Holding hover");
            if (_dockNote != note) { _dockNote = note; _displayDirty = true; }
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
                    _beaconJumpErr = Mx.Dist(pos, predPos);
                    _motherLinAccel = Mx.Dist(vel, _bcnVel) / dt;
                }
            }
            else
            {
                _beaconJumpErr = 0;
                _motherLinAccel = 0;
            }

            _bcnPos = pos;
            _bcnFwd = fwd.Lsq() > 0.01 ? Mx.Nrm(fwd) : Vector3D.Forward;
            _bcnUp = up.Lsq() > 0.01 ? Mx.Nrm(up) : Vector3D.Up;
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

        // Shared by hover hold and return transit: near the asteroid, head out to this worker's own lane point first.
        // The lane is latched as done once the worker is within 22 m of it (reset when a new return starts).
        Vector3D ApplyReturnLane(Vector3D pos, Vector3D finalGoal, out bool toLane)
        {
            if (_hasLane && Mx.Dist(pos, _lanePos) <= 22.0) _laneReached = true;
            toLane = _hasLane && !_laneReached && _hasAsteroidPos
                && Mx.Dist(pos, _asteroidPos) < _cfg.AsteroidClearDist
                && Mx.Dist(pos, _lanePos) > 22.0;
            return toLane ? _lanePos : finalGoal;
        }

        double HullInflate()
        {
            return _blocks.MinerRadius + _cfg.MotherSafetyMargin;
        }

        double TightHullInflate()
        {
            return _blocks.MinerRadius + 2.0;
        }

        bool IsInsideMotherObb(Vector3D pos, Vector3D center, bool hasObb, Vector3D f, Vector3D u, Vector3D h)
        {
            if (!hasObb) return false;
            return FlightMath.IsInsideBox(pos, center, f, u, h + Mx.V3(HullInflate()));
        }

        bool IsClearOfAsteroid(Vector3D pos)
        {
            if (!_hasAsteroidPos) return false;
            return Mx.Dist(pos, _asteroidPos) > _cfg.AsteroidClearDist;
        }

        // Hover distance along the connector's true outward axis:
        // HoverClearance (default 25 m) + minerRadius outside the mothership's OBB face.
        // Falls back cleanly to HoverDist (50 m) if no OBB is available from an older beacon.
        double ComputeHoverDist(Vector3D conn, Vector3D axis, Vector3D center, bool hasObb, Vector3D f, Vector3D u, Vector3D h)
        {
            if (hasObb)
                return FlightMath.BoxExtentAlong(conn, axis, center, f, u, h) + _blocks.MinerRadius + _cfg.HoverClearance;
            return Mx.Max(_cfg.ApproachDist, _blocks.MinerRadius + 15.0);
        }

        // Dynamic standoff outside mothership OBB when mothership is moving/rotating too fast to dock.
        // Scales with worker's live worst-case braking acceleration so heavy ore-loaded miners hold further away.
        Vector3D ComputeShadowApproachPoint(Vector3D estConn, Vector3D estMotherCenter, out double clearance)
        {
            double aMin = Mx.Max(0.5, _flight.SafeBrakeAccel(_blocks));
            double vMother = _bcnVel.Len();
            double stopMargin = (vMother * vMother) / (2.0 * aMin) + vMother * 1.5;
            double lever = _bcnHasMotherBounds ? Mx.Max(10.0, _bcnMotherRadius) : 30.0;
            double turnMargin = _bcnAngSpeed * lever * 2.5;
            clearance = FlightMath.Clamp(_cfg.HoverClearance + stopMargin + turnMargin, _cfg.ShadowMinClearance, _cfg.ShadowMaxClearance);

            double dist;
            if (_bcnHasObb)
                dist = FlightMath.BoxExtentAlong(estConn, _bcnFwd, estMotherCenter, _bcnObbF, _bcnObbU, _bcnObbH) + _blocks.MinerRadius + clearance;
            else
                dist = Mx.Max(ComputeHoverDist(estConn, _bcnFwd, estMotherCenter, false, _bcnObbF, _bcnObbU, _bcnObbH), _blocks.MinerRadius + clearance);

            return estConn + _bcnFwd * dist;
        }

        // Speed selector:
        // 1) Inside mothership OBB (+ skin margin): capped to InsideObbMaxSpeed (default 3.5 m/s).
        // 2) Outside OBB & > AsteroidClearDist from asteroid & sensor clear: open-space max recall/cruise speed.
        // 3) Near asteroid or sensor active: conservative sensor-cone braking speed.
        double ComputeTransitSpeed(Vector3D pos, Vector3D center, bool hasObb, Vector3D f, Vector3D u, Vector3D h)
        {
            if (IsInsideMotherObb(pos, center, hasObb, f, u, h))
            {
                _transitSpeedNote = "OBB";
                _flight.LastTransitSpeedCap = _cfg.InsideObbMaxSpeed;
                return _cfg.InsideObbMaxSpeed;
            }

            double nearSpeed = _flight.ComputeSafeTransitSpeed(_blocks, _cfg);
            if (InClusterRockCooldown())
            {
                _transitSpeedNote = "CLUSTER";
                _flight.LastTransitSpeedCap = nearSpeed;
                return nearSpeed;
            }
            if (IsClearOfAsteroid(pos))
            {
                bool sensorHot = _blocks.AvoidSensor != null
                    && !_blocks.AvoidSensor.Cls()
                    && _blocks.AvoidSensor.IsWorking
                    && !_blocks.AvoidSensor.LastDetectedEntity.IsEmpty();
                // Player watch: stay within the speed that can stop inside the 50 m sensor range.
                if (!sensorHot && !SensorWatchesPlayers())
                {
                    double openSpd = Mx.Max(nearSpeed, _cfg.OpenSpaceSpeed);
                    _transitSpeedNote = "OPEN";
                    _flight.LastTransitSpeedCap = openSpd;
                    return openSpd;
                }
            }

            _transitSpeedNote = "";
            return nearSpeed;
        }

        // Perpendicular evasive dodge when a faster mothership is closing on the worker's corridor.
        bool TickMotherDodge()
        {
            if (!_hasBeacon || (_tick - _bcnTick) > 180 || _blocks.Controller == null || _blocks.Controller.Cls())
            {
                _motherDodgeActive = false;
                _motherDodgeNote = "";
                return false;
            }

            Vector3D wPos = _blocks.Controller.Pos();
            Vector3D wVel = _blocks.Controller.GetShipVelocities().LinearVelocity;
            Vector3D mCenter = EstimateMotherCenter();
            Vector3D mVel = _bcnVel;

            Vector3D relPos = wPos - mCenter;
            double dist = relPos.Len();
            Vector3D relVel = mVel - wVel;
            double relSpdSq = relVel.Lsq();

            if (dist < 0.1 || relSpdSq < 2.25)
            {
                _motherDodgeActive = false;
                _motherDodgeNote = "";
                return false;
            }

            double closingSpeed = Mx.Dot(relVel, relPos) / dist;
            double minClose = _motherDodgeActive ? 1.5 : 3.0;
            if (closingSpeed <= minClose)
            {
                _motherDodgeActive = false;
                _motherDodgeNote = "";
                return false;
            }

            double aMin = Mx.Max(0.5, _flight.SafeBrakeAccel(_blocks));
            double horizon = FlightMath.Clamp((closingSpeed / aMin) + 3.0, 2.5, 12.0) + (_motherDodgeActive ? 2.0 : 0.0);
            double tCpa = Mx.Dot(relPos, relVel) / relSpdSq;
            if (tCpa < 0.0 || tCpa > horizon)
            {
                _motherDodgeActive = false;
                _motherDodgeNote = "";
                return false;
            }

            Vector3D cpaPos = wPos - relVel * tCpa;
            double margin = _blocks.MinerRadius + _cfg.MotherSafetyMargin + 8.0 + (_motherDodgeActive ? 6.0 : 0.0);
            bool hitsCorridor;
            if (_bcnHasObb)
                hitsCorridor = FlightMath.IsInsideBox(cpaPos, mCenter, _bcnObbF, _bcnObbU, _bcnObbH + Mx.V3(margin));
            else
                hitsCorridor = Mx.Dist(cpaPos, mCenter) < (_bcnMotherRadius + margin);

            if (!hitsCorridor)
            {
                _motherDodgeActive = false;
                _motherDodgeNote = "";
                return false;
            }

            Vector3D vDir = relVel / Math.Sqrt(relSpdSq);
            Vector3D dodgeDir = PickPerpDodgeDir(relPos, vDir);
            if (_motherDodgeActive && Mx.Dot(dodgeDir, _motherDodgeDir) < -0.25)
                dodgeDir = _motherDodgeDir; // keep consistent side while actively clearing

            _motherDodgeActive = true;
            _motherDodgeDir = dodgeDir;
            double burnSpd = FlightMath.Clamp(closingSpeed * 1.25, 18.0, 45.0);
            Vector3D desVel = dodgeDir * burnSpd;

            _flight.FlyVelocity(_blocks, desVel, _blocks.Controller.Wm(),
                _blocks.Controller.Wm().Forward, _blocks.Controller.Wm().Up, false, 3.0);
            _motherDodgeNote = "Dodge mother (" + closingSpeed.ToString("0") + "m/s)";
            _dockNote = _motherDodgeNote;
            return true;
        }

        Vector3D PickPerpDodgeDir(Vector3D relPos, Vector3D vDir)
        {
            Vector3D perp = relPos - vDir * Mx.Dot(relPos, vDir);
            if (perp.Lsq() > 1.0)
                return Mx.Nrm(perp);

            // Head-on tie-break: pick the OBB axis most perpendicular to vDir with the smallest half-extent
            if (_bcnHasObb)
            {
                Vector3D r = Mx.Crs(_bcnObbF, _bcnObbU);
                Vector3D bestAxis = _bcnObbU;
                double bestScore = Mx.DMax;
                for (int k = 0; k < 3; k++)
                {
                    Vector3D ax = (k == 0) ? r : (k == 1 ? _bcnObbU : _bcnObbF);
                    double h = (k == 0) ? _bcnObbH.X : (k == 1 ? _bcnObbH.Y : _bcnObbH.Z);
                    Vector3D p = ax - vDir * Mx.Dot(ax, vDir);
                    if (p.Lsq() < 0.04) continue;
                    double sc = h / Math.Sqrt(p.Lsq());
                    if (sc < bestScore) { bestScore = sc; bestAxis = Mx.Nrm(p); }
                }
                return bestAxis;
            }

            Vector3D fb = Mx.Crs(vDir, Vector3D.Up);
            if (fb.Lsq() < 0.04) fb = Mx.Crs(vDir, Vector3D.Right);
            return Mx.Nrm(fb);
        }

        void ResetMotherDetour()
        {
            _motherDetourActive = false;
            _motherTightTier = false;
            _hasMotherDetourWp = false;
        }

        // Straight to goal unless that segment clips the mothership OBB + (miner radius + HullMargin).
        // Hysteresis: a detour starts when pos -> goal hits the routing box, and ends only when pos -> goal clears
        // the routing box inflated by MotherDetourExitMargin (2 m), or when the kept waypoint (4 m outside the face)
        // is reached and pos -> goal clears the routing box itself. Waypoints are 4 m out and the exit margin is 2 m,
        // so the band between them lets the worker leave the detour without the 2 m test trapping it at the waypoint.
        Vector3D RouteAroundMother(Vector3D pos, Vector3D goal, Vector3D center, bool hasObb, Vector3D f, Vector3D u, Vector3D h, out bool isDetour)
        {
            isDetour = false;
            if (!hasObb) { ResetMotherDetour(); return goal; }
            Vector3D hOuter = h + Mx.V3(HullInflate());
            bool inOuter = FlightMath.IsInsideBox(pos, center, f, u, hOuter) || FlightMath.IsInsideBox(goal, center, f, u, hOuter);
            if (_motherTightTier)
            {
                Vector3D hHold = hOuter + Mx.V3(MotherTierMargin);
                if (!FlightMath.IsInsideBox(pos, center, f, u, hHold) && !FlightMath.IsInsideBox(goal, center, f, u, hHold))
                    _motherTightTier = false;
            }
            else if (inOuter)
                _motherTightTier = true;
            if (_hasMotherDetourWp && _motherDetourWpTight != _motherTightTier) _hasMotherDetourWp = false;

            Vector3D hBox = _motherTightTier ? h + Mx.V3(TightHullInflate()) : hOuter;
            Vector3D push = (_motherTightTier && _vein.HasPlan && _hasAsteroidPos && Mx.Dist(pos, _asteroidPos) < _cfg.AsteroidClearDist) ? _vein.DigDir : Mx.Zero;

            bool blockedBase = FlightMath.SegmentHitsBox(pos, goal, center, f, u, hBox);
            Vector3D hExit = hBox + Mx.V3(MotherDetourExitMargin);
            bool goalInsideExit = FlightMath.IsInsideBox(goal, center, f, u, hExit);
            if (_motherDetourActive)
            {
                // If the goal itself lies inside the exit band, fall back to the plain box test so the detour can still end.
                if (!blockedBase && (goalInsideExit || !FlightMath.SegmentHitsBox(pos, goal, center, f, u, hExit)))
                {
                    _motherDetourActive = false;
                    _hasMotherDetourWp = false;
                }
            }
            else if (blockedBase)
                _motherDetourActive = true;

            if (!_motherDetourActive) return goal;
            isDetour = true;

            bool hasPrev = _hasMotherDetourWp;
            Vector3D prevLocal = _motherDetourWpLocal;
            if (_hasMotherDetourWp)
            {
                Vector3D wp = FlightMath.FromBoxLocal(_motherDetourWpLocal, center, f, u);
                if (Mx.Dist(pos, wp) <= MotherDetourReach)
                {
                    if (!blockedBase)
                    {
                        // Reached the waypoint and the straight line to the goal clears the routing box: detour done.
                        _motherDetourActive = false;
                        _hasMotherDetourWp = false;
                        isDetour = false;
                        return goal;
                    }
                    _hasMotherDetourWp = false;
                }
                else
                {
                    bool posInside = FlightMath.IsInsideBox(pos, center, f, u, hBox);
                    bool legClear = posInside || !FlightMath.SegmentHitsBox(pos, wp, center, f, u, hBox);
                    bool goalInsideBase = FlightMath.IsInsideBox(goal, center, f, u, hBox);
                    bool outClear = goalInsideBase || !FlightMath.SegmentHitsBox(wp, goal, center, f, u, hBox);
                    if (legClear && outClear) return wp;
                    _hasMotherDetourWp = false;
                }
            }

            bool dummy;
            Vector3D chosen;
            if (blockedBase)
                chosen = FlightMath.ComputeBoxAvoidWaypoint(pos, goal, center, f, u, hBox, out dummy, push, MotherDetourPad, hasPrev, prevLocal);
            else
                // Held by the exit margin only: the plain box is clear, so route around the exit box to get a waypoint beyond it.
                chosen = FlightMath.ComputeBoxAvoidWaypoint(pos, goal, center, f, u, hExit, out dummy, push, MotherDetourPad - MotherDetourExitMargin + 1.0, hasPrev, prevLocal);
            _motherDetourWpLocal = FlightMath.ToBoxLocal(chosen, center, f, u);
            _motherDetourWpTight = _motherTightTier;
            _hasMotherDetourWp = true;
            return chosen;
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
            if (_bcnVel.Len() > _cfg.MaxDockMotherSpeed) { whyNot = "Mother too fast"; return false; }
            if (_bcnAngSpeed > _cfg.MaxDockMotherAngSpeed) { whyNot = "Mother turning"; return false; }
            if (_motherLinAccel > _cfg.MaxDockMotherAccel) { whyNot = "Mother accelerating"; return false; }
            if (_beaconJumpErr > _cfg.MaxBeaconJump) { whyNot = "Mother maneuvered"; return false; }
            return true;
        }

        void TickRequestingDock()
        {
            if (TickMotherDodge()) return;

            if (_tick - _lastDockReqTick >= 150)
            {
                SendDockRequest();
                _lastDockReqTick = _tick;
            }

            bool cleared = _hasBeacon && (_tick - _bcnTick) < 180 && _bcnReady != 0;
            if (cleared) SetReturnTransit(true);
            else TickHoldHover();
            if (TickDockPathHold(false)) return;
        }

        void TickTransitToMother()
        {
            if (_blocks.Controller == null || _blocks.DockConnector == null) { SetState(MinerState.Stopped); return; }
            if (_hasBeacon && (_tick - _bcnTick) < 180 && _bcnReady == 0)
            {
                SetReturnTransit(false);
                return;
            }

            if (_tick - _bcnTick > 240 && _tick - _lastDockReqTick >= 150)
            {
                SendDockRequest();
                _lastDockReqTick = _tick;
            }

            if (TickMotherDodge()) return;

            Vector3D estConn = EstimateMotherConnPos();
            Vector3D estCenter = EstimateMotherCenter();
            Vector3D highApproach = ComputeHighApproachPoint(estConn, estCenter);
            // Route from the controller: the dock connector swings several metres when the worker turns in place.
            Vector3D connPos = _blocks.DockConnector.Pos();
            Vector3D pos = _blocks.Controller.Pos();
            double safeSpeed = ComputeTransitSpeed(pos, estCenter, _bcnHasObb, _bcnObbF, _bcnObbU, _bcnObbH);

            bool toLane;
            Vector3D goal = ApplyReturnLane(pos, highApproach, out toLane);
            bool isDetour = false;
            Vector3D navTarget = RouteAroundMother(pos, goal, estCenter, _bcnHasObb, _bcnObbF, _bcnObbU, _bcnObbH, out isDetour);

            Vector3D toNav = navTarget - pos;
            double navDist = toNav.Len();
            double goalDist = Mx.Dist(pos, highApproach);
            Vector3D travelDir = navDist > 0.5 ? (toNav / navDist) : -_bcnFwd;

            if (_avoid.TickAvoid(_blocks, _flight, _blocks.Controller.Pos(), travelDir, safeSpeed,
                Me.CubeGrid.EntityId, _motherGridId,
                estCenter, _bcnHasMotherBounds ? _bcnMotherRadius : 0.0,
                Mx.Zero, false))
            {
                if (_avoid.LastThreatIsAsteroid) _lastClusterRockTick = _tick;
                NoteTransitAsteroid(_blocks.Controller.Pos());
                _dockNote = _avoid.StatusNote;
                return;
            }

            if (TickDockPathHold(true)) return;
            if (TickPlayerAhead(travelDir)) return;

            _dockNote = toLane ? "Lane back" : (isDetour ? "Routing around mother" : (_transitSpeedNote == "OPEN" ? "Open-space recall" : "To high approach"));

            bool finalAlign = !toLane && !isDetour && goalDist <= 25.0;
            // Near the asteroid, finish turning in place before speeding up so the forward sensor looks along the flight path.
            if (!finalAlign && !IsClearOfAsteroid(pos) && travelDir.Lsq() > 0.5
                && Mx.Dot(_blocks.Controller.Wm().Forward, travelDir) < 0.94)
                safeSpeed = Mx.Min(safeSpeed, 1.0);
            Vector3D desFwd = finalAlign ? -_bcnFwd : travelDir;
            MatrixD alignRef = finalAlign ? GetWorkerDockAlignMatrix() : _blocks.Controller.Wm();

            // Close to the high approach on the straight final leg, fly the dock connector to it (dock alignment reference).
            _flight.FlyPointTo(_blocks, finalAlign ? connPos : pos, navTarget, _bcnVel, safeSpeed,
                alignRef, desFwd, _bcnUp, finalAlign, 0.85, 1.8);

            if (!toLane && !isDetour && goalDist < 6.0)
            {
                _dockStableTicks = 0;
                SetDockApproach(false);
            }
        }

        void TickApproachingOrShadowing(bool isShadowing)
        {
            if (_hoverHold && !_wantDock)
            {
                TickHoldHover();
                return;
            }
            if (_blocks.Controller == null || _blocks.DockConnector == null) { SetState(MinerState.Stopped); return; }
            if (_hasBeacon && (_tick - _bcnTick) < 180 && _bcnReady == 0)
            {
                SetReturnTransit(false);
                return;
            }

            if (_tick - _bcnTick > 240 && _tick - _lastDockReqTick >= 150)
            {
                SendDockRequest();
                _lastDockReqTick = _tick;
            }

            if (TickMotherDodge()) return;

            Vector3D estConn = EstimateMotherConnPos();
            Vector3D estCenter = EstimateMotherCenter();
            Vector3D connPos = _blocks.DockConnector.Pos();

            string why;
            bool stable = IsMotherStableForFinalDock(out why);

            double shadowClear = _cfg.HoverClearance;
            Vector3D goalPoint = stable
                ? ComputeHighApproachPoint(estConn, estCenter)
                : ComputeShadowApproachPoint(estConn, estCenter, out shadowClear);

            // Even while shadowing, never cut through the mothership hull if the mothership turned
            Vector3D ctrlPos = _blocks.Controller.Pos();
            bool isDetour;
            Vector3D navTarget = RouteAroundMother(ctrlPos, goalPoint, estCenter, _bcnHasObb, _bcnObbF, _bcnObbU, _bcnObbH, out isDetour);

            if (isShadowing)
            {
                // Chasing a moving mother: 50 m forward transit box, same as return transit
                if (_sensorMode != 1)
                {
                    _blocks.SetSensorBox(50, _cfg.SensorMargin);
                    SwitchSensorMode(1);
                }
                Vector3D toNav = navTarget - ctrlPos;
                Vector3D travelDir = toNav.Lsq() > 0.25 ? Mx.Nrm(toNav) : _blocks.Controller.Wm().Forward;
                double safeSpd = _flight.ComputeSafeTransitSpeed(_blocks, _cfg);
                if (_avoid.TickAvoid(_blocks, _flight, _blocks.Controller.Pos(), travelDir, safeSpd,
                    Me.CubeGrid.EntityId, _motherGridId,
                    estCenter, _bcnHasMotherBounds ? _bcnMotherRadius : 0.0,
                    Mx.Zero, false))
                {
                    if (_avoid.LastThreatIsAsteroid)
                    {
                        _lastClusterRockTick = _tick;
                        NoteTransitAsteroid(_blocks.Controller.Pos());
                    }
                    _dockStableTicks = 0;
                    _dockNote = _avoid.StatusNote;
                    return;
                }
            }

            // Approach, shadowing and hover: voxels, grids and players between the worker and the mother
            if (TickDockPathHold(true))
            {
                _dockStableTicks = 0;
                return;
            }

            double maxSpd = Mx.Max(8.0, _bcnVel.Len() + 8.0);
            if (InClusterRockCooldown())
                maxSpd = Mx.Min(maxSpd, _flight.ComputeSafeTransitSpeed(_blocks, _cfg));
            if (IsInsideMotherObb(connPos, estCenter, _bcnHasObb, _bcnObbF, _bcnObbU, _bcnObbH))
                maxSpd = Mx.Min(maxSpd, _cfg.InsideObbMaxSpeed);

            // While clearing the mother hull fly the controller to the detour waypoint; otherwise fly the connector to the hover point.
            _flight.FlyPointTo(_blocks, isDetour ? ctrlPos : connPos, navTarget, _bcnVel, maxSpd,
                GetWorkerDockAlignMatrix(), -_bcnFwd, _bcnUp, true, 1.1, 2.2);

            if (isDetour)
            {
                _dockStableTicks = 0;
                _dockNote = "Clearing mother hull";
                return;
            }

            if (!stable)
            {
                _dockStableTicks = 0;
                _dockNote = "Shadowing " + shadowClear.ToString("0") + "m: " + why;
                if (!isShadowing) SetDockApproach(true);
                return;
            }

            double distErr = Mx.Dist(connPos, goalPoint);
            double relVel = (_blocks.Controller.GetShipVelocities().LinearVelocity - _bcnVel).Len();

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
                _dockNote = isShadowing ? "Closing to hover" : "Aligning hover";
            }
        }

        // Dock corridor blocked by rock: hold station relative to the mother, or gently back 2 m away from the rock hit if known.
        void HoldClearOfDockRock(Vector3D connPos)
        {
            Vector3D away = Mx.Zero;
            for (int i = 0; i < _rockBuf.Cnt(); i++)
            {
                MyDetectedEntityInfo e = _rockBuf[i];
                if (e.Type != MyDetectedEntityType.Asteroid && e.Type != MyDetectedEntityType.Planet) continue;
                if (!e.HitPosition.HasValue) continue;
                Vector3D d = connPos - e.HitPosition.Value;
                if (d.Lsq() > 0.25) { away = Mx.Nrm(d); break; }
            }
            if (away.Lsq() > 0.5)
                _flight.FlyPointTo(_blocks, connPos, connPos + away * 2.0, _bcnVel, 1.5,
                    GetWorkerDockAlignMatrix(), -_bcnFwd, _bcnUp, true, 1.0, 2.0);
            else
                _flight.FlyPointTo(_blocks, connPos, connPos, _bcnVel, 1.0,
                    GetWorkerDockAlignMatrix(), -_bcnFwd, _bcnUp, true, 1.0, 2.0);
        }

        void TickFinalDocking()
        {
            if (_blocks.Controller == null || _blocks.DockConnector == null) { SetState(MinerState.Stopped); return; }

            if (_blocks.DockConnector.IsConn())
            {
                CompleteDocking();
                return;
            }
            if (_blocks.DockConnector.Status == MyShipConnectorStatus.Connectable)
            {
                _blocks.DockConnector.Connect();
                if (_blocks.DockConnector.IsConn())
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
                SetDockApproach(true);
                return;
            }

            Vector3D estConn = EstimateMotherConnPos();
            Vector3D estCenter = EstimateMotherCenter();
            Vector3D connPos = _blocks.DockConnector.Pos();

            // Final descent: voxels, grids and players between the worker and the mother
            if (TickDockPathHold(true))
            {
                _dockStableTicks = 0;
                // Back to the approach phase (not shadowing), which keeps holding while the obstacle is there
                SetDockApproach(false);
                return;
            }

            Vector3D rel = connPos - estConn;
            double along = Mx.Dot(rel, _bcnFwd);
            Vector3D latVec = rel - _bcnFwd * along;

            if (latVec.Len() > 3.5 || along < -1.0)
            {
                _dockStableTicks = 0;
                _dockNote = "Aborted -> Shadowing (offset)";
                SetDockApproach(true);
                return;
            }

            double closeSpeed = along > 18.0 ? 5.5 : (along > 6.0 ? 2.5 : (along > 1.8 ? 1.0 : 0.45));
            if (IsInsideMotherObb(connPos, estCenter, _bcnHasObb, _bcnObbF, _bcnObbU, _bcnObbH))
                closeSpeed = Mx.Min(closeSpeed, _cfg.InsideObbMaxSpeed);

            Vector3D target = estConn - _bcnFwd * 0.05;

            _flight.FlyPointTo(_blocks, connPos, target, _bcnVel, closeSpeed,
                GetWorkerDockAlignMatrix(), -_bcnFwd, _bcnUp, true, 1.3, 2.6);
        }


        // Surround sensor (mode 4): 50 m on all sides, so the corridor to the mother is covered whatever way the sensor faces.
        void ArmDockPathSensor()
        {
            if (!_blocks.SensorOk()) return;
            _blocks.SetSensorSurroundBox();
            if (!_blocks.AvoidSensor.Enabled) _blocks.AvoidSensor.Enabled = true;
            SwitchSensorMode(4);
        }

        static bool IsPlayerType(MyDetectedEntityType t)
        {
            return t == MyDetectedEntityType.CharacterHuman || t == MyDetectedEntityType.CharacterOther;
        }

        static bool IsGridType(MyDetectedEntityType t)
        {
            return t == MyDetectedEntityType.SmallGrid || t == MyDetectedEntityType.LargeGrid;
        }

        // Nearest point of a detection to the worker: hit position when known, else the bounding box.
        static Vector3D DetectionPoint(MyDetectedEntityInfo e, Vector3D from)
        {
            if (e.HitPosition.HasValue) return e.HitPosition.Value;
            return e.BoundingBox.Contains(from) == ContainmentType.Contains ? from : Vector3D.Clamp(from, e.BoundingBox.Min, e.BoundingBox.Max);
        }

        // Looks for voxels, other grids and players between the worker and the mother's dock connector.
        // The worker's own grid and the bound mother grid are ignored; other ships near the mother are not.
        // Returns "voxel", "grid" or "player", or null when the corridor is clear.
        string FindDockPathObstacle(Vector3D target)
        {
            IMySensorBlock sn = _blocks.AvoidSensor;
            if (sn == null || sn.Cls() || !sn.IsWorking || !sn.IsActive) return null;
            if (_tick < _sensorSettleUntil) return null;
            Vector3D pos = _blocks.Controller.Pos();
            Vector3D seg = target - pos;
            double len = seg.Len();
            if (len < 1.0) return null;
            Vector3D dir = seg / len;
            double corridor = _blocks.MinerRadius + 3.0;
            _rockBuf.Clear();
            sn.DetectedEntities(_rockBuf);
            string found = null;
            double bestAlong = Mx.DMax;
            for (int i = 0; i < _rockBuf.Cnt(); i++)
            {
                MyDetectedEntityInfo e = _rockBuf[i];
                if (e.IsEmpty()) continue;
                string kind;
                if (e.Type == MyDetectedEntityType.Asteroid || e.Type == MyDetectedEntityType.Planet) kind = "voxel";
                else if (IsPlayerType(e.Type)) kind = "player";
                else if (IsGridType(e.Type)) kind = "grid";
                else continue;
                if (kind == "grid")
                {
                    if (e.EntityId == Me.CubeGrid.EntityId) continue;
                    if (_motherGridId != 0 && e.EntityId == _motherGridId) continue;
                }
                Vector3D pt = DetectionPoint(e, pos);
                if (kind == "player" && Mx.Dist(pt, pos) <= _blocks.MinerRadius) continue;
                Vector3D rel = pt - pos;
                double along = Mx.Dot(rel, dir);
                if (along < 0.5 || along > len + 1.0) continue;
                double lat = (rel - dir * along).Len();
                double allow = corridor;
                if (kind == "voxel") allow = _blocks.MinerRadius + 1.5;
                if (lat > allow) continue;
                // Close to the connector the mother hull itself is not the target grid only if ids differ; already filtered.
                if (along < bestAlong)
                {
                    bestAlong = along;
                    found = kind;
                }
            }
            return found;
        }

        // Holds station relative to the mother while something is between the worker and the dock connector.
        // holdFlight = false only reports (caller already holds). Returns true when blocked and flight was taken over.
        bool TickDockPathHold(bool holdFlight)
        {
            if (_blocks.Controller == null) return false;
            if (!_hasBeacon || (_tick - _bcnTick) >= 180) return false;
            ArmDockPathSensor();
            Vector3D target = EstimateMotherConnPos();
            string kind = FindDockPathObstacle(target);
            if (kind == null)
            {
                if (_dockNote.StartsWith("Path blocked (", StringComparison.Ordinal)) { _dockNote = ""; _displayDirty = true; }
                return false;
            }
            if (kind == "voxel") _lastClusterRockTick = _tick;
            string note = "Path blocked (" + kind + ")";
            if (_dockNote != note) { _dockNote = note; _displayDirty = true; }
            if (!holdFlight) return false;
            Vector3D connPos = _blocks.DockConnector != null ? _blocks.DockConnector.Pos() : _blocks.Controller.Pos();
            if (kind == "voxel") HoldClearOfDockRock(connPos);
            else
                _flight.FlyPointTo(_blocks, connPos, connPos, _bcnVel, 1.0,
                    GetWorkerDockAlignMatrix(), -_bcnFwd, _bcnUp, true, 1.0, 2.0);
            return true;
        }

        // Player ahead along travel during transit: stop and hold until the player is gone.
        bool TickPlayerAhead(Vector3D travelDir)
        {
            IMySensorBlock sn = _blocks.AvoidSensor;
            if (sn == null || sn.Cls() || !sn.IsWorking || !sn.IsActive || !sn.DetectPlayers) return false;
            if (_tick < _sensorSettleUntil || _blocks.Controller == null) return false;
            if (travelDir.Lsq() < 0.01) travelDir = _blocks.Controller.Wm().Forward;
            else travelDir = Mx.Nrm(travelDir);
            Vector3D pos = _blocks.Controller.Pos();
            _rockBuf.Clear();
            sn.DetectedEntities(_rockBuf);
            bool hit = false;
            for (int i = 0; i < _rockBuf.Cnt(); i++)
            {
                MyDetectedEntityInfo e = _rockBuf[i];
                if (e.IsEmpty() || !IsPlayerType(e.Type)) continue;
                Vector3D pt = DetectionPoint(e, pos);
                if (Mx.Dist(pt, pos) <= _blocks.MinerRadius) continue;
                Vector3D rel = pt - pos;
                double along = Mx.Dot(rel, travelDir);
                if (along < 0.0) continue;
                double lat = (rel - travelDir * along).Len();
                if (lat <= _blocks.MinerRadius + 3.0) { hit = true; break; }
            }
            if (!hit) return false;
            _flight.FlyVelocity(_blocks, Mx.Zero, _blocks.Controller.Wm(), travelDir, _blocks.Controller.Wm().Up, false, 2.5);
            if (_dockNote != "Path blocked (player)") { _dockNote = "Path blocked (player)"; _displayDirty = true; }
            return true;
        }

        // Players are watched while flying in transit (both directions), undocking and docking, never while working a shaft.
        void UpdateSensorPlayerDetection()
        {
            bool watch = _state == MinerState.Undocking || _state == MinerState.TransitToStandoff
                || _state == MinerState.Returning || _state == MinerState.DockApproach || _state == MinerState.FinalDocking;
            _blocks.SetSensorDetectPlayers(watch);
        }
        bool SensorWatchesPlayers()
        {
            return _state == MinerState.Undocking || _state == MinerState.TransitToStandoff
                || _state == MinerState.Returning || _state == MinerState.DockApproach || _state == MinerState.FinalDocking;
        }
        // Undocking: a player close to the hull (hull-clearance sensor) holds the worker with the mother's velocity.
        bool TickUndockPlayerHold(Vector3D pos)
        {
            IMySensorBlock sn = _blocks.AvoidSensor;
            if (sn == null || sn.Cls() || !sn.IsWorking || !sn.IsActive || !sn.DetectPlayers) return false;
            if (_tick < _sensorSettleUntil) return false;
            _rockBuf.Clear();
            sn.DetectedEntities(_rockBuf);
            for (int i = 0; i < _rockBuf.Cnt(); i++)
            {
                MyDetectedEntityInfo e = _rockBuf[i];
                if (e.IsEmpty() || !IsPlayerType(e.Type)) continue;
                if (Mx.Dist(DetectionPoint(e, pos), pos) <= _blocks.MinerRadius) continue;
                _flight.FlyPointTo(_blocks, pos, pos, UndockMotherVelAt(pos), 1.0,
                    _blocks.Controller.Wm(), _undockFwd, _undockUp, true, 1.0, 2.0);
                if (_dockNote != "Path blocked (player)") { _dockNote = "Path blocked (player)"; _displayDirty = true; }
                return true;
            }
            return false;
        }
        void CompleteDocking()
        {
            CaptureWorkerDockFrame();
            _flight.EnterDockedPowerMode(_blocks);
            _hasBeacon = false;
            if (!_resumeJobPending) _hasAsteroidPos = false;
            _hasDockRef = _blocks.Controller != null;
            if (_hasDockRef) _dockRefMat = _blocks.Controller.Wm();
            ResetResumeWait();
            _motherDodgeActive = false;
            _motherDodgeNote = "";
            _transitSpeedNote = "";
            _dockNote = "Docked";
            // Safely docked: the return reason is history now, not a live fault.
            if (_rtb != RtbReason.None) _lastRtb = _rtb;
            _rtb = RtbReason.None;
            _stuckTicks = 0;
            SetState(MinerState.Docked);
            SendRegistration();
            Save();
        }
    }
}
