using Sandbox.ModAPI.Ingame;

namespace IngameScript
{
    // Combat Drone (drone PB, multi-role; first role: Escort). Scaffold only: Program wires things up; logic goes in UseCases/ and Features/.
    // Behavior is added phase by phase after the plan (MD files Roadmaps/Combat Drone.md) is approved.
    partial class Program : MyGridProgram
    {
        // Same bool shorthand as AMS (Shared/RepeatIgcSender.cs uses it).
        const bool Yes = true, No = false;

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
