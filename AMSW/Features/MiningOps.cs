using System;
using System.Collections.Generic;
using Sandbox.ModAPI.Ingame;
using VRageMath;

namespace IngameScript
{
    partial class Program
    {
        const double ShaftFwdTolRad = 2.5 * Math.PI / 180.0;
        const double ShaftRollTolRad = 3.0 * Math.PI / 180.0;
        const double ShaftLatTol = 0.35;

        const double ShaftFwdClearRad = 1.5 * Math.PI / 180.0;
        const double ShaftRollClearRad = 2.0 * Math.PI / 180.0;
        const double ShaftLatClear = 0.20;
        const int ApproachCycleTicks = 12;
        const int StallDetectTicks = 120;
        const int WiggleStageTicks = 90;
        const int StoneOnlyExitTicks = 180;
        const int StoneSeenBridgeTicks = 90;

        Vector3D _undockStartPos;
        Vector3D _undockAxis;
        Vector3D _undockFwd;
        Vector3D _undockUp;
        double _undockTargetDist;
        int _undockWarmupTicks;
        bool _didPostUndockReload;
        // Undock path carried in the mother's frame: start offset and axes relative to the dock point,
        // plus the mother's linear/angular velocity and bounds centre, so the path moves and turns with the mother.
        bool _undockTrack;
        bool _undockWasConn;
        Vector3D _uoStart, _uoAxis, _uoFwd, _uoUp, _uoMUp;
        Vector3D _uoVel, _uoAng, _uoCenter, _uoAnchor;
        bool _uoHasCenter;
        int _uoTick, _uoBcnTick;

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

        bool _digActive;
        bool _rockAheadSlowing;
        int _sensorMode;
        int _sensorSettleUntil;
        int _rockSeenTick = -9999;
        int _lastClusterRockTick = -99999;
        int _lastPickupTick = -9999;
        double _regSpeed = -1.0;
        double _lastApproachLook;
        double _lastApproachTargetSpeed;
        readonly List<MyDetectedEntityInfo> _rockBuf = new List<MyDetectedEntityInfo>(8);

        double _currentDepth;
        double _lastOreDepth;
        const int IntakeBuckets = 6;
        const int IntakeBucketTicks = 30;
        const double MinRatioSampleKg = 20.0;
        readonly double[] _winOre = new double[IntakeBuckets];
        readonly double[] _winStone = new double[IntakeBuckets];
        int _winIdx;
        int _winBucketTicks;
        double _lastNonStoneOre;
        double _lastShipStone;
        double _lastEjectStone;
        double _liveStonePct = -1.0;
        int _lastStoneSeenTick = -9999;
        int _stoneOnlyTicks;
        bool _sawFringeOre;
        double _fringeStartDepth;
        int _fringeHighStoneTicks;
        bool _shaftFoundOre;
        bool _clearingOverburden;

        // Overburden clearing pulses (SE MyShipDrill harvests every 90 ticks = 1.5s). Clearing mode destroys
        // voxel without collecting, so ore is only seen in the normal-drill checks between pulses.
        // Per-drill check window: one full harvest cycle (drills harvest every 90 ticks = 1.5 s), so every drill at rock
        // has delivered once. A drill that delivers nothing (open air) is ignored.
        const int DrillHarvestCycleTicks = 90;
        const int PulseClearTicks = 120; // max 2.0s per pulse; also ends after 0.25 x clear margin of progress
        bool _pulseClearing;
        double _pulseStartDepth;
        // Any non-stone ore intake in this shaft (fringe included): ends all clearing for the shaft.
        bool _anyOre;
        // Depth where this shaft first reached rock (dry cutoff is measured from it, not the job plane).
        bool _hasRockDepth;
        double _rockDepth;
        int _pulseClearTicks;

        void ResetClearingPulse()
        {
            _pulseClearing = false;
            _pulseClearTicks = 0;
            RestartDrillWindow();
        }

        // Per-drill intake over one check window. Only increases between ticks count, so stone that conveyors,
        // sorters or ejectors pull out of a drill never reads as intake (or hides a later harvest's increase).
        readonly double[] _dPrevO = new double[16], _dPrevS = new double[16], _dWinO = new double[16], _dWinS = new double[16];
        int _dTicks, _dStoneN, _dN;
        bool _dWinDig, _dClearOk, _dRich;
        string _exitWhy = "";
        // Latest harvest per drill (gains seen within DrillHarvestMergeTicks of each other count as one harvest).
        readonly double[] _dLastO = new double[16], _dLastS = new double[16];
        readonly int[] _dLastT = new int[16];
        const int DrillHarvestMergeTicks = 5;
        // A drill that harvested within this many ticks is cutting rock (one 90-tick harvest cycle + margin).
        const int DrillEngagedTicks = 120;

        void RestartDrillWindow()
        {
            _dTicks = 0;
            _dWinDig = true;
            for (var i = 0; i < 16; i++) { _dWinO[i] = 0; _dWinS[i] = 0; }
        }

        // True at the end of each window. _dClearOk: drills were at the face the whole window, at least one drill
        // pulled in stone and no drill got ore (drills that delivered nothing are ignored).
        // _dRich: some drill got >= 5 kg ore at <= MaxStonePct stone (angled vein edge).
        bool TickDrillWindow()
        {
            var n = _inv.DCnt;
            for (var i = 0; i < n; i++)
            {
                double o = _inv.DOre[i], s = _inv.DStone[i];
                double gO = o > _dPrevO[i] ? o - _dPrevO[i] : 0.0, gS = s > _dPrevS[i] ? s - _dPrevS[i] : 0.0;
                _dPrevO[i] = o;
                _dPrevS[i] = s;
                if (gO + gS <= 0.0) continue;
                _dWinO[i] += gO;
                _dWinS[i] += gS;
                if (_tick - _dLastT[i] > DrillHarvestMergeTicks) { _dLastO[i] = 0; _dLastS[i] = 0; }
                _dLastO[i] += gO;
                _dLastS[i] += gS;
                _dLastT[i] = _tick;
            }
            if (!_digActive) _dWinDig = false;
            ++_dTicks;
            if (_dTicks < DrillHarvestCycleTicks) return false;
            int ok = 0, st = 0;
            var ore = false;
            _dRich = false;
            for (var i = 0; i < n; i++)
            {
                if (!_inv.DOk[i]) continue;
                ok++;
                double o = _dWinO[i], s = _dWinS[i];
                if (o > 0.5)
                {
                    ore = true;
                    if (o >= 5.0 && s * 100.0 <= _cfg.MaxStonePct * (o + s)) _dRich = true;
                }
                else if (s > 0.5) st++;
            }
            if (_dN != ok || _dStoneN != st) _displayDirty = true;
            _dN = ok;
            _dStoneN = st;
            _dClearOk = _dWinDig && st > 0 && !ore;
            RestartDrillWindow();
            return true;
        }

        // Post-ore stone exit: every drill that harvested recently got >= MaxStonePct stone in its latest harvest.
        // Drills with no harvest in DrillEngagedTicks (not at rock) are ignored; at least one must be engaged.
        bool AllDrillsStone()
        {
            var eng = 0;
            for (var i = 0; i < _inv.DCnt; i++)
            {
                if (!_inv.DOk[i] || _tick - _dLastT[i] > DrillEngagedTicks) continue;
                double o = _dLastO[i], s = _dLastS[i];
                if (o + s <= 0.5 || s * 100.0 < _cfg.MaxStonePct * (o + s)) return false;
                eng++;
            }
            return eng > 0;
        }

        void NoteExit(string why)
        {
            _exitWhy = why + " @" + _currentDepth.ToString("0.0") + "m";
            _displayDirty = true;
        }

        void ResetIntakeTracking()
        {
            double initOre, initShipStone, initEjectStone;
            _inv.GetOreAndStoneAmounts(_blocks, out initOre, out initShipStone, out initEjectStone);
            _lastNonStoneOre = initOre;
            _lastShipStone = initShipStone;
            _lastEjectStone = initEjectStone;
            for (var i = 0; i < _inv.DCnt; i++) { _dPrevO[i] = _inv.DOre[i]; _dPrevS[i] = _inv.DStone[i]; _dLastT[i] = -9999; }
            _dN = 0;
            _dStoneN = 0;
            _dClearOk = false;
            for (var i = 0; i < IntakeBuckets; i++) { _winOre[i] = 0.0; _winStone[i] = 0.0; }
            _winIdx = 0;
            _winBucketTicks = 0;
            _liveStonePct = -1.0;
            _lastStoneSeenTick = -9999;
            _stoneOnlyTicks = 0;
            _sawFringeOre = false;
            _fringeStartDepth = 0.0;
            _fringeHighStoneTicks = 0;
            _anyOre = false;
            _hasRockDepth = false;
            ResetEjectShuffle();
            ResetClearingPulse();
        }

        double EffectiveClearMargin()
        {
            if (_cfg.ClearMargin > 0.1) return _cfg.ClearMargin;
            var isLarge = _blocks.Controller != null && !_blocks.Controller.Cls()
                && _blocks.Controller.CubeGrid.GridSizeEnum == VRage.Game.MyCubeSize.Large;
            return isLarge ? 7.0 : 4.0;
        }

        // Blind continuous clearing stops 2 x margin above the shallowest known ore (the ore surface is not flat);
        // below that, clearing is pulsed with ore checks.
        double ClearStop() { return _vein.MinOreStartDepth - 2.0 * EffectiveClearMargin(); }

        // Axial blocked-ejector shuffle (back-and-forth along DigDir only; never lateral)
        const double EjectShuffleDist = 1.5;
        const double EjectShuffleSpeed = 1.2;
        const int EjectShuffleMaxAttempts = 3;
        const int EjectShuffleMinLegTicks = 35;
        const int EjectShuffleMaxLegTicks = 110;
        const int EjectShuffleCooldownTicks = 1800; // 30s cooldown after failed/completed mining shuffle
        bool _ejectShuffleActive;
        int _ejectShuffleAttempts;
        int _ejectShufflePhase; // 0=back (-DigDir), 1=forward (to anchorDepth)
        int _ejectShufflePhaseTicks;
        double _ejectShuffleAnchorDepth;
        double _ejectShuffleStartVol;
        int _ejectShuffleCooldownUntil = -9999;

        void ResetEjectShuffle()
        {
            _ejectShuffleActive = false;
            _ejectShuffleAttempts = 0;
            _ejectShufflePhase = 0;
            _ejectShufflePhaseTicks = 0;
            _ejectShuffleAnchorDepth = 0.0;
            _ejectShuffleStartVol = 0.0;
        }

        void StartEjectShuffle(double anchorDepth)
        {
            _ejectShuffleActive = true;
            _ejectShufflePhase = 0;
            _ejectShufflePhaseTicks = 0;
            _ejectShuffleAnchorDepth = anchorDepth;
            _ejectShuffleStartVol = _inv.GetEjectorVolume(_blocks);
            SetShaftNote("Ejector shuffle " + (_ejectShuffleAttempts + 1) + "/" + EjectShuffleMaxAttempts);
        }

        double _stuckRefDepth;
        int _stuckTicks;
        RtbReason _lastRtb = RtbReason.None;

        // Shaft lock, alignment-first recovery, and last-resort wiggle state
        bool _shaftAligning;
        double _stallRefDepth;
        int _stallTicks;
        int _recoverStage; // 0=normal, 1=re-align/center, 2=wiggle
        int _recoverTicks;
        int _recoverAttempts;
        int _wiggleStep;
        int _wiggleCycles;
        bool _backoutWedged;
        int _backoutClearTicks;
        double _backoutStartDepth;
        double _backoutMarginDepth;
        bool _backoutMarginSet;
        bool _backoutHullOk;
        double _backoutClearDepth;
        bool _isLateralHop;
        bool _hopBacking;
        int _hopClearTicks;

