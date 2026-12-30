using Sandbox.ModAPI.Ingame;
using System;
using System.Collections.Generic;
using VRageMath;

namespace IngameScript
{
    partial class Program : MyGridProgram
    {
        // ============================================================
        // IMPROVED TURRET LEAD SYSTEM
        // ============================================================
        //
        // Reference turret:
        //     AIM REFERENCE
        //
        // The reference turret is controlled entirely by vanilla SE.
        // This script NEVER writes to:
        //     referenceTurret.Azimuth
        //     referenceTurret.Elevation
        //
        // The reference turret only provides:
        //     - target lock
        //     - target position
        //     - target velocity
        //
        // All other turrets on the same grid are aimed at a predicted
        // future position using estimated target acceleration.
        //
        // ============================================================


        // ============================================================
        // CONFIGURATION
        // ============================================================

        const string REFERENCE_TURRET_NAME = "AIM REFERENCE";// Projectile speed in m/s - adjust per weapon type
        double PROJECTILE_SPEED = 500.0;   // Gatling ~400-500, Rockets ~200, Artillery lower
        
        //SMOOTHING
        //Lower = faster response but more shaking.
        //Higher = smoother but slower to converge.

        const double MAX_ALLOWED_ERROR = 1;   // degrees - tune this


        // ============================================================
        // BLOCKS
        // ============================================================

        List<IMyLargeTurretBase> controlledTurrets = new List<IMyLargeTurretBase>();
        List<IMyLargeTurretBase> referenceTurrets = new List<IMyLargeTurretBase>();
        IMyLargeTurretBase referenceTurret;


        // ============================================================
        // PROGRAM INITIALIZATION
        // ============================================================

        public Program()
        {
            Runtime.UpdateFrequency = UpdateFrequency.Update1;
            Reload();
        }


        // ============================================================
        // MAIN
        // ============================================================

        public void Main(string argument)
        {
            Echo(GsStamp);
            foreach (IMyLargeTurretBase referenceTurret in referenceTurrets)
            {
                Echo("HasTarget: " + referenceTurret.HasTarget);
                Echo("TargetedEntity IsEmpty: " + referenceTurret.GetTargetedEntity().IsEmpty());
                Echo("-----");
            }

            if (argument == "reload")
            {
                Reload();
                return;
            }

            if (referenceTurrets.Count == 0)
            {
                Echo("ERROR:");
                Echo("Reference turret not found");
                Echo("");
                Echo("Required name:");
                Echo(REFERENCE_TURRET_NAME);

                return;
            }

            Echo("Reference turrets: " + referenceTurrets.Count);
            Echo("Controlled turrets: " + controlledTurrets.Count);

            Run();
        }
    }
}
