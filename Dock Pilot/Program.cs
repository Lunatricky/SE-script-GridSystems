using Sandbox.ModAPI.Ingame;

namespace IngameScript
{
    // Dock Pilot (drone PB): docks the ship on a Dock Control carrier and launches it again, then hands the ship back to
    // the drone script (Combat Drone by default). Program only wires things up: the run is in UseCases/DockRun.cs,
    // the parts in Features/. Docking code is copy-adapted from AMSW (AMS keeps its own).
    partial class Program : MyGridProgram
    {
        readonly ScriptIni _ini = new ScriptIni("Dock Pilot");
        readonly DpSettings _cfg = new DpSettings();
        readonly DpBlocks _blocks = new DpBlocks();
        readonly PilotFlight _flight = new PilotFlight();
        readonly RepeatIgcSender _tx = new RepeatIgcSender();
        readonly RunStats _rs = new RunStats();

        public Program()
        {
            LoadState();
            SyncSettings();
            Listen();
            _blocks.Scan(GridTerminalSystem, Me, _cfg, Runtime);
            BuildEcho();
            Runtime.UpdateFrequency = Active() ? UpdateFrequency.Update1 : UpdateFrequency.None;
        }

        public void Save()
        {
            Storage = SaveState();
        }

        public void Main(string argument, UpdateType updateSource)
        {
            Echo(GsStamp);
            if (_reloadClear)
            {
                _reloadClear = false;
                if (OverrideOwn.ClearOnReloadRequest(_st)) ClearConstructOverrides();
            }
            var upd = (updateSource & (UpdateType.Update1 | UpdateType.Update10 | UpdateType.Update100)) != 0;
            if (upd) _tick++;
            if ((updateSource & (UpdateType.Terminal | UpdateType.Trigger | UpdateType.Script)) != 0) Command(argument ?? "");
            ReadIgc();
            if (upd) TickRun();
            else Runtime.UpdateFrequency = UpdateFrequency.Update1;
            _rs.Tick(Runtime, DockMsg.State(_st));
            Echo(_echo);
        }
    }
}