        // Asteroid seen near the worker in the last 20 s (dock/undock hull sensor or transit avoidance): stay at safe transit speed.
        bool InClusterRockCooldown()
        {
            return (_tick - _lastClusterRockTick) < 1200;
        }

        void SwitchSensorMode(int mode)
        {
            if (_sensorMode == mode) return;
            _sensorMode = mode;
            _sensorSettleUntil = _tick + 12;
            _rockSeenTick = -9999;
        }

        void ArmHullClearanceSensor()
        {
            if (!_blocks.SensorOk()) return;
            var hullMargin = (_blocks.Controller != null && !_blocks.Controller.Cls() && _blocks.Controller.CubeGrid.GridSizeEnum == VRage.Game.MyCubeSize.Large) ? 6.0 : 4.0;
            _blocks.SetSensorHullClearanceBox(hullMargin);
            if (!_blocks.AvoidSensor.Enabled) _blocks.AvoidSensor.Enabled = true;
            SwitchSensorMode(3);
        }

        static double ComputeDynamicLook(double v, double safeDecel, double reactionSec, double minClearance, double minLook, double maxLook)
        {
            var spd = v > 0.0 ? v : 0.0;
            return FlightMath.Clamp((spd * spd) / (2.0 * safeDecel) + spd * reactionSec + minClearance, minLook, maxLook);
        }

        double StepDynamicSpeed(double curSpeed, double minSpeed, double maxSpeed, double safeDecel, double reactionSec, double minClearance, double minLook, double maxLook, bool rockActive, out double lookOut)
        {
            var cSpd = curSpeed > 0.0 ? curSpeed : 0.0;
            if (_regSpeed < 0.0) _regSpeed = FlightMath.Clamp(cSpd, minSpeed, maxSpeed);
            if (rockActive)
                _regSpeed = Mx.Max(minSpeed, Mx.Min(_regSpeed, cSpd) - safeDecel * (1.25 / 60.0));
            else
                _regSpeed = Mx.Min(maxSpeed, Mx.Max(_regSpeed, cSpd) + safeDecel * (0.85 / 60.0));
            var vEnv = Mx.Max(cSpd, _regSpeed);
            lookOut = ComputeDynamicLook(vEnv, safeDecel, reactionSec, minClearance, minLook, maxLook);
            return _regSpeed;
        }

        int _lastSkipTick = -9999;

        bool SkipCurrentShaft()
        {
            if (!_vein.HasPlan || _blocks.Controller == null || _blocks.Controller.Cls()) return false;
            if (_state != MinerState.TransitToStandoff
                && _state != MinerState.Digging
                && _state != MinerState.EjectingStone)
                return false;
            if ((_tick - _lastSkipTick) < 180) return false;

            _lastSkipTick = _tick;
            _flight.SetDrills(_blocks, false);
            _rtb = RtbReason.None;
            var d = Mx.Dot(_blocks.GetDrillCenterWorld() - _vein.CurrentEntryPos(), _vein.DigDir);
            _currentDepth = d;
            if (_shaftFoundOre) _vein.NoteOreDepth(_lastOreDepth);
            ResetShaftRecovery(d);
            SetShaftNote("Skipping shaft");
            NoteExit("skip");
            Save();
            SetState(MinerState.BackingOut);
            SendStatus();
            return true;
        }

        bool ShouldBackoutOnRecall()
        {
            if (_state == MinerState.Digging
                || _state == MinerState.EjectingStone
                || _state == MinerState.BackingOut)
                return true;
            if (!_vein.HasPlan || _blocks.Controller == null) return false;
            if (SensorDetectsAsteroid(_blocks.AvoidSensor, _rockBuf)) return true;
            return Mx.Dist(_blocks.GetDrillCenterWorld(), _vein.CurrentEntryPos()) < 45.0;
        }

        static bool SensorDetectsAsteroid(IMySensorBlock sn, List<MyDetectedEntityInfo> buf)
        {
            if (sn == null || sn.Cls() || !sn.IsWorking || !sn.IsActive) return false;
            buf.Clear();
            sn.DetectedEntities(buf);
            for (var i = 0; i < buf.Cnt(); i++)
            {
                var t = buf[i].Type;
                if (t == MyDetectedEntityType.Asteroid || t == MyDetectedEntityType.Planet)
                    return true;
            }
            return false;
        }
        string _shaftNote = "";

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

        void SetShaftNote(string note)
        {
            if (note == _shaftNote) return;
            _shaftNote = note;
            _displayDirty = true;
        }

        // Drill-center depth along DigDir at which the rearmost point of the whole hull (subgrids included) has left the entry plane.
        double HullOutDepth()
        {
            return -(_blocks.HullRearExtent + 1.0);
        }

        // Drill-center depth at which backout ends and transit may start: 3 hull lengths outside the entry plane.
        // Until the hull length is measured, fall back to 3 x (rear extent + 2 m).
        double BackoutExitDepth()
        {
            return -3.0 * HullLen();
        }

        // Measured hull length; until measured, rear extent + 2 m. Also sets the 10-length nose-forward leg threshold.
        double HullLen()
        {
            return _blocks.HullLength > 0.5 ? _blocks.HullLength : _blocks.HullRearExtent + 2.0;
        }

        double DrillDepthNow()
        {
            if (_blocks.Controller == null || !_vein.HasPlan) return _currentDepth;
            return Mx.Dot(_blocks.GetDrillCenterWorld() - _vein.CurrentEntryPos(), _vein.DigDir);
        }

        // True while any part of the hull is still past the shaft entry plane.
        bool HullInsideShaft()
        {
            return _vein.HasPlan && DrillDepthNow() > HullOutDepth();
        }

        void ResetShaftRecovery(double depth)
        {
            _shaftAligning = false;
            _stallRefDepth = depth;
            _stallTicks = 0;
            _recoverStage = 0;
            _recoverTicks = 0;
            _recoverAttempts = 0;
            _wiggleStep = 0;
            _wiggleCycles = 0;
            _backoutWedged = false;
            SetShaftNote("");
        }

        static bool IsResumableRtb(RtbReason r)
        {
            return r == RtbReason.CargoFull || r == RtbReason.LowFuel;
        }

        void CancelResume()
        {
            _resumeJobPending = false;
            _resumeShaftHadOre = false;
            _resumeShaftDepth = 0;
            ResetResumeWait();
        }

        void ClearSavedJob()
        {
            _vein.Clear();
            _currentDepth = 0;
            _lastOreDepth = 0;
            _shaftFoundOre = false;
            _hasAsteroidPos = false;
            CancelResume();
            _awaitShaft = false;
            _sresPending = false;
            _shaftQueued = false;
            _resultSentForShaft = false;
            _hoverHold = false;
            _hoverCommand = false;
            RejectCommandedHover();
            _endStayDock = -1;
            _wantDock = false;
            _inv.ResetFoundOre();
        }

        void BeginJob(Vector3D hit, Vector3D dir, double standoff, double maxDepth, Vector3D motherUp, bool hasShaft, int shaftIdx, int q, int r, double spX, double spY, bool hex, double oreStart, double oreEnd, double safeStandoff)
        {
            NbReset();
            _hoverCommand = false;
            RejectCommandedHover();
            _endStayDock = -1;
            _sresPending = false;
            _shaftQueued = false;
            _resultSentForShaft = false;
            var isDocked = (_state == MinerState.Docked)
                || (_blocks.DockConnector != null && _blocks.DockConnector.IsConn());
            var matchesSaved = _vein.MatchesTarget(hit, dir);
            var sameCell = matchesSaved && hasShaft && _vein.HasShaft && _vein.CurrentQ == q && _vein.CurrentR == r;

            if (!matchesSaved)
            {
                ClearSavedJob();
                _vein.Reset(hit, dir, spX > 1.5 ? spX : _blocks.AutoSpacingX, spY > 1.5 ? spY : _blocks.AutoSpacingY, hex, standoff, maxDepth, motherUp);
            }
            else
            {
                if (maxDepth >= 5.0) _vein.MaxDepth = maxDepth;
                if (standoff > 6.0) _vein.StandoffDist = standoff;
                if (spX > 1.5)
                {
                    _vein.SpacingX = spX;
                    _vein.SpacingY = spY > 1.5 ? spY : spX;
                    _vein.HexPacking = hex;
                }
                if (motherUp.Lsq() > 1e-4) _vein.SetMotherUp(motherUp);
            }

            _hasAsteroidPos = true;
            _asteroidPos = _vein.OriginHit;
            if (oreStart > -9000.0) _vein.NoteOreDepth(oreStart);
            if (oreEnd > -9000.0) _vein.NoteOreDepth(oreEnd);
            if (safeStandoff > _vein.SafeStandoff) _vein.SafeStandoff = safeStandoff;

            var savedHadOre = sameCell && (_shaftFoundOre || _resumeShaftHadOre);
            var savedDepth = sameCell ? Mx.Max(_currentDepth, _resumeShaftDepth) : 0;
            if (savedDepth < 0) savedDepth = 0;
            var savedOreDepth = sameCell && _lastOreDepth > 0 ? _lastOreDepth : (savedHadOre ? savedDepth : 0);

            if (hasShaft) _vein.Assign(q, r, shaftIdx);
            else _vein.ClearShaft();

            _rtb = RtbReason.None;
            _lastRtb = RtbReason.None;
            _resumeJobPending = false;
            ResetResumeWait();
            _resumeShaftHadOre = savedHadOre;
            _resumeShaftDepth = savedDepth;
            _shaftFoundOre = savedHadOre;
            _lastOreDepth = savedOreDepth;
            if (!sameCell) _currentDepth = 0;

            _hoverHold = !hasShaft;
            _awaitShaft = !hasShaft;
            _wantDock = false;

            if (!hasShaft)
            {
                if (!isDocked) EnterHoverHold();
                else if (_shareConnectors && _blocks.SensorOk()) BeginUndock();
                return;
            }

            if (isDocked)
            {
                BeginUndock();
                return;
            }

            _flight.ExitDockedPowerMode(_blocks);
            if (!sameCell)
            {
                SetState(MinerState.TransitToStandoff);
                return;
            }

            var drillPos = _blocks.GetDrillCenterWorld();
            var entry = _vein.CurrentEntryPos();
            var rel = drillPos - entry;
            var depth = Mx.Dot(rel, _vein.DigDir);
            var latDist = (rel - _vein.DigDir * depth).Len();

            if (depth > 0.5 && latDist < 2.5)
            {
                _currentDepth = depth;
                _shaftFoundOre = savedHadOre;
                _lastOreDepth = savedHadOre ? (savedOreDepth > 0 ? savedOreDepth : depth) : 0;
                _digActive = false;
                _rockAheadSlowing = false;
                _rockSeenTick = -9999;
                _lastPickupTick = -9999;
                _regSpeed = -1.0;
                _stuckRefDepth = depth;
                _stuckTicks = 0;
                ResetShaftRecovery(depth);
                _shaftAligning = true;
                ResetIntakeTracking();
                _inv.ResetEjectorCounters();
                if (_blocks.HasStoneEjector) _flight.EnableStoneEjector(_blocks, true);
                _blocks.SetSensorApproachBox(0, 1.0);
                SwitchSensorMode(2);
                _aligned = true;
                SetState(MinerState.Digging);
            }
            else if (depth > -_vein.StandoffDist - 3.0 && depth <= 0.5 && latDist < 2.5)
            {
                _aligned = false;
                SetState(MinerState.Digging);
            }
            else
            {
                SetState(MinerState.TransitToStandoff);
            }
        }

