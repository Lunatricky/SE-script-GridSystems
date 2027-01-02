using System;
using Sandbox.ModAPI.Ingame;
using VRageMath;

namespace IngameScript
{
    partial class Program
    {
        // Waiting spot, approach / shadow, final descent and connect: copy-adapted from AMSW DockingOps.cs
        // (asteroid hold, mining resume and transit avoidance removed; the dock lessons are unchanged).
        const double MotherDetourPad = 4.0, MotherDetourExitMargin = 2.0, MotherDetourReach = 3.0, MotherTierMargin = 2.5;
        const string TxPathBlocked = "Path blocked (", TxVoxel = "voxel";

        // Waiting for a connector: hold the spot Dock Control gave us (box-local, so it moves and turns with her).
        void TickWait()
        {
            var ctrl = _blocks.Controller;
            if (!BeaconFresh(240)) { _flight.StopAllMotion(_blocks); _note = "Waiting for beacon"; return; }
            if (TickMotherDodge()) return;
            var c = EstimateMotherCenter();
            var pos = ctrl.Pos();
            var goal = FromBoxLocal(_spot, c, _bcnObbF, _bcnObbU);
            if (TickProgress(Dist(pos, goal), goal, Yes)) return;
            bool det;
            var nav = RouteAroundMother(pos, goal, c, _bcnHasObb, _bcnObbF, _bcnObbU, _bcnObbH, out det);
            // Far from the spot: the way-in speed and transit avoidance, as on the way to the hover point.
            var far = Dist(pos, goal) > 60.0;
            var travel = nav - pos;
            var maxSpd = far ? ComputeTransitSpeed(pos, c) : Max(8.0, _bcnVel.Len() + 8.0);
            if (far && _avoid.TickAvoid(_blocks, _flight, pos, travel, maxSpd, Me.CubeGrid.EntityId, _motherGridId, c, _bcnMotherRadius))
            {
                if (_avoid.LastThreatIsAsteroid) _lastClusterRockTick = _tick;
                _note = _avoid.StatusNote;
                return;
            }
            if (TickDockPathHold(Yes, travel, Dist(nav, pos) + _blocks.Half(travel))) return;
            if (!far && InClusterRockCooldown()) maxSpd = Min(maxSpd, _flight.ComputeSafeTransitSpeed(_blocks, _cfg));
            if (IsInsideMotherObb(pos, c, _bcnHasObb, _bcnObbF, _bcnObbU, _bcnObbH)) maxSpd = Min(maxSpd, _cfg.InsideObbMaxSpeed);
            _flight.FlyPointTo(_blocks, pos, nav, _bcnVel, maxSpd, ctrl.Wm(), _bcnObbF, _bcnObbU, Yes, 1.1, 2.2);
            _note = det ? "Clearing mother hull" : "Waiting in spot " + _slot;
        }

