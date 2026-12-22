using System;
using System.Collections.Generic;
using Sandbox.ModAPI.Ingame;
using VRageMath;

namespace IngameScript
{
    partial class Program
    {
        Vector3D _undockStartPos;
        Vector3D _undockAxis;
        Vector3D _undockFwd;
        Vector3D _undockUp;
        double _undockTargetDist;
        int _undockWarmupTicks;
        bool _didPostUndockReload;

        bool _hasJobMotherBounds;
        Vector3D _jobMotherCenter;
        double _jobMotherRadius;
        double _jobClearDist;
        bool _hasJobObb;
        Vector3D _jobObbF, _jobObbU, _jobObbH;

        void SetJobMotherBounds(bool hasBounds, Vector3D center, double radius, double clearDist, bool hasObb, Vector3D f, Vector3D u, Vector3D h)
        {
            _hasJobObb = hasObb;
            _jobObbF = f;
            _jobObbU = u;
            _jobObbH = h;
            _hasJobMotherBounds = hasBounds;
            _jobMotherCenter = center;
            _jobMotherRadius = radius;
            _jobClearDist = clearDist;
        }

        bool _rockContacted;
        double _approachFill;
        readonly List<MyDetectedEntityInfo> _rockBuf = new List<MyDetectedEntityInfo>(8);

        double _currentDepth;
        double _lastOreDepth;
        double _lastNonStoneOre;
        bool _shaftFoundOre;
        MinerState _resumeAfterEject = MinerState.BoringToOre;

        double _stuckRefDepth;
        int _stuckTicks;
        RtbReason _lastRtb = RtbReason.None;

        // Auto unload-and-resume after CargoFull / LowBattery / LowH2 returns
        bool _resumeJobPending;
        bool _resumeShaftHadOre;
        double _resumeShaftDepth;
        int _resumeReadyTick = -1;
        int _resumeCargo, _resumeBatt, _resumeH2 = -1;
        int _resumeBestBatt = -1, _resumeBestH2 = -1, _resumeProgTick = -1;
        string _resumeWhy = "";
        bool _hasDockRef;
        MatrixD _dockRefMat;

        static bool IsResumableRtb(RtbReason r)
        {
            return r == RtbReason.CargoFull || r == RtbReason.LowBattery || r == RtbReason.LowH2;
        }

        void CancelResume()
        {
            _resumeJobPending = false;
            _resumeShaftHadOre = false;
            _resumeShaftDepth = 0;
            ResetResumeWait();
        }

        void ResetResumeWait()
        {
            _resumeReadyTick = -1;
            _resumeBestBatt = -1;
            _resumeBestH2 = -1;
            _resumeProgTick = -1;
            _resumeWhy = "";
            _displayDirty = true;
        }

        void SetResumeWhy(string why)
        {
            if (why == _resumeWhy) return;
            _resumeWhy = why;
            _displayDirty = true;
        }

