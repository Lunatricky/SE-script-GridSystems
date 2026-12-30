using System;
using System.Text;
using Sandbox.ModAPI.Ingame;
using VRageMath;

namespace IngameScript
{
    partial class Program : MyGridProgram
    {
        readonly WorkerSettings _cfg = new WorkerSettings();
        readonly WorkerBlocks _blocks = new WorkerBlocks();
        readonly VeinPlanner _vein = new VeinPlanner();
        readonly InventoryTracker _inv = new InventoryTracker();
        readonly WorkerFlight _flight = new WorkerFlight();
        readonly TransitAvoidance _avoid = new TransitAvoidance();
        readonly RepeatIgcSender _tx = new RepeatIgcSender();
        readonly IgcDedup _dedup = new IgcDedup(64);

        IMyBroadcastListener _bcastListener;
        IMyUnicastListener _unicastListener;

        MinerState _state = MinerState.Idle;
        // Internal phases of the merged states (same behaviour as the old separate states).
        bool _aligned;        // Digging: false = alignment gate at the shaft mouth, true = boring/mining
        bool _returnTransit;  // Returning: false = requesting dock clearance, true = transit to mother
        bool _shadowPhase;    // DockApproach: true = shadowing / hover hold, false = approaching connector
        RtbReason _rtb = RtbReason.None;
        int _tick;

        public Program()
        {
            _cfg.SyncCustomData(Me);
            _tx.DefaultTicks = _cfg.TxTicks;
            LoadStorage();
            _blocks.Rt = Runtime;
            _blocks.Scan(GridTerminalSystem, Me, _cfg);
            RestoreAntenna();

            _bcastListener = IGC.RegisterBroadcastListener(_cfg.ChannelTag);
            _bcastListener.SetMessageCallback(_cfg.ChannelTag);
            _unicastListener = IGC.UnicastListener;
            _unicastListener.SetMessageCallback("UNI");

            if (_blocks.DockConnector != null && _blocks.DockConnector.IsConn())
            {
                if (CaptureWorkerDockFrame()) Save();
                _flight.EnterDockedPowerMode(_blocks);
                _state = MinerState.Docked;
                var reportedThis = _sresPending && _sresIdx == _vein.ShaftIndex && _sresQ == _vein.CurrentQ && _sresR == _vein.CurrentR;
                if (_vein.HasShaft && !reportedThis) _resumeJobPending = Yes;
            }
            else
            {
                _flight.StopAllMotion(_blocks);
                _flight.EnableStoneEjector(_blocks, No);
                _state = MinerState.Idle;
            }

            SendRegistration();
            Runtime.UpdateFrequency = UpdateFrequency.Update1;
            UpdateDisplay();
        }

        void SetState(MinerState next)
        {
            if (_state == next) return;
            var prev = _state;
            if (next != MinerState.Stopped) ClearStuckAlarm();
            _state = next;
            // Digging entered from the shaft mouth starts in the alignment gate; entered from inside the shaft it digs.
            if (next == MinerState.Digging && prev == MinerState.EjectingStone) _aligned = Yes;
            if (next == MinerState.Returning) _returnTransit = No;
            if (next == MinerState.DockApproach) _shadowPhase = No;
            ApplyStateEntry(next);
        }

