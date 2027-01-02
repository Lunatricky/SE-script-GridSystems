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
            ReleaseControlledTurrets();

            controlledTurrets.Clear();
            referenceTurrets.Clear();
            turretWeapons.Clear();
            shipControllers.Clear();
            gravityController = null;
            tracker = new TargetTracker();

            GridTerminalSystem.GetBlocksOfType(controlledTurrets, CheckGridPri);
            GridTerminalSystem.GetBlocksOfType(shipControllers, CheckGridPri);

            for (int i = 0; i < shipControllers.Count; i++)
            {
                if (shipControllers[i].IsMainCockpit || shipControllers[i].CanControlShip)
                {
                    gravityController = shipControllers[i];
                    break;
                }
            }

            if (gravityController == null && shipControllers.Count > 0)
                gravityController = shipControllers[0];

            for (int i = controlledTurrets.Count - 1; i >= 0; i--)
            {
                IMyLargeTurretBase turret = controlledTurrets[i];
                if (turret.CustomName == REFERENCE_TURRET_NAME)
                {
                    referenceTurrets.Add(turret);
                    controlledTurrets.RemoveAt(i);
                    continue;
                }

                turretWeapons[turret] = GetWeaponProfile(turret);
            }
        }

        void ReleaseControlledTurrets()
        {
            for (int i = 0; i < controlledTurrets.Count; i++)
            {
                IMyLargeTurretBase turret = controlledTurrets[i];
                if (turret == null || !turret.IsFunctional) continue;
                turret.Shoot = false;
                turret.ResetTargetingToDefault();
            }
        }

        // ============================================================
        // GRID FILTER
        // ============================================================

        bool CheckGridPri(IMyTerminalBlock block) => block.CubeGrid == Me.CubeGrid;
    }
}