        void TickDockedResume()
        {
            if (!_resumeJobPending || _state != MinerState.Docked) return;
            if (!_blocks.SensorOk()) { SetResumeWhy("Need Sensor"); return; }
            if (_blocks.HasCriticalDamage() || _blocks.Controller == null) { CancelResume(); return; }

            // Stone is ejected at the site anyway, so leftover stone the mother won't take must not block the resume
            _resumeCargo = (int)Math.Round(_inv.GetResumeFillRatio(_blocks) * 100.0);
            _resumeBatt = _inv.GetBatteryPct(_blocks);
            _resumeH2 = _blocks.HasH2 ? _inv.GetH2Pct(_blocks) : -1;

            if (_resumeProgTick < 0 || _resumeBatt > _resumeBestBatt || _resumeH2 > _resumeBestH2)
            {
                if (_resumeBatt > _resumeBestBatt) _resumeBestBatt = _resumeBatt;
                if (_resumeH2 > _resumeBestH2) _resumeBestH2 = _resumeH2;
                _resumeProgTick = _tick;
            }
            // Mother can't charge/fill any further: after 30 s without progress accept a level safely above the RTB thresholds
            bool stalled = _tick - _resumeProgTick > 1800;
            string why = null;
            if (_resumeCargo > _cfg.ResumeCargoPct)
                why = "wait Cargo " + _resumeCargo + "%>" + _cfg.ResumeCargoPct.ToString("0") + "%";
            else if (_resumeBatt < _cfg.ResumeBattPct && !(stalled && _resumeBatt >= _cfg.LowBattPct + 10))
                why = "wait Batt " + _resumeBatt + "%<" + _cfg.ResumeBattPct.ToString("0") + "%";
            else if (_resumeH2 >= 0 && _resumeH2 < _cfg.ResumeH2Pct && !(stalled && _resumeH2 >= _cfg.LowH2Pct + 10))
                why = "wait H2 " + _resumeH2 + "%<" + _cfg.ResumeH2Pct.ToString("0") + "%";
            if (why != null)
            {
                _resumeReadyTick = -1;
                SetResumeWhy(why);
                return;
            }
            if (_resumeReadyTick < 0) _resumeReadyTick = _tick;
            int left = 120 - (_tick - _resumeReadyTick); // let sorters pull the last items
            if (left > 0) { SetResumeWhy("ready in " + ((left + 59) / 60) + "s"); return; }

            RefreshJobBoundsForResume();
            _resumeJobPending = false;
            _resumeReadyTick = -1;
            BeginUndock();
        }

        // Mother may have moved/turned while docked: carry the job's mother centre + OBB axes along with the docked pose
        void RefreshJobBoundsForResume()
        {
            if (_hasBeacon && (_tick - _bcnTick) < 180 && _bcnHasObb)
            {
                _jobMotherCenter = EstimateMotherCenter();
                _hasJobObb = true;
                _jobObbF = _bcnObbF;
                _jobObbU = _bcnObbU;
                _jobObbH = _bcnObbH;
                return;
            }
            if (!_hasDockRef || _blocks.Controller == null) return;
            MatrixD delta = MatrixD.Invert(_dockRefMat) * _blocks.Controller.WorldMatrix;
            _jobMotherCenter = Vector3D.Transform(_jobMotherCenter, delta);
            if (_hasJobObb)
            {
                _jobObbF = Vector3D.TransformNormal(_jobObbF, delta);
                _jobObbU = Vector3D.TransformNormal(_jobObbU, delta);
            }
            _dockRefMat = _blocks.Controller.WorldMatrix;
        }

        void BeginUndock()
        {
            _rtb = RtbReason.None;
            _lastRtb = RtbReason.None;
            _flight.ExitDockedPowerMode(_blocks);
            _undockWarmupTicks = 10;
            _didPostUndockReload = false;

            CaptureWorkerDockFrame();
            _undockFwd = _blocks.Controller != null ? _blocks.Controller.WorldMatrix.Forward : Vector3D.Forward;
            _undockUp = _blocks.Controller != null ? _blocks.Controller.WorldMatrix.Up : Vector3D.Up;
            if (_blocks.DockConnector != null && !_blocks.DockConnector.Closed)
            {
                _undockStartPos = _blocks.Controller != null ? _blocks.Controller.GetPosition() : Me.GetPosition();
                // Back away opposite the docking connector's true outward face (which points into mother's connector)
                _undockAxis = -GetWorkerDockOutwardDir();
            }
            else
            {
                _undockStartPos = _blocks.Controller != null ? _blocks.Controller.GetPosition() : Me.GetPosition();
                _undockAxis = _undockFwd;
            }

            // Straight out along the connector axis to the hover point (HoverDist, default 50 m)
            _undockTargetDist = Math.Max(_cfg.UndockDist,
                ComputeHoverDist(_undockStartPos, _undockAxis, _jobMotherCenter, _hasJobObb, _jobObbF, _jobObbU, _jobObbH));

            SetState(MinerState.Undocking);
        }

