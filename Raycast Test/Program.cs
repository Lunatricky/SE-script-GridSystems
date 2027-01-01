using Sandbox.ModAPI.Ingame;

namespace IngameScript
{
    // Raycast Test: fires camera raycasts at set distances and records what each one hit.
    // Program only wires things up; the test is in Features/RangeTest.cs, output in Features/Report.cs.
    partial class Program : MyGridProgram
    {
        readonly ScriptIni _ini = new ScriptIni("Raycast Test");
        readonly RtSettings _cfg = new RtSettings();

        public Program()
        {
            LoadResults();
            SyncSettings();
            Runtime.UpdateFrequency = UpdateFrequency.None;
            BuildEcho();
        }

        public void Save()
        {
            Storage = SaveResults();
        }

        public void Main(string argument, UpdateType updateSource)
        {
            Echo(GsStamp);
            if ((updateSource & (UpdateType.Terminal | UpdateType.Trigger | UpdateType.Script)) != 0) Command(argument ?? "");
            if ((updateSource & UpdateType.Update1) != 0) TickTest();
            Echo(_echo);
        }
    }
}