        void TickApproach()
        {
            var ctrl = _blocks.Controller;
            if (!BeaconFresh(240)) { _flight.StopAllMotion(_blocks); _note = "Waiting for beacon"; _dockStableTicks = 0; return; }
            if (TickMotherDodge()) { _dockStableTicks = 0; return; }
            if (_transit) { TickTransit(); return; }
            var estConn = EstimateMotherConnPos();
            var estCenter = EstimateMotherCenter();
            var connPos = _blocks.DockConnector.Pos();

            string why;
            var ms = MotherDockState(out why);
            var stable = ms < 2;
            var shadowClear = _cfg.HoverClearance;
            var goalPoint = stable ? ComputeHighApproachPoint(estConn, estCenter) : ComputeShadowApproachPoint(estConn, estCenter, out shadowClear);

            // Never cut through the carrier's hull if she turned.
            var ctrlPos = ctrl.Pos();
            if (TickProgress(Dist(ctrlPos, goalPoint), goalPoint, No)) return;
            bool isDetour;
            var navTarget = RouteAroundMother(ctrlPos, goalPoint, estCenter, _bcnHasObb, _bcnObbF, _bcnObbU, _bcnObbH, out isDetour);

            // Shadowing (chasing her): transit avoidance along the direction to the nav target.
            var approachTravel = navTarget - ctrlPos;
            if (!stable && _avoid.TickAvoid(_blocks, _flight, ctrlPos, approachTravel.Lsq() > 0.25 ? approachTravel : ctrl.Wm().Forward,
                _flight.ComputeSafeTransitSpeed(_blocks, _cfg), Me.CubeGrid.EntityId, _motherGridId, estCenter, _bcnMotherRadius))
            {
                if (_avoid.LastThreatIsAsteroid) _lastClusterRockTick = _tick;
                _dockStableTicks = 0;
                _note = _avoid.StatusNote;
                return;
            }
            // Voxels, grids and players ahead along the direction of travel.
            var pathDir = approachTravel.Lsq() > 0.25 ? approachTravel : estConn - ctrlPos;
            if (TickDockPathHold(Yes, pathDir, Dist(estConn, ctrlPos) + _blocks.Half(pathDir)))
            {
                _dockStableTicks = 0;
                return;
            }

            var maxSpd = Max(8.0, _bcnVel.Len() + 8.0);
            if (InClusterRockCooldown()) maxSpd = Min(maxSpd, _flight.ComputeSafeTransitSpeed(_blocks, _cfg));
            if (IsInsideMotherObb(connPos, estCenter, _bcnHasObb, _bcnObbF, _bcnObbU, _bcnObbH)) maxSpd = Min(maxSpd, _cfg.InsideObbMaxSpeed);

            // Clearing her hull: fly the controller to the detour waypoint; otherwise fly the connector to the hover point.
            _flight.FlyPointTo(_blocks, isDetour ? ctrlPos : connPos, navTarget, ConnVel(), maxSpd,
                GetDockAlignMatrix(), -_bcnFwd, _bcnUp, Yes, 1.1, 2.2);

            if (isDetour) { _dockStableTicks = 0; _note = "Clearing mother hull"; return; }
            if (!stable) { _dockStableTicks = 0; _note = "Shadowing " + shadowClear.F0() + "m: " + why; return; }
            // Small disturbance: keep station at the hover point (relative to her), no descent until steady again.
            if (ms > 0) { _dockStableTicks = 0; _note = "Dock hold: " + why; return; }
            if (TryDirectDock(connPos, estConn)) return;

            var distErr = Dist(connPos, goalPoint);
            var relVel = (ctrl.Lv() - ConnVel()).Len();
            if (distErr < 2.2 && _flight.LastAlignErrRad < 0.08 && relVel < 1.2)
            {
                _dockStableTicks++;
                _note = "Settling " + _dockStableTicks + "/" + _cfg.SettleTicks;
                if (_dockStableTicks >= _cfg.SettleTicks) { _note = "Final descent"; SetState(DockMsg.StFinal); }
            }
            else
            {
                _dockStableTicks = 0;
                _note = "Aligning hover";
            }
        }