        void TickUndocking()
        {
            if (_undockWarmupTicks > 0)
            {
                _undockWarmupTicks--;
                if (_undockWarmupTicks == 0 && _blocks.DockConnector != null && _blocks.DockConnector.Status == MyShipConnectorStatus.Connected)
                    _blocks.DockConnector.Disconnect();
                return;
            }

            if (_blocks.Controller == null) { TriggerRtb(RtbReason.Damaged, false); return; }

            Vector3D target = _undockStartPos + _undockAxis * _undockTargetDist;
            Vector3D pos = _blocks.Controller.GetPosition();
            double backedOut = Vector3D.Dot(pos - _undockStartPos, _undockAxis);
            double undockSpeed = backedOut > 6.0 ? 6.5 : _cfg.InsideObbMaxSpeed;
            if (IsInsideMotherObb(pos, _jobMotherCenter, _hasJobObb, _jobObbF, _jobObbU, _jobObbH))
                undockSpeed = Math.Min(undockSpeed, _cfg.InsideObbMaxSpeed);
            _flight.FlyPointTo(_blocks, pos, target, Vector3D.Zero, undockSpeed,
                _blocks.Controller.WorldMatrix, _undockFwd, _undockUp, true, 1.0, 2.0);

            if (Vector3D.Distance(pos, target) < 2.0)
            {
                if (!_didPostUndockReload)
                {
                    _didPostUndockReload = true;
                    _blocks.Scan(GridTerminalSystem, Me, _cfg);
                }
                SetState(MinerState.TransitToStandoff);
            }
        }

        void TickTransitToStandoff()
        {
            if (CheckSafetyRtb(false)) return;

            if (TickMotherDodge()) return;

            Vector3D target = _blocks.ControllerTargetForDrillPoint(_vein.CurrentStandoffPos(), _vein.DigDir, _vein.UpAxis);
            Vector3D pos = _blocks.Controller.GetPosition();
            bool liveBcn = _hasBeacon && (_tick - _bcnTick) < 180 && _bcnHasObb;
            Vector3D mCenter = liveBcn ? EstimateMotherCenter() : _jobMotherCenter;
            bool mHasObb = liveBcn ? _bcnHasObb : _hasJobObb;
            Vector3D mF = liveBcn ? _bcnObbF : _jobObbF;
            Vector3D mU = liveBcn ? _bcnObbU : _jobObbU;
            Vector3D mH = liveBcn ? _bcnObbH : _jobObbH;
            double safeSpeed = ComputeTransitSpeed(pos, mCenter, mHasObb, mF, mU, mH);

            // From the hover point aim straight at the current lane's entry standoff; only hop a hull face if that line clips the mothership OBB
            bool isDetour;
            Vector3D navTarget = RouteAroundMother(pos, target, mCenter, mHasObb, mF, mU, mH, out isDetour);

            Vector3D toNav = navTarget - pos;
            double navDist = toNav.Length();
            double goalDist = Vector3D.Distance(pos, target);
            Vector3D travelDir = navDist > 0.5 ? (toNav / navDist) : _vein.DigDir;

            bool suppressTargetRock = !isDetour && goalDist < 55.0;
            if (_avoid.TickAvoid(_blocks, _flight, pos, travelDir, safeSpeed,
                Me.CubeGrid.EntityId, _motherGridId,
                _jobMotherCenter, _hasJobMotherBounds ? _jobMotherRadius : 0.0,
                _vein.CurrentEntryPos(), suppressTargetRock))
                return;

            Vector3D fwd = (isDetour || goalDist > 20.0) ? travelDir : _vein.DigDir;
            bool matchRoll = !isDetour && goalDist <= 20.0;
            _flight.FlyPointTo(_blocks, pos, navTarget, Vector3D.Zero, safeSpeed,
                _blocks.Controller.WorldMatrix, fwd, _vein.UpAxis, matchRoll, 0.9, 1.8);

            if (!isDetour && goalDist < 1.5 && _blocks.Controller.GetShipVelocities().LinearVelocity.Length() < 0.6)
                SetState(MinerState.AlignDigVector);
        }

