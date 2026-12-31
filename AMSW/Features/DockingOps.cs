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

        // Mother connector accel (smoothed, m/s^2), hull accel vector (smoothed) and the rotation share of the connector velocity.
        double _mAcc;
        Vector3D _mAccV, _bcnRotVel;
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

        // Nose-forward latch for the current leg (see NoseFwdLeg); cleared on every state/phase entry.
        bool _noseFwd;

        bool CaptureWorkerDockFrame()
        {
            var wc = _blocks.DockConnector;
            if (wc == null || wc.Cls()) return No;
            if (wc.NotConn() || wc.OtherConnector == null) return No;

            var mc = wc.OtherConnector;
            var toMother = mc.Pos() - wc.Pos();
            if (toMother.Lsq() < 0.0025) return No;

            var wAxis = SnapToCardinalAxis(wc.Wm(), toMother);
            var mAxis = SnapToCardinalAxis(mc.Wm(), -toMother);
            var mUpAxis = GetPerpCardinalAxisIndex(mAxis);
            var mUpWorld = GetCardinalAxis(mc.Wm(), mUpAxis);
            var wUpAxis = SnapToPerpCardinalAxis(wc.Wm(), mUpWorld, wAxis);

            var changed = !_hasWorkerDockFrame || _workerDockAxis != wAxis || _workerDockUpAxis != wUpAxis;
            _hasWorkerDockFrame = Yes;
            _workerDockAxis = wAxis;
            _workerDockUpAxis = wUpAxis;
            return changed;
        }

        Vector3D GetWorkerDockOutwardDir()
        {
            var wc = _blocks.DockConnector;
            if (wc == null || wc.Cls()) return VFw;
            var axis = _hasWorkerDockFrame ? _workerDockAxis : GuessDefaultConnectorAxis(wc);
            return GetCardinalAxis(wc.Wm(), axis);
        }

        MatrixD GetWorkerDockAlignMatrix()
        {
            var wc = _blocks.DockConnector;
            if (wc == null || wc.Cls()) return _blocks.Controller.Wm();
            var axis = _hasWorkerDockFrame ? _workerDockAxis : GuessDefaultConnectorAxis(wc);
            var upAxis = _hasWorkerDockFrame ? _workerDockUpAxis : GetPerpCardinalAxisIndex(axis);
            return BuildAlignedMatrix(wc.Wm(), axis, upAxis);
        }

        void BeginRequestDock()
        {
            _hasBeacon = No;
            _dockStableTicks = 0;
            _lastDockReqTick = -9999;
            _wantDock = Yes;
            _hoverHold = No;
            _hoverCommand = No;
            RejectCommandedHover();
            _dockNote = "Waiting for dock clearance";
            SetReturnTransit(No);
        }

        void EnterHoverHold()
        {
            _hoverHold = Yes;
            _wantDock = No;
            var note = _awaitShaft ? "Waiting for shaft" : TxHoldingHover;
            if (_dockNote != note) { _dockNote = note; _displayDirty = Yes; }
            if (!InShadowPhase())
                SetDockApproach(Yes);
        }

        void TickHoldHover()
        {
            if (_blocks.Controller == null) return;
            var pos = _blocks.Controller.Pos();
            var fresh = _hasBeacon && (_tick - _bcnTick) < 180 && _bcnHasObb;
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
                hasObb = Yes;
            }
            else if (_hasHoverFrame)
            {
                center = _hovCenter;
                f = _hovFrameF;
                u = _hovFrameU;
                h = _hovFrameH;
                hasObb = Yes;
            }
            else
            {
                center = _jobMotherCenter;
                f = _jobObbF;
                u = _jobObbU;
                h = _jobObbH;
                hasObb = _hasJobObb;
            }
            // Waiting for a shaft, waiting for a dock, or holding hover: go straight to this worker's own hover slot.
            var goal = pos;
            if (_hasHover)
            {
                var gf = f.Lsq() > 0.25 ? f : VFw;
                var gu = u.Lsq() > 0.25 ? u : VUp;
                goal = FromGridLocal(center, gf, gu, _hovR, _hovU, _hovB);
            }
            bool isDetour;
            var nav = RouteAroundMother(pos, goal, center, hasObb, f, u, h, out isDetour);
            var spd = ComputeTransitSpeed(pos, center, hasObb, f, u, h);
            var vel = fresh ? _bcnVel : Zero;
            // Nose along the travel direction only on a long leg (NoseFwdLeg); otherwise and once there hold current facing.
            var toNav = nav - pos;
            var fwdAim = NoseFwdLeg(Dist(pos, goal)) && toNav.Lsq() > 4.0 ? toNav / toNav.Len() : _blocks.Controller.Wm().Forward;
            fwdAim = GuardPostBackoutTurn(fwdAim);
            _flight.FlyPointTo(_blocks, pos, nav, vel, spd, _blocks.Controller.Wm(), fwdAim, _blocks.Controller.Wm().Up, No, 0.9, 1.8);
            var note = _awaitShaft ? "Waiting for shaft" : TxHoldingHover;
            if (_dockNote != note) { _dockNote = note; _displayDirty = Yes; }
        }

        // Turn nose-forward only when the leg is longer than 10 hull lengths; latched until within 3 m of the goal
        // or the next state/phase entry, so it never flips at the threshold. The turn runs while translating.
        bool NoseFwdLeg(double dist)
        {
            _noseFwd = dist > 10.0 * HullLen() || (_noseFwd && dist > 3.0);
            return _noseFwd;
        }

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
                    // Beacon velocity is the hull's (centre of mass), without the turn at the connector. Connector accel =
                    // hull accel + w^2 r + dw/dt r (r = lever from her centre), halved into a running average per beacon.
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

        // Between beacons: hull velocity + turn share at the connector + half the smoothed hull accel (accel term <= 1.5 s).
        double BcnDt() { return Clamp((_tick - _bcnTick) / 60.0, 0.0, 2.5); }

        Vector3D ConnVel() { return _bcnVel + _bcnRotVel + _mAccV * Min(BcnDt(), 1.5); }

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
            if (!hasObb) return No;
            return IsInsideBox(pos, center, f, u, h + V3(HullInflate()));
        }

        bool IsClearOfAsteroid(Vector3D pos)
        {
            if (!_hasAsteroidPos) return No;
            return Dist(pos, _asteroidPos) > _cfg.AsteroidClearDist;
        }

        // Hover distance along the connector's true outward axis:
        // HoverClearance (default 25 m) + minerRadius outside the mothership's OBB face.
        // Falls back cleanly to HoverDist (50 m) if no OBB is available from an older beacon.
        double ComputeHoverDist(Vector3D conn, Vector3D axis, Vector3D center, bool hasObb, Vector3D f, Vector3D u, Vector3D h)
        {
            if (hasObb)
                return BoxExtentAlong(conn, axis, center, f, u, h) + _blocks.MinerRadius + _cfg.HoverClearance;
            return Max(_cfg.ApproachDist, _blocks.MinerRadius + 15.0);
        }

        // Dynamic standoff outside mothership OBB when mothership is moving/rotating too fast to dock.
        // Scales with worker's live worst-case braking acceleration so heavy ore-loaded miners hold further away.
        Vector3D ComputeShadowApproachPoint(Vector3D estConn, Vector3D estMotherCenter, out double clearance)
        {
            var aMin = Max(0.5, _flight.SafeBrakeAccel(_blocks));
            var vMother = _bcnVel.Len();
            var stopMargin = (vMother * vMother) / (2.0 * aMin) + vMother * 1.5;
            var lever = _bcnHasMotherBounds ? Max(10.0, _bcnMotherRadius) : 30.0;
            var turnMargin = _bcnAngSpeed * lever * 2.5;
            clearance = Clamp(_cfg.HoverClearance + stopMargin + turnMargin, _cfg.ShadowMinClearance, _cfg.ShadowMaxClearance);

            double dist;
            if (_bcnHasObb)
                dist = BoxExtentAlong(estConn, _bcnFwd, estMotherCenter, _bcnObbF, _bcnObbU, _bcnObbH) + _blocks.MinerRadius + clearance;
            else
                dist = Max(ComputeHoverDist(estConn, _bcnFwd, estMotherCenter, No, _bcnObbF, _bcnObbU, _bcnObbH), _blocks.MinerRadius + clearance);

            return estConn + _bcnFwd * dist;
        }

        // Speed selector:
        // 1) Inside mothership OBB (+ skin margin): capped to InsideObbMaxSpeed (default 3.5 m/s).
        // 2) Deep space (> 2 km from the asteroid GPS and from the mother): 100 m/s.
        // 3) Otherwise: conservative sensor-cone braking speed.
        double ComputeTransitSpeed(Vector3D pos, Vector3D center, bool hasObb, Vector3D f, Vector3D u, Vector3D h)
        {
            if (IsInsideMotherObb(pos, center, hasObb, f, u, h))
            {
                return _cfg.InsideObbMaxSpeed;
            }

            var nearSpeed = _flight.ComputeSafeTransitSpeed(_blocks, _cfg);
            if (InClusterRockCooldown())
            {
                return nearSpeed;
            }
            // Deep space: more than 2 km from both the asteroid GPS and the mother: full 100 m/s.
            // Avoidance and the player watch still brake at once when something is detected ahead.
            var motherKnown = hasObb || _hasJobMotherBounds || _hasHoverFrame || (_hasBeacon && _bcnHasMotherBounds);
            if (_hasAsteroidPos && motherKnown && Dist(pos, _asteroidPos) > 2000.0 && Dist(pos, center) > 2000.0)
            {
                return 100.0;
            }
            return nearSpeed;
        }

        // Perpendicular evasive dodge when a faster mothership is closing on the worker's corridor.
        bool TickMotherDodge()
        {
            if (!_hasBeacon || (_tick - _bcnTick) > 180 || _blocks.Controller == null || _blocks.Controller.Cls())
            {
                _motherDodgeActive = No;
                _motherDodgeNote = "";
                return No;
            }

            var wPos = _blocks.Controller.Pos();
            var wVel = _blocks.Controller.Lv();
            var mCenter = EstimateMotherCenter();
            var mVel = _bcnVel;

            var relPos = wPos - mCenter;
            var dist = relPos.Len();
            var relVel = mVel - wVel;
            var relSpdSq = relVel.Lsq();

            if (dist < 0.1 || relSpdSq < 2.25)
            {
                _motherDodgeActive = No;
                _motherDodgeNote = "";
                return No;
            }

            var closingSpeed = Dot(relVel, relPos) / dist;
            var minClose = _motherDodgeActive ? 1.5 : 3.0;
            if (closingSpeed <= minClose)
            {
                _motherDodgeActive = No;
                _motherDodgeNote = "";
                return No;
            }

            var aMin = Max(0.5, _flight.SafeBrakeAccel(_blocks));
            var horizon = Clamp((closingSpeed / aMin) + 3.0, 2.5, 12.0) + (_motherDodgeActive ? 2.0 : 0.0);
            var tCpa = Dot(relPos, relVel) / relSpdSq;
            if (tCpa < 0.0 || tCpa > horizon)
            {
                _motherDodgeActive = No;
                _motherDodgeNote = "";
                return No;
            }

            var cpaPos = wPos - relVel * tCpa;
            var margin = _blocks.MinerRadius + _cfg.MotherSafetyMargin + 8.0 + (_motherDodgeActive ? 6.0 : 0.0);
            bool hitsCorridor;
            if (_bcnHasObb)
                hitsCorridor = IsInsideBox(cpaPos, mCenter, _bcnObbF, _bcnObbU, _bcnObbH + V3(margin));
            else
                hitsCorridor = Dist(cpaPos, mCenter) < (_bcnMotherRadius + margin);

            if (!hitsCorridor)
            {
                _motherDodgeActive = No;
                _motherDodgeNote = "";
                return No;
            }

            var vDir = relVel / Sqrt(relSpdSq);
            var dodgeDir = PickPerpDodgeDir(relPos, vDir);
            if (_motherDodgeActive && Dot(dodgeDir, _motherDodgeDir) < -0.25)
                dodgeDir = _motherDodgeDir; // keep consistent side while actively clearing

            _motherDodgeActive = Yes;
            _motherDodgeDir = dodgeDir;
            var burnSpd = Clamp(closingSpeed * 1.25, 18.0, 45.0);
            var desVel = dodgeDir * burnSpd;

            _flight.FlyVelocity(_blocks, desVel, _blocks.Controller.Wm(),
                _blocks.Controller.Wm().Forward, _blocks.Controller.Wm().Up, No, 3.0);
            _motherDodgeNote = "Dodge mother (" + closingSpeed.F0() + "m/s)";
            _dockNote = _motherDodgeNote;
            return Yes;
        }

        Vector3D PickPerpDodgeDir(Vector3D relPos, Vector3D vDir)
        {
            var perp = relPos - vDir * Dot(relPos, vDir);
            if (perp.Lsq() > 1.0)
                return Nrm(perp);

            // Head-on tie-break: pick the OBB axis most perpendicular to vDir with the smallest half-extent
            if (_bcnHasObb)
            {
                var r = Crs(_bcnObbF, _bcnObbU);
                var bestAxis = _bcnObbU;
                var bestScore = DMax;
                for (var k = 0; k < 3; k++)
                {
                    var ax = (k == 0) ? r : (k == 1 ? _bcnObbU : _bcnObbF);
                    var h = (k == 0) ? _bcnObbH.X : (k == 1 ? _bcnObbH.Y : _bcnObbH.Z);
                    var p = ax - vDir * Dot(ax, vDir);
                    if (p.Lsq() < 0.04) continue;
                    var sc = h / Sqrt(p.Lsq());
                    if (sc < bestScore) { bestScore = sc; bestAxis = Nrm(p); }
                }
                return bestAxis;
            }

            var fb = Crs(vDir, VUp);
            if (fb.Lsq() < 0.04) fb = Crs(vDir, Vector3D.Right);
            return Nrm(fb);
        }

        void ResetMotherDetour()
        {
            _motherDetourActive = No;
            _motherTightTier = No;
            _hasMotherDetourWp = No;
        }

        // Straight to goal unless that segment clips the mothership OBB + (miner radius + HullMargin).
        // Hysteresis: a detour starts when pos -> goal hits the routing box, and ends only when pos -> goal clears
        // the routing box inflated by MotherDetourExitMargin (2 m), or when the kept waypoint (4 m outside the face)
        // is reached and pos -> goal clears the routing box itself. Waypoints are 4 m out and the exit margin is 2 m,
        // so the band between them lets the worker leave the detour without the 2 m test trapping it at the waypoint.
        Vector3D RouteAroundMother(Vector3D pos, Vector3D goal, Vector3D center, bool hasObb, Vector3D f, Vector3D u, Vector3D h, out bool isDetour)
        {
            isDetour = No;
            if (!hasObb) { ResetMotherDetour(); return goal; }
            var hOuter = h + V3(HullInflate());
            var inOuter = IsInsideBox(pos, center, f, u, hOuter) || IsInsideBox(goal, center, f, u, hOuter);
            if (_motherTightTier)
            {
                var hHold = hOuter + V3(MotherTierMargin);
                if (!IsInsideBox(pos, center, f, u, hHold) && !IsInsideBox(goal, center, f, u, hHold))
                    _motherTightTier = No;
            }
            else if (inOuter)
                _motherTightTier = Yes;
            if (_hasMotherDetourWp && _motherDetourWpTight != _motherTightTier) _hasMotherDetourWp = No;

            var hBox = _motherTightTier ? h + V3(TightHullInflate()) : hOuter;
            var push = (_motherTightTier && _vein.HasPlan && _hasAsteroidPos && Dist(pos, _asteroidPos) < _cfg.AsteroidClearDist) ? _vein.DigDir : Zero;

            var blockedBase = SegmentHitsBox(pos, goal, center, f, u, hBox);
            var hExit = hBox + V3(MotherDetourExitMargin);
            var goalInsideExit = IsInsideBox(goal, center, f, u, hExit);
            if (_motherDetourActive)
            {
                // If the goal itself lies inside the exit band, fall back to the plain box test so the detour can still end.
                if (!blockedBase && (goalInsideExit || !SegmentHitsBox(pos, goal, center, f, u, hExit)))
                {
                    _motherDetourActive = No;
                    _hasMotherDetourWp = No;
                }
            }
            else if (blockedBase)
                _motherDetourActive = Yes;

            if (!_motherDetourActive) return goal;
            isDetour = Yes;

            var hasPrev = _hasMotherDetourWp;
            var prevLocal = _motherDetourWpLocal;
            if (_hasMotherDetourWp)
            {
                var wp = FromBoxLocal(_motherDetourWpLocal, center, f, u);
                if (Dist(pos, wp) <= MotherDetourReach)
                {
                    if (!blockedBase)
                    {
                        // Reached the waypoint and the straight line to the goal clears the routing box: detour done.
                        _motherDetourActive = No;
                        _hasMotherDetourWp = No;
                        isDetour = No;
                        return goal;
                    }
                    _hasMotherDetourWp = No;
                }
                else
                {
                    var posInside = IsInsideBox(pos, center, f, u, hBox);
                    var legClear = posInside || !SegmentHitsBox(pos, wp, center, f, u, hBox);
                    var goalInsideBase = IsInsideBox(goal, center, f, u, hBox);
                    var outClear = goalInsideBase || !SegmentHitsBox(wp, goal, center, f, u, hBox);
                    if (legClear && outClear) return wp;
                    _hasMotherDetourWp = No;
                }
            }

            bool dummy;
            Vector3D chosen;
            if (blockedBase)
                chosen = ComputeBoxAvoidWaypoint(pos, goal, center, f, u, hBox, out dummy, push, MotherDetourPad, hasPrev, prevLocal);
            else
                // Held by the exit margin only: the plain box is clear, so route around the exit box to get a waypoint beyond it.
                chosen = ComputeBoxAvoidWaypoint(pos, goal, center, f, u, hExit, out dummy, push, MotherDetourPad - MotherDetourExitMargin + 1.0, hasPrev, prevLocal);
            _motherDetourWpLocal = ToBoxLocal(chosen, center, f, u);
            _motherDetourWpTight = _motherTightTier;
            _hasMotherDetourWp = Yes;
            return chosen;
        }

        // Hover point directly above the live (velocity-predicted) mother connector along its captured outward axis.
        Vector3D ComputeHighApproachPoint(Vector3D estConn, Vector3D estMotherCenter)
        {
            return estConn + _bcnFwd * ComputeHoverDist(estConn, _bcnFwd, estMotherCenter, _bcnHasObb, _bcnObbF, _bcnObbU, _bcnObbH);
        }

        // 0 = steady, 1 = hold (small disturbance), 2 = back off to the shadow point. No speed limit except near the
        // game's max speed (no headroom to catch up); accel is the connector's (turns included) against DockAccelPct of
        // the worker's weakest-axis thrust accel, holding from half of that.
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

        // Direct dock (caller: steady mother, path clear, no detour): in front of the connector inside the cone, 1-150 m
        // out, closing no faster than the descent would, aligned; beyond the hover point the line to it must miss her box.
        bool TryDirectDock(Vector3D connPos, Vector3D estConn)
        {
            var al = Dot(connPos - estConn, _bcnFwd);
            if (!InDockCone(connPos, estConn) || al < 1.0 || al > 150.0
                || (_blocks.Controller.Lv() - ConnVel()).Len() > Max(3.0, al * 0.15) || _flight.LastAlignErrRad > 0.2) return No;
            var c = EstimateMotherCenter();
            var hp = ComputeHighApproachPoint(estConn, c);
            if (al > Dist(hp, estConn) + 5.0 && _bcnHasObb
                && SegmentHitsBox(connPos, hp, c, _bcnObbF, _bcnObbU, _bcnObbH + V3(_blocks.MinerRadius))) return No;
            _dockNote = "Direct dock";
            SetState(MinerState.FinalDocking);
            return Yes;
        }

        void TickRequestingDock()
        {
            if (TickMotherDodge()) return;

            if (_tick - _lastDockReqTick >= 150)
            {
                SendDockRequest();
                _lastDockReqTick = _tick;
            }

            var cleared = _hasBeacon && (_tick - _bcnTick) < 180 && _bcnReady != 0;
            if (cleared) SetReturnTransit(Yes);
            else TickHoldHover();
            if (_blocks.Controller != null && TickDockPathHold(No, EstimateMotherConnPos() - _blocks.Controller.Pos(), Dist(EstimateMotherConnPos(), _blocks.Controller.Pos()) + _blocks.MinerRadius)) return;
        }

        void TickTransitToMother()
        {
            if (_blocks.Controller == null || _blocks.DockConnector == null) { SetState(MinerState.Stopped); return; }
            if (_hasBeacon && (_tick - _bcnTick) < 180 && _bcnReady == 0)
            {
                SetReturnTransit(No);
                return;
            }

            if (_tick - _bcnTick > 240 && _tick - _lastDockReqTick >= 150)
            {
                SendDockRequest();
                _lastDockReqTick = _tick;
            }

            if (TickMotherDodge()) return;

            var estConn = EstimateMotherConnPos();
            var estCenter = EstimateMotherCenter();
            var highApproach = ComputeHighApproachPoint(estConn, estCenter);
            // Route from the controller: the dock connector swings several metres when the worker turns in place.
            var pos = _blocks.Controller.Pos();
            var safeSpeed = ComputeTransitSpeed(pos, estCenter, _bcnHasObb, _bcnObbF, _bcnObbU, _bcnObbH);

            // Straight from wherever backout ended to the dock approach point (no lane/above-site waypoint);
            // only the mother OBB detour and avoidance may bend the line.
            var isDetour = No;
            var navTarget = RouteAroundMother(pos, highApproach, estCenter, _bcnHasObb, _bcnObbF, _bcnObbU, _bcnObbH, out isDetour);

            var toNav = navTarget - pos;
            var navDist = toNav.Len();
            var goalDist = Dist(pos, highApproach);
            var travelDir = navDist > 0.5 ? (toNav / navDist) : -_bcnFwd;

            if (_avoid.TickAvoid(_blocks, _flight, _blocks.Controller.Pos(), travelDir, safeSpeed,
                Me.Gid(), _motherGridId,
                estCenter, _bcnHasMotherBounds ? _bcnMotherRadius : 0.0,
                Zero, No))
            {
                if (_avoid.LastThreatIsAsteroid) _lastClusterRockTick = _tick;
                NoteTransitAsteroid(_blocks.Controller.Pos());
                _dockNote = _avoid.StatusNote;
                return;
            }

            if (TickDockPathHold(Yes, travelDir, DMax)) return;
            string why;
            if (!isDetour && MotherDockState(out why) == 0 && TryDirectDock(_blocks.DockConnector.Pos(), estConn)) return;

            _dockNote = isDetour ? "Routing around mother" : "To high approach";

            // Nose-forward only on a leg longer than 10 hull lengths (NoseFwdLeg), turning while it keeps moving;
            // otherwise hold the current facing. The docking orientation is only taken in DockApproach / FinalDocking.
            _flight.FlyPointTo(_blocks, pos, navTarget, _bcnVel, safeSpeed,
                _blocks.Controller.Wm(), GuardPostBackoutTurn(NoseFwdLeg(goalDist) ? travelDir : _blocks.Controller.Wm().Forward), _bcnUp, No, 0.85, 1.8);

            if (!isDetour && goalDist < 6.0)
            {
                _dockStableTicks = 0;
                SetDockApproach(No);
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
                SetReturnTransit(No);
                return;
            }

            if (_tick - _bcnTick > 240 && _tick - _lastDockReqTick >= 150)
            {
                SendDockRequest();
                _lastDockReqTick = _tick;
            }

            if (TickMotherDodge()) return;

            var estConn = EstimateMotherConnPos();
            var estCenter = EstimateMotherCenter();
            var connPos = _blocks.DockConnector.Pos();

            string why;
            var ms = MotherDockState(out why);
            var stable = ms < 2;

            var shadowClear = _cfg.HoverClearance;
            var goalPoint = stable
                ? ComputeHighApproachPoint(estConn, estCenter)
                : ComputeShadowApproachPoint(estConn, estCenter, out shadowClear);

            // Even while shadowing, never cut through the mothership hull if the mothership turned
            var ctrlPos = _blocks.Controller.Pos();
            bool isDetour;
            var navTarget = RouteAroundMother(ctrlPos, goalPoint, estCenter, _bcnHasObb, _bcnObbF, _bcnObbU, _bcnObbH, out isDetour);

            if (isShadowing)
            {
                // Chasing a moving mother: travel box along the direction to the nav target
                var toNav = navTarget - ctrlPos;
                var travelDir = toNav.Lsq() > 0.25 ? Nrm(toNav) : _blocks.Controller.Wm().Forward;
                var safeSpd = _flight.ComputeSafeTransitSpeed(_blocks, _cfg);
                if (_avoid.TickAvoid(_blocks, _flight, _blocks.Controller.Pos(), travelDir, safeSpd,
                    Me.Gid(), _motherGridId,
                    estCenter, _bcnHasMotherBounds ? _bcnMotherRadius : 0.0,
                    Zero, No))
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

            // Approach, shadowing and hover: voxels, grids and players ahead along the direction of travel
            var approachTravel = navTarget - ctrlPos;
            if (TickDockPathHold(Yes, approachTravel.Lsq() > 0.25 ? approachTravel : estConn - ctrlPos, Dist(estConn, ctrlPos) + _blocks.MinerRadius))
            {
                _dockStableTicks = 0;
                return;
            }

            var maxSpd = Max(8.0, _bcnVel.Len() + 8.0);
            if (InClusterRockCooldown())
                maxSpd = Min(maxSpd, _flight.ComputeSafeTransitSpeed(_blocks, _cfg));
            if (IsInsideMotherObb(connPos, estCenter, _bcnHasObb, _bcnObbF, _bcnObbU, _bcnObbH))
                maxSpd = Min(maxSpd, _cfg.InsideObbMaxSpeed);

            // While clearing the mother hull fly the controller to the detour waypoint; otherwise fly the connector to the hover point.
            _flight.FlyPointTo(_blocks, isDetour ? ctrlPos : connPos, navTarget, ConnVel(), maxSpd,
                GetWorkerDockAlignMatrix(), -_bcnFwd, _bcnUp, Yes, 1.1, 2.2);

            if (isDetour)
            {
                _dockStableTicks = 0;
                _dockNote = "Clearing mother hull";
                return;
            }

            if (!stable)
            {
                _dockStableTicks = 0;
                _dockNote = "Shadowing " + shadowClear.F0() + "m: " + why;
                if (!isShadowing) SetDockApproach(Yes);
                return;
            }

            // Small disturbance: keep station at the hover point (relative to her), no descent until steady again.
            if (ms > 0)
            {
                _dockStableTicks = 0;
                _dockNote = "Dock hold: " + why;
                return;
            }
            if (TryDirectDock(connPos, estConn)) return;

            var distErr = Dist(connPos, goalPoint);
            var relVel = (_blocks.Controller.Lv() - ConnVel()).Len();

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
            var away = Zero;
            for (var i = 0; i < _rockBuf.Cnt(); i++)
            {
                var e = _rockBuf[i];
                if (!IsVox(e.Type)) continue;
                if (!e.HitPosition.HasValue) continue;
                var d = connPos - e.HitPosition.Value;
                if (d.Lsq() > 0.25) { away = Nrm(d); break; }
            }
            if (away.Lsq() > 0.5)
                _flight.FlyPointTo(_blocks, connPos, connPos + away * 2.0, _bcnVel, 1.5,
                    GetWorkerDockAlignMatrix(), -_bcnFwd, _bcnUp, Yes, 1.0, 2.0);
            else
                _flight.FlyPointTo(_blocks, connPos, connPos, _bcnVel, 1.0,
                    GetWorkerDockAlignMatrix(), -_bcnFwd, _bcnUp, Yes, 1.0, 2.0);
        }

        int _fdHold;
        Vector3D _fdRel;

        // Dock cone: in front of the connector, sideways error at most 3.5 m + along x tan 20 deg (0.364).
        bool InDockCone(Vector3D connPos, Vector3D estConn)
        {
            var rel = connPos - estConn;
            var a = Dot(rel, _bcnFwd);
            return (rel - _bcnFwd * a).Len() <= 3.5 + Max(0.0, a) * 0.364;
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
            var ms = MotherDockState(out why);
            if (ms > 1)
            {
                _dockStableTicks = 0;
                _dockNote = "Aborted -> Shadowing (" + why + ")";
                SetDockApproach(Yes);
                return;
            }

            var estConn = EstimateMotherConnPos();
            var estCenter = EstimateMotherCenter();
            var connPos = _blocks.DockConnector.Pos();

            // Final descent: voxels, grids and players between the worker and the mother. Hold this spot relative to the
            // mother (offset from her connector saved when the hold starts) and carry on when it clears; after 30 s blocked,
            // fall back to the approach phase (which keeps holding while the obstacle is there).
            var rel = connPos - estConn;
            var along = Dot(rel, _bcnFwd);
            var lat = (rel - _bcnFwd * along).Len();

            // Can't recover safely: behind the connector plane or about twice the cone off the line -> shadow point.
            if (along < -0.5 || lat > 7.0 + Max(0.0, along) * 0.73)
            {
                _dockStableTicks = 0;
                _dockNote = "Aborted -> Shadowing (offset)";
                SetDockApproach(Yes);
                return;
            }

            // Hold relative to the mother (her connector velocity fed forward) and resume the descent when it clears:
            // path blocked or mother maneuvering -> keep the offset saved when the hold began; off the cone -> slide back
            // onto the connector axis at this distance. 30 s in holds -> approach phase.
            TickDockPathHold(No, estConn - connPos, Dist(estConn, connPos) + _blocks.MinerRadius);
            var blocked = _dockNote.Sw(TxPathBlocked);
            var cone = InDockCone(connPos, estConn);
            if (blocked || ms > 0 || !cone)
            {
                _dockStableTicks = 0;
                if (_fdHold++ == 0) _fdRel = rel;
                if (_fdHold > 1800) { SetDockApproach(No); return; }
                if (!blocked) _dockNote = "Dock hold: " + (cone ? why : "off line");
                _flight.FlyPointTo(_blocks, connPos, blocked || cone ? estConn + _fdRel : estConn + _bcnFwd * Max(2.0, along), ConnVel(), 1.5,
                    GetWorkerDockAlignMatrix(), -_bcnFwd, _bcnUp, Yes, 1.0, 2.0);
                return;
            }
            _fdHold = 0;

            // Long direct descents close at up to 0.3 m/s per metre out (<= 25 m/s, brake-limited by FlyPointTo).
            var closeSpeed = along > 18.0 ? Min(25.0, along * 0.3) : (along > 6.0 ? 2.5 : (along > 1.8 ? 1.0 : 0.45));
            if (IsInsideMotherObb(connPos, estCenter, _bcnHasObb, _bcnObbF, _bcnObbU, _bcnObbH))
                closeSpeed = Min(closeSpeed, _cfg.InsideObbMaxSpeed);

            // Aim at the connector axis about 2.75 x the sideways error out (inside the 20 deg cone), so an off-axis start
            // (direct dock) slides onto the axis while closing; on the axis this is the connector itself.
            var target = estConn + _bcnFwd * (Min(Max(0.0, along), lat * 2.75) - 0.05);

            _flight.FlyPointTo(_blocks, connPos, target, ConnVel(), closeSpeed,
                GetWorkerDockAlignMatrix(), -_bcnFwd, _bcnUp, Yes, 1.3, 2.6);
        }


        // Travel sensor (mode 4): long reach along travelDir, hull + margin on the sides, tight behind.
        void ArmTravelSensor(Vector3D travelDir, double reach)
        {
            if (!_blocks.SensorOk()) return;
            _blocks.SetSensorTravelBox(travelDir, reach, _cfg.SensorMargin);
            if (!_blocks.AvoidSensor.Enabled) _blocks.AvoidSensor.Enabled = Yes;
            SwitchSensorMode(4);
        }

        bool IsPlayerType(MyDetectedEntityType t)
        {
            return t == MyDetectedEntityType.CharacterHuman || t == MyDetectedEntityType.CharacterOther;
        }

        bool IsGridType(MyDetectedEntityType t)
        {
            return t == MyDetectedEntityType.SmallGrid || t == MyDetectedEntityType.LargeGrid;
        }

        // Nearest point of a detection to the worker: hit position when known, else the bounding box.
        Vector3D DetectionPoint(MyDetectedEntityInfo e, Vector3D from)
        {
            if (e.HitPosition.HasValue) return e.HitPosition.Value;
            return e.BoundingBox.Contains(from) == ContainmentType.Contains ? from : Vector3D.Clamp(from, e.BoundingBox.Min, e.BoundingBox.Max);
        }

        // Nearest voxel, other grid or player ahead along travelDir, within the side margin around the hull.
        // The worker's own grid and the bound mother grid are ignored by EntityId.
        // Returns "voxel", "grid" or "player", or null when the way ahead is clear.
        string FindTravelObstacle(Vector3D travelDir, double maxAlong)
        {
            var sn = _blocks.AvoidSensor;
            if (sn == null || sn.Cls() || !sn.IsWorking || !sn.IsActive) return null;
            if (_tick < _sensorSettleUntil || _blocks.Controller == null) return null;
            if (travelDir.Lsq() < 0.01) travelDir = _blocks.Controller.Wm().Forward;
            else travelDir = Nrm(travelDir);
            var pos = _blocks.Controller.Pos();
            var corridor = _blocks.MinerRadius + 3.0;
            _rockBuf.Clear();
            sn.DetectedEntities(_rockBuf);
            string found = null;
            var bestAlong = DMax;
            for (var i = 0; i < _rockBuf.Cnt(); i++)
            {
                var e = _rockBuf[i];
                if (e.IsEmpty()) continue;
                string kind;
                if (IsVox(e.Type)) kind = TxVoxel;
                else if (IsPlayerType(e.Type)) kind = "player";
                else if (IsGridType(e.Type)) kind = "grid";
                else continue;
                if (kind == "grid")
                {
                    if (e.EntityId == Me.Gid()) continue;
                    if (_motherGridId != 0 && e.EntityId == _motherGridId) continue;
                    // Mother subgrids and workers docked on her: box centre inside her hull box (+ this worker's radius) and
                    // moving with her (< 2 m/s relative). A ship crossing the path moves relative to her and still counts.
                    if (_bcnHasObb && IsInsideBox(e.BoundingBox.Center, EstimateMotherCenter(), _bcnObbF, _bcnObbU, _bcnObbH + V3(_blocks.MinerRadius))
                        && (new Vector3D(e.Velocity) - _bcnVel).Lsq() < 4.0) continue;
                }
                var pt = DetectionPoint(e, pos);
                if (kind == "player" && Dist(pt, pos) <= _blocks.MinerRadius) continue;
                var rel = pt - pos;
                var along = Dot(rel, travelDir);
                if (along < 0.5 || along > maxAlong) continue;
                var lat = (rel - travelDir * along).Len();
                var allow = kind == TxVoxel ? _blocks.MinerRadius + 1.5 : corridor;
                if (lat > allow) continue;
                if (along < bestAlong)
                {
                    bestAlong = along;
                    found = kind;
                }
            }
            return found;
        }

        // Holds station relative to the mother while something is ahead along the docking travel direction.
        // holdFlight = false only reports (caller already holds). Returns true when blocked and flight was taken over.
        bool TickDockPathHold(bool holdFlight, Vector3D travelDir, double maxAlong)
        {
            if (_blocks.Controller == null) return No;
            ArmTravelSensor(travelDir, Min(50.0, maxAlong));
            if (!_hasBeacon || (_tick - _bcnTick) >= 180) return No;
            var kind = FindTravelObstacle(travelDir, maxAlong);
            if (kind == null)
            {
                if (_dockNote.Sw(TxPathBlocked)) { _dockNote = ""; _displayDirty = Yes; }
                return No;
            }
            if (kind == TxVoxel) _lastClusterRockTick = _tick;
            var note = TxPathBlocked + kind + ")";
            if (_dockNote != note) { _dockNote = note; _displayDirty = Yes; }
            if (!holdFlight) return No;
            var connPos = _blocks.DockConnector != null ? _blocks.DockConnector.Pos() : _blocks.Controller.Pos();
            if (kind == TxVoxel) HoldClearOfDockRock(connPos);
            else
                _flight.FlyPointTo(_blocks, connPos, connPos, _bcnVel, 1.0,
                    GetWorkerDockAlignMatrix(), -_bcnFwd, _bcnUp, Yes, 1.0, 2.0);
            return Yes;
        }

        // Outbound transit: a player ahead along travel stops the worker until the player is gone.
        bool TickPlayerAhead(Vector3D travelDir)
        {
            if (FindTravelObstacle(travelDir, DMax) != "player") return No;
            _flight.FlyVelocity(_blocks, Zero, _blocks.Controller.Wm(), travelDir, _blocks.Controller.Wm().Up, No, 2.5);
            if (_dockNote != "Path blocked (player)") { _dockNote = "Path blocked (player)"; _displayDirty = Yes; }
            return Yes;
        }

        // Players are watched while flying in transit (both directions), undocking, docking and backing out, never while digging.
        void UpdateSensorPlayerDetection()
        {
            _blocks.SetSensorDetectPlayers(SensorWatchesPlayers());
        }
        bool SensorWatchesPlayers()
        {
            return _state == MinerState.Undocking || _state == MinerState.TransitToStandoff || _state == MinerState.BackingOut
                || _state == MinerState.Returning || _state == MinerState.DockApproach || _state == MinerState.FinalDocking;
        }
        void CompleteDocking()
        {
            CaptureWorkerDockFrame();
            _flight.EnterDockedPowerMode(_blocks);
            _hasBeacon = No;
            if (!_resumeJobPending) _hasAsteroidPos = No;
            _hasDockRef = _blocks.Controller != null;
            if (_hasDockRef) _dockRefMat = _blocks.Controller.Wm();
            ResetResumeWait();
            _motherDodgeActive = No;
            _motherDodgeNote = "";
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
