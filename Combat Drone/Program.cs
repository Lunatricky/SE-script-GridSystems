using Sandbox.ModAPI.Ingame;

namespace IngameScript
{
    // Combat Drone (drone PB, multi-role; first role: Escort). Program wires things up; logic goes in UseCases/ and Features/.
    // Escort v1: patrol slots around the bound carrier, engage, return to dock through Dock Pilot (MD files
    // Roadmaps/Combat Drone.md, section H; logic in docs/Grid Systems/Combat Drone.md). Docking and launch belong to Dock Pilot.
    partial class Program : MyGridProgram
    {
        readonly ScriptIni _ini = new ScriptIni("Combat Drone");
        readonly CdSettings _cfg = new CdSettings();
        readonly RepeatIgcSender _tx = new RepeatIgcSender();
        readonly RunStats _rs = new RunStats();

        public Program()
        {
            LoadState();
            SyncSettings();
            Listen();
            ScanBlocks();
            if (_handed) { _pilot = FindPilot(); Note("Docking: Dock Pilot flies"); }
            BuildStatus();
            Runtime.UpdateFrequency = UpdateFrequency.Update10;
        }

        public void Save()
        {
            Storage = SaveState();
        }

        public void Main(string argument, UpdateType updateSource)
        {
            Echo(GsStamp);
            AdvanceClock();
            if ((updateSource & (UpdateType.Terminal | UpdateType.Trigger | UpdateType.Script)) != 0) Command(argument ?? "");
            ReadIgc();
            TickHandoff((updateSource & (UpdateType.Update1 | UpdateType.Update10 | UpdateType.Update100)) != 0);
            TickMission();
            _rs.Tick(Runtime, MsName());
            EchoStatus();
        }
    }
}
