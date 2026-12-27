using System.Text;
using Sandbox.ModAPI.Ingame;

namespace IngameScript
{
    partial class Program : MyGridProgram
    {
        readonly MotherSettings _cfg = new MotherSettings();
        readonly MotherBlocks _blocks = new MotherBlocks();
        readonly SeatHold _hold;
        readonly WorkerRegistry _registry = new WorkerRegistry();
        readonly MotherLidar _lidar = new MotherLidar();
        readonly RepeatIgcSender _tx = new RepeatIgcSender();
        readonly IgcDedup _dedup = new IgcDedup(64);

        IMyBroadcastListener _bcastListener;
        IMyUnicastListener _unicastListener;
        MotherAlert _alert = MotherAlert.None;
        int _tick;

        public Program()
        {
            _hold = new SeatHold(GridTerminalSystem, Me, "AMSM");
            _cfg.SyncCustomData(Me);
            _tx.DefaultTicks = _cfg.TxTicks;
            _alert = _blocks.Scan(GridTerminalSystem, Me, _cfg);
            bool capturedAny = false;
            for (int i = 0; i < _registry.Workers.Cnt(); i++)
            {
                WorkerEntry w = _registry.Workers[i];
                IMyShipConnector c = _blocks.FindConstructConnector(w.WorkerGridId);
                if (c != null)
                {
                    if (w.MotherConnId != c.EntityId) { w.MotherConnId = c.EntityId; capturedAny = true; }
                    if (CaptureMotherDockFrame(w, c)) capturedAny = true;
                }
            }
            if (capturedAny) Save();

            _bcastListener = IGC.RegisterBroadcastListener(_cfg.ChannelTag);
            _bcastListener.SetMessageCallback(_cfg.ChannelTag);
            _unicastListener = IGC.UnicastListener;
            _unicastListener.SetMessageCallback("UNI");

            LoadStorage();
            if (_snapValid)
            {
                RestoreMenuSnap();
                _snapValid = false;
            }
            // The menu starts closed: hand back a seat hold saved before the recompile.
            _hold.Start();
            Save();
            PrimeQuotas();
            Runtime.UpdateFrequency = UpdateFrequency.Update10;
            UpdateDisplay();
        }

        void LoadStorage()
        {
            if (Mx.IsE(Storage)) return;
            string[] lines = Storage.Split('\n');
            for (int i = 0; i < lines.Length; i++)
            {
                string line = lines[i].Trim();
                if (line.Length == 0) continue;
                if (line.StartsWith("D|"))
                {
                    double d;
                    if (AmsProtocol.TryParseDouble(line.Substring(2), out d) && d >= 5.0 && d <= 500.0)
                        _cfg.MaxDepth = d;
                }
                else if (line.StartsWith("T|"))
                    _lidar.DeserializeLine(line);
                else if (line.StartsWith("W|"))
                    _registry.DeserializeLine(line);
                else if (line.StartsWith("P|") || line.StartsWith("F|") || line.StartsWith("A|") || line.StartsWith("U|"))
                    _plan.DeserializeLine(line);
                else if (line.StartsWith("K|"))
                    _jobClosing = line.Length > 2 && line[2] == '1';
                else if (line.StartsWith("O|"))
                {
                    int mask;
                    if (AmsProtocol.TryParseInt(line.Substring(2), out mask) && mask > 0)
                        _jobOreMask = mask & ((1 << AmsProtocol.OreCount) - 1);
                }
                else if (line.StartsWith("G|"))
                    LoadVeinLine(line);
                else if (line.StartsWith("N|"))
                    LoadSnapLine(line);
                else if (line.StartsWith("Z|"))
                    _snapText = Unesc(line.Substring(2));
                else
                    _hold.Load(line);
            }
            if (_plan.JobId > _jobCounter) _jobCounter = _plan.JobId;
        }

        public void Save()
        {
            StringBuilder sb = new StringBuilder(2048);
            sb.Ap("D|").Ap(AmsProtocol.FmtD(_cfg.MaxDepth)).Ap('\n');
            _lidar.Serialize(sb);
            _registry.Serialize(sb);
            _plan.Serialize(sb);
            if (_jobClosing) sb.Ap("K|1\n");
            AppendCatalogStorage(sb);
            AppendMenuSnap(sb);
            _hold.Save(sb);
            _hold.Changed = false;
            Storage = sb.ToString();
        }

        public void Main(string argument, UpdateType updateSource)
        {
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
                TickMenu();
                TickJobCoordination();
                TickDockBeacons();
                TickCollisionWarning();
                TickAutoUnload();
            }
            else if (isU10)
            {
                _tick += 10;
                TickMenu();
                TickJobCoordination();
                TickDockBeacons();
                TickCollisionWarning();
                TickAutoUnload();
                _displayDirty = true;
            }
            if (isU1 || isU10) _lidar.TickCharge(_blocks, _cfg);

            UpdateFrequency want = (_tx.HasActive || _menuOpen || _hold.Busy) ? UpdateFrequency.Update1 : UpdateFrequency.Update10;
            if (Runtime.UpdateFrequency != want)
                Runtime.UpdateFrequency = want;

            if (_displayDirty || (_tick % 30 == 0))
            {
                _displayDirty = false;
                UpdateDisplay();
            }
            else if (!Mx.IsE(_lastText))
            {
                Echo(_lastText);
            }
        }
    }
}
