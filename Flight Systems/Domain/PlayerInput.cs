using Sandbox.ModAPI.Ingame;
using Sandbox.ModAPI.Interfaces;
using System.Collections.Generic;

namespace IngameScript
{
    class PlayerInput
    {
        /// <summary>
        /// Only allow player input when MainState = Idle
        /// so gyro lock won't interfere with gyro override from flight systems
        /// </summary>
        /// 

        IMyShipController controller;
        float DeadZone;


        public PlayerInput(List<IMyShipController> controllers, float deadZone = 0.1f)
        {
            DeadZone = deadZone;
        }

        public void OcupiedController(List<IMyShipController> controllers)
        {
            foreach (var block in controllers)
            {
                if (block.IsUnderControl)
                    this.controller = block;
            }
        }

        // Keen's IMyShipController.ControlThrusters / IsMainCockpit setters silently no-op when another seat
        // on the grid is main. SetValueBool uses the terminal property path, which writes the private fields.
        static void SetThrusters(IMyShipController c, bool on) { c.SetValueBool("ControlThrusters", on); }
        static void SetWheels(IMyShipController c, bool on) { c.SetValueBool("ControlWheels", on); }
        static void SetMain(IMyShipController c, bool on) { c.SetValueBool("MainCockpit", on); }

        // Every empty controller becomes main so scripts (GPS/cnav/dampeners) keep flying the ship while
        // the occupied seat only drives the menu. Call this only while that hold is on.
        // The seated cockpit keeps ControlThrusters on (off kills dampeners). Another controller being main locks its input.
        public void HoldSeat(List<IMyShipController> controllers)
        {
            // A spare cockpit is preferred as main. A remote is main only when no spare cockpit exists,
            // so a remote later in the list cannot take main away from the cockpit.
            bool spareCockpit = false;
            foreach (var block in controllers)
            {
                if (block.IsUnderControl)
                    this.controller = block;
                else if (block is IMyCockpit)
                    spareCockpit = true;
            }
            foreach (var block in controllers)
            {
                if (block.IsUnderControl)
                    continue;
                if (!block.ControlThrusters) SetThrusters(block, true);
                var main = !spareCockpit || block is IMyCockpit;
                if (block.IsMainCockpit != main)
                    SetMain(block, main);
            }
        }

        public void ResetControllers(List<IMyShipController> controllers)
        {
            foreach (var c in controllers)
                SetMain(c, false);
            if (controller == null) return;
            SetThrusters(controller, true);
            SetWheels(controller, true);
        }

        // controller stays null until someone has sat in a seat since compile, so every read is null-safe.
        public bool W() => controller != null && controller.MoveIndicator.Z < - DeadZone;
        public bool S() => controller != null && controller.MoveIndicator.Z > DeadZone;
        public bool A() => controller != null && controller.MoveIndicator.X < -DeadZone;
        public bool D() => controller != null && controller.MoveIndicator.X > DeadZone;
        public bool E() => controller != null && controller.RollIndicator > DeadZone;
        public bool Q() => controller != null && controller.RollIndicator < -DeadZone;
        public bool Space() => controller != null && controller.MoveIndicator.Y > DeadZone;
        public bool C() => controller != null && controller.MoveIndicator.Y < - DeadZone;
    }
}