        // Side effects of entering a state. Also re-run when an internal phase changes inside a merged
        // state (align -> dig, requesting -> transit to mother, approach <-> shadow), so those phase
        // changes keep the exact resets the old separate states had.
        void ApplyStateEntry(MinerState next)
        {
            var diggingShaft = next == MinerState.Digging && _aligned;
            _avoid.Reset();
            ResetMotherDetour();
            _noseFwd = No;
            if (!diggingShaft) { _clearingOverburden = No; _digActive = No; _flight.SetDrills(_blocks, No); }
            if (next != MinerState.TransitToStandoff) { _isLateralHop = No; _hopBacking = No; _hopClearTicks = 0; }
            if (next == MinerState.BackingOut)
            {
                _backoutClearTicks = 0;
                _backoutMarginSet = No;
                _backoutHullOk = No;
                _regSpeed = -1.0;
                _backoutStartDepth = _blocks.Controller != null ? Dot(_blocks.GetDrillCenterWorld() - _vein.CurrentEntryPos(), _vein.DigDir) : _currentDepth;
                ArmHullClearanceSensor();
            }
            else if (next == MinerState.Digging || next == MinerState.EjectingStone)
            {
                if (_sensorMode != 2) { _blocks.SetSensorApproachBox(0, 1.0); SwitchSensorMode(2); }
                if (!diggingShaft) { _rockAheadSlowing = No; _lastApproachLook = 0; }
                _regSpeed = -1.0;
            }
            else if (next == MinerState.TransitToStandoff && _isLateralHop)
            {
                ArmHullClearanceSensor();
                _rockAheadSlowing = No;
                _lastApproachLook = 0;
                _regSpeed = -1.0;
            }
            else
            {
                _blocks.SetSensorBox(50, _cfg.SensorMargin);
                SwitchSensorMode(1);
                _rockAheadSlowing = No;
                _lastApproachLook = 0;
                _regSpeed = -1.0;
            }
            if (next < MinerState.Digging || next > MinerState.BackingOut) { _backoutWedged = No; _shaftNote = ""; _unOff = V3(0); }
            if (next < MinerState.TransitToStandoff || next > MinerState.BackingOut) NbReset();
            if (next == MinerState.Idle) { _flight.StopAllMotion(_blocks); _flight.EnableStoneEjector(_blocks, No); }
            _displayDirty = Yes;
            SendStatus();
        }

        // Alignment gate finished at the shaft mouth: same entry effects as the old AlignDigVector -> Boring/Mining change.
        void EnterShaftDig()
        {
            _aligned = Yes;
            if (_state != MinerState.Digging) { SetState(MinerState.Digging); return; }
            ApplyStateEntry(MinerState.Digging);
        }

        void SetReturnTransit(bool transit)
        {
            if (_state != MinerState.Returning) { SetState(MinerState.Returning); return; }
            if (_returnTransit == transit) return;
            _returnTransit = transit;
            ApplyStateEntry(MinerState.Returning);
        }

        void SetDockApproach(bool shadow)
        {
            if (_state != MinerState.DockApproach) { SetState(MinerState.DockApproach); _shadowPhase = shadow; if (shadow) ApplyStateEntry(MinerState.DockApproach); return; }
            if (_shadowPhase == shadow) return;
            _shadowPhase = shadow;
            ApplyStateEntry(MinerState.DockApproach);
        }

        bool InShadowPhase()
        {
            return _state == MinerState.DockApproach && _shadowPhase;
        }