        void TickFinal()
        {
            var wc = _blocks.DockConnector;
            if (wc.IsConn()) { CompleteDocking(); return; }
            if (wc.Status == MyShipConnectorStatus.Connectable)
            {
                wc.Connect();
                if (wc.IsConn()) { CompleteDocking(); return; }
            }

            string why;
            var ms = MotherDockState(out why);
            if (ms > 1) { _note = "Aborted -> Shadowing (" + why + ")"; SetState(DockMsg.StApproach); return; }

            var estConn = EstimateMotherConnPos();
            var estCenter = EstimateMotherCenter();
            var connPos = wc.Pos();
            var rel = connPos - estConn;
            var along = Dot(rel, _bcnFwd);
            var lat = (rel - _bcnFwd * along).Len();

            // Can't recover safely: behind the connector plane or about twice the cone off the line -> shadow point.
            if (along < -0.5 || lat > 7.0 + Max(0.0, along) * 0.73) { _note = "Aborted -> Shadowing (offset)"; SetState(DockMsg.StApproach); return; }

            // Hold relative to her: path blocked or she maneuvers -> keep the offset saved when the hold began; off the
            // cone -> slide back onto the connector axis at this distance. 30 s in holds -> approach phase.
            TickDockPathHold(No, estConn - connPos, Dist(estConn, connPos) + _blocks.Half(estConn - connPos));
            var blocked = _note.Sw(TxPathBlocked);
            var cone = InDockCone(connPos, estConn);
            if (blocked || ms > 0 || !cone)
            {
                _dockStableTicks = 0;
                if (_fdHold++ == 0) _fdRel = rel;
                if (_fdHold > 1800) { SetState(DockMsg.StApproach); return; }
                if (!blocked) _note = "Dock hold: " + (cone ? why : "off line");
                _flight.FlyPointTo(_blocks, connPos, blocked || cone ? estConn + _fdRel : estConn + _bcnFwd * Max(2.0, along), ConnVel(), 1.5,
                    GetDockAlignMatrix(), -_bcnFwd, _bcnUp, Yes, 1.0, 2.0);
                return;
            }
            _fdHold = 0;
            _note = "Final descent " + along.F1() + " m";

            // Long direct descents close at up to 0.3 m/s per metre out (<= 25 m/s, brake-limited by FlyPointTo).
            var closeSpeed = along > 18.0 ? Min(25.0, along * 0.3) : (along > 6.0 ? 2.5 : (along > 1.8 ? 1.0 : 0.45));
            if (IsInsideMotherObb(connPos, estCenter, _bcnHasObb, _bcnObbF, _bcnObbU, _bcnObbH)) closeSpeed = Min(closeSpeed, _cfg.InsideObbMaxSpeed);

            // Aim at the connector axis about 2.75 x the sideways error out, so an off-axis start slides onto the axis.
            var target = estConn + _bcnFwd * (Min(Max(0.0, along), lat * 2.75) - 0.05);
            _flight.FlyPointTo(_blocks, connPos, target, ConnVel(), closeSpeed, GetDockAlignMatrix(), -_bcnFwd, _bcnUp, Yes, 1.3, 2.6);
        }

        // Connected: power mode, tell Dock Control, then (after the repeats) turn the drone script off and this PB off.
        void CompleteDocking()
        {
            CaptureDockFrame();
            if (OverrideOwn.ClearOnDocked()) ClearConstructOverrides();
            _flight.EnterDockedPowerMode(_blocks);
            _hasBeacon = No;
            _note = "Docked";
            SetState(DockMsg.StDocked);
            SendRelease("D");
            _offAt = _tick + _cfg.TxTicks + 2;
        }

        // Voxels, grids and players ahead (AMSW TickDockPathHold; a voxel holds like a grid here).
        bool TickDockPathHold(bool holdFlight, Vector3D travelDir, double maxAlong)
        {
            ArmTravelSensor(travelDir, Min(50.0, maxAlong));
            if (!BeaconFresh(180)) return No;
            var kind = FindTravelObstacle(travelDir, maxAlong);
            if (kind == null)
            {
                if (_note.Sw(TxPathBlocked)) _note = "";
                return No;
            }
            if (kind == TxVoxel) _lastClusterRockTick = _tick;
            _note = TxPathBlocked + kind + ")";
            if (!holdFlight) return No;
            var connPos = _blocks.DockConnector != null ? _blocks.DockConnector.Pos() : _blocks.Controller.Pos();
            if (kind == TxVoxel) HoldClearOfDockRock(connPos);
            else _flight.FlyPointTo(_blocks, connPos, connPos, _bcnVel, 1.0, GetDockAlignMatrix(), -_bcnFwd, _bcnUp, Yes, 1.0, 2.0);
            return Yes;
        }

        // Asteroid near the dock (AMSW HoldClearOfDockRock): step 2 m straight away from the rock surface the sensor hit,
        // moving with her; no hit point -> hold this spot relative to her. A rock seen also starts a 20 s slow-down
        // (InClusterRockCooldown) so the way in near rocks stays within the sensor's stopping distance.
        void HoldClearOfDockRock(Vector3D connPos)
        {
            var away = Zero;
            foreach (var e in _rockBuf)
            {
                if (!IsVox(e.Type) || !e.HitPosition.HasValue) continue;
                var d = connPos - e.HitPosition.Value;
                if (d.Lsq() > 0.25) { away = Nrm(d); break; }
            }
            if (away.Lsq() > 0.5)
                _flight.FlyPointTo(_blocks, connPos, connPos + away * 2.0, _bcnVel, 1.5, GetDockAlignMatrix(), -_bcnFwd, _bcnUp, Yes, 1.0, 2.0);
            else
                _flight.FlyPointTo(_blocks, connPos, connPos, _bcnVel, 1.0, GetDockAlignMatrix(), -_bcnFwd, _bcnUp, Yes, 1.0, 2.0);
        }

