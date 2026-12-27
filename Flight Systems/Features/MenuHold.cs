using Sandbox.ModAPI.Ingame;
using SpaceEngineers.Game.ModAPI.Ingame;
using System;
using System.Collections.Generic;
using System.Linq;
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

        void HoldMenuSeat()
        {
            if (!PlayerInSeat())
                return;
            pi.HoldSeat(gc.Controllers);
        }

        void CloseMenuFromC()
        {
            menuHud.ReleaseScreenMarker();
            menuToggle = false;
            gc.ReleaseBorrowed();
            SaveSnaps();
            gc.ReloadLCDs();
            BeginSeatHold();
        }

        void CloseMenuFromSpace()
        {
            menuHud.ReleaseScreenMarker();
            menuToggle = false;
            gc.ReleaseBorrowed();
            SaveSnaps();
            gc.ReloadLCDs();
            BeginSeatHold();
        }

        void SaveSnaps()
        {
            if (gc.Snaps != null)
                Storage = gc.Snaps.Save();
        }

        // Every key that is down at the close keeps the spare cockpit main. A key pressed later does not.
        void BeginSeatHold()
        {
            int held = ReadHeldKeys();
            if (held != 0)
            {
                menuSeatHold = true;
                seatHoldKeys = held;
                HoldMenuSeat();
                return;
            }

            menuSeatHold = false;
            seatHoldKeys = 0;
            pi.ResetControllers(gc.Controllers);
        }

        void ReleaseMenuSeatHold()
        {
            if (!menuSeatHold)
                return;
            if ((ReadHeldKeys() & seatHoldKeys) != 0)
            {
                HoldMenuSeat();
                return;
            }

            menuSeatHold = false;
            seatHoldKeys = 0;
            pi.ResetControllers(gc.Controllers);
        }

        int ReadHeldKeys()
        {
            int keys = 0;
            if (pi.W()) keys |= 1;
            if (pi.A()) keys |= 2;
            if (pi.S()) keys |= 4;
            if (pi.D()) keys |= 8;
            if (pi.Q()) keys |= 16;
            if (pi.E()) keys |= 32;
            if (pi.C()) keys |= 64;
            if (pi.Space()) keys |= 128;
            return keys;
        }

        bool ControlHeld() => ReadHeldKeys() != 0;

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
