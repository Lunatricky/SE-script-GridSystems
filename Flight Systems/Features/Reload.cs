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
        // Reload state. rp is the phase (1..6) of the reload in progress, 0 when ready. One phase runs per tick.
        int rp, drift;
        bool sd, quiet, stale, wasDocked, afterUndock;
        string rl = "";
        int lastP, lastI;

        void Reload(bool q = false)
        {
            rp = 1;
            sd = false;
            quiet = q;
            rl = "";
            stale = false;
            drift = 0;
            if (command.State == MainState.Reload)
                command.Empty();
        }

        void Phase()
        {
            int n = rp++;
            // Phase 1 first finishes the block scan, which may take several ticks.
            if (n == 1 && !sd)
            {
                sd = gc.Scan(Runtime);
                rp = 1;
                return;
            }
            switch (n)
            {
                case 1:
                    ic.ParseIni();
                    gc.Setup(ic);
                    // Setup turns thrust on for every cockpit. The occupied seat is the menu keyboard.
                    // The remote in gc.Controller keeps its thrust.
                    if (menuToggle || menuSeatHold)
                        HoldMenuSeat();
                    // A quiet reload skips the tag sync and the LCD rebind. After an undock it keeps the LCD rebind.
                    if (quiet)
                        rp = afterUndock ? 3 : 4;
                    break;
                case 2:
                    SyncDockConnectors();
                    RememberSyncedGroupIds();
                    break;
                case 3:
                    gc.ReloadLCDs();
                    if (menuToggle)
                    {
                        gc.BindOccupiedMenuSeat(OccupiedSeat());
                        SaveSnaps();
                    }
                    break;
                case 4:
                    gc.ReloadH2Tanks().ReloadBatteries();
                    if (gc.ErrorMessage.Length > 0)
                    {
                        rp = 6;
                        break;
                    }

                    pc = new PhysicsContext(gc, stt, timeSinceLastRun);

                    // Flight cached blocks. A static grid skips this even when low-fuel land is on.
                    if (!GridIsStatic() && (ic.AllowFlightSystems || ic.AllowLowFuelLand))
                    {
                        if (!quiet)
                            SoftAbort(gc);
                        sb.LastCheckIsOnNatGrav = pc.Gravity > 0;
                    }
                    break;
                case 5:
                    // Dock cached blocks. Tanks were filled in phase 4.
                    if (ic.AllowDockMode)
                        gc.ReloadConnectors()
                            .ReloadControlledBlocks(ic.DockGroupTag, ic.OverrideBlockTag);
                    if (quiet)
                    {
                        rp = 0;
                        afterUndock = false;
                    }
                    break;
                default:
                    if (gc.ErrorMessage.Length == 0)
                    {
                        if (ic.RenameSubgrids) RenameSubgrids.GetSubgridsAndRename(gc.All, gc.Me.CubeGrid);
                        if (ic.PaintSurfaces)
                            gc.PaintAllScreens(ic);
                    }

                    knownGridStatic = GridIsStatic();
                    ic.ApplySavedCommand(command, ref sb);
                    tick = 0;
                    rp = 0;
                    RedrawSpriteLcds();
                    break;
            }

            lastP = n;
            lastI = Runtime.CurrentInstructionCount;
        }
        // Every 100 ticks, never while docked: reload once after undock, when a cached thruster, gyro or
        // controller was closed, and as a drift refresh about every 53 s. These wait for Idle.
        // A destroyed active controller reloads at once.
        void RefreshCheck()
        {
            if (isDocked)
            {
                wasDocked = true;
                return;
            }

            if (wasDocked)
            {
                wasDocked = false;
                stale = true;
                afterUndock = true;
            }

            if (++drift >= 32)
                stale = true;

            if (gc.Controller != null && gc.Controller.Closed)
            {
                Reload();
                return;
            }

            if (gc.Thrusters.Any(Hlp.D) || gc.Gyros.Any(Hlp.D) || gc.Controllers.Any(Hlp.D))
                stale = true;

            if (stale && command.State == MainState.Idle && currentOverride == 0 && !dockWarning && !menuToggle)
                Reload(true);
        }
    }
}
