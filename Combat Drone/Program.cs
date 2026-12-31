using Sandbox.ModAPI.Ingame;

namespace IngameScript
{
    // Combat Drone (drone PB, multi-role; first role: Escort). Program wires things up; logic goes in UseCases/ and Features/.
    // Behavior is added phase by phase (MD files Roadmaps/Combat Drone.md).
    partial class Program : MyGridProgram
    {
        public Program()
        {
            Runtime.UpdateFrequency = UpdateFrequency.Update100;
            BuildStatus();
        }

        public void Main(string argument, UpdateType updateSource)
        {
            EchoStatus();
        }
    }
}