        void TickAlignDigVector()
        {
            if (CheckSafetyRtb(false)) return;

            Vector3D target = _blocks.ControllerTargetForDrillPoint(_vein.CurrentStandoffPos(), _vein.DigDir, _vein.UpAxis);
            Vector3D pos = _blocks.Controller.GetPosition();
            _flight.FlyPointTo(_blocks, pos, target, Vector3D.Zero, 4.0,
                _blocks.Controller.WorldMatrix, _vein.DigDir, _vein.UpAxis, true, 1.2, 2.2);

            double speed = _blocks.Controller.GetShipVelocities().LinearVelocity.Length();
            if (Vector3D.Distance(pos, target) < 1.2 && _flight.LastAlignErrRad < 0.04 && speed < 0.35)
            {
                _shaftFoundOre = false;
                _rockContacted = false;
                _approachFill = _inv.GetCargoFillRatio(_blocks);
                _currentDepth = 0;
                _lastOreDepth = 0;
                MinerState digState = MinerState.BoringToOre;
                if (_resumeShaftHadOre)
                {
                    // Re-entering an interrupted ore shaft: the tunnel is open up to where it filled, keep mining from there
                    _shaftFoundOre = true;
                    _lastOreDepth = _resumeShaftDepth;
                    digState = MinerState.MiningOre;
                }
                _stuckRefDepth = Vector3D.Dot(_blocks.GetDrillCenterWorld() - _vein.CurrentEntryPos(), _vein.DigDir);
                _stuckTicks = 0;
                _lastNonStoneOre = _inv.GetNonStoneOreAmount(_blocks);
                _inv.ResetEjectorCounters();
                if (_blocks.HasStoneEjector) _flight.EnableStoneEjector(_blocks, true);
                SetState(digState);
            }
        }

        void TickBoringOrMining(bool isMiningOre)
        {
            if (CheckSafetyRtb(true)) return;

            _flight.SetDrills(_blocks, true);
            if (_blocks.HasStoneEjector) _flight.EnableStoneEjector(_blocks, true);

            // Check drill fullness (drills fill last)
            double drillFill = _inv.GetDrillFillRatio(_blocks) * 100.0;
            if (drillFill >= _cfg.DrillFullPct)
            {
                if (_blocks.HasStoneEjector)
                {
                    _resumeAfterEject = isMiningOre ? MinerState.MiningOre : MinerState.BoringToOre;
                    _inv.ResetEjectorCounters();
                    _flight.SetDrills(_blocks, false);
                    SetState(MinerState.EjectingStone);
                    return;
                }
                else
                {
                    TriggerRtb(RtbReason.CargoFull, true);
                    return;
                }
            }

            // Compute drill-center depth along DigDir relative to CurrentEntryPos
            Vector3D pos = _blocks.GetDrillCenterWorld();
            Vector3D entry = _vein.CurrentEntryPos();
            Vector3D rel = pos - entry;
            _currentDepth = Vector3D.Dot(rel, _vein.DigDir);

            // Check non-stone ore delta
            double oreNow = _inv.GetNonStoneOreAmount(_blocks);
            if (oreNow > _lastNonStoneOre + 0.5)
            {
                _lastNonStoneOre = oreNow;
                _lastOreDepth = _currentDepth;
                if (!_shaftFoundOre)
                {
                    _shaftFoundOre = true;
                    if (!isMiningOre) SetState(MinerState.MiningOre);
                }
            }
            else if (oreNow < _lastNonStoneOre)
            {
                _lastNonStoneOre = oreNow;
            }

            // Stuck guard: needs 0.25 m of dig progress within StuckSec (Update1 = 60 ticks/s);
            // drills slow down hard against fresh voxel, so the window must be generous.
            if (_currentDepth - _stuckRefDepth >= 0.25)
            {
                _stuckRefDepth = _currentDepth;
                _stuckTicks = 0;
            }
            else
            {
                _stuckTicks++;
                if (_stuckTicks >= (int)(_cfg.StuckSec * 60.0))
                {
                    TriggerRtb(RtbReason.Stuck, true);
                    return;
                }
            }

            // Depth / depletion checks
            if (!_shaftFoundOre)
            {
                if (_currentDepth >= _vein.MaxDepth)
                {
                    // No ore found in this shaft
                    _flight.SetDrills(_blocks, false);
                    SetState(MinerState.BackingOut);
                    return;
                }
            }
            else
            {
                double sinceOre = _currentDepth - _lastOreDepth;
                if (sinceOre >= _cfg.DepleteDist || _currentDepth >= _vein.MaxDepth + 30.0)
                {
                    _flight.SetDrills(_blocks, false);
                    SetState(MinerState.BackingOut);
                    return;
                }
            }

            // Hold lateral centerline + advance smoothly along DigDir
            double fwdSpeed = _rockContacted ? _cfg.MineSpeed : RockApproachSpeed();
            Vector3D centerline = entry + _vein.DigDir * _currentDepth;
            Vector3D latErr = centerline - pos;
            Vector3D desVel = _vein.DigDir * fwdSpeed + latErr * 1.4;

            _flight.FlyVelocity(_blocks, desVel, _blocks.Controller.WorldMatrix, _vein.DigDir, _vein.UpAxis, true, 2.5);
        }

