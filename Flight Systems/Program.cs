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
        GridContext gc;
        IniContext ic;
        PhysicsContext pc;
        SpeedTimeTracker stt;
        PlayerInput pi;

        Command command;
        MenuScreens menuHud;
        Sprites hudStack1,
            hudStack2,
            menuStack;

        int inputLock = 0,
            tickSplit = 3,
            tick,
            tickCount;
        double timeSinceLastRun;

        //Dock Mode
        bool isDocked,
            isDockMode,
            lastDockMode,
            dockSynced,
            anyConnected;
        int connectorSafePasses,
            connectorSafeMisses,
            dockChecks;
        bool knownGridStatic,
            dockWarning;
        int dockWarningTicks,
            dockWarningRow = 1,
            dockPressCount,
            ticksSinceDockPress;
        bool dockSeatsHeld,
            dockLatch,
            autoDockSuppress,
            suppressSawUnsafe,
            releaseDock;
        int dockPend;
        string dockLow;
        List<long> autoLockRestore = new List<long>();
        List<IMyLandingGear> dockTriggerGroup = new List<IMyLandingGear>();
        List<IMyShipConnector> constructConnectors = new List<IMyShipConnector>(),
            dockTriggerConnectors = new List<IMyShipConnector>(),
            landingPadConnectors = new List<IMyShipConnector>(),
            ownGridConnectors = new List<IMyShipConnector>();
        List<long> lastTriggerGearIds = new List<long>(),
            lastTriggerConnectorIds = new List<long>(),
            lastPadConnectorIds = new List<long>(),
            sampleTriggerGearIds = new List<long>(),
            sampleTriggerConnectorIds = new List<long>(),
            samplePadConnectorIds = new List<long>();
        int groupSyncTicks;
        bool menuToggle,
            menuIsLocked,
            menuSeatHold;
        int seatHoldKeys;
        string textModeEcho;

        double planetRadius = 0;
        bool haveFall;
        double fallAlt,
            fallDecel;

        SystemBools sb;

        Task task;

        public Program()
        {
            Runtime.UpdateFrequency = UpdateFrequency.Update1;

            gc = new GridContext(GridTerminalSystem, Me);
            ic = new IniContext(gc);
            sb = new SystemBools();
            stt = new SpeedTimeTracker();
            pi = new PlayerInput(gc.Controllers);
            command = new Command();
            menuHud = new MenuScreens();
            hudStack1 = new Sprites(ic);
            hudStack2 = new Sprites(ic);
            menuStack = new Sprites(ic);

            gc.Snaps = new SurfaceSnap();
            gc.Snaps.Load(Storage);
            gc.ReleaseBorrowed();
            SaveSnaps();

            rp = 1;
        }

        public void Main(string argument)
        {
            argument = argument.Trim().ToLowerInvariant();
            Sprites.NoteSpriteTick();

            // Stop at 121 so a long idle cannot wrap the gap back into the 120-tick window.
            if (dockPressCount > 0 && ticksSinceDockPress <= 120)
                ticksSinceDockPress++;

            if (!Hlp.E(argument))
            {
                foreach (var param in ic.IniParamList)
                {
                    if (argument.Contains(param))
                    {
                        var parts = argument.Split(
                            new[] { ':' },
                            StringSplitOptions.RemoveEmptyEntries
                        );

                        double value;
                        try
                        {
                            value = double.Parse(parts[1]);
                        }
                        catch (Exception)
                        {
                            return;
                        }
                        switch (parts[0])
                        {
                            case IniContext.MAX_SPEED:
                                ic.MaxSpeed = value;
                                break;
                            case IniContext.CRUISE_SPEED:
                                ic.CruiseSpeed = value;
                                break;
                            case IniContext.CNAV_ALTITUDE:
                                ic.SafeAltitude = value;
                                break;
                            case IniContext.DISTANCE_TO_GPS:
                                ic.DistanceToGPS = value;
                                break;
                            case IniContext.MINIMUM_ACCEPTED_FUEL:
                                ic.MinimumAcceptedFuel = value;
                                break;
                        }
                        return;
                    }
                }

                if (argument == "dock" || argument == "dock confirm" || argument == "dock cancel")
                {
                    if (argument == "dock")
                        OnDock();
                    else if (argument == "dock confirm")
                        OnDockConfirm();
                    else
                        CancelDockWarning();
                }
                else if (argument == "text")
                {
                    ic.TextPanels = !ic.TextPanels;
                    textModeEcho = ic.TextPanels ? "Text" : "Sprites";
                    Echo(textModeEcho);
                }
                else if (argument == "fs menu" || argument == "menu") // toolbar: FS menu (Main lowercases the argument)
                {
                    if (!menuToggle)
                    {
                        // Occupied seat only. A missing [Flight Systems] Menu key is written as -1 (auto).
                        // Original gate: another cockpit (or docked) so a spare can stay MainCockpit for scripts/dampeners.
                        if (!PlayerInSeat())
                        {
                            Echo("FS menu: sit in a cockpit or seat");
                        }
                        else if (!(gc.Cockpits.Count > 1 || isDocked))
                        {
                            Echo("FS menu: need another cockpit (or dock) so scripts keep ship control");
                        }
                        else
                        {
                            menuToggle = true;
                            menuSeatHold = false;
                            menuHud.ShowHome();
                            CockpitSpriteIni.EnsureMenuAuto(OccupiedSeat());
                            gc.BindOccupiedMenuSeat(OccupiedSeat());
                            SaveSnaps();
                            HoldMenuSeat();
                        }
                    }
                    else
                    {
                        menuToggle = false;
                        menuHud.ReleaseScreenMarker();
                        menuSeatHold = false;
                        pi.ResetControllers(gc.Controllers);
                        gc.ReleaseBorrowed();
                        SaveSnaps();
                        gc.ReloadLCDs();
                    }
                }
                else if (!DroppedArg(argument))
                    command = new Command(argument);
            }

            if (lastP > 0)
            {
                rl += "P" + lastP + ":" + Runtime.LastRunTimeMs.ToString("F1") + "ms " + lastI + "i\n";
                lastP = 0;
            }

            if (rp > 0)
            {
                Phase();
                Echo(rl);
                return;
            }

            // The undock routine ran last tick. Free the tagged dock blocks now that power and thrust are back.
            if (releaseDock)
            {
                releaseDock = false;
                if (!GridIsStatic())
                {
                    TriggerConnectors(false);
                    DockGears(false);
                }
            }

            // Connect and lock were sent. Connector status can lag, so wait for it before picking the battery routine.
            if (dockPend > 0)
            {
                dockPend--;
                if (ConnectorSafeToDock() || dockPend == 0 && GearDocking())
                {
                    dockPend = 0;
                    ManualEnterDock(false);
                }
                else if (dockPend == 0)
                {
                    dockPressCount = 1;
                    ticksSinceDockPress = 0;
                    ArmDockWarning();
                }
            }

            CloseMenuIfSeatEmpty();

            inputLock++;
            if (inputLock > 10)
            {
                inputLock = 0;
                menuIsLocked = false;
            }

            ReleaseMenuSeatHold();

            // Keep the hold every tick while the menu or the key hold owns the seat (same as TargetControl).
            if (menuToggle || menuSeatHold)
                HoldMenuSeat();

            if (dockWarning)
            {
                dockWarningTicks++;
                if (dockWarningTicks >= 900)
                {
                    // Timeout is its own reset. A dock after it starts at 1 even inside 120 ticks.
                    dockPressCount = 0;
                    ticksSinceDockPress = 0;
                    CancelDockWarning();
                }
            }

            if (dockWarning)
            {
                HandleDockWarningInput();
                if (dockWarning)
                    DrawDockWarning();
            }
            else if (menuToggle && gc.LcdsMenu.Count > 0)
            {
                // Sample Space while the menu is open, including a locked tick that does not read keys.
                menuHud.NoteSpace(pi);
                if (!menuIsLocked)
                {
                    RefreshHudLines();
                    if (menuHud.ShouldClose(ic))
                    {
                        CloseMenuFromC();
                        menuHud.FlightSystemIdle(ic, gc, sb, menuStack);
                        // menuToggle is false now. Rebind so the shared panel is the flight HUD, not the idle list.
                        RefreshHudLines();
                        Sprites.PaintHud();
                        task = Task.ResetControllers;
                        Echo(rl + GetRuntimeInfo());
                        return;
                    }

                    menuHud.Handle(
                        pi, gc, ic, sb, command, menuToggle,
                        () => { ic.ClearRestoreHold(); AbortShipContext(gc); },
                        () => SoftAbort(gc),
                        CloseMenuFromSpace,
                        LockInput);
                    // A pick tagged a block. Rebuild the LCD lists, then put the menu back on the occupied seat.
                    if (menuHud.ScreensChanged)
                    {
                        gc.ReloadLCDs();
                        menuHud.ScreensReloaded();
                        if (menuToggle)
                        {
                            gc.BindOccupiedMenuSeat(OccupiedSeat());
                            SaveSnaps();
                        }
                    }
                    if (!menuToggle)
                    {
                        RefreshHudLines();
                        Sprites.PaintHud();
                    }
                }
            }

            if (!menuToggle && ic.AnalogThrotle && command.State == MainState.Idle)
                AnalogThrust();

            tickCount++;
            groupSyncTicks++;
            if (groupSyncTicks >= 100)
            {
                groupSyncTicks = 0;
                SyncDockGroupsIfChanged();
                RefreshCheck();
            }
            if (tickCount % 50 == 1)
            {
                if (autoLockRestore.Count > 0)
                    RestoreAutoLock();
                // Station and ship write different connector ini. Do not wait for the 500-tick parse.
                var gridStatic = GridIsStatic();
                if (gridStatic != knownGridStatic)
                {
                    ic.ParseIni();
                    Reload();
                    gridStatic = GridIsStatic();
                }

                anyConnected = gc.IsAnyConnectorConnected();
                SaveDockGps();
                // Two connector passes to enter. One failed read does not dock and does not undock.
                // A locked gear whose line matches Dock Trigger Tag joins connectorOpen as one hold.
                if (dockChecks < 3) dockChecks++;
                bool connectorOpen = ConnectorSafeToDock(), gearDock = GearDocking();
                var held = connectorOpen || gearDock;
                var connectorSafe = ic.AllowDockMode && !gridStatic && connectorOpen;
                if (connectorSafe)
                {
                    connectorSafeMisses = 0;
                    if (connectorSafePasses < 2)
                        connectorSafePasses++;
                }
                else if (connectorSafePasses >= 2)
                {
                    connectorSafeMisses++;
                    if (connectorSafeMisses >= 2)
                    {
                        connectorSafePasses = 0;
                        connectorSafeMisses = 0;
                    }
                }
                else
                {
                    connectorSafePasses = 0;
                    connectorSafeMisses = 0;
                }

                if (autoDockSuppress)
                {
                    if (!held)
                        suppressSawUnsafe = true;
                    else if (suppressSawUnsafe)
                        autoDockSuppress = false;
                }

                if (dockLatch)
                    isDocked = true;
                else if (autoDockSuppress || gridStatic)
                    isDocked = false;
                else
                    isDocked = connectorSafePasses >= 2 || gearDock;
                task = Task.IsDocked;
                Echo(rl + GetRuntimeInfo());
                return;
            }

            // After a recompile the dock flags start false, so an undocked ship whose tanks are still in
            // stockpile never sees a dock-mode change. Apply it once, off the dock-check tick. A docked ship
            // gets its change from the dock-mode transition below.
            if (tickCount % 50 == 11 && !dockSynced && ic.AllowDockMode && (isDocked || dockChecks >= 3 && connectorSafePasses != 1))
            {
                dockSynced = true;
                if (!isDocked)
                {
                    DockToggle(gc, false, anyConnected);
                    lastDockMode = isDockMode;
                }
            }
            if (tickCount % 50 == 2 && !IsShipControlled())
                DrawFlightLcds();

            if (dockLatch)
                isDocked = true;

            if (ic.AllowDockMode)
            {
                if (!isDocked) isDockMode = false;
                else if (isDocked && !isDockMode) isDockMode = true;

                if (lastDockMode != isDockMode)
                {
                    AbortShipContext(gc);
                    DockToggle(gc, isDockMode, anyConnected);
                    lastDockMode = isDockMode;
                }
            }

            if (isDockMode)
            {
                Echo(rl + GetRuntimeInfo());
                return;
            }

            if (gc.ErrorMessage.Length > 0)
            {
                ic.SaveCommand(command);
                Echo("ErrorMessage: \n" + gc.ErrorMessage.ToString());
                if (tickCount > 500)
                {
                    tickCount = 0;
                    Reload();
                }
                return;
            }

            timeSinceLastRun = Runtime.TimeSinceLastRun.TotalSeconds;

            if (tickCount > 500)
            {
                if (CheckIni())
                {
                    task = Task.CheckIni;
                    Echo(rl + GetRuntimeInfo());
                    return;
                }

                if (pc.Gravity > 0 && planetRadius == 0)
                    planetRadius = Vector3D.Distance(gc.Controller.GetPosition(), pc.PlanetCenter) - pc.SeaLevel;
                else if (pc.Gravity == 0)
                    planetRadius = 0;
            }

            switch (tick % tickSplit)
            {
                case 0:
                    task = Task.PhysicsUpdate;
                    var aimAt = command.Param.TargetCoordinates;
                    pc.NewRun(timeSinceLastRun, aimAt, command);
                    break;
                case 1:
                    task = Task.FlightSystems;
                    FlightSystems(gc, ic, pc);
                    break;
                case 2:
                    task = Task.LCDs;
                    if (IsShipControlled())
                        DrawFlightLcds();
                    pc.CacheValues();
                    break;
            }

            tick++;

            Echo(rl + GetRuntimeInfo());
        }
    }
}
