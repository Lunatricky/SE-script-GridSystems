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
        private void FlightSystems(GridContext gc, IniContext ic, PhysicsContext pc)
        {
            if (ic.ControlAntennas)
            {
                // Keep one antenna on, a working one first. Writes only on change.
                var firstValid = gc.Antennas.FirstOrDefault(b => !Hlp.D(b) && b.IsFunctional) ?? gc.Antennas.FirstOrDefault(b => !Hlp.D(b));
                gc.Antennas.ForEach(b => { if (b != null && b != firstValid && b.Enabled) b.Enabled = false; });
                if (firstValid != null && !firstValid.Enabled) firstValid.Enabled = true;
            }

            // The toggle is forced off while static. Low fuel must not start a landing from Idle before the next parse.
            if (GridIsStatic())
            {
                if (command.State == MainState.Reload)
                    Reload();
                else if (command.State == MainState.Abort)
                    AbortShipContext(gc);
                return;
            }

            var allowedStates = new[] { MainState.CNav, MainState.Cruise, MainState.Orbit, MainState.Land, MainState.Gps };

            if (!ic.AllowFlightSystems && allowedStates.Contains(command.State))
                return;

            ic.SaveCommand(command);
            if (Hlp.D(gc.Controller))
            {
                if (command.State == MainState.Reload)
                    Reload();
                else if (command.State == MainState.Abort)
                    AbortShipContext(gc);
                return;
            }
            ic.ApplySavedCommand(command, ref sb);
            ic.ClearRestoreHold();

            if (ic.AllowLowFuelLand && pc.Gravity > 0)
            {
                if (pc.H2Cache.Percent < ic.MinimumAcceptedFuel && gc.Controller.GetNaturalGravity().Length() / 9.81 > 0.75)
                    command.State = MainState.Land;
                else if (pc.H2Cache.Percent < ic.MinimumAcceptedFuel && gc.Controller.GetNaturalGravity().Length() / 9.81 < 0.75)
                    command.State = MainState.Orbit;
            }

            // Stop cruise control when leaves gravity well
            if (sb.StopCruiseWhenOutOfGrav && sb.LastCheckIsOnNatGrav && pc.Gravity == 0.0)
            {
                AbortShipContext(gc);
                return;
            }
            else sb.LastCheckIsOnNatGrav = pc.Gravity > 0.0;

            switch (command.State)
            {
                case MainState.Reload:
                    Reload();
                    break;
                case MainState.Abort:
                    AbortShipContext(gc);
                    break;
                case MainState.Cruise:
                    gc.Controller.DampenersOverride = true;
                    CruiseControlStateSwitch(gc, ic, command);
                    break;
                case MainState.Orbit:
                    gc.Controller.DampenersOverride = true;
                    OrbitStateSwitch(gc, ic, command);
                    break;
                case MainState.CNav: // Circumnavigation
                    if (pc.Gravity > 0)
                    {
                        gc.Controller.DampenersOverride = true;
                        CircumNavigateStateSwitch(gc, ic, command);
                    }
                    else AbortShipContext(gc);
                    break;
                case MainState.Gps: // Fly to GPS
                    gc.Controller.DampenersOverride = true;
                    GPSStateSwitch(gc, ic, command);
                    break;
                case MainState.Land: // Auto Land
                    if (pc.Gravity == 0)
                    {
                        AbortShipContext(gc);
                        return;
                    }
                    if (command.Param.AutoLandState == AutoLandState.Idle) command.Param.AutoLandState = AutoLandState.Align;
                    AutoLandStateSwitch(gc, command);
                    break;
            }
        }

        static bool DroppedArg(string argument)
        {
            var cmd = argument.Trim().ToLowerInvariant();
            return cmd == "glide" || cmd == "sburn" || cmd.StartsWith("glide ") || cmd.StartsWith("sburn ");
        }
    }
}
