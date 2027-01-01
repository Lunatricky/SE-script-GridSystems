using Sandbox.ModAPI.Ingame;

namespace IngameScript
{
    // Dock Control (mother PB): registers docking ships of any role, assigns connectors, corridor locks, dock beacons,
    // waiting spots, connector sharing and launch. Program only wires things up: the traffic loop is in
    // UseCases/DockTraffic.cs, the parts in Features/. Idles at UpdateFrequency None when there is no dock traffic.
    partial class Program : MyGridProgram
    {
        readonly ScriptIni _ini = new ScriptIni("Dock Control");
        readonly DcSettings _cfg = new DcSettings();
        readonly RepeatIgcSender _tx = new RepeatIgcSender();
        readonly RunStats _rs = new RunStats();

        public Program()
        {
            LoadShips();
            SyncSettings();
            Listen();
            ScanBlocks();
            BuildEcho();
            Runtime.UpdateFrequency = UpdateFrequency.Update10;
        }

        public void Save()
        {
            Storage = SaveShips();
        }

        public void Main(string argument, UpdateType updateSource)
        {
            Echo(GsStamp);
            var upd = (updateSource & (UpdateType.Update1 | UpdateType.Update10 | UpdateType.Update100)) != 0;
            AdvanceClock();
            if ((updateSource & (UpdateType.Terminal | UpdateType.Trigger | UpdateType.Script)) != 0) Command(argument ?? "");
            ReadIgc();
            TickTraffic(upd);
            _rs.Tick(Runtime, "");
            Echo(_echo);
        }
    }
}