        // Fast approach until the forward sensor sweep (ahead of the drill tips) sees rock, drills gain items, or a resumed tunnel nears its old face
        double RockApproachSpeed()
        {
            IMySensorBlock sn = _blocks.AvoidSensor;
            double v = _cfg.RockApproachSpeed, a = _flight.ForwardBrakeAccel(_blocks);
            double look = FlightMath.Clamp(v * v / (2.0 * a) + 3.0, 4.0, 15.0);
            bool hit = !_blocks.SensorOk() || (_shaftFoundOre && _resumeShaftDepth <= 2.0)
                || (_resumeShaftDepth > 2.0 && _currentDepth >= _resumeShaftDepth - 3.0);
            double fill = _inv.GetCargoFillRatio(_blocks);
            if (fill > _approachFill + 0.0005) hit = true;
            else if (fill < _approachFill) _approachFill = fill;
            if (!hit)
            {
                _blocks.SetSensorBox(_blocks.SensorNoseOffset + look, 0.3);
                if (!sn.Enabled) sn.Enabled = true;
                if (sn.IsActive)
                {
                    _rockBuf.Clear();
                    sn.DetectedEntities(_rockBuf);
                    for (int i = 0; i < _rockBuf.Count; i++)
                        if (_rockBuf[i].Type == MyDetectedEntityType.Asteroid) hit = true;
                }
            }
            if (!hit) return Math.Min(v, Math.Sqrt(1.6 * a * (look - 1.0)));
            _rockContacted = true;
            _blocks.SetSensorBox(50, _cfg.SensorMargin);
            _displayDirty = true;
            return _cfg.MineSpeed;
        }

        void TickEjectingStone()
        {
            if (CheckSafetyRtb(true)) return;

            _flight.SetDrills(_blocks, false);
            _flight.EnableStoneEjector(_blocks, true);

            // Hold drill center smoothly on tunnel centerline
            Vector3D pos = _blocks.GetDrillCenterWorld();
            Vector3D entry = _vein.CurrentEntryPos();
            double d = Vector3D.Dot(pos - entry, _vein.DigDir);
            Vector3D holdPos = entry + _vein.DigDir * d;
            _flight.FlyPointTo(_blocks, pos, holdPos, Vector3D.Zero, 1.5,
                _blocks.Controller.WorldMatrix, _vein.DigDir, _vein.UpAxis, true, 1.2, 2.5);

            _inv.TickEjectorState(_blocks);

            bool drained = _inv.EjectorEmptyTicks >= _cfg.StoneEmptyTicks;
            bool stalled = _inv.EjectorStallTicks >= _cfg.StoneStallTicks;

            if (drained || stalled)
            {
                double drillFill = _inv.GetDrillFillRatio(_blocks) * 100.0;
                if (drillFill >= _cfg.DrillFullPct)
                {
                    // Still full of pure ore (or stalled full) -> return to mothership
                    TriggerRtb(RtbReason.CargoFull, true);
                }
                else
                {
                    // Space freed up -> resume mining!
                    _stuckTicks = 0;
                    _stuckRefDepth = d;
                    SetState(_resumeAfterEject);
                }
            }
        }