        bool InClusterRockCooldown() { return (_tick - _lastClusterRockTick) < 1200; }

        // Way-in speed (AMSW ComputeTransitSpeed): inside her box InsideObbMaxSpeed; near rocks or her, the sensor's
        // stopping speed (<= CruiseSpeed); more than 2 km from her with no rock for 20 s, DeepSpaceSpeed.
        double ComputeTransitSpeed(Vector3D pos, Vector3D center)
        {
            if (IsInsideMotherObb(pos, center, _bcnHasObb, _bcnObbF, _bcnObbU, _bcnObbH)) return _cfg.InsideObbMaxSpeed;
            if (!InClusterRockCooldown() && Dist(pos, center) > 2000.0) return Min(_cfg.DeepSpaceSpeed, _cfg.SpeedLimit);
            return _flight.ComputeSafeTransitSpeed(_blocks, _cfg);
        }

        // Nose-forward only on a leg longer than 10 hull lengths, kept until 3 m out (AMSW NoseFwdLeg).
        bool NoseFwdLeg(double dist)
        {
            _noseFwd = dist > 10.0 * _blocks.HullLength || (_noseFwd && dist > 3.0);
            return _noseFwd;
        }

        // Way in (AMSW TickTransitToMother): straight from wherever we are to the hover point at the way-in speed, bent
        // only by the route around her box and transit avoidance; direct dock when the cone allows; within 6 m of the
        // hover point -> the dock approach (settle, then final descent).
        void TickTransit()
        {
            var ctrl = _blocks.Controller;
            if (_bcnReady == 0) { _transit = No; return; }
            var estConn = EstimateMotherConnPos();
            var estCenter = EstimateMotherCenter();
            var highApproach = ComputeHighApproachPoint(estConn, estCenter);
            var pos = ctrl.Pos();
            var safeSpeed = ComputeTransitSpeed(pos, estCenter);
            bool isDetour;
            var navTarget = RouteAroundMother(pos, highApproach, estCenter, _bcnHasObb, _bcnObbF, _bcnObbU, _bcnObbH, out isDetour);
            var toNav = navTarget - pos;
            var navDist = toNav.Len();
            var goalDist = Dist(pos, highApproach);
            if (TickProgress(goalDist, highApproach, No)) return;
            var travelDir = navDist > 0.5 ? toNav / navDist : -_bcnFwd;
            if (_avoid.TickAvoid(_blocks, _flight, pos, travelDir, safeSpeed, Me.CubeGrid.EntityId, _motherGridId, estCenter, _bcnMotherRadius))
            {
                if (_avoid.LastThreatIsAsteroid) _lastClusterRockTick = _tick;
                _note = _avoid.StatusNote;
                return;
            }
            if (TickDockPathHold(Yes, travelDir, DMax)) return;
            string why;
            if (!isDetour && MotherDockState(out why) == 0 && TryDirectDock(_blocks.DockConnector.Pos(), estConn)) return;
            _note = isDetour ? "Routing around mother" : "To high approach " + goalDist.F0() + " m";
            _flight.FlyPointTo(_blocks, pos, navTarget, _bcnVel, safeSpeed, ctrl.Wm(), NoseFwdLeg(goalDist) ? travelDir : ctrl.Wm().Forward, _bcnUp, No, 0.85, 1.8);
            if (!isDetour && goalDist < 6.0) { _transit = No; _dockStableTicks = 0; }
        }