        void LoadStorage()
        {
            // A pasted or projected copy starts fresh: unbound, no job (see CopiedStore).
            if (IsE(Storage) || CopiedStore()) return;
            var lines = Storage.Split('\n');
            var savedMotherUp = Zero;
            for (var i = 0; i < lines.Length; i++)
            {
                var line = lines[i].Trim();
                if (line.Sw("C|"))
                {
                    long id;
                    if (TryParseLong(line.Substring(2), out id))
                        _blocks.SavedDockConnId = id;
                }
                else if (line.Sw("M|"))
                {
                    long id;
                    if (TryParseLong(line.Substring(2), out id))
                        _motherPbId = id;
                }
                else if (line.Sw("G|"))
                {
                    long id;
                    if (TryParseLong(line.Substring(2), out id))
                        _motherGridId = id;
                }
                else if (line.Sw("F|"))
                {
                    var fp = line.Split('|');
                    int hasF, wAxis, wUp;
                    if (fp.Length >= 4
                        && TryParseInt(fp[1], out hasF)
                        && TryParseInt(fp[2], out wAxis)
                        && TryParseInt(fp[3], out wUp))
                    {
                        _hasWorkerDockFrame = (hasF != 0);
                        _workerDockAxis = (wAxis >= 0 && wAxis <= 5) ? wAxis : 0;
                        _workerDockUpAxis = (wUp >= 0 && wUp <= 5) ? wUp : 2;
                    }
                }
                else if (line.Sw("A|"))
                {
                    var ap = line.Split('|');
                    int hasA;
                    double ax, ay, az;
                    if (ap.Length >= 5
                        && TryParseInt(ap[1], out hasA) && hasA != 0
                        && TryParseDouble(ap[2], out ax)
                        && TryParseDouble(ap[3], out ay)
                        && TryParseDouble(ap[4], out az))
                    {
                        _hasAsteroidPos = Yes;
                        _asteroidPos = V3(ax, ay, az);
                    }
                }
                else if (line.Sw("J|"))
                {
                    var jp = line.Split('|');
                    double sDepth, sOreDepth;
                    int sOre;
                    if (jp.Length >= 4
                        && TryParseDouble(jp[1], out sDepth)
                        && TryParseInt(jp[2], out sOre)
                        && TryParseDouble(jp[3], out sOreDepth))
                    {
                        _resumeShaftDepth = sDepth > 0 ? sDepth : 0;
                        _resumeShaftHadOre = (sOre != 0);
                        _currentDepth = _resumeShaftDepth;
                        _shaftFoundOre = _resumeShaftHadOre;
                        _lastOreDepth = sOreDepth > 0 ? sOreDepth : 0;
                        double mux, muy, muz;
                        if (jp.Length >= 7 && TryParseDouble(jp[4], out mux) && TryParseDouble(jp[5], out muy) && TryParseDouble(jp[6], out muz))
                            savedMotherUp = V3(mux, muy, muz);
                    }
                }
                else if (line.Sw("H|"))
                {
                    LoadStuck(line);
                }
                else if (line.Sw("V|"))
                {
                    _vein.Clear();
                }
                else if (line.Sw("S|"))
                {
                    if (!_vein.DeserializeLine(line))
                        _vein.Clear();
                }
                else if (line.Sw("R|"))
                {
                    var rp = line.Split('|');
                    int job, idx, q, r, exp;
                    double oreStart, oreEnd, safe;
                    if (rp.Length >= 9
                        && TryParseInt(rp[1], out job)
                        && TryParseInt(rp[2], out idx)
                        && TryParseInt(rp[3], out q)
                        && TryParseInt(rp[4], out r)
                        && TryParseInt(rp[5], out exp)
                        && TryParseDouble(rp[6], out oreStart)
                        && TryParseDouble(rp[7], out oreEnd)
                        && TryParseDouble(rp[8], out safe))
                    {
                        _activeJobId = job;
                        _sresIdx = idx;
                        _sresQ = q;
                        _sresR = r;
                        _sresExpand = exp;
                        _sresStart = oreStart;
                        _sresEnd = oreEnd;
                        _sresSafe = safe;
                        _sresPending = Yes;
                        _resultSentForShaft = Yes;
                    }
                }
            }
            if (_vein.HasPlan && savedMotherUp.Lsq() > 1e-4)
                _vein.SetMotherUp(savedMotherUp);
            if (!_vein.HasPlan)
            {
                _resumeShaftDepth = 0;
                _resumeShaftHadOre = No;
                _currentDepth = 0;
                _shaftFoundOre = No;
                _lastOreDepth = 0;
            }
        }

