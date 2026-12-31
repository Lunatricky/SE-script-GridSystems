using Sandbox.ModAPI.Ingame;

namespace IngameScript
{
    // Combat Drone (drone PB, multi-role; first role: Escort). Program wires things up; logic goes in UseCases/ and Features/.
    // Behavior is added phase by phase (MD files Roadmaps/Combat Drone.md). Docking and launch belong to Dock Pilot.
    partial class Program : MyGridProgram
    {
        public Program()
        {
            Runtime.UpdateFrequency = UpdateFrequency.Update100;
            IGC.UnicastListener.SetMessageCallback("igc");
            BuildStatus();
        }

        public void Main(string argument, UpdateType updateSource)
        {
            if ((updateSource & (UpdateType.Terminal | UpdateType.Trigger | UpdateType.Script)) != 0) HandoffCommand(argument ?? "");
            TickHandoff((updateSource & (UpdateType.Update10 | UpdateType.Update100)) != 0);
            EchoStatus();
        }
    }
}