        // Mother dodge (AMSW TickMotherDodge): she closes on us faster than 3 m/s (1.5 while dodging) and her box (+ radius,
        // HullMargin, 8 m) would reach our spot within the brake horizon -> burn sideways away from her path at
        // 18-45 m/s, keeping the same side while clearing.
        bool TickMotherDodge()
        {
            if (!BeaconFresh(181) || _blocks.Controller == null || _blocks.Controller.Cls()) { _motherDodgeActive = No; return No; }
            var wPos = _blocks.Controller.Pos();
            var mCenter = EstimateMotherCenter();
            var relPos = wPos - mCenter;
            var dist = relPos.Len();
            var relVel = _bcnVel - _blocks.Controller.Lv();
            var relSpdSq = relVel.Lsq();
            if (dist < 0.1 || relSpdSq < 2.25) { _motherDodgeActive = No; return No; }
            var closingSpeed = Dot(relVel, relPos) / dist;
            if (closingSpeed <= (_motherDodgeActive ? 1.5 : 3.0)) { _motherDodgeActive = No; return No; }
            var aMin = Max(0.5, _flight.SafeBrakeAccel(_blocks));
            var horizon = Clamp(closingSpeed / aMin + 3.0, 2.5, 12.0) + (_motherDodgeActive ? 2.0 : 0.0);
            var tCpa = Dot(relPos, relVel) / relSpdSq;
            if (tCpa < 0.0 || tCpa > horizon) { _motherDodgeActive = No; return No; }
            var cpaPos = wPos - relVel * tCpa;
            var pad = _cfg.HullMargin + 8.0 + (_motherDodgeActive ? 6.0 : 0.0);
            var hits = _bcnHasObb ? IsInsideBox(cpaPos, mCenter, _bcnObbF, _bcnObbU, _bcnObbH + _blocks.Grow(_bcnObbF, _bcnObbU, pad)) : Dist(cpaPos, mCenter) < _bcnMotherRadius + _blocks.Half(cpaPos - mCenter) + pad;
            if (!hits) { _motherDodgeActive = No; return No; }
            var vDir = relVel / Sqrt(relSpdSq);
            var dodgeDir = PickPerpDodgeDir(relPos, vDir);
            if (_motherDodgeActive && Dot(dodgeDir, _motherDodgeDir) < -0.25) dodgeDir = _motherDodgeDir;
            _motherDodgeActive = Yes;
            _motherDodgeDir = dodgeDir;
            _flight.FlyVelocity(_blocks, dodgeDir * Clamp(closingSpeed * 1.25, 18.0, 45.0), _blocks.Controller.Wm(), _blocks.Controller.Wm().Forward, _blocks.Controller.Wm().Up, No, 3.0);
            _note = "Dodge mother (" + closingSpeed.F0() + "m/s)";
            return Yes;
        }

