using Sandbox.ModAPI.Ingame;
using System;
using System.Collections.Generic;
using VRageMath;

namespace IngameScript
{
    partial class Program : MyGridProgram
    {
        // ============================================================
        // RELOAD
        // ============================================================

        void Reload()
        {
            controlledTurrets.Clear();
            referenceTurrets.Clear();
            turretData.Clear();
            tracker = new TargetTracker();

            GridTerminalSystem.GetBlocksOfType(controlledTurrets, CheckGridPri);

            for (int i = controlledTurrets.Count - 1; i >= 0; i--)
            {
                IMyLargeTurretBase turret = controlledTurrets[i];
                turretData[turret] = new TurretData(0, 0);
                if (turret.CustomName == REFERENCE_TURRET_NAME)
                {
                    referenceTurrets.Add(turret);
                    controlledTurrets.RemoveAt(i);
                }
            }
        }
        // ============================================================
        // GRID FILTER
        // ============================================================

        bool CheckGridPri(IMyTerminalBlock block) => block.CubeGrid == Me.CubeGrid;
    }
}