        void TickBackingOut()
        {
            if (_blocks.Controller == null) { SetState(MinerState.Stopped); return; }
            _flight.SetDrills(_blocks, false);

            Vector3D pos = _blocks.GetDrillCenterWorld();
            Vector3D entry = _vein.CurrentEntryPos();
            Vector3D standoff = _vein.CurrentStandoffPos();
            double depth = Vector3D.Dot(pos - entry, _vein.DigDir);
            _currentDepth = depth;

            // Keep alignment strictly along DigDir while reversing straight out of the tunnel!
            if (depth > -_vein.StandoffDist + 1.5)
            {
                Vector3D centerline = entry + _vein.DigDir * depth;
                Vector3D latErr = centerline - pos;
                Vector3D desVel = -_vein.DigDir * _cfg.BackoutSpeed + latErr * 1.4;
                _flight.FlyVelocity(_blocks, desVel, _blocks.Controller.WorldMatrix, _vein.DigDir, _vein.UpAxis, true, 2.5);
                return;
            }

            // Reached standoff plane safely outside the asteroid!
            if (_rtb != RtbReason.None)
            {
                BeginRequestDock();
                return;
            }

            _vein.ReportCurrentShaftResult(_shaftFoundOre || _resumeShaftHadOre);
            _resumeShaftHadOre = false;
            _resumeShaftDepth = 0;

            if (!_vein.AnyOreFoundInVein)
            {
                TriggerRtb(RtbReason.NoOreFound, false);
                return;
            }

            if (_vein.TrySelectNextShaft())
            {
                SetState(MinerState.TransitToStandoff);
            }
            else
            {
                TriggerRtb(RtbReason.VeinExhausted, false);
            }
        }

        bool CheckSafetyRtb(bool insideTunnel)
        {
            if (_blocks.HasCriticalDamage())
            {
                TriggerRtb(RtbReason.Damaged, insideTunnel);
                return true;
            }
            int batt = _inv.GetBatteryPct(_blocks);
            if (batt <= _cfg.LowBattPct)
            {
                TriggerRtb(RtbReason.LowBattery, insideTunnel);
                return true;
            }
            if (_blocks.HasH2)
            {
                int h2 = _inv.GetH2Pct(_blocks);
                if (h2 >= 0 && h2 <= _cfg.LowH2Pct)
                {
                    TriggerRtb(RtbReason.LowH2, insideTunnel);
                    return true;
                }
            }
            return false;
        }

        void TriggerRtb(RtbReason reason, bool insideTunnel)
        {
            if (_rtb == RtbReason.None) _rtb = reason;
            if (IsResumableRtb(reason) && IsResumableRtb(_rtb) && _vein.ShaftIndex > 0)
            {
                _resumeJobPending = true;
                if (insideTunnel)
                {
                    if (_shaftFoundOre) _resumeShaftHadOre = true;
                    if (_currentDepth > _resumeShaftDepth) _resumeShaftDepth = _currentDepth;
                }
            }
            else
            {
                CancelResume();
            }
            _flight.SetDrills(_blocks, false);
            if (insideTunnel)
                SetState(MinerState.BackingOut);
            else
                BeginRequestDock();
        }
    }
}
