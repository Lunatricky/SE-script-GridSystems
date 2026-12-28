using Sandbox.ModAPI.Ingame;
using System;
using VRage.Game;
using VRageMath;

namespace IngameScript
{
    partial class Program : MyGridProgram
    {
        WeaponProfile GetWeaponProfile(IMyLargeTurretBase turret)
        {
            string typeId = turret.BlockDefinition.TypeIdString;
            string subtype = turret.BlockDefinition.SubtypeName;
            if (subtype == null) subtype = "";

            if (ContainsIgnoreCase(subtype, "AutoCannon"))
                return new WeaponProfile(AUTOCANNON_SPEED, true);

            if (ContainsIgnoreCase(typeId, "InteriorTurret") || ContainsIgnoreCase(subtype, "InteriorTurret"))
                return new WeaponProfile(INTERIOR_SPEED, true);

            if (ContainsIgnoreCase(subtype, "LargeCalibre") || ContainsIgnoreCase(subtype, "MediumCalibre"))
                return new WeaponProfile(ASSAULT_ARTILLERY_SPEED, true);

            if (ContainsIgnoreCase(typeId, "LargeMissileTurret") || ContainsIgnoreCase(subtype, "MissileTurret"))
            {
                double rocketSpeed = ROCKET_SPEED;
                if (turret.SelectedAmmoType.HasValue)
                {
                    string ammo = turret.SelectedAmmoType.Value.SubtypeName;
                    if (ContainsIgnoreCase(ammo, "Missile") && !ContainsIgnoreCase(ammo, "Rocket"))
                        rocketSpeed = HOMING_MISSILE_SPEED;
                }
                return new WeaponProfile(rocketSpeed, false);
            }

            if (ContainsIgnoreCase(typeId, "GatlingTurret") || ContainsIgnoreCase(subtype, "GatlingTurret"))
                return new WeaponProfile(GATLING_SPEED, true);

            return new WeaponProfile(DEFAULT_PROJECTILE_SPEED, true);
        }

        bool ContainsIgnoreCase(string value, string token)
        {
            if (string.IsNullOrEmpty(value) || string.IsNullOrEmpty(token)) return false;
            return value.IndexOf(token, StringComparison.OrdinalIgnoreCase) >= 0;
        }

        Vector3D GetNaturalGravity()
        {
            if (gravityController != null && gravityController.IsFunctional)
                return gravityController.GetNaturalGravity();

            for (int i = 0; i < shipControllers.Count; i++)
            {
                IMyShipController controller = shipControllers[i];
                if (controller != null && controller.IsFunctional)
                {
                    gravityController = controller;
                    return controller.GetNaturalGravity();
                }
            }

            return Vector3D.Zero;
        }
    }
}