        void StartAssignedShaft()
        {
            if (!_blocks.SensorOk())
            {
                if (_dockNote != "Need Sensor") { _dockNote = "Need Sensor"; _displayDirty = true; }
                return;
            }
            _hoverHold = false;
            _hoverCommand = false;
            _awaitShaft = false;
            _wantDock = false;
            _rtb = RtbReason.None;
            _endStayDock = -1;
            var close = false;
            if (_blocks.Controller != null && _vein.HasShaft)
            {
                var drill = _blocks.GetDrillCenterWorld();
                var entry = _vein.CurrentEntryPos();
                var depth = Mx.Dot(drill - entry, _vein.DigDir);
                var lat = (drill - entry - _vein.DigDir * depth).Len();
                var spacing = _vein.SpacingX > _vein.SpacingY ? _vein.SpacingX : _vein.SpacingY;
                close = lat < spacing && depth > -_vein.SafeStandoff - 8.0 && depth < 2.0;
            }
            _isLateralHop = close;
            var docked = _state == MinerState.Docked
                || (_blocks.DockConnector != null && _blocks.DockConnector.IsConn());
            // Never hop or fly to another shaft while any part of the hull is still inside the shaft: back straight out first.
            if (!docked && HullInsideShaft())
            {
                NoteExit("new shaft");
                _isLateralHop = false;
                _shaftQueued = true;
                ResetShaftRecovery(_currentDepth);
                SetState(MinerState.BackingOut);
                Save();
                return;
            }
            if (docked) BeginUndock();
            else SetState(MinerState.TransitToStandoff);
            Save();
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

        void TickShareUnpark()
        {
            if (!_shareConnectors || !_awaitShaft || _resumeJobPending || _state != MinerState.Docked || _vein.HasShaft) return;
            if (!_blocks.SensorOk() || !_vein.HasPlan) return;
            var cargo = (int)Math.Round(_inv.GetResumeFillRatio(_blocks) * 100.0);
            var batt = _inv.GetBatteryPct(_blocks);
            var h2 = _blocks.HasH2 ? _inv.GetH2Pct(_blocks) : 100;
            if (cargo > _cfg.ResumeCargoPct || batt < _cfg.ResumeBattPct || h2 < _cfg.ResumeH2Pct) return;
            BeginUndock();
        }

        void TickDockedResume()
        {
            TickShareUnpark();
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
            var stalled = _tick - _resumeProgTick > 1800;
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
            var left = 120 - (_tick - _resumeReadyTick); // let sorters pull the last items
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
            var delta = MatrixD.Invert(_dockRefMat) * _blocks.Controller.Wm();
            _jobMotherCenter = Vector3D.Transform(_jobMotherCenter, delta);
            if (_hasJobObb)
            {
                _jobObbF = Vector3D.TransformNormal(_jobObbF, delta);
                _jobObbU = Vector3D.TransformNormal(_jobObbU, delta);
            }
            _dockRefMat = _blocks.Controller.Wm();
        }

        void BeginUndock()
        {
            _rtb = RtbReason.None;
            _lastRtb = RtbReason.None;
            _flight.ExitDockedPowerMode(_blocks);
            _dockNote = "";
            _undockWarmupTicks = 10;
            _didPostUndockReload = false;

            CaptureWorkerDockFrame();
            _undockFwd = _blocks.Controller != null ? _blocks.Controller.Wm().Forward : Vector3D.Forward;
            _undockUp = _blocks.Controller != null ? _blocks.Controller.Wm().Up : Vector3D.Up;
            if (_blocks.DockConnector != null && !_blocks.DockConnector.Cls())
            {
                _undockStartPos = _blocks.Controller != null ? _blocks.Controller.Pos() : Me.Pos();
                // Back away opposite the docking connector's true outward face (which points into mother's connector)
                _undockAxis = -GetWorkerDockOutwardDir();
            }
            else
            {
                _undockStartPos = _blocks.Controller != null ? _blocks.Controller.Pos() : Me.Pos();
                _undockAxis = _undockFwd;
            }

            // Straight out along the connector axis to the hover point (HoverDist, default 50 m)
            _undockTargetDist = Mx.Max(_cfg.UndockDist,
                ComputeHoverDist(_undockStartPos, _undockAxis, _jobMotherCenter, _hasJobObb, _jobObbF, _jobObbU, _jobObbH));

            BeginUndockTrack();
            SetState(MinerState.Undocking);
        }

        static bool UndockDockConnected(IMyShipConnector c)
        {
            return c != null && !c.Cls() && c.IsConn() && c.OtherConnector != null;
        }

        // Mother up perpendicular to the undock axis: from the docked mother connector when known, else the worker's own up.
        Vector3D UndockMotherUp()
        {
            var up = _undockUp;
            var wc = _blocks.DockConnector;
            if (_hasWorkerDockFrame && UndockDockConnected(wc))
            {
                var mc = wc.OtherConnector;
                up = AmsProtocol.GetCardinalAxis(mc.Wm(), AmsProtocol.SnapToPerpCardinalAxis(mc.Wm(), GetWorkerDockAlignMatrix().Up, AmsProtocol.SnapToCardinalAxis(mc.Wm(), _undockAxis)));
            }
            up = up - _undockAxis * Mx.Dot(up, _undockAxis);
            if (up.Lsq() < 1e-4) up = _undockFwd - _undockAxis * Mx.Dot(_undockFwd, _undockAxis);
            if (up.Lsq() < 1e-4) up = Mx.Crs(_undockAxis, Vector3D.Right);
            if (up.Lsq() < 1e-4) up = Mx.Crs(_undockAxis, Vector3D.Up);
            return Mx.Nrm(up);
        }

        void BeginUndockTrack()
        {
            _undockTrack = true;
            _uoBcnTick = _tick;
            _uoTick = _tick;
            _uoVel = Mx.Zero;
            _uoAng = Mx.Zero;
            _uoHasCenter = false;
            _uoCenter = Mx.Zero;
            var ctrl = _blocks.Controller;
            if (ctrl != null && !ctrl.Cls())
            {
                var v = ctrl.GetShipVelocities();
                _uoVel = v.LinearVelocity;
                _uoAng = v.AngularVelocity;
            }
            if (_hasJobMotherBounds) { _uoCenter = _jobMotherCenter; _uoHasCenter = true; }
            _undockWasConn = UndockDockConnected(_blocks.DockConnector);
            _uoMUp = UndockMotherUp();
            if (_undockWasConn) SampleDockedUndockFrame();
            else
            {
                _uoAnchor = _blocks.DockConnector != null && !_blocks.DockConnector.Cls() ? _blocks.DockConnector.Pos() : _undockStartPos;
                StoreUndockLocal();
            }
        }

        // Still docked: the worker moves with the mother, so read the frame straight from the dock.
        void SampleDockedUndockFrame()
        {
            var wc = _blocks.DockConnector;
            var ctrl = _blocks.Controller;
            _undockStartPos = ctrl != null ? ctrl.Pos() : Me.Pos();
            _undockAxis = -GetWorkerDockOutwardDir();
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
            if (_hasBeacon && _bcnHasMotherBounds && _bcnTick > _uoBcnTick) { _uoCenter = EstimateMotherCenter(); _uoHasCenter = true; }
            else if (_hasJobMotherBounds)
            {
                // Job bounds may predate mother movement: keep the centre's offset from the dock point as sampled while docked.
                _uoCenter = _undockStartPos + (_jobMotherCenter - _undockStartPos);
                _uoHasCenter = true;
            }
            _uoTick = _tick;
        }

        void StoreUndockLocal()
        {
            var anchor = _uoAnchor;
            var basis = MatrixD.CreateWorld(Vector3D.Zero, _undockAxis, _uoMUp);
            var inv = MatrixD.Transpose(basis);
            _uoStart = Vector3D.TransformNormal(_undockStartPos - anchor, inv);
            _uoAxis = Vector3D.TransformNormal(_undockAxis, inv);
            _uoFwd = Vector3D.TransformNormal(_undockFwd, inv);
            _uoUp = Vector3D.TransformNormal(_undockUp, inv);

            _uoTick = _tick;
        }

        static Vector3D RotateByAngVel(Vector3D v, Vector3D angVel, double dt)
        {
            var w = angVel.Len();
            if (w < 1e-6 || dt <= 0.0) return v;
            return Vector3D.TransformNormal(v, MatrixD.CreateFromAxisAngle(angVel / w, w * dt));
        }

        // Released: carry the dock point and axes with the mother's velocity and turn, corrected by each new beacon.
        void UpdateUndockFrame()
        {
            if (!_undockTrack) return;
            if (UndockDockConnected(_blocks.DockConnector))
            {
                _undockWasConn = true;
                SampleDockedUndockFrame();
                return;
            }
            if (_undockWasConn)
            {
                _undockWasConn = false;
                if (_uoMUp.Lsq() < 0.5) _uoMUp = UndockMotherUp();
                StoreUndockLocal();
            }

            var dt = (_tick - _uoTick) / 60.0;
            if (dt > 0.0)
            {
                var anchorVel = _uoVel;
                if (_uoHasCenter) anchorVel += Mx.Crs(_uoAng, _uoAnchor - _uoCenter);
                _uoAnchor += anchorVel * dt;
                if (_uoHasCenter) _uoCenter += _uoVel * dt;
                _undockAxis = Mx.Nrm(RotateByAngVel(_undockAxis, _uoAng, dt));
                _uoMUp = RotateByAngVel(_uoMUp, _uoAng, dt);
                _uoMUp = Mx.Nrm(_uoMUp - _undockAxis * Mx.Dot(_uoMUp, _undockAxis));
                _uoTick = _tick;
                RebuildUndockWorld();
            }

            if (_hasBeacon && _bcnTick > _uoBcnTick && (_tick - _bcnTick) < 180)
            {
                _uoBcnTick = _bcnTick;
                var age = FlightMath.Clamp((_tick - _bcnTick) / 60.0, 0.0, 2.5);
                var anc = EstimateMotherConnPos();
                if (_bcnHasMotherBounds)
                {
                    var c = EstimateMotherCenter();
                    anc = c + RotateByAngVel(_bcnPos - _bcnMotherCenter, _uoAng, age);
                    _uoCenter = c;
                    _uoHasCenter = true;
                }
                // Only a beacon for the dock just left may move the path. The mother may already offer another connector
                // (e.g. overflow docks off again); its frame would send the worker out along that connector's axis instead.
                var sameDock = Mx.Dist(anc, _uoAnchor) < 4.0 && Mx.Dot(_bcnFwd, _undockAxis) > 0.9;
                if (sameDock) _uoAnchor = anc;
                _uoVel = _bcnVel;
                if (_bcnAngSpeed < 1e-3) _uoAng = Mx.Zero;
                else if (_uoAng.Len() > 1e-4) _uoAng = Mx.Nrm(_uoAng) * _bcnAngSpeed;
                if (sameDock && _bcnFwd.Lsq() > 0.5 && _bcnUp.Lsq() > 0.5)
                {
                    var nf = Mx.Nrm(_bcnFwd);
                    var nu = _bcnUp - nf * Mx.Dot(_bcnUp, nf);
                    if (nu.Lsq() > 1e-4)
                    {
                        nu = Mx.Nrm(nu);
                        // Local offsets are stored in the mother's dock frame, so only the frame itself changes.
                        _undockAxis = nf;
                        _uoMUp = nu;
                    }
                }
                RebuildUndockWorld();
            }
        }

        void RebuildUndockWorld()
        {
            var basis = MatrixD.CreateWorld(Vector3D.Zero, _undockAxis, _uoMUp);
            _undockStartPos = _uoAnchor + Vector3D.TransformNormal(_uoStart, basis);
            _undockAxis = Mx.Nrm(Vector3D.TransformNormal(_uoAxis, basis));
            _undockFwd = Mx.Nrm(Vector3D.TransformNormal(_uoFwd, basis));
            _undockUp = Mx.Nrm(Vector3D.TransformNormal(_uoUp, basis));
        }

        // Velocity of a point fixed to the mother at world position p.
        Vector3D UndockMotherVelAt(Vector3D p)
        {
            if (!_undockTrack) return Mx.Zero;
            var v = _uoVel;
            if (_uoHasCenter) v += Mx.Crs(_uoAng, p - _uoCenter);
            return v;
        }

        void TickUndocking()
        {
            if (_undockWarmupTicks > 0)
            {
                _undockWarmupTicks--;
                if (_undockWarmupTicks == 0 && _blocks.DockConnector != null && _blocks.DockConnector.IsConn())
                    _blocks.DockConnector.Disconnect();
                UpdateUndockFrame();
                return;
            }

            if (_blocks.Controller == null) { TriggerRtb(RtbReason.Damaged, false); return; }
            UpdateUndockFrame();

            var target = _undockStartPos + _undockAxis * _undockTargetDist;
            var pos = _blocks.Controller.Pos();
            var backedOut = Mx.Dot(pos - _undockStartPos, _undockAxis);

            // Travel box points along the undock axis, away from the mother: voxels, other grids and players ahead.
            // Own grid and the bound mother grid are ignored by EntityId.
            var undockCap = Mx.Dist(pos, target) + _blocks.MinerRadius;
            ArmTravelSensor(_undockAxis, Mx.Min(50.0, undockCap));
            var undockBlock = FindTravelObstacle(_undockAxis, undockCap);
            if (undockBlock != null)
            {
                if (undockBlock == "voxel") _lastClusterRockTick = _tick;
                if (undockBlock == "voxel" && backedOut >= 4.0)
                {
                    // Clear of the connector: stop pushing along the undock axis and let transit avoidance steer around the rock
                    if (!_didPostUndockReload)
                    {
                        _didPostUndockReload = true;
                        _blocks.Scan(GridTerminalSystem, Me, _cfg);
                    }
                    if (_dockNote.StartsWith("Path blocked (", StringComparison.Ordinal)) _dockNote = "";
                    _undockTrack = false;
                    if (_hoverHold || !_vein.HasShaft) EnterHoverHold();
                    else SetState(MinerState.TransitToStandoff);
                    return;
                }
                _flight.FlyPointTo(_blocks, pos, pos, UndockMotherVelAt(pos), 1.0,
                    _blocks.Controller.Wm(), _undockFwd, _undockUp, true, 1.0, 2.0);
                var undockNote = "Path blocked (" + undockBlock + ")";
                if (_dockNote != undockNote) { _dockNote = undockNote; _displayDirty = true; }
                return;
            }
            if (_dockNote.StartsWith("Path blocked (", StringComparison.Ordinal)) { _dockNote = ""; _displayDirty = true; }
            var undockSpeed = backedOut > 6.0 ? 6.5 : _cfg.InsideObbMaxSpeed;
            var obbCenter = _uoHasCenter && _undockTrack ? _uoCenter : _jobMotherCenter;
            if (IsInsideMotherObb(pos, obbCenter, _hasJobObb, _jobObbF, _jobObbU, _jobObbH))
                undockSpeed = Mx.Min(undockSpeed, _cfg.InsideObbMaxSpeed);
            _flight.FlyPointTo(_blocks, pos, target, UndockMotherVelAt(target), undockSpeed,
                _blocks.Controller.Wm(), _undockFwd, _undockUp, true, 1.0, 2.0);

            if (Mx.Dist(pos, target) < 2.0)
            {
                if (!_didPostUndockReload)
                {
                    _didPostUndockReload = true;
                    _blocks.Scan(GridTerminalSystem, Me, _cfg);
                }
                _undockTrack = false;
                if (_hoverHold || !_vein.HasShaft) EnterHoverHold();
                else SetState(MinerState.TransitToStandoff);
            }
        }

        void BeginShaftEntry()
        {
            _shaftFoundOre = false;
            _digActive = false;
            _rockAheadSlowing = false;
            _rockSeenTick = -9999;
            _lastPickupTick = -9999;
            _regSpeed = -1.0;
            _currentDepth = 0;
            _lastOreDepth = 0;
            if (_resumeShaftHadOre)
            {
                _shaftFoundOre = true;
                _lastOreDepth = _resumeShaftDepth;
            }
            var startDepth = Mx.Dot(_blocks.GetDrillCenterWorld() - _vein.CurrentEntryPos(), _vein.DigDir);
            _stuckRefDepth = startDepth;
            _stuckTicks = 0;
            ResetShaftRecovery(startDepth);
            ResetIntakeTracking();
            _inv.ResetEjectorCounters();
            if (_blocks.HasStoneEjector) _flight.EnableStoneEjector(_blocks, true);
            EnterShaftDig();
        }

        void TickLateralShaftHop()
        {
            ArmHullClearanceSensor();
            var capPct = _cfg.ShaftThrustCapPct / 100.0;
            var capAccel = _cfg.ShaftMaxAccel;
            var ctrlMat = _blocks.Controller.Wm();
            var drillPos = _blocks.GetDrillCenterWorld();
            var newEntry = _vein.CurrentEntryPos();
            var curDepth = Mx.Dot(drillPos - newEntry, _vein.DigDir);
            var linePoint = newEntry + _vein.DigDir * Mx.Min(curDepth, _limMax);
            var target = _blocks.ControllerTargetForDrillPoint(linePoint, _vein.DigDir, _vein.UpAxis);
            var pos = _blocks.Controller.Pos();

            var rockNearHull = _tick >= _sensorSettleUntil && SensorDetectsAsteroid(_blocks.AvoidSensor, _rockBuf);
            if (rockNearHull)
            {
                _hopBacking = true;
                _hopClearTicks = 0;
            }
            else if (_hopBacking && _tick >= _sensorSettleUntil)
            {
                _hopClearTicks++;
                if (_hopClearTicks >= 12) _hopBacking = false;
            }

            if (_hopBacking)
            {
                SetShaftNote("Hop: backing clear");
                _flight.FlyVelocity(_blocks, -_vein.DigDir * _cfg.BackoutSpeed, ctrlMat, _vein.DigDir, _vein.UpAxis, true, 2.0, capPct, capAccel);
                return;
            }

            SetShaftNote("Hop: to shaft #" + _vein.ShaftIndex);
            _flight.FlyPointTo(_blocks, pos, target, Mx.Zero, 4.0, ctrlMat, _vein.DigDir, _vein.UpAxis, true, 1.2, 2.2, capPct, capAccel);
            var latDist = (linePoint - drillPos).Len();
            var speed = _blocks.Controller.GetShipVelocities().LinearVelocity.Len();
            if (latDist < 0.45 && _flight.LastFwdErrRad < ShaftFwdClearRad && _flight.LastRollErrRad < ShaftRollClearRad && speed < 0.5 && !EntryHeld())
            {
                _isLateralHop = false;
                BeginShaftEntry();
            }
        }

        void TickTransitToStandoff()
        {
            if (CheckSafetyRtb(false)) return;
            if (!_vein.HasShaft) { EnterHoverHold(); return; }
            if (TickMotherDodge()) return;
            if (_isLateralHop) { TickLateralShaftHop(); return; }

            var shaftWorld = HeldStandoffPos();
            var pos = _blocks.Controller.Pos();
            var viaLane = false;
            if (_hasLane)
            {
                var toLane = Mx.Dist(pos, _lanePos);
                var toShaft = Mx.Dist(pos, shaftWorld);
                var laneToShaft = Mx.Dist(_lanePos, shaftWorld);
                if (toLane > 22.0 && toLane + laneToShaft < toShaft + 35.0)
                    viaLane = true;
            }
            var target = viaLane ? _lanePos : _blocks.ControllerTargetForDrillPoint(shaftWorld, _vein.DigDir, _vein.UpAxis);
            var liveBcn = _hasBeacon && (_tick - _bcnTick) < 180 && _bcnHasObb;
            var mCenter = liveBcn ? EstimateMotherCenter() : _jobMotherCenter;
            var mHasObb = liveBcn ? _bcnHasObb : _hasJobObb;
            var mF = liveBcn ? _bcnObbF : _jobObbF;
            var mU = liveBcn ? _bcnObbU : _jobObbU;
            var mH = liveBcn ? _bcnObbH : _jobObbH;
            var maxTransitSpd = ComputeTransitSpeed(pos, mCenter, mHasObb, mF, mU, mH);

            bool isDetour;
            var navTarget = RouteAroundMother(pos, target, mCenter, mHasObb, mF, mU, mH, out isDetour);

            var toNav = navTarget - pos;
            var navDist = toNav.Len();
            var goalDist = Mx.Dist(pos, target);
            var travelDir = navDist > 0.5 ? (toNav / navDist) : _vein.DigDir;

            // Cap transit speed near target asteroid so stopping distance always stays strictly inside the 50m sensor range
            var fullBrakeA = Mx.Max(0.8, _flight.ForwardBrakeAccel(_blocks) * 0.70);
            var distToEntry = Mx.Dist(_blocks.GetDrillCenterWorld(), _vein.CurrentEntryPos());
            if (!isDetour && distToEntry < 180.0)
            {
                var sensorSafeV = Math.Sqrt(2.0 * fullBrakeA * 30.0);
                maxTransitSpd = Mx.Min(maxTransitSpd, Mx.Min(_cfg.CruiseSpeed, sensorSafeV));
                if (distToEntry < 80.0)
                    maxTransitSpd = Mx.Min(maxTransitSpd, Mx.Min(12.0, sensorSafeV));
            }

            // Dynamic-sensor closed-loop speed regulator (L always uses actual speed + fullBrakeA, never capped during emergency brake)
            var curFwd = Mx.Max(0.0, Mx.Dot(_blocks.Controller.GetShipVelocities().LinearVelocity, travelDir));
            var rockNow = _tick >= _sensorSettleUntil && SensorDetectsAsteroid(_blocks.AvoidSensor, _rockBuf);
            if (rockNow) _rockSeenTick = _tick;
            var rockActive = (_tick - _rockSeenTick) <= 8;
            if (rockActive != _rockAheadSlowing) { _rockAheadSlowing = rockActive; _displayDirty = true; }

            double look;
            var regSpd = StepDynamicSpeed(curFwd, 0.0, maxTransitSpd, fullBrakeA, 0.25, 4.0, 8.0, 50.0, rockActive, out look);
            _lastApproachLook = look;
            _lastApproachTargetSpeed = rockActive ? 0.0 : regSpd;
            if (!_isLateralHop)
                ArmTravelSensor(travelDir, FlightMath.Clamp(_blocks.SensorNoseOffset + look, 10.0, 50.0));

            if (TickPlayerAhead(travelDir)) return;

            // Far from target asteroid: keep full obstacle avoidance for stray grids/asteroids
            if (isDetour || distToEntry > 65.0)
            {
                if (_avoid.TickAvoid(_blocks, _flight, pos, travelDir, maxTransitSpd,
                    Me.CubeGrid.EntityId, _motherGridId,
                    _jobMotherCenter, _hasJobMotherBounds ? _jobMotherRadius : 0.0,
                    _vein.CurrentEntryPos(), false))
                {
                    if (_avoid.LastThreatIsAsteroid) _lastClusterRockTick = _tick;
                    NoteTransitAsteroid(pos);
                    return;
                }
            }

            var fwd = (isDetour || goalDist > 20.0) ? travelDir : _vein.DigDir;
            var matchRoll = !isDetour && goalDist <= 20.0;
            var speed = _blocks.Controller.GetShipVelocities().LinearVelocity.Len();

            if (!isDetour && rockActive)
            {
                if (speed > 1.2)
                {
                    // Full uncapped braking thrust to stop cleanly BEFORE touching the asteroid
                    _regSpeed = 0.0;
                    _flight.FlyVelocity(_blocks, Mx.Zero, _blocks.Controller.Wm(), fwd, _vein.UpAxis, matchRoll, 2.5, 1.0, 0.0);
                    return;
                }
                // Stopped in front of rock (or against rock): never keep pushing forward into an unreachable point
                var drillPos = _blocks.GetDrillCenterWorld();
                var entry = _vein.CurrentEntryPos();
                var drillDepth = Mx.Dot(drillPos - entry, _vein.DigDir);
                var latDistToLine = ((entry + _vein.DigDir * drillDepth) - drillPos).Len();
                var alignDot = Mx.Dot(travelDir, _vein.DigDir);
                if (latDistToLine < 6.0 && alignDot > 0.25)
                {
                    // On the shaft side: pull standoff back to verified open space and hand off to AlignDigVector -> inset shaft controller
                    if (_vein.ExpandSafeStandoff(Mx.Max(0.0, -drillDepth) + 4.0)) Save();
                    _aligned = false;
                    SetState(MinerState.Digging);
                    return;
                }
                // Off-axis / blocked by asteroid while routing to shaft side: sidestep around instead of ramming
                if (_avoid.TickAvoid(_blocks, _flight, pos, travelDir, Mx.Min(maxTransitSpd, 6.0),
                    Me.CubeGrid.EntityId, _motherGridId,
                    _jobMotherCenter, _hasJobMotherBounds ? _jobMotherRadius : 0.0,
                    entry, false))
                {
                    if (_avoid.LastThreatIsAsteroid) _lastClusterRockTick = _tick;
                    NoteTransitAsteroid(pos);
                    return;
                }
                _flight.FlyVelocity(_blocks, -travelDir * 3.0, _blocks.Controller.Wm(), fwd, _vein.UpAxis, matchRoll, 2.0, 0.5, 2.5);
                return;
            }

            var cmdSpd = !isDetour ? Mx.Min(maxTransitSpd, regSpd) : maxTransitSpd;
            var useCapPct = (!isDetour && goalDist < 20.0 && speed < 3.0) ? (_cfg.ShaftThrustCapPct / 100.0) : 1.0;
            var useCapAccel = (!isDetour && goalDist < 20.0 && speed < 3.0) ? _cfg.ShaftMaxAccel : 0.0;
            _flight.FlyPointTo(_blocks, pos, navTarget, Mx.Zero, cmdSpd,
                _blocks.Controller.Wm(), GuardPostBackoutTurn(fwd), _vein.UpAxis, matchRoll, 0.9, 1.8, useCapPct, useCapAccel);

            if (!isDetour && goalDist < 1.5 && speed < 0.6)
            {
                _aligned = false;
                SetState(MinerState.Digging);
            }
        }

        void TickAlignDigVector()
        {
            if (CheckSafetyRtb(false)) return;

            var capPct = _cfg.ShaftThrustCapPct / 100.0;
            var capAccel = _cfg.ShaftMaxAccel;
            var target = _blocks.ControllerTargetForDrillPoint(HeldStandoffPos(), _vein.DigDir, _vein.UpAxis);
            var pos = _blocks.Controller.Pos();
            _flight.FlyPointTo(_blocks, pos, target, Mx.Zero, 4.0,
                _blocks.Controller.Wm(), _vein.DigDir, _vein.UpAxis, true, 1.2, 2.2, capPct, capAccel);

            var distToStandoff = Mx.Dist(pos, target);
            if (_sensorMode != 2 && _blocks.SensorOk())
            {
                _blocks.SetSensorApproachBox(0, 1.0);
                SwitchSensorMode(2);
            }

            var speed = _blocks.Controller.GetShipVelocities().LinearVelocity.Len();
            if (distToStandoff < 0.5
                && _flight.LastFwdErrRad < ShaftFwdClearRad
                && _flight.LastRollErrRad < ShaftRollClearRad
                && speed < 0.35
                && !EntryHeld())
            {
                BeginShaftEntry();
            }
        }

        void TickBoringOrMining()
        {
            if (CheckSafetyRtb(true)) return;

            if (_blocks.HasStoneEjector) _flight.EnableStoneEjector(_blocks, true);

            // Check drill fullness (drills fill last)
            var drillFill = _inv.GetDrillFillRatio(_blocks) * 100.0;
            if (drillFill >= _cfg.DrillFullPct)
            {
                if (_blocks.HasStoneEjector)
                {
                    _inv.ResetEjectorCounters();
                    ResetEjectShuffle();
            ResetClearingPulse();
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
            var pos = _blocks.GetDrillCenterWorld();
            var entry = _vein.CurrentEntryPos();
            var rel = pos - entry;
            _currentDepth = Mx.Dot(rel, _vein.DigDir);

            // Track non-stone ore and stone intake over a 3s rolling window (accurate even with active stone ejectors)
            double oreNow, shipStoneNow, ejectStoneNow;
            _inv.GetOreAndStoneAmounts(_blocks, out oreNow, out shipStoneNow, out ejectStoneNow);
            var totalStoneNow = shipStoneNow + ejectStoneNow;
            var lastTotalStone = _lastShipStone + _lastEjectStone;

            var oreDelta = oreNow > _lastNonStoneOre ? (oreNow - _lastNonStoneOre) : 0.0;
            var dShipStone = shipStoneNow > _lastShipStone ? (shipStoneNow - _lastShipStone) : 0.0;
            var dTotalStone = totalStoneNow > lastTotalStone ? (totalStoneNow - lastTotalStone) : 0.0;
            var stoneDelta = dShipStone > dTotalStone ? dShipStone : dTotalStone;

            _lastNonStoneOre = oreNow;
            _lastShipStone = shipStoneNow;
            _lastEjectStone = ejectStoneNow;
            var dEnd = TickDrillWindow();

            _winBucketTicks++;
            if (_winBucketTicks >= IntakeBucketTicks)
            {
                _winBucketTicks = 0;
                _winIdx = (_winIdx + 1) % IntakeBuckets;
                _winOre[_winIdx] = 0.0;
                _winStone[_winIdx] = 0.0;
            }
            _winOre[_winIdx] += oreDelta;
            _winStone[_winIdx] += stoneDelta;

            double winOre = 0.0, winStone = 0.0;
            for (var i = 0; i < IntakeBuckets; i++) { winOre += _winOre[i]; winStone += _winStone[i]; }
            var winTotal = winOre + winStone;
            var hasRatioSample = winTotal >= MinRatioSampleKg;
            var stonePct = hasRatioSample ? (winStone / winTotal) * 100.0 : -1.0;
            _liveStonePct = stonePct;
            var highStone = hasRatioSample && (_cfg.MaxStonePct >= 99.9 ? (winOre <= 0.5) : (stonePct > _cfg.MaxStonePct));

            var gotOre = oreDelta > 0.5;
            var stoneGained = stoneDelta > 0.5;
            if (gotOre) _anyOre = true;
            var ejectorActive = _blocks.HasStoneEjector && _inv.GetEjectorVolume(_blocks) > 0.0001;
            if (stoneGained || ejectorActive)
                _lastStoneSeenTick = _tick;
            if (gotOre || stoneGained || ejectorActive)
                _lastPickupTick = _tick;

            var richOreHit = (gotOre && ((hasRatioSample && !highStone) || (!hasRatioSample && oreDelta >= MinRatioSampleKg)))
                || (!_shaftFoundOre && hasRatioSample && !highStone && winOre >= MinRatioSampleKg)
                || (dEnd && _dRich);

            if (richOreHit)
            {
                _lastOreDepth = _currentDepth;
                _stoneOnlyTicks = 0;
                _sawFringeOre = false;
                _fringeHighStoneTicks = 0;
            ResetEjectShuffle();
            ResetClearingPulse();
                _vein.NoteOreDepth(_currentDepth);
                if (!_shaftFoundOre)
                {
                    _shaftFoundOre = true;
                    Save();
                    // Same resets as the old BoringToOre -> MiningOre state change.
                    _avoid.Reset();
                    _regSpeed = -1.0;
                    _displayDirty = true;
                    SendStatus();
                }
            }
            else if (gotOre && !_shaftFoundOre && !_sawFringeOre)
            {
                // Any ore that is not rich (fringe, or too small a sample): track as fringe, do not expand VeinPlanner neighbors
                _sawFringeOre = true;
                _fringeStartDepth = _currentDepth;
                _fringeHighStoneTicks = 0;
            ResetEjectShuffle();
            ResetClearingPulse();
            }

            if (_digActive)
            {
                if (_shaftFoundOre)
                {
                    if (highStone || (!gotOre && !hasRatioSample && (_tick - _lastStoneSeenTick) <= StoneSeenBridgeTicks))
                        _stoneOnlyTicks++;
                }
                else if (_sawFringeOre)
                {
                    if (highStone || (!gotOre && (_tick - _lastStoneSeenTick) <= StoneSeenBridgeTicks))
                        _fringeHighStoneTicks++;
                }
            }

            // Overall net progress guard (StuckSec)
            if (_currentDepth - _stuckRefDepth >= 0.25 || NbHolding())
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

            if (_digActive && !_hasRockDepth) { _hasRockDepth = true; _rockDepth = _currentDepth; }

            // Depth / depletion checks
            var searchDepth = _vein.EffectiveSearchDepth;
            if (!_shaftFoundOre)
            {
                var fringeSkip = _digActive
                    && _sawFringeOre
                    && (_currentDepth - _fringeStartDepth) >= _cfg.StoneOnlyDist
                    && _fringeHighStoneTicks >= StoneOnlyExitTicks
                    && (!_vein.HasOreStartDepth || _currentDepth >= _vein.MinOreStartDepth);
                // Pure-stone border shaft: the fringe rule needs some fringe ore first, so a dry shaft
                // instead backs out once it is past the known vein start by a clean margin without rich ore.
                var dryPastVeinStart = _vein.HasOreStartDepth
                    && _digActive
                    && !_anyOre
                    && _currentDepth >= Mx.Max(_vein.MinOreStartDepth, _rockDepth) + Mx.Max(_cfg.StoneOnlyDist, EffectiveClearMargin());
                if (fringeSkip || dryPastVeinStart || _currentDepth >= searchDepth)
                {
                    // No rich ore found in this shaft (dry or > MaxStonePct fringe)
                    NoteExit(fringeSkip ? "fringe" : dryPastVeinStart ? "dry" : "max depth");
                    _flight.SetDrills(_blocks, false);
                    ResetShaftRecovery(_currentDepth);
                    SetState(MinerState.BackingOut);
                    return;
                }
            }
            else
            {
                var sinceOre = _currentDepth - _lastOreDepth;
                // Ends the shaft as soon as every drill at the rock reads >= MaxStonePct stone in its latest harvest.
                var stoneOnlyExit = _digActive && AllDrillsStone();
                var sanityCap = Mx.Max(150.0, searchDepth + 100.0);
                if (stoneOnlyExit || sinceOre >= _cfg.DepleteDist || _currentDepth >= sanityCap)
                {
                    NoteExit(stoneOnlyExit ? "stone" : sinceOre >= _cfg.DepleteDist ? "no ore" : "cap");
                    _vein.NoteOreDepth(_lastOreDepth);
                    Save();
                    _flight.SetDrills(_blocks, false);
                    ResetShaftRecovery(_currentDepth);
                    SetState(MinerState.BackingOut);
                    return;
                }
            }

            // Detect sustained stone-ejector blockage even before drills reach 95% full
            if (_blocks.HasStoneEjector && _digActive && !_clearingOverburden)
            {
                _inv.TickEjectorState(_blocks);
                var miningStallLimit = Mx.Max(_cfg.StoneStallTicks * 2, 360); // >= 6s sustained stall
                if (_inv.EjectorStallTicks >= miningStallLimit && _tick >= _ejectShuffleCooldownUntil)
                {
                    _inv.ResetEjectorCounters();
                    ResetEjectShuffle();
            ResetClearingPulse();
                    StartEjectShuffle(_currentDepth);
                    _flight.SetDrills(_blocks, false);
                    SetState(MinerState.EjectingStone);
                    return;
                }
            }

            // Clearing (TerrainClearingMode destroys voxel without collecting it) only starts after a normal-drill
            // check of one harvest cycle in which at least one drill pulled in stone and no drill got ore: on an angled
            // face one drill can be on stone while another is on ore, and a drill in open air may get nothing.
            // Above ClearStop a run lasts up to one clear margin; past it (or vein start unknown)
            // 2 s or 0.25 x margin. Any ore intake ends clearing for this shaft.
            if (!_shaftFoundOre && !_anyOre)
            {
                if (_pulseClearing)
                {
                    _pulseClearTicks++;
                    var prog = _currentDepth - _pulseStartDepth;
                    if (_vein.HasOreStartDepth && _currentDepth < ClearStop() ? prog >= EffectiveClearMargin()
                        : (_pulseClearTicks >= PulseClearTicks || prog >= 0.25 * EffectiveClearMargin()))
                    {
                        ResetClearingPulse();
                        _displayDirty = true;
                    }
                }
                else if (dEnd && _dClearOk)
                {
                    _pulseClearing = true;
                    _pulseStartDepth = _currentDepth;
                    _pulseClearTicks = 0;
                    _displayDirty = true;
                }
            }
            else if (_pulseClearing)
            {
                ResetClearingPulse();
                _displayDirty = true;
            }

            // Unified continuous dynamic-sensor forward shaft controller (smoothly rides 6 m/s in open pockets/tunnels & brakes to ClearSpeed/MineSpeed at rock)
            var fwdSpeed = StepForwardShaftControl();
            TickShaftMotion(pos, _currentDepth, fwdSpeed, +1, true);
        }

        // Parallel lidar-line shaft flight with low thrust cap, alignment-first recovery, and last-resort wiggle.
        void TickShaftMotion(Vector3D drillPos, double depth, double desiredAxialSpeed, int axialSign = -1, bool isForwardDig = false)
        {
            NbClamp(depth, ref desiredAxialSpeed, ref axialSign);
            var capPct = _cfg.ShaftThrustCapPct / 100.0;
            var capAccel = _cfg.ShaftMaxAccel;
            var ctrlMat = _blocks.Controller.Wm();

            var entry = _vein.CurrentEntryPos();
            var nearestOnLine = entry + _vein.DigDir * depth;
            var latErr = nearestOnLine - drillPos;
            var latDist = latErr.Len();

            double fwdErr, rollErr;
            FlightMath.ComputeAlignmentErrors(ctrlMat, _vein.DigDir, _vein.UpAxis, true, out fwdErr, out rollErr);

            // Track axial progress (< 0.05 m/s over 2s = < 0.10 m) when trying to advance axially
            var axialProgress = (depth - _stallRefDepth) * axialSign;
            if (axialProgress >= 0.10)
            {
                _stallRefDepth = depth;
                _stallTicks = 0;
                _recoverAttempts = 0;
                _wiggleCycles = 0;
                if (_recoverStage == 2)
                {
                    _recoverStage = 0;
                    _wiggleStep = 0;
                }
            }
            else if (_recoverStage == 0 && !_shaftAligning && desiredAxialSpeed >= 0.2)
            {
                _stallTicks++;
                if (_stallTicks >= StallDetectTicks)
                {
                    _stallTicks = 0;
                    if (_recoverAttempts == 0)
                    {
                        // Step 1: Always re-align & center onto the exact parallel shaft line first
                        _recoverStage = 1;
                        _recoverTicks = 0;
                        _recoverAttempts++;
                        _shaftAligning = true;
                    }
                    else if (_wiggleCycles < 2)
                    {
                        // Step 2: Last-resort gentle low-thrust lateral wiggle + short opposite nudge
                        _recoverStage = 2;
                        _recoverTicks = 0;
                        _wiggleStep = 0;
                    }
                    else
                    {
                        // Step 3: Still wedged after wiggle attempts
                        if (isForwardDig)
                        {
                            TriggerRtb(RtbReason.Stuck, true);
                        }
                        else
                        {
                            _backoutWedged = true;
                            _rtb = RtbReason.Stuck;
                            SetShaftNote("WEDGED in shaft (thrusters off)");
                            _flight.HoldAlignmentOnly(_blocks, ctrlMat, _vein.DigDir, _vein.UpAxis);
                            SendStatus();
                        }
                        return;
                    }
                }
            }

            // Continuous shaft-line & orientation lock (never veer off; zero axial thrust until squared up & centered)
            if (_recoverStage != 2)
            {
                // Inside the shaft, lateral offset no longer triggers the stop-and-center gate (no sideways centering there).
                var latGate = depth <= 0.0;
                if (!_shaftAligning && (fwdErr > ShaftFwdTolRad || rollErr > ShaftRollTolRad || (latGate && latDist > ShaftLatTol)))
                    _shaftAligning = true;
                else if (_shaftAligning && fwdErr < ShaftFwdClearRad && rollErr < ShaftRollClearRad && (!latGate || latDist < ShaftLatClear))
                    _shaftAligning = false;
            }

            // Backing out follows a hole that is already cut. Do not hold axial reverse for centering.
            if (!isForwardDig && _recoverStage != 2)
            {
                _shaftAligning = false;
                if (_recoverStage == 1) { _recoverStage = 0; _recoverTicks = 0; }
            }

            if (_shaftAligning || _recoverStage == 1)
            {
                var desVel = Mx.Zero;
                var angOff = fwdErr > (2.0 * Math.PI / 180.0) || rollErr > (2.5 * Math.PI / 180.0);
                if (angOff)
                {
                    // Pure gyro re-alignment with zero linear thrust
                    SetShaftNote("Re-aligning");
                }
                else if (depth > 0.0)
                {
                    // Inside the shaft: never strafe sideways to center; hold the line and keep the locked orientation.
                    SetShaftNote("Holding line");
                }
                else
                {
                    // Before the drills enter: pull gently back onto exact parallel shaft centerline
                    var pull = latErr * 1.2;
                    var pLen = pull.Len();
                    if (pLen > 1.0) pull *= (1.0 / pLen);
                    desVel = pull;
                    SetShaftNote("Centering");
                }

                _flight.FlyVelocity(_blocks, desVel, ctrlMat, _vein.DigDir, _vein.UpAxis, true, 2.0, capPct, capAccel);

                if (_recoverStage == 1)
                {
                    _recoverTicks++;
                    if (!_shaftAligning || _recoverTicks >= 180)
                    {
                        _recoverStage = 0;
                        _recoverTicks = 0;
                        _stallRefDepth = depth;
                        _stallTicks = 0;
                    }
                }
                return;
            }

            // Last-resort gentle low-thrust wiggle while holding (DigDir, UpAxis) orientation
            if (_recoverStage == 2)
            {
                _recoverTicks++;
                // Axial back-and-forth only: never sideways inside the shaft. Even steps back off, odd steps push on.
                var nudgeAxial = (_wiggleStep & 1) == 0 ? -0.6 : 0.5;
                if (!isForwardDig && nudgeAxial > 0.0) nudgeAxial = 0.35;

                SetShaftNote("Axial shuffle " + (_wiggleStep + 1) + "/5");
                var wVel = _vein.DigDir * nudgeAxial;

                _flight.FlyVelocity(_blocks, wVel, ctrlMat, _vein.DigDir, _vein.UpAxis, true, 2.0, capPct, capAccel);

                if (_recoverTicks >= WiggleStageTicks)
                {
                    _recoverTicks = 0;
                    _wiggleStep++;
                    if (_wiggleStep >= 5)
                    {
                        _wiggleStep = 0;
                        _wiggleCycles++;
                        // Re-align & center onto shaft line before retrying axial travel
                        _recoverStage = 1;
                        _shaftAligning = true;
                    }
                }
                return;
            }

            // Normal locked axial flight along the parallel shaft line under low thrust cap
            SetShaftNote("");
            var latVel = latErr * 1.4;
            var lMag = latVel.Len();
            if (lMag > 1.2) latVel *= (1.2 / lMag);
            // Backing out: no sideways pull toward the centerline, which can pin a grazing hull against the wall. Pure axial reverse.
            // Forward digging inside the shaft (drills past the entry plane): axial only too.
            if (!isForwardDig || depth > 0.0) latVel = Mx.Zero;
            var normalVel = _vein.DigDir * (desiredAxialSpeed * axialSign) + latVel;
            _flight.FlyVelocity(_blocks, normalVel, ctrlMat, _vein.DigDir, _vein.UpAxis, true, 2.2, capPct, capAccel);
        }

        // Unified continuous dynamic-sensor forward shaft controller: smoothly rides up to RockApproachSpeed (6 m/s)
        // in open tunnels/pockets and brakes smoothly down to ClearSpeed / MineSpeed at rock contact.
        double StepForwardShaftControl()
        {
            var canClear = !_shaftFoundOre && !_anyOre && _pulseClearing;
            var digSpeed = canClear ? _cfg.ClearSpeed : _cfg.MineSpeed;

            if (!_blocks.SensorOk())
            {
                _digActive = true;
                if (canClear != _clearingOverburden) { _clearingOverburden = canClear; _displayDirty = true; }
                _flight.SetDrills(_blocks, true, canClear);
                _lastApproachLook = 0;
                _lastApproachTargetSpeed = digSpeed;
                return digSpeed;
            }

            var sn = _blocks.AvoidSensor;
            if (!sn.Enabled) sn.Enabled = true;
            SwitchSensorMode(2);

            var vMax = _cfg.RockApproachSpeed;
            var safeA = Mx.Max(0.4, _flight.ShaftBrakeAccel(_blocks, _cfg) * 0.85);
            double reactionSec;
            int holdTicks;
            var boxIdx = ApproachBoxTiming(out reactionSec, out holdTicks);

            var curFwd = AxialSpeed(1.0);

            if (_tick >= _sensorSettleUntil && SensorDetectsAsteroid(sn, _rockBuf))
                _rockSeenTick = _tick;

            var rockAhead = (_tick - _rockSeenTick) <= holdTicks;
            var activePickup = (_tick - _lastPickupTick) <= 18;
            if (rockAhead != _rockAheadSlowing) { _rockAheadSlowing = rockAhead; _displayDirty = true; }

            double look;
            var regSpd = StepDynamicSpeed(curFwd, digSpeed, vMax, safeA, reactionSec, 0.5, 0.8, 28.0, rockAhead || activePickup, out look);
            _blocks.SetSensorApproachBox(boxIdx, look);
            _lastApproachLook = look;

            var digLook = ComputeDynamicLook(digSpeed, safeA, reactionSec, 0.5, 0.8, 28.0);
            var atFace = (rockAhead && look <= digLook + 0.5) || activePickup;
            if (atFace != _digActive) { _digActive = atFace; _displayDirty = true; }
            var drillsOn = atFace || (rockAhead && look <= Mx.Max(2.5, digLook + 1.0));
            var clearNow = drillsOn && canClear;
            if (clearNow != _clearingOverburden) { _clearingOverburden = clearNow; _displayDirty = true; }

            _flight.SetDrills(_blocks, drillsOn, clearNow);

            var target = atFace ? digSpeed : regSpd;
            _lastApproachTargetSpeed = target;
            return target;
        }

        // Approach box timing: current inset box (multi-box heads cycle every ApproachCycleTicks), sensor reaction time
        // and how long a hit is held.
        int ApproachBoxTiming(out double reactionSec, out int holdTicks)
        {
            var n = _blocks.ApproachBoxCount > 0 ? _blocks.ApproachBoxCount : 1;
            reactionSec = n <= 1 ? 0.20 : (n * ApproachCycleTicks / 60.0 + 0.14);
            holdTicks = n > 1 ? (n * ApproachCycleTicks + 6) : 8;
            return (_tick / ApproachCycleTicks) % n;
        }

        // Speed along DigDir (sign 1) or -DigDir (sign -1), m/s, never negative.
        double AxialSpeed(double sign)
        {
            return Mx.Max(0.0, sign * Mx.Dot(_blocks.Controller.GetShipVelocities().LinearVelocity, _vein.DigDir));
        }

        // Backout speed from the rear-looking sensor (mode 5): the inset drill-footprint box of StepForwardShaftControl, mirrored
        // to reach behind the hull rear, so the shaft walls stay outside it; its look grows with speed (0.8-28 m).
        // Braking uses the forward thrust (stopping a reverse) under the shaft caps. Clear: ride up to vMax, never faster than
        // it can stop within 20 m. Voxel behind: brake to a 1.5 m/s crawl (stall recovery handles contact). Another grid or a
        // player behind: brake to stop 1.5 m short of it. The bound mother is left to BackoutWouldHitMother: near its hull box
        // (stopping distance + 3 m) and near BackoutExitDepth() the speed drops to BackoutSpeed.
        double StepReverseShaftControl(double depth, double vMax)
        {
            var safeA = Mx.Max(0.4, _flight.ShaftBrakeAccel(_blocks, _cfg, 5) * 0.85);
            var bk = _cfg.BackoutSpeed;
            var cur = AxialSpeed(-1.0);
            vMax = Mx.Min(Mx.Min(vMax, Math.Sqrt(safeA * 40.0)), Mx.Max(bk, Math.Sqrt(2.0 * safeA * Mx.Max(0.0, depth - BackoutExitDepth()))));
            if (BackoutWouldHitMother(3.0 + cur * cur / (2.0 * safeA))) vMax = bk;
            var sn = _blocks.AvoidSensor;
            if (!sn.Enabled) sn.Enabled = true;
            SwitchSensorMode(5);
            double reactionSec;
            int holdTicks;
            var boxIdx = ApproachBoxTiming(out reactionSec, out holdTicks);
            var back = -_vein.DigDir;
            var rear = _blocks.GetDrillCenterWorld() + back * _blocks.HullRearExtent;
            var gap = Mx.DMax;
            if (_tick >= _sensorSettleUntil && sn.IsWorking && sn.IsActive)
            {
                _rockBuf.Clear();
                sn.DetectedEntities(_rockBuf);
                for (var i = 0; i < _rockBuf.Cnt(); i++)
                {
                    var e = _rockBuf[i];
                    if (e.Type == MyDetectedEntityType.Asteroid || e.Type == MyDetectedEntityType.Planet) _rockSeenTick = _tick;
                    else if (IsPlayerType(e.Type) || (IsGridType(e.Type) && e.EntityId != Me.CubeGrid.EntityId && e.EntityId != _motherGridId))
                    {
                        // Gap from the hull rear to the nearest point of its box; own subgrids sit at or ahead of the rear.
                        var g = Mx.Dot(Vector3D.Clamp(rear, e.BoundingBox.Min, e.BoundingBox.Max) - rear, back);
                        if (g > 0.5 && g < gap) gap = g;
                    }
                }
            }
            double look;
            var v = StepDynamicSpeed(cur, Mx.Min(1.5, bk), vMax, safeA, reactionSec, 0.5, 0.8, 28.0, (_tick - _rockSeenTick) <= holdTicks, out look);
            _blocks.SetSensorApproachBox(boxIdx, look, true);
            if (gap < Mx.DMax) v = Mx.Min(v, Math.Sqrt(2.0 * safeA * Mx.Max(0.0, gap - 1.5)));
            SetShaftNote(gap < Mx.DMax ? "Blocked behind" : "Backing out");
            return v;
        }

        // Hull out of the shaft and exit check passed: the rest of the backout to BackoutExitDepth() uses the larger transit
        // travel box (mode 4) aimed along -DigDir, with hull + SensorMargin on the sides, so neighbouring miners are seen.
        // Voxel behind: crawl at 1.5 m/s. Other grid or player behind (within the side margin): stop 1.5 m short.
        double StepBackoutTravelControl(double depth, double vMax)
        {
            var safeA = Mx.Max(0.4, _flight.ShaftBrakeAccel(_blocks, _cfg, 5) * 0.85);
            var bk = _cfg.BackoutSpeed;
            var cur = AxialSpeed(-1.0);
            vMax = Mx.Min(Mx.Min(vMax, Math.Sqrt(safeA * 40.0)), Mx.Max(bk, Math.Sqrt(2.0 * safeA * Mx.Max(0.0, depth - BackoutExitDepth()))));
            if (BackoutWouldHitMother(3.0 + cur * cur / (2.0 * safeA))) vMax = bk;
            ArmTravelSensor(-_vein.DigDir, 50.0);
            var sn = _blocks.AvoidSensor;
            var back = -_vein.DigDir;
            var rear = _blocks.GetDrillCenterWorld() + back * _blocks.HullRearExtent;
            var side = _blocks.MinerRadius + _cfg.SensorMargin;
            var gap = Mx.DMax;
            var rock = false;
            if (_tick >= _sensorSettleUntil && sn.IsWorking && sn.IsActive)
            {
                _rockBuf.Clear();
                sn.DetectedEntities(_rockBuf);
                for (var i = 0; i < _rockBuf.Cnt(); i++)
                {
                    var e = _rockBuf[i];
                    if (e.IsEmpty()) continue;
                    var voxel = e.Type == MyDetectedEntityType.Asteroid || e.Type == MyDetectedEntityType.Planet;
                    var other = IsPlayerType(e.Type) || (IsGridType(e.Type) && e.EntityId != Me.CubeGrid.EntityId && e.EntityId != _motherGridId);
                    if (!voxel && !other) continue;
                    var rel = DetectionPoint(e, rear) - rear;
                    var along = Mx.Dot(rel, back);
                    if (along <= 0.5) continue;
                    if ((rel - back * along).Len() > side) continue;
                    if (voxel) rock = true;
                    else if (along < gap) gap = along;
                }
            }
            double look;
            var v = StepDynamicSpeed(cur, Mx.Min(1.5, bk), vMax, safeA, 0.25, 0.5, 0.8, 28.0, rock, out look);
            if (gap < Mx.DMax) v = Mx.Min(v, Math.Sqrt(2.0 * safeA * Mx.Max(0.0, gap - 1.5)));
            SetShaftNote(gap < Mx.DMax ? "Blocked behind" : "Backing out");
            return v;
        }

        // Turn watch after backout: from the end of backout until the worker is 3 MinerRadius (min 20 m) away from that point,
        // the sensor stays on the travel box along -DigDir and any turn is held while another grid or player is within the
        // hull sweep radius (MinerRadius + SensorMargin), so two workers side by side do not turn into each other.
        bool _turnWatch;
        Vector3D _turnWatchPos;
        Vector3D _backoutOutDir;

        void StartTurnWatch()
        {
            _turnWatch = _blocks.Controller != null;
            if (!_turnWatch) return;
            _turnWatchPos = _blocks.Controller.Pos();
            _backoutOutDir = -_vein.DigDir;
        }

        bool NeighborInHullSweep()
        {
            var sn = _blocks.AvoidSensor;
            if (sn == null || sn.Cls() || !sn.IsWorking) return false;
            if (_tick < _sensorSettleUntil) return true;
            if (!sn.IsActive) return false;
            var pos = _blocks.Controller.Pos();
            var lim = _blocks.MinerRadius + _cfg.SensorMargin;
            _rockBuf.Clear();
            sn.DetectedEntities(_rockBuf);
            for (var i = 0; i < _rockBuf.Cnt(); i++)
            {
                var e = _rockBuf[i];
                if (e.IsEmpty()) continue;
                if (IsGridType(e.Type))
                {
                    if (e.EntityId == Me.CubeGrid.EntityId || (_motherGridId != 0 && e.EntityId == _motherGridId)) continue;
                }
                else if (!IsPlayerType(e.Type)) continue;
                if (Mx.Dist(DetectionPoint(e, pos), pos) <= lim) return true;
            }
            return false;
        }

        // Returns the facing to use: desiredFwd, or the current facing while a turn must wait for a clear sweep.
        Vector3D GuardPostBackoutTurn(Vector3D desiredFwd)
        {
            if (!_turnWatch || _blocks.Controller == null) return desiredFwd;
            var pos = _blocks.Controller.Pos();
            if (Mx.Dist(pos, _turnWatchPos) > Mx.Max(20.0, 3.0 * _blocks.MinerRadius) || (_state == MinerState.DockApproach && !_hoverHold))
            {
                _turnWatch = false;
                return desiredFwd;
            }
            if (_blocks.SensorOk()) ArmTravelSensor(_backoutOutDir, 50.0);
            if (desiredFwd.Lsq() < 0.01) return desiredFwd;
            var cur = _blocks.Controller.Wm().Forward;
            if (Mx.Dot(cur, Mx.Nrm(desiredFwd)) >= 0.978) return desiredFwd; // within ~12 deg: not turning
            if (!NeighborInHullSweep()) return desiredFwd;
            if (_dockNote != "Waiting to turn (miner near)") { _dockNote = "Waiting to turn (miner near)"; _displayDirty = true; }
            return cur;
        }

        void TickEjectingStone()
        {
            if (CheckSafetyRtb(true)) return;

            _flight.SetDrills(_blocks, false);
            _flight.EnableStoneEjector(_blocks, true);

            var capPct = _cfg.ShaftThrustCapPct / 100.0;
            var capAccel = _cfg.ShaftMaxAccel;
            var pos = _blocks.GetDrillCenterWorld();
            var entry = _vein.CurrentEntryPos();
            var d = Mx.Dot(pos - entry, _vein.DigDir);
            _currentDepth = d;

            _inv.TickEjectorState(_blocks);

            var drained = _inv.EjectorEmptyTicks >= _cfg.StoneEmptyTicks;

            // Active axial back-and-forth shuffle along DigDir (never lateral, never forward past anchor)
            if (_ejectShuffleActive)
            {
                var unjammed = drained || (_inv.LastEjectorVol < _ejectShuffleStartVol - 0.0001);
                if (unjammed)
                {
                    _ejectShuffleActive = false;
                    _ejectShuffleCooldownUntil = _tick + EjectShuffleCooldownTicks;
                    SetShaftNote("");
                    // Fall through to normal hold/drain logic below
                }
                else
                {
                    var targetDepth = _ejectShufflePhase == 0
                        ? (_ejectShuffleAnchorDepth - EjectShuffleDist)
                        : _ejectShuffleAnchorDepth;
                    // Axial only: keep the current lateral offset instead of steering back to the centerline.
                    var targetPos = pos + _vein.DigDir * (targetDepth - d);
                    _flight.FlyPointTo(_blocks, pos, targetPos, Mx.Zero, EjectShuffleSpeed,
                        _blocks.Controller.Wm(), _vein.DigDir, _vein.UpAxis, true, 1.2, 2.5, capPct, capAccel);

                    _ejectShufflePhaseTicks++;
                    var legDone = (_ejectShufflePhaseTicks >= EjectShuffleMinLegTicks && Mx.Abs(d - targetDepth) < 0.25)
                        || (_ejectShufflePhaseTicks >= EjectShuffleMaxLegTicks);
                    if (legDone)
                    {
                        _ejectShufflePhaseTicks = 0;
                        if (_ejectShufflePhase == 0)
                        {
                            _ejectShufflePhase = 1;
                        }
                        else
                        {
                            _ejectShufflePhase = 0;
                            _ejectShuffleAttempts++;
                            if (_ejectShuffleAttempts >= EjectShuffleMaxAttempts)
                            {
                                _ejectShuffleActive = false;
                                _ejectShuffleCooldownUntil = _tick + EjectShuffleCooldownTicks;
                                SetShaftNote("");
                                // Exhausted shuffle attempts -> fall back to existing stalled behavior
                                var df = _inv.GetDrillFillRatio(_blocks) * 100.0;
                                if (df >= _cfg.DrillFullPct)
                                {
                                    TriggerRtb(RtbReason.CargoFull, true);
                                }
                                else
                                {
                                    _stuckTicks = 0;
                                    _stuckRefDepth = d;
                                    ResetShaftRecovery(d);
                                    SetState(MinerState.Digging);
                                }
                                return;
                            }
                            SetShaftNote("Ejector shuffle " + (_ejectShuffleAttempts + 1) + "/" + EjectShuffleMaxAttempts);
                        }
                    }
                    return;
                }
            }

            // Hold position without sideways centering while inside the shaft, under low thrust cap
            var holdPos = pos;
            _flight.FlyPointTo(_blocks, pos, holdPos, Mx.Zero, 1.5,
                _blocks.Controller.Wm(), _vein.DigDir, _vein.UpAxis, true, 1.2, 2.5, capPct, capAccel);

            var stalled = _inv.EjectorStallTicks >= _cfg.StoneStallTicks;
            if (!drained && stalled && _ejectShuffleAttempts < EjectShuffleMaxAttempts)
            {
                _inv.ResetEjectorCounters();
                StartEjectShuffle(d);
                return;
            }

            if (drained || stalled)
            {
                SetShaftNote("");
                ResetEjectShuffle();
            ResetClearingPulse();
                var drillFill = _inv.GetDrillFillRatio(_blocks) * 100.0;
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
                    ResetShaftRecovery(d);
                    SetState(MinerState.Digging);
                }
            }
        }

        // True when the worker (controller) is in, or probe m (default 3) further back along -DigDir would enter, the mother's tight hull box.
        bool BackoutWouldHitMother(double probe = 3.0)
        {
            var fresh = _hasBeacon && (_tick - _bcnTick) < 180 && _bcnHasObb;
            if (!fresh && !_hasJobObb) return false;
            var c = fresh ? EstimateMotherCenter() : _jobMotherCenter;
            var f = fresh ? _bcnObbF : _jobObbF;
            var u = fresh ? _bcnObbU : _jobObbU;
            var ht = (fresh ? _bcnObbH : _jobObbH) + Mx.V3(_blocks.MinerRadius + 2.0);
            var cp = _blocks.Controller.Pos();
            return FlightMath.IsInsideBox(cp, c, f, u, ht) || FlightMath.IsInsideBox(cp - _vein.DigDir * probe, c, f, u, ht);
        }

        // Asteroid spike seen by transit avoidance near the mining area and protruding in front of the hit plane:
        // raise SafeStandoff so this worker's backout and (via SRES) every other worker's standoff clear it.
        void NoteTransitAsteroid(Vector3D pos)
        {
            if (!_avoid.LastThreatIsAsteroid || !_vein.HasPlan || IsClearOfAsteroid(pos)) return;
            var td = Mx.Dot(_avoid.LastThreatPos - _vein.OriginHit, _vein.DigDir);
            var pd = Mx.Dot(pos - _vein.OriginHit, _vein.DigDir);
            if (td >= 0.0 && pd < td) td = pd;
            if (td < 0.0 && _vein.ExpandSafeStandoff(-td + _blocks.MinerRadius + 4.0)) Save();
        }
        void TickBackingOut()
        {
            if (_blocks.Controller == null) { SetState(MinerState.Stopped); return; }
            _flight.SetDrills(_blocks, false);

            if (_backoutWedged)
            {
                _flight.HoldAlignmentOnly(_blocks, _blocks.Controller.Wm(), _vein.DigDir, _vein.UpAxis);
                return;
            }

            var pos = _blocks.GetDrillCenterWorld();
            var entry = _vein.CurrentEntryPos();
            var depth = Mx.Dot(pos - entry, _vein.DigDir);
            _currentDepth = depth;

            // Straight reverse along -DigDir. While the hull is still inside the shaft, speed comes from the rear-looking sensor
            // (StepReverseShaftControl). Once the hull is out: hull sensor clear plus max(1.5 m, MinerRadius) and 12 clear ticks
            // (latched in _backoutHullOk), then sensor-driven reverse again until depth <= BackoutExitDepth() (3 hull lengths outside).
            var exitDepth = BackoutExitDepth();
            var maxBackoutDepth = Mx.Min(-150.0, Mx.Min(exitDepth - 10.0, _backoutStartDepth - 150.0));
            var sensorDone = true;
            var motherGuardOk = false;
            if (depth > maxBackoutDepth)
            {
                if (_blocks.SensorOk() && !_backoutHullOk)
                {
                    if (depth > HullOutDepth())
                    {
                        TickShaftMotion(pos, depth, StepReverseShaftControl(depth, _cfg.RockApproachSpeed));
                        return;
                    }
                    sensorDone = false;
                    ArmHullClearanceSensor();
                    if (_tick < _sensorSettleUntil)
                    {
                        SetShaftNote("Checking exit");
                        TickShaftMotion(pos, depth, Mx.Min(_cfg.BackoutSpeed, AxialSpeed(-1.0)));
                        return;
                    }
                    if (SensorDetectsAsteroid(_blocks.AvoidSensor, _rockBuf))
                    {
                        _backoutClearTicks = 0;
                        _backoutMarginSet = false;
                        SetShaftNote("Clearing rock");
                        TickShaftMotion(pos, depth, _cfg.BackoutSpeed);
                        return;
                    }
                    if (!_backoutMarginSet)
                    {
                        _backoutMarginSet = true;
                        _backoutClearDepth = depth;
                        _backoutMarginDepth = depth - Mx.Max(1.5, _blocks.MinerRadius);
                    }
                    _backoutClearTicks++;
                    motherGuardOk = _backoutClearDepth - depth >= 1.5;
                    sensorDone = _backoutHullOk = depth <= _backoutMarginDepth && _backoutClearTicks >= 12;
                }
                else motherGuardOk = true;

                // Closely parked mother: once clear of rock (+1.5 m), stop before reversing into its tight hull box.
                if (motherGuardOk && BackoutWouldHitMother())
                {
                    SetShaftNote("Mother behind");
                }
                else if (!sensorDone || depth > exitDepth)
                {
                    if (!sensorDone && depth > _backoutMarginDepth)
                    {
                        SetShaftNote("Exit margin");
                        TickShaftMotion(pos, depth, Mx.Min(_cfg.BackoutSpeed, 2.0));
                    }
                    else if (!sensorDone)
                    {
                        SetShaftNote("Checking exit");
                        TickShaftMotion(pos, depth, 0.0);
                    }
                    else TickShaftMotion(pos, depth, _blocks.SensorOk() ? StepBackoutTravelControl(depth, _cfg.RockApproachSpeed * 2.0) : _cfg.BackoutSpeed);
                    return;
                }
            }

            // Mother behind stopped the reverse while the hull is still inside: hold straight, locked orientation,
            // and retry the reverse; never turn, strafe or hop until the whole hull is out.
            if (HullInsideShaft())
            {
                if (BackoutWouldHitMother())
                {
                    SetShaftNote("Mother behind, hull still in shaft");
                    TickShaftMotion(pos, depth, 0.0);
                }
                else
                {
                    SetShaftNote("Backing out hull");
                    TickShaftMotion(pos, depth, _cfg.BackoutSpeed);
                }
                return;
            }
            // Reached verified open space outside the asteroid!
            StartTurnWatch();
            _backoutClearTicks = 0;
            _backoutMarginSet = false;
            ResetShaftRecovery(depth);
            if (_rtb != RtbReason.None)
            {
                if (!IsResumableRtb(_rtb))
                {
                    if (!_shaftQueued) CaptureShaftResult();
                    _awaitShaft = false;
                    _shaftQueued = false;
                    _vein.ClearShaft();
                }
                Save();
                BeginRequestDock();
                return;
            }
            if (!_shaftQueued)
                CaptureShaftResult();
            _resumeShaftHadOre = false;
            _resumeShaftDepth = 0;
            if (_endStayDock >= 0)
            {
                _vein.ClearShaft();
                Save();
                if (_endStayDock == 1) BeginRequestDock();
                else EnterHoverHold();
                return;
            }
            if (_shaftQueued)
            {
                _shaftQueued = false;
                StartAssignedShaft();
                return;
            }
            _currentDepth = 0;
            _lastOreDepth = 0;
            _shaftFoundOre = false;
            _vein.ClearShaft();
            _awaitShaft = true;
            Save();
            EnterHoverHold();
        }

        bool CheckSafetyRtb(bool insideTunnel)
        {
            if (_blocks.HasCriticalDamage())
            {
                TriggerRtb(RtbReason.Damaged, insideTunnel);
                return true;
            }
            var batt = _inv.GetBatteryPct(_blocks);
            if (batt <= _cfg.LowBattPct)
            {
                TriggerRtb(RtbReason.LowFuel, insideTunnel);
                return true;
            }
            if (_blocks.HasH2)
            {
                var h2 = _inv.GetH2Pct(_blocks);
                if (h2 >= 0 && h2 <= _cfg.LowH2Pct)
                {
                    TriggerRtb(RtbReason.LowFuel, insideTunnel);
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
                Save();
            }
            else
            {
                CancelResume();
                if (reason == RtbReason.NoOre)
                {
                    ClearSavedJob();
                    Save();
                }
            }
            _flight.SetDrills(_blocks, false);
            if (insideTunnel)
            {
                ResetShaftRecovery(_currentDepth);
                SetState(MinerState.BackingOut);
            }
            else
            {
                BeginRequestDock();
            }
        }
    }
}