        Vector3D PickPerpDodgeDir(Vector3D relPos, Vector3D vDir)
        {
            var perp = relPos - vDir * Dot(relPos, vDir);
            if (perp.Lsq() > 1.0) return Nrm(perp);
            // Head-on: the box axis most perpendicular to her path with the smallest half-extent.
            if (_bcnHasObb)
            {
                var r = Crs(_bcnObbF, _bcnObbU);
                var bestAxis = _bcnObbU;
                var bestScore = DMax;
                for (var k = 0; k < 3; k++)
                {
                    var ax = k == 0 ? r : (k == 1 ? _bcnObbU : _bcnObbF);
                    var h = k == 0 ? _bcnObbH.X : (k == 1 ? _bcnObbH.Y : _bcnObbH.Z);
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

        void ArmTravelSensor(Vector3D travelDir, double reach)
        {
            if (!_blocks.SensorOk()) return;
            _blocks.SetTravelBox(travelDir, reach, _cfg.SensorMargin);
        }

        string FindTravelObstacle(Vector3D travelDir, double maxAlong)
        {
            var sn = _blocks.Sensor;
            if (!_blocks.SensorOk() || !sn.IsWorking || !sn.IsActive || _tick < _sensorSettleUntil) return null;
            travelDir = travelDir.Lsq() < 0.01 ? _blocks.Controller.Wm().Forward : Nrm(travelDir);
            var pos = _blocks.Controller.Pos();
            _rockBuf.Clear();
            sn.DetectedEntities(_rockBuf);
            string found = null;
            var bestAlong = DMax;
            var me = Me.CubeGrid.EntityId;
            foreach (var e in _rockBuf)
            {
                if (e.IsEmpty()) continue;
                string kind;
                if (IsVox(e.Type)) kind = TxVoxel;
                else if (e.Type == MyDetectedEntityType.CharacterHuman || e.Type == MyDetectedEntityType.CharacterOther) kind = "player";
                else if (e.Type == MyDetectedEntityType.SmallGrid || e.Type == MyDetectedEntityType.LargeGrid) kind = "grid";
                else continue;
                if (kind == "grid")
                {
                    if (e.EntityId == me || (_motherGridId != 0 && e.EntityId == _motherGridId)) continue;
                    // Her subgrids and ships docked on her: box centre inside her box (+ our radius) and moving with her
                    // (< 2 m/s relative). A ship crossing the path moves relative to her and still counts.
                    if (_bcnHasObb && IsInsideBox(e.BoundingBox.Center, EstimateMotherCenter(), _bcnObbF, _bcnObbU, _bcnObbH + _blocks.Grow(_bcnObbF, _bcnObbU, 0))
                        && (new Vector3D(e.Velocity) - _bcnVel).Lsq() < 4.0) continue;
                }
                var pt = e.HitPosition.HasValue ? e.HitPosition.Value
                    : (e.BoundingBox.Contains(pos) == ContainmentType.Contains ? pos : Vector3D.Clamp(pos, e.BoundingBox.Min, e.BoundingBox.Max));
                if (kind == "player" && Dist(pt, pos) <= _blocks.Half(pt - pos)) continue;
                var rel = pt - pos;
                var along = Dot(rel, travelDir);
                if (along < 0.5 || along > maxAlong) continue;
                // Corridor per axis: our hull's half-size along the sideways offset to the contact.
                var latV = rel - travelDir * along;
                var lat = latV.Len();
                if (lat > _blocks.Half(latV) + (kind == TxVoxel ? 1.5 : 3.0)) continue;
                if (along < bestAlong) { bestAlong = along; found = kind; }
            }
            return found;
        }

        // Our connector's outward axis and up axis (captured from the last dock, else guessed).
        bool CaptureDockFrame()
        {
            var wc = _blocks.DockConnector;
            if (wc == null || wc.Cls() || wc.NotConn() || wc.OtherConnector == null) return No;
            var mc = wc.OtherConnector;
            var toMother = mc.Pos() - wc.Pos();
            if (toMother.Lsq() < 0.0025) return No;
            var wAxis = SnapToCardinalAxis(wc.Wm(), toMother);
            var mAxis = SnapToCardinalAxis(mc.Wm(), -toMother);
            var mUpWorld = GetCardinalAxis(mc.Wm(), GetPerpCardinalAxisIndex(mAxis));
            var wUpAxis = SnapToPerpCardinalAxis(wc.Wm(), mUpWorld, wAxis);
            var changed = !_hasDockFrame || _dockAxis != wAxis || _dockUpAxis != wUpAxis;
            _hasDockFrame = Yes;
            _dockAxis = wAxis;
            _dockUpAxis = wUpAxis;
            return changed;
        }

        Vector3D GetDockOutwardDir()
        {
            var wc = _blocks.DockConnector;
            if (wc == null || wc.Cls()) return VFw;
            return GetCardinalAxis(wc.Wm(), _hasDockFrame ? _dockAxis : GuessDefaultConnectorAxis(wc));
        }

        MatrixD GetDockAlignMatrix()
        {
            var wc = _blocks.DockConnector;
            if (wc == null || wc.Cls()) return _blocks.Controller.Wm();
            var axis = _hasDockFrame ? _dockAxis : GuessDefaultConnectorAxis(wc);
            var upAxis = _hasDockFrame ? _dockUpAxis : GetPerpCardinalAxisIndex(axis);
            return BuildAlignedMatrix(wc.Wm(), axis, upAxis);
        }

        // Route around her box (AMSW RouteAroundMother, two tiers and a kept waypoint; no dig push).
        Vector3D RouteAroundMother(Vector3D pos, Vector3D goal, Vector3D center, bool hasObb, Vector3D f, Vector3D u, Vector3D h, out bool isDetour)
        {
            isDetour = No;
            if (!hasObb) { _motherDetourActive = _motherTightTier = _hasMotherDetourWp = No; return goal; }
            var hOuter = h + HullInflate(f, u);
            var inOuter = IsInsideBox(pos, center, f, u, hOuter) || IsInsideBox(goal, center, f, u, hOuter);
            if (_motherTightTier)
            {
                var hHold = hOuter + V3(MotherTierMargin);
                if (!IsInsideBox(pos, center, f, u, hHold) && !IsInsideBox(goal, center, f, u, hHold)) _motherTightTier = No;
            }
            else if (inOuter) _motherTightTier = Yes;
            if (_hasMotherDetourWp && _motherDetourWpTight != _motherTightTier) _hasMotherDetourWp = No;

            var hBox = _motherTightTier ? h + _blocks.Grow(f, u, 2.0) : hOuter;
            var blockedBase = SegmentHitsBox(pos, goal, center, f, u, hBox);
            var hExit = hBox + V3(MotherDetourExitMargin);
            var goalInsideExit = IsInsideBox(goal, center, f, u, hExit);
            if (_motherDetourActive)
            {
                if (!blockedBase && (goalInsideExit || !SegmentHitsBox(pos, goal, center, f, u, hExit)))
                {
                    _motherDetourActive = No;
                    _hasMotherDetourWp = No;
                }
            }
            else if (blockedBase) _motherDetourActive = Yes;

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
                        _motherDetourActive = No;
                        _hasMotherDetourWp = No;
                        isDetour = No;
                        return goal;
                    }
                    _hasMotherDetourWp = No;
                }
                else
                {
                    var legClear = IsInsideBox(pos, center, f, u, hBox) || !SegmentHitsBox(pos, wp, center, f, u, hBox);
                    if (legClear) return wp;
                    _hasMotherDetourWp = No;
                }
            }

            bool dummy;
            var chosen = blockedBase
                ? ComputeBoxAvoidWaypoint(pos, goal, center, f, u, hBox, out dummy, Zero, MotherDetourPad, hasPrev, prevLocal)
                : ComputeBoxAvoidWaypoint(pos, goal, center, f, u, hExit, out dummy, Zero, MotherDetourPad - MotherDetourExitMargin + 1.0, hasPrev, prevLocal);
            _motherDetourWpLocal = ToBoxLocal(chosen, center, f, u);
            _motherDetourWpTight = _motherTightTier;
            _hasMotherDetourWp = Yes;
            return chosen;
        }