        public void Save()
        {
            var sb = new StringBuilder(256);
            sb.Ap("I|").Ap(Me.EntityId).Ap('\n');
            sb.Ap("C|").Ap(_blocks.SavedDockConnId).Ap('\n');
            sb.Ap("M|").Ap(_motherPbId).Ap('\n');
            sb.Ap("G|").Ap(_motherGridId).Ap('\n');
            sb.Ap("F|").Ap(_hasWorkerDockFrame ? 1 : 0).Ap('|')
              .Ap(_workerDockAxis).Ap('|')
              .Ap(_workerDockUpAxis).Ap('\n');
            if (_hasAsteroidPos)
                sb.Ap("A|1|").Ap(FmtD(_asteroidPos.X)).Ap('|')
                  .Ap(FmtD(_asteroidPos.Y)).Ap('|')
                  .Ap(FmtD(_asteroidPos.Z)).Ap('\n');
            if (_vein.HasPlan)
            {
                var savedDepth = Max(_currentDepth, _resumeShaftDepth);
                if (savedDepth < 0) savedDepth = 0;
                var savedOre = _shaftFoundOre || _resumeShaftHadOre;
                var savedOreDepth = _lastOreDepth > 0 ? _lastOreDepth : (savedOre ? savedDepth : 0);
                sb.Ap("J|").Ap(FmtD(savedDepth)).Ap('|')
                  .Ap(savedOre ? 1 : 0).Ap('|')
                  .Ap(FmtD(savedOreDepth)).Ap('|')
                  .Ap(FmtD(_vein.MotherUp.X)).Ap('|')
                  .Ap(FmtD(_vein.MotherUp.Y)).Ap('|')
                  .Ap(FmtD(_vein.MotherUp.Z)).Ap('\n');
                _vein.Serialize(sb);
            }
            if (_sresPending)
            {
                sb.Ap("R|").Ap(_activeJobId).Ap('|')
                  .Ap(_sresIdx).Ap('|').Ap(_sresQ).Ap('|').Ap(_sresR).Ap('|')
                  .Ap(_sresExpand).Ap('|')
                  .Ap(FmtD(_sresStart)).Ap('|')
                  .Ap(FmtD(_sresEnd)).Ap('|')
                  .Ap(FmtD(_sresSafe)).Ap('\n');
            }
            SaveStuck(sb);
            Storage = sb.ToString();
        }

        public void Main(string argument, UpdateType updateSource)
        {
            if (_blocks.ContinueTrim(Me, _cfg)) { SendRegistration(); _displayDirty = Yes; }
            if ((updateSource & (UpdateType.Terminal | UpdateType.Trigger | UpdateType.Script)) != 0 && !IsE(argument))
                HandleCommand(argument);

            if ((updateSource & UpdateType.IGC) != 0)
                ProcessIncomingIgc();

            var isU1 = (updateSource & UpdateType.Update1) != 0;
            var isU10 = (updateSource & UpdateType.Update10) != 0;

            if (isU1)
            {
                _tick++;
                _tx.Tick(IGC);
                if (_unPh == 0) StepStateMachine();
                TickStuck();
                UpdateSensorPlayerDetection();
                TickDockedResume();
                TickHeartbeats();
            }
            else if (isU10)
            {
                _tick += 10;
                TickStuck();
                TickDockedResume();
                TickHeartbeats();
            }

            var needsFastTick = _tx.HasActive || (_state >= MinerState.Undocking && _state <= MinerState.FinalDocking);
            var want = needsFastTick ? UpdateFrequency.Update1 : UpdateFrequency.Update10;
            if (Runtime.UpdateFrequency != want)
                Runtime.UpdateFrequency = want;

            if (_displayDirty || (_tick % 20 == 0))
            {
                _displayDirty = No;
                UpdateDisplay();
            }
            else if (!IsE(_lastText))
            {
                Echo(_lastText);
            }
        }

        void StepStateMachine()
        {
            switch (_state)
            {
                case MinerState.Undocking:
                    TickUndocking();
                    break;
                case MinerState.TransitToStandoff:
                    TickTransitToStandoff();
                    break;
                case MinerState.Digging:
                    if (!_aligned) TickAlignDigVector();
                    else TickBoringOrMining();
                    break;
                case MinerState.EjectingStone:
                    TickEjectingStone();
                    break;
                case MinerState.BackingOut:
                    TickBackingOut();
                    break;
                case MinerState.Returning:
                    if (_returnTransit) TickTransitToMother();
                    else TickRequestingDock();
                    break;
                case MinerState.DockApproach:
                    TickApproachingOrShadowing(_shadowPhase);
                    break;
                case MinerState.FinalDocking:
                    TickFinalDocking();
                    break;
                default:
                    break;
            }
        }
    }
}
