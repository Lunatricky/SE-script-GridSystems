using Sandbox.ModAPI.Ingame;
using System;
using VRageMath;

namespace IngameScript
{
    // Gimbal Cockpit: the main grid's gyros chase the orientation of a cockpit on a
    // gimbal subgrid, and the cockpit's WASD/Space/C input drives the main grid's thrusters.
    partial class Program : MyGridProgram
    {
        bool active = true;
        int tick;
        string lastMsg = "";

        public Program()
        {
            LoadConfig();
            Refresh();
            Runtime.UpdateFrequency = UpdateFrequency.Update1 | UpdateFrequency.Update10;
        }

        public void Main(string argument, UpdateType updateSource)
        {
            Echo(GsStamp);
            if ((updateSource & (UpdateType.Trigger | UpdateType.Terminal | UpdateType.Script)) != 0)
                Command(argument ?? "");

            if ((updateSource & UpdateType.Update1) == 0) return;
            tick++;
            if (tick % 100 == 0 || !BlocksOk()) Refresh();

            bool run = active && cockpit != null && (!requirePilot || cockpit.IsUnderControl);
            if (run && enableGyros) GyroTick(); else ReleaseGyros();
            if (run && enableThrusters) ThrustTick(); else ReleaseThrust();

            if (tick % 10 == 0) DrawStatus(run);
        }

        void Command(string arg)
        {
            switch (arg.Trim().ToUpper())
            {
                case "": return;
                case "TOGGLE": active = !active; break;
                case "ON": active = true; break;
                case "OFF": active = false; break;
                case "GYRO": enableGyros = !enableGyros; SaveConfig(); break;
                case "THRUST": enableThrusters = !enableThrusters; SaveConfig(); break;
                case "FRAME": thrustShipFrame = !thrustShipFrame; SaveConfig(); break;
                case "REFRESH": Refresh(); break;
                case "RELOAD": LoadConfig(); Refresh(); break;
                case "RESET": ReleaseGyros(); ReleaseThrust(); hasPrev = false; active = false; break;
                default: lastMsg = "Unknown command: " + arg; return;
            }
            lastMsg = "Ran: " + arg.Trim().ToLower();
        }
    }
}
