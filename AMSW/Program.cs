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
                bool reportedThis = _sresPending && _sresIdx == _vein.ShaftIndex && _sresQ == _vein.CurrentQ && _sresR == _vein.CurrentR;
                if (_vein.HasShaft && !reportedThis) _resumeJobPending = true;
            }
            else
            {
                _flight.StopAllMotion(_blocks);
                _flight.EnableStoneEjector(_blocks, false);
                _state = MinerState.Idle;
            }

            SendRegistration();
            Runtime.UpdateFrequency = UpdateFrequency.Update1;
            UpdateDisplay();
        }

        void SetState(MinerState next)
        {
            if (_state == next) return;
            MinerState prev = _state;
            if (next != MinerState.Stopped) ClearStuckAlarm();
            _state = next;
            // Digging entered from the shaft mouth starts in the alignment gate; entered from inside the shaft it digs.
            if (next == MinerState.Digging && prev == MinerState.EjectingStone) _aligned = true;
            if (next == MinerState.Returning) _returnTransit = false;
            if (next == MinerState.DockApproach) _shadowPhase = false;
            ApplyStateEntry(next);
        }

        // Side effects of entering a state. Also re-run when an internal phase changes inside a merged
        // state (align -> dig, requesting -> transit to mother, approach <-> shadow), so those phase
        // changes keep the exact resets the old separate states had.
        void ApplyStateEntry(MinerState next)
        {
            bool diggingShaft = next == MinerState.Digging && _aligned;
            _avoid.Reset();
            ResetMotherDetour();
            _noseFwd = false;
            if (!diggingShaft) { _clearingOverburden = false; _digActive = false; _flight.SetDrills(_blocks, false); }
            if (next != MinerState.TransitToStandoff) { _isLateralHop = false; _hopBacking = false; _hopClearTicks = 0; }
            if (next == MinerState.BackingOut)
            {
                _backoutClearTicks = 0;
                _backoutMarginSet = false;
                _backoutHullOk = false;
                _regSpeed = -1.0;
                _backoutStartDepth = _blocks.Controller != null ? Mx.Dot(_blocks.GetDrillCenterWorld() - _vein.CurrentEntryPos(), _vein.DigDir) : _currentDepth;
                ArmHullClearanceSensor();
            }
            else if (next == MinerState.Digging || next == MinerState.EjectingStone)
            {
                if (_sensorMode != 2) { _blocks.SetSensorApproachBox(0, 1.0); SwitchSensorMode(2); }
                if (!diggingShaft) { _rockAheadSlowing = false; _lastApproachLook = 0; }
                _regSpeed = -1.0;
            }
            else if (next == MinerState.TransitToStandoff && _isLateralHop)
            {
                ArmHullClearanceSensor();
                _rockAheadSlowing = false;
                _lastApproachLook = 0;
                _regSpeed = -1.0;
            }
            else
            {
                _blocks.SetSensorBox(50, _cfg.SensorMargin);
                SwitchSensorMode(1);
                _rockAheadSlowing = false;
                _lastApproachLook = 0;
                _regSpeed = -1.0;
            }
            if (next < MinerState.Digging || next > MinerState.BackingOut) { _backoutWedged = false; _shaftNote = ""; }
            if (next < MinerState.TransitToStandoff || next > MinerState.BackingOut) NbReset();
            if (next == MinerState.Idle) { _flight.StopAllMotion(_blocks); _flight.EnableStoneEjector(_blocks, false); }
            _displayDirty = true;
            SendStatus();
        }

        // Alignment gate finished at the shaft mouth: same entry effects as the old AlignDigVector -> Boring/Mining change.
        void EnterShaftDig()
        {
            _aligned = true;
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
            if (Mx.IsE(Storage)) return;
            string[] lines = Storage.Split('\n');
            Vector3D savedMotherUp = Mx.Zero;
            for (int i = 0; i < lines.Length; i++)
            {
                string line = lines[i].Trim();
                if (line.StartsWith("C|"))
                {
                    long id;
                    if (AmsProtocol.TryParseLong(line.Substring(2), out id))
                        _blocks.SavedDockConnId = id;
                }
                else if (line.StartsWith("M|"))
                {
                    long id;
                    if (AmsProtocol.TryParseLong(line.Substring(2), out id))
                        _motherPbId = id;
                }
                else if (line.StartsWith("G|"))
                {
                    long id;
                    if (AmsProtocol.TryParseLong(line.Substring(2), out id))
                        _motherGridId = id;
                }
                else if (line.StartsWith("F|"))
                {
                    string[] fp = line.Split('|');
                    int hasF, wAxis, wUp;
                    if (fp.Length >= 4
                        && AmsProtocol.TryParseInt(fp[1], out hasF)
                        && AmsProtocol.TryParseInt(fp[2], out wAxis)
                        && AmsProtocol.TryParseInt(fp[3], out wUp))
                    {
                        _hasWorkerDockFrame = (hasF != 0);
                        _workerDockAxis = (wAxis >= 0 && wAxis <= 5) ? wAxis : 0;
                        _workerDockUpAxis = (wUp >= 0 && wUp <= 5) ? wUp : 2;
                    }
                }
                else if (line.StartsWith("A|"))
                {
                    string[] ap = line.Split('|');
                    int hasA;
                    double ax, ay, az;
                    if (ap.Length >= 5
                        && AmsProtocol.TryParseInt(ap[1], out hasA) && hasA != 0
                        && AmsProtocol.TryParseDouble(ap[2], out ax)
                        && AmsProtocol.TryParseDouble(ap[3], out ay)
                        && AmsProtocol.TryParseDouble(ap[4], out az))
                    {
                        _hasAsteroidPos = true;
                        _asteroidPos = Mx.V3(ax, ay, az);
                    }
                }
                else if (line.StartsWith("J|"))
                {
                    string[] jp = line.Split('|');
                    double sDepth, sOreDepth;
                    int sOre;
                    if (jp.Length >= 4
                        && AmsProtocol.TryParseDouble(jp[1], out sDepth)
                        && AmsProtocol.TryParseInt(jp[2], out sOre)
                        && AmsProtocol.TryParseDouble(jp[3], out sOreDepth))
                    {
                        _resumeShaftDepth = sDepth > 0 ? sDepth : 0;
                        _resumeShaftHadOre = (sOre != 0);
                        _currentDepth = _resumeShaftDepth;
                        _shaftFoundOre = _resumeShaftHadOre;
                        _lastOreDepth = sOreDepth > 0 ? sOreDepth : 0;
                        double mux, muy, muz;
                        if (jp.Length >= 7 && AmsProtocol.TryParseDouble(jp[4], out mux) && AmsProtocol.TryParseDouble(jp[5], out muy) && AmsProtocol.TryParseDouble(jp[6], out muz))
                            savedMotherUp = Mx.V3(mux, muy, muz);
                    }
                }
                else if (line.StartsWith("H|"))
                {
                    LoadStuck(line);
                }
                else if (line.StartsWith("V|"))
                {
                    _vein.Clear();
                }
                else if (line.StartsWith("S|"))
                {
                    if (!_vein.DeserializeLine(line))
                        _vein.Clear();
                }
                else if (line.StartsWith("R|"))
                {
                    string[] rp = line.Split('|');
                    int job, idx, q, r, exp;
                    double oreStart, oreEnd, safe;
                    if (rp.Length >= 9
                        && AmsProtocol.TryParseInt(rp[1], out job)
                        && AmsProtocol.TryParseInt(rp[2], out idx)
                        && AmsProtocol.TryParseInt(rp[3], out q)
                        && AmsProtocol.TryParseInt(rp[4], out r)
                        && AmsProtocol.TryParseInt(rp[5], out exp)
                        && AmsProtocol.TryParseDouble(rp[6], out oreStart)
                        && AmsProtocol.TryParseDouble(rp[7], out oreEnd)
                        && AmsProtocol.TryParseDouble(rp[8], out safe))
                    {
                        _activeJobId = job;
                        _sresIdx = idx;
                        _sresQ = q;
                        _sresR = r;
                        _sresExpand = exp;
                        _sresStart = oreStart;
                        _sresEnd = oreEnd;
                        _sresSafe = safe;
                        _sresPending = true;
                        _resultSentForShaft = true;
                    }
                }
            }
            if (_vein.HasPlan && savedMotherUp.Lsq() > 1e-4)
                _vein.SetMotherUp(savedMotherUp);
            if (!_vein.HasPlan)
            {
                _resumeShaftDepth = 0;
                _resumeShaftHadOre = false;
                _currentDepth = 0;
                _shaftFoundOre = false;
                _lastOreDepth = 0;
            }
        }

        public void Save()
        {
            StringBuilder sb = new StringBuilder(256);
            sb.Ap("C|").Ap(_blocks.SavedDockConnId).Ap('\n');
            sb.Ap("M|").Ap(_motherPbId).Ap('\n');
            sb.Ap("G|").Ap(_motherGridId).Ap('\n');
            sb.Ap("F|").Ap(_hasWorkerDockFrame ? 1 : 0).Ap('|')
              .Ap(_workerDockAxis).Ap('|')
              .Ap(_workerDockUpAxis).Ap('\n');
            if (_hasAsteroidPos)
                sb.Ap("A|1|").Ap(AmsProtocol.FmtD(_asteroidPos.X)).Ap('|')
                  .Ap(AmsProtocol.FmtD(_asteroidPos.Y)).Ap('|')
                  .Ap(AmsProtocol.FmtD(_asteroidPos.Z)).Ap('\n');
            if (_vein.HasPlan)
            {
                double savedDepth = Mx.Max(_currentDepth, _resumeShaftDepth);
                if (savedDepth < 0) savedDepth = 0;
                bool savedOre = _shaftFoundOre || _resumeShaftHadOre;
                double savedOreDepth = _lastOreDepth > 0 ? _lastOreDepth : (savedOre ? savedDepth : 0);
                sb.Ap("J|").Ap(AmsProtocol.FmtD(savedDepth)).Ap('|')
                  .Ap(savedOre ? 1 : 0).Ap('|')
                  .Ap(AmsProtocol.FmtD(savedOreDepth)).Ap('|')
                  .Ap(AmsProtocol.FmtD(_vein.MotherUp.X)).Ap('|')
                  .Ap(AmsProtocol.FmtD(_vein.MotherUp.Y)).Ap('|')
                  .Ap(AmsProtocol.FmtD(_vein.MotherUp.Z)).Ap('\n');
                _vein.Serialize(sb);
            }
            if (_sresPending)
            {
                sb.Ap("R|").Ap(_activeJobId).Ap('|')
                  .Ap(_sresIdx).Ap('|').Ap(_sresQ).Ap('|').Ap(_sresR).Ap('|')
                  .Ap(_sresExpand).Ap('|')
                  .Ap(AmsProtocol.FmtD(_sresStart)).Ap('|')
                  .Ap(AmsProtocol.FmtD(_sresEnd)).Ap('|')
                  .Ap(AmsProtocol.FmtD(_sresSafe)).Ap('\n');
            }
            SaveStuck(sb);
            Storage = sb.ToString();
        }

        public void Main(string argument, UpdateType updateSource)
        {
            if (_blocks.ContinueTrim(Me, _cfg)) { SendRegistration(); _displayDirty = true; }
            if ((updateSource & (UpdateType.Terminal | UpdateType.Trigger | UpdateType.Script)) != 0 && !Mx.IsE(argument))
                HandleCommand(argument);

            if ((updateSource & UpdateType.IGC) != 0)
                ProcessIncomingIgc();

            bool isU1 = (updateSource & UpdateType.Update1) != 0;
            bool isU10 = (updateSource & UpdateType.Update10) != 0;

            if (isU1)
            {
                _tick++;
                _tx.Tick(IGC);
                StepStateMachine();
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

            bool needsFastTick = _tx.HasActive || (_state >= MinerState.Undocking && _state <= MinerState.FinalDocking);
            UpdateFrequency want = needsFastTick ? UpdateFrequency.Update1 : UpdateFrequency.Update10;
            if (Runtime.UpdateFrequency != want)
                Runtime.UpdateFrequency = want;

            if (_displayDirty || (_tick % 20 == 0))
            {
                _displayDirty = false;
                UpdateDisplay();
            }
            else if (!Mx.IsE(_lastText))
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
