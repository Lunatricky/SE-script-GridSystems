using Sandbox.ModAPI.Ingame;
using SpaceEngineers.Game.ModAPI.Ingame;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using VRageMath;

namespace IngameScript
{
    partial class Program : MyGridProgram
    {
        private void LockInput()
        {
            menuIsLocked = true;
            inputLock = 0;
        }

        // Shared seat hold (Shared/SeatHold.cs): reapplied every tick while the menu is open and during the key wait
        // after it closes. Menu keys read the held seat.
        void TickHold()
        {
            hold.Tick(gc.Controllers);
            if (hold.Active)
                pi.Use(hold.Seat);
            if (hold.Changed)
                SaveSnaps();
        }

        // Every menu close (argument, C, Space, seat left). The hold stays until the menu seat has no move or roll
        // input. A dock warning on screen keeps the hold until the warning ends.
        void CloseMenu()
        {
            menuHud.ReleaseScreenMarker();
            menuToggle = false;
            gc.ReleaseBorrowed();
            if (!dockSeatsHeld)
                hold.End();
            SaveSnaps();
            gc.ReloadLCDs();
        }

        // Storage: surface snapshots (S| lines) and the seat hold (H| lines).
        void SaveSnaps()
        {
            var s = new StringBuilder(gc.Snaps.Save());
            hold.Save(s);
            hold.Changed = false;
            Storage = s.ToString();
        }

        void AbortShipContext(GridContext gc)
        {
            sb = new SystemBools();
            landNoClear = false;

            command.Empty();
            previousRate = PREV_RATE;

            SoftAbort(gc);
        }

        void SoftAbort(GridContext gc)
        {
            currentOverride = 0;
            currentBrake = 0;
            integral = 0;
            lastError = 0;
            gearLockNote = null;
            haveFall = false;
            lockEntryAgl = -1;
            stillTicks = 0;
            ClearClimbBoost(gc);

            if (gc.Controller != null)
                gc.Controller.DampenersOverride = true;
            sb.StopCruiseWhenOutOfGrav = false;

            gc.ResetGyros();
            gc.ResetThrusters(gc.Thrusters);
            DisarmForwardRay(gc);
            DisarmDown();
        }
    }
}
