using Sandbox.ModAPI.Ingame;
using System.Collections.Generic;
using VRageMath;

namespace IngameScript
{
    // Move and roll keys of the seat a player sits in. While a menu is open the shared seat hold (Shared/SeatHold.cs)
    // makes another controller main, which locks this seat's flight input, so the keys only drive the menu.
    class PlayerInput
    {
        const float DeadZone = 0.1f;
        IMyShipController controller;

        public IMyShipController Seat => controller;

        public void Use(IMyShipController seat) { controller = seat; }

        public void OcupiedController(List<IMyShipController> controllers)
        {
            foreach (var block in controllers)
            {
                if (block.IsUnderControl)
                    this.controller = block;
            }
        }

        // controller stays null until someone has sat in a seat since compile, so every read is null-safe.
        Vector3 Mv => controller == null ? Vector3.Zero : controller.MoveIndicator;
        float Roll => controller == null ? 0 : controller.RollIndicator;

        public bool W() => Mv.Z < -DeadZone;
        public bool S() => Mv.Z > DeadZone;
        public bool A() => Mv.X < -DeadZone;
        public bool D() => Mv.X > DeadZone;
        public bool E() => Roll > DeadZone;
        public bool Q() => Roll < -DeadZone;
        public bool Space() => Mv.Y > DeadZone;
        public bool C() => Mv.Y < -DeadZone;
    }
}