        void ResetProgress()
        {
            _progBest = -1;
            _progAt = _tick;
            _progStage = 0;
        }

        // Geometry only. First timeout re-plans; second timeout gives the booking back (cleared) or asks for a new spot (waiting).
        bool TickProgress(double dist, Vector3D goal, bool waiting)
        {
            if (Dist(goal, _progGoal) > 5.0) { _progGoal = goal; ResetProgress(); }
            if (DockProgress.Progressed(dist, _progBest))
            {
                if (_progBest < 0 || dist < _progBest) _progBest = dist;
                _progAt = _tick;
                if (dist <= DockProgress.ReachM) _progStage = 0;
                return No;
            }
            var act = DockWatch.Next(_progStage, DockProgress.TimedOut(_tick - _progAt, (int)(_cfg.NoProgressSec * 60)));
            if (act == DockWatch.ActNone) return No;
            if (act == DockWatch.ActReplan)
            {
                _motherDetourActive = _motherTightTier = _hasMotherDetourWp = No;
                _progStage = 1;
                _progAt = _tick;
                _progEcho = Yes;
                _note = "No progress: re-planning";
                return No;
            }
            _flight.StopAllMotion(_blocks);
            if (waiting)
            {
                _note = "No progress to spot";
                SendRequest();
                _progAt = _tick;
                _progStage = 0;
                return Yes;
            }
            SendRelease("B");
            _note = "No progress: booking released";
            _slot = -1;
            _conn = 0;
            ResetProgress();
            SetState(DockMsg.StRequest);
            SendRequest();
            return Yes;
        }
    }
}
