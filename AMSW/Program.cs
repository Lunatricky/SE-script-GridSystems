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
        RtbReason _rtb = RtbReason.None;
        int _tick;

        public Program()
        {
            string seeded = _cfg.LoadOrSeed(Me.CustomData); if (seeded != null) Me.CustomData = seeded;
            _tx.DefaultTicks = _cfg.TxTicks;
            LoadStorage();
            _blocks.Scan(GridTerminalSystem, Me, _cfg);

            _bcastListener = IGC.RegisterBroadcastListener(_cfg.ChannelTag);
            _bcastListener.SetMessageCallback(_cfg.ChannelTag);
            _unicastListener = IGC.UnicastListener;
            _unicastListener.SetMessageCallback("UNI");

            if (_blocks.DockConnector != null && _blocks.DockConnector.Status == MyShipConnectorStatus.Connected)
            {
                if (CaptureWorkerDockFrame()) Save();
                _flight.EnterDockedPowerMode(_blocks);
                _state = MinerState.Docked;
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
            _avoid.Reset();
            _state = next;
            if (next != MinerState.BoringToOre && next != MinerState.MiningOre) { _blocks.SetSensorBox(50, _cfg.SensorMargin); _rockAheadSlowing = false; }
            if (next < MinerState.AlignDigVector || next > MinerState.BackingOut) { _backoutWedged = false; _shaftNote = ""; }
            if (next == MinerState.Idle) { _flight.StopAllMotion(_blocks); _flight.EnableStoneEjector(_blocks, false); }
            _displayDirty = true;
            SendStatus();
        }

        void LoadStorage()
        {
            if (string.IsNullOrEmpty(Storage)) return;
            string[] lines = Storage.Split('\n');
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
            }
        }

        public void Save()
        {
            StringBuilder sb = new StringBuilder(64);
            sb.Append("C|").Append(_blocks.SavedDockConnId).Append('\n');
            sb.Append("M|").Append(_motherPbId).Append('\n');
            sb.Append("F|").Append(_hasWorkerDockFrame ? 1 : 0).Append('|')
              .Append(_workerDockAxis).Append('|')
              .Append(_workerDockUpAxis).Append('\n');
            if (_hasAsteroidPos)
                sb.Append("A|1|").Append(AmsProtocol.FmtD(_asteroidPos.X)).Append('|')
                  .Append(AmsProtocol.FmtD(_asteroidPos.Y)).Append('|')
                  .Append(AmsProtocol.FmtD(_asteroidPos.Z)).Append('\n');
            Storage = sb.ToString();
        }

        public void Main(string argument, UpdateType updateSource)
        {
            if ((updateSource & (UpdateType.Terminal | UpdateType.Trigger | UpdateType.Script)) != 0 && !string.IsNullOrEmpty(argument))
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
                TickDockedResume();
                TickHeartbeats();
            }
            else if (isU10)
            {
                _tick += 10;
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
                case MinerState.AlignDigVector:
                    TickAlignDigVector();
                    break;
                case MinerState.BoringToOre:
                    TickBoringOrMining(false);
                    break;
                case MinerState.MiningOre:
                    TickBoringOrMining(true);
                    break;
                case MinerState.EjectingStone:
                    TickEjectingStone();
                    break;
                case MinerState.BackingOut:
                    TickBackingOut();
                    break;
                case MinerState.RequestingDock:
                    TickRequestingDock();
                    break;
                case MinerState.TransitToMother:
                    TickTransitToMother();
                    break;
                case MinerState.ApproachingConnector:
                    TickApproachingOrShadowing(false);
                    break;
                case MinerState.ShadowingMother:
                    TickApproachingOrShadowing(true);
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
