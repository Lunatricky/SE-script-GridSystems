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
            var capturedAny = false;
            for (var i = 0; i < _registry.Workers.Cnt(); i++)
            {
                var w = _registry.Workers[i];
                var c = _blocks.FindConstructConnector(w.WorkerGridId);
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
            if (IsE(Storage)) return;
            // A pasted or projected copy keeps only player settings (depth, ore mask, ore catalog); workers, scan, job and seat holds belonged to the original.
            var copy = CopiedStore();
            var lines = Storage.Split('\n');
            for (var i = 0; i < lines.Length; i++)
            {
                var line = lines[i].Trim();
                if (line.Length == 0) continue;
                if (copy && !line.StartsWith("D|") && !line.StartsWith("O|") && !line.StartsWith("G|")) continue;
                if (line.StartsWith("D|"))
                {
                    double d;
                    if (TryParseDouble(line.Substring(2), out d) && d >= 5.0 && d <= 500.0)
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
                    if (TryParseInt(line.Substring(2), out mask) && mask > 0)
                        _jobOreMask = mask & ((1 << OreCount) - 1);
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
            // Worker rows whose mother connector is gone came from a copy saved before the I| line (or a removed connector): drop them, live workers re-register.
            var ws = _registry.Workers;
            for (var i = ws.Cnt() - 1; i >= 0; i--)
                if (ws[i].MotherConnId != 0 && GridTerminalSystem.GetBlockWithId(ws[i].MotherConnId) == null) ws.RemoveAt(i);
        }

        public void Save()
        {
            var sb = new StringBuilder(2048);
            sb.Ap("I|").Ap(Me.EntityId).Ap('\n');
            sb.Ap("D|").Ap(FmtD(_cfg.MaxDepth)).Ap('\n');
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

            var want = (_tx.HasActive || _menuOpen || _hold.Busy) ? UpdateFrequency.Update1 : UpdateFrequency.Update10;
            if (Runtime.UpdateFrequency != want)
                Runtime.UpdateFrequency = want;

            if (_displayDirty || (_tick % 30 == 0))
            {
                _displayDirty = false;
                UpdateDisplay();
            }
            else if (!IsE(_lastText))
            {
                Echo(_lastText);
            }
        }
    }
}
