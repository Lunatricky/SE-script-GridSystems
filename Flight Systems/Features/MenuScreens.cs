using Sandbox.ModAPI.Ingame;
using SpaceEngineers.Game.ModAPI.Ingame;
using System;
using System.Collections.Generic;
using VRageMath;

namespace IngameScript
{
    enum MenuView
    {
        Home,
        Flight,
        Toggles,
        Numbers,
        Colors,
        ColorChannels,
        DockKinds,
        DockBlocks,
        ScreenSlots,
        ScreenSurfaces
    }

    enum DockBlockKind
    {
        TriggerGears,
        TriggerConnectors,
        PadConnectors,
        HomeConnector
    }

    enum ScreenSlot
    {
        Lcd1,
        Lcd2,
        Menu
    }

    class MenuScreens
    {
        int SelectedRow = 1;
        public bool IsDefaultScreen;
        GpsMenu gpsMenu = new GpsMenu();
        MenuView view = MenuView.Home;
        bool spaceWasDown,
            spaceEdge,
            cWasDown,
            cEdge,
            qWasDown,
            qEdge,
            eWasDown,
            eEdge;

        public const string BackLabel = "Back (C)";

        const int ToggleValueRows = 9,
            NumberValueRows = 5,
            ColorValueRows = 5,
            DockKindRows = 4;
        DockBlockKind dockKind = DockBlockKind.TriggerGears;
        int dockKindRow = 1;
        List<IMyTerminalBlock> shownBlocks = new List<IMyTerminalBlock>();
        List<IMyLandingGear> gearScan = new List<IMyLandingGear>();
        List<IMyShipConnector> connectorScan = new List<IMyShipConnector>();
        List<IMyLandingGear> gearGroup = new List<IMyLandingGear>();
        List<IMyShipConnector> connectorGroup = new List<IMyShipConnector>();
        List<IMyTerminalBlock> providerScan = new List<IMyTerminalBlock>(),
            surfaceBlocks = new List<IMyTerminalBlock>();
        List<int> surfaceIndexes = new List<int>();
        List<IMyTerminalBlock> tagScan = new List<IMyTerminalBlock>();
        ScreenSlot screenSlot = ScreenSlot.Lcd1;
        int screenSlotRow = 1;
        IMyTextSurface markedSurface;
        long markedBlockId;
        int markedIndex = -1;
        // The press-space marker gets the surface's own content back when the pick moves on or ends.
        SurfaceSnap markSnap = new SurfaceSnap();
        IMyGridTerminalSystem markGts;
        // Set when a pick tagged a block. Program rebuilds the LCD lists and rebinds the menu seat.
        public bool ScreensChanged;
        Color draftLcdBg,
            draftLcdFg,
            draftPlate,
            draftBar,
            draftText;
        int colorRow = 1;

        public void ShowHome()
        {
            ReleaseScreenMarker();
            view = MenuView.Home;
            SelectedRow = 1;
            gpsMenu.Close();
            // A new open has not seen Space down, so the first press counts.
            spaceWasDown = false;
            spaceEdge = false;
            // C already held must not close the menu on the open tick.
            cWasDown = true;
            cEdge = false;
            qWasDown = false;
            qEdge = false;
            eWasDown = false;
            eEdge = false;
        }

        public void NoteSpace(PlayerInput pi)
        {
            spaceEdge = Rising(pi.Space(), ref spaceWasDown);
            cEdge = Rising(pi.C(), ref cWasDown);
            qEdge = Rising(pi.Q(), ref qWasDown);
            eEdge = Rising(pi.E(), ref eWasDown);
        }

        static bool Rising(bool down, ref bool wasDown)
        {
            var edge = down && !wasDown;
            wasDown = down;
            return edge;
        }

        public bool ShouldClose(IniContext ic) => cEdge && view == MenuView.Home;

        // C leaves the current input page: back one level, or close/cancel at the top level.
        public bool CLeave => cEdge;

        // C already held when a page opens must not leave it on the first tick.
        public void ArmC() { cWasDown = true; cEdge = false; }

        public void Handle(
            PlayerInput pi,
            GridContext gc,
            IniContext ic,
            SystemBools sb,
            Command command,
            bool menuToggle,
            Action abort,
            Action softAbort,
            Action close,
            Action lockInput)
        {
            // Closed surfaces are the flight-command list. Handle is the open menu.
            if (!menuToggle)
            {
                FlightSystemIdle(ic, gc, sb);
                return;
            }

            if (gpsMenu.IsOpen)
            {
                if (cEdge)
                {
                    lockInput();
                    gpsMenu.Back();
                    // The book is the GPS list. Closing it returns to Flight, not home.
                    if (!gpsMenu.IsOpen)
                        view = MenuView.Flight;
                }

                if (gpsMenu.IsOpen)
                {
                    gpsMenu.Tick(pi, gc, ic, command, lockInput, close, softAbort, spaceEdge);
                    return;
                }

                ClampFor(gc, ic);
                PaintFlight(ic, gc, true);
                return;
            }

            if (pi.W())
            {
                lockInput();
                SelectedRow--;
            }

            if (pi.S())
            {
                lockInput();
                SelectedRow++;
            }

            // Q and E change the sibling page. They do not move the row and they do not go back.
            var backed = false;
            if (cEdge && view != MenuView.Home)
            {
                lockInput();
                GoBack();
                backed = true;
            }
            else if (qEdge || eEdge)
            {
                if (CycleSibling(qEdge ? -1 : 1, ic))
                {
                    lockInput();
                    backed = true;
                }
            }

            ClampFor(gc, ic);

            bool acted = false, closed = false;
            if (!backed && spaceEdge)
                acted = Activate(ic, gc, sb, command, abort, softAbort, close, ref closed);

            if (closed)
            {
                FlightSystemIdle(ic, gc, sb);
                return;
            }

            if (gpsMenu.IsOpen)
                return;

            if (!backed && !acted)
                AdjustValue(ic, pi, lockInput);

            ClampFor(gc, ic);
            Paint(ic, gc);
        }

        public void FlightSystemIdle(IniContext ic, GridContext gc, SystemBools sb)
        {
            FlightSystemIdle(ic, gc, sb, null);
        }

        public void FlightSystemIdle(IniContext ic, GridContext gc, SystemBools sb, Sprites reuse)
        {
            Sprites spt = reuse;
            if (spt == null)
                spt = new Sprites(ic);
            else
                spt.Clear();

            SelectedRow = RunningFlightRow(gc, sb);

            AddFlightRows(spt, ic, gc, false);
            spt.DrawIdleTo(gc.LcdsMenu);
        }

        bool Activate(
            IniContext ic,
            GridContext gc,
            SystemBools sb,
            Command command,
            Action abort,
            Action softAbort,
            Action close,
            ref bool closed)
        {
            if (view == MenuView.Home)
            {
                if (SelectedRow == 1)
                {
                    view = MenuView.Flight;
                    int running = RunningFlightRow(gc, sb);
                    SelectedRow = running == 0 ? 1 : running;
                    return true;
                }
                if (SelectedRow == 2)
                {
                    view = MenuView.Toggles;
                    SelectedRow = 1;
                    return true;
                }
                if (SelectedRow == 3)
                {
                    view = MenuView.Numbers;
                    SelectedRow = 1;
                    return true;
                }
                if (SelectedRow == 4)
                {
                    CopyColors(ic);
                    view = MenuView.Colors;
                    SelectedRow = 1;
                    return true;
                }
                if (SelectedRow == 5)
                {
                    view = MenuView.DockKinds;
                    SelectedRow = 1;
                    return true;
                }
                if (SelectedRow == 6)
                {
                    view = MenuView.ScreenSlots;
                    SelectedRow = 1;
                    return true;
                }
                if (SelectedRow == 7)
                {
                    close();
                    closed = true;
                    return true;
                }
                return false;
            }

            if (view == MenuView.ScreenSlots)
                return ActivateScreenSlots();

            if (view == MenuView.ScreenSurfaces)
                return ActivateScreenSurface(ic, gc);

            if (view == MenuView.DockKinds)
                return ActivateDockKinds();

            if (view == MenuView.DockBlocks)
                return ActivateDockBlock(ic, gc);

            if (view == MenuView.Flight)
                return ActivateFlight(gc, sb, command, abort, softAbort, close, ref closed);

            if (view == MenuView.Toggles && SelectedRow == ToggleValueRows + 1)
            {
                ReturnHome();
                return true;
            }

            if (view == MenuView.Numbers && SelectedRow == NumberValueRows + 1)
            {
                ReturnHome();
                return true;
            }

            if (view == MenuView.ColorChannels)
                return ActivateColorChannel();

            if (view == MenuView.Colors)
                return ActivateColors(ic);

            return false;
        }

        bool ActivateColors(IniContext ic)
        {
            if (SelectedRow >= 1 && SelectedRow <= ColorValueRows)
            {
                colorRow = SelectedRow;
                view = MenuView.ColorChannels;
                SelectedRow = 1;
                return true;
            }

            if (SelectedRow == ColorValueRows + 1)
            {
                ApplyColors(ic);
                ReturnHome();
                return true;
            }

            if (SelectedRow == ColorValueRows + 2 || SelectedRow == ColorValueRows + 3)
            {
                ReturnHome();
                return true;
            }

            return false;
        }

        bool ActivateColorChannel()
        {
            if (SelectedRow != 4)
                return false;

            view = MenuView.Colors;
            SelectedRow = colorRow < 1 ? 1 : colorRow;
            return true;
        }

        void ApplyColors(IniContext ic)
        {
            ic.LcdBackgroundColor = draftLcdBg;
            ic.LcdFontColor = draftLcdFg;
            ic.SpriteMenuColor = draftPlate;
            ic.SpriteBackgroundColor = draftBar;
            ic.SpriteFontColor = draftText;
        }

        bool ActivateFlight(
            GridContext gc,
            SystemBools sb,
            Command command,
            Action abort,
            Action softAbort,
            Action close,
            ref bool closed)
        {
            int backRow = FlightBackRow(gc);
            if (SelectedRow == backRow)
            {
                ReturnHome();
                return true;
            }

            if (SelectedRow == 1)
            {
                gpsMenu.Open();
                return true;
            }

            MainState ms = MainState.Idle;

            if (SelectedRow == 2) ms = MainState.Cruise;
            else if (SelectedRow == 3) ms = MainState.CNav;
            else if (SelectedRow == 4) ms = MainState.Land;
            else if (gc.ShipType != ShipType.Atmo && SelectedRow == 5) ms = MainState.Orbit;

            if (ms == MainState.Idle)
                return false;

            close();
            closed = true;
            if (sb.GetModeState(ms))
                abort();
            else
            {
                softAbort();
                command.Empty(ms);
            }
            return true;
        }

        void AdjustValue(IniContext ic, PlayerInput pi, Action lockInput)
        {
            if (view == MenuView.Toggles)
                AdjustToggles(ic, pi, lockInput);
            else if (view == MenuView.Numbers)
                AdjustNumbers(ic, pi, lockInput);
            else if (view == MenuView.ColorChannels)
                AdjustColorChannel(pi, lockInput);
        }

        void AdjustColorChannel(PlayerInput pi, Action lockInput)
        {
            if (SelectedRow < 1 || SelectedRow > 3)
                return;

            int delta = 0;
            if (pi.D())
                delta += 15;
            if (pi.A())
                delta -= 15;
            if (delta == 0)
                return;

            lockInput();
            var edited = DraftColor();
            int r = edited.R, g = edited.G, b = edited.B;
            if (SelectedRow == 1)
                r = ClampChannel(r + delta);
            else if (SelectedRow == 2)
                g = ClampChannel(g + delta);
            else
                b = ClampChannel(b + delta);
            SetDraft(new Color(r, g, b));
        }

        static int ClampChannel(int value)
        {
            if (value < 0)
                return 0;
            if (value > 255)
                return 255;
            return value;
        }

        Color DraftColor()
        {
            if (colorRow == 2)
                return draftLcdFg;
            if (colorRow == 3)
                return draftPlate;
            if (colorRow == 4)
                return draftBar;
            if (colorRow == 5)
                return draftText;
            return draftLcdBg;
        }

        void SetDraft(Color color)
        {
            if (colorRow == 2)
                draftLcdFg = color;
            else if (colorRow == 3)
                draftPlate = color;
            else if (colorRow == 4)
                draftBar = color;
            else if (colorRow == 5)
                draftText = color;
            else
                draftLcdBg = color;
        }

        void AdjustToggles(IniContext ic, PlayerInput pi, Action lockInput)
        {
            if (!pi.A() && !pi.D())
                return;
            if (SelectedRow < 1 || SelectedRow > ToggleValueRows)
                return;

            lockInput();
            int row = 1;
            if (SelectedRow == row++) ic.AllowFlightSystems = !ic.AllowFlightSystems;
            else if (SelectedRow == row++) ic.AnalogThrotle = !ic.AnalogThrotle;
            else if (SelectedRow == row++) ic.AllowLowFuelLand = !ic.AllowLowFuelLand;
            else if (SelectedRow == row++) ic.AllowDockMode = !ic.AllowDockMode;
            else if (SelectedRow == row++) ic.ControlAntennas = !ic.ControlAntennas;
            else if (SelectedRow == row++) ic.RenameSubgrids = !ic.RenameSubgrids;
            else if (SelectedRow == row++) ic.PaintSurfaces = !ic.PaintSurfaces;
            else if (SelectedRow == row++) ic.TransparentLCD = !ic.TransparentLCD;
            else if (SelectedRow == row++) ic.TextPanels = !ic.TextPanels;
        }

        void AdjustNumbers(IniContext ic, PlayerInput pi, Action lockInput)
        {
            int row = 1;
            if (SelectedRow == row++) ic.MaxSpeed = IncrementedValue(ic.MaxSpeed, pi, lockInput);
            else if (SelectedRow == row++) ic.CruiseSpeed = IncrementedValue(ic.CruiseSpeed, pi, lockInput);
            else if (SelectedRow == row++) ic.SafeAltitude = IncrementedValue(ic.SafeAltitude, pi, lockInput);
            else if (SelectedRow == row++) ic.DistanceToGPS = IncrementedValue(ic.DistanceToGPS, pi, lockInput);
            else if (SelectedRow == row++) ic.MinimumAcceptedFuel = IncrementedValue(ic.MinimumAcceptedFuel, pi, lockInput);
        }

        void Paint(IniContext ic, GridContext gc)
        {
            if (view == MenuView.Home)
                PaintHome(ic, gc);
            else if (view == MenuView.Flight)
                PaintFlight(ic, gc, true);
            else if (view == MenuView.Toggles)
                PaintToggles(ic, gc);
            else if (view == MenuView.Numbers)
                PaintNumbers(ic, gc);
            else if (view == MenuView.Colors)
                PaintColors(ic, gc);
            else if (view == MenuView.ColorChannels)
                PaintColorChannels(ic, gc);
            else if (view == MenuView.DockKinds)
                PaintDockKinds(ic, gc);
            else if (view == MenuView.DockBlocks)
                PaintDockBlocks(ic, gc);
            else if (view == MenuView.ScreenSlots)
                PaintScreenSlots(ic, gc);
            else if (view == MenuView.ScreenSurfaces)
                PaintScreenSurfaces(ic, gc);
        }

        void PaintHome(IniContext ic, GridContext gc)
        {
            Sprites spt = new Sprites(ic);
            spt.Add("Menu");
            int row = 1;
            AddRow(spt, ic, "Flight", ref row);
            AddRow(spt, ic, "Toggles", ref row);
            AddRow(spt, ic, "Numbers", ref row);
            AddRow(spt, ic, "Colors", ref row);
            AddRow(spt, ic, "Dock blocks", ref row);
            AddRow(spt, ic, "Screens", ref row);
            AddRow(spt, ic, "Close (C)", ref row);
            spt.KeepVisible(SelectedRow);
            spt.DrawTo(gc.LcdsMenu);
        }

        void PaintFlight(IniContext ic, GridContext gc, bool includeClose)
        {
            Sprites spt = new Sprites(ic);
            AddFlightRows(spt, ic, gc, includeClose);
            spt.KeepVisible(SelectedRow);
            spt.DrawTo(gc.LcdsMenu);
        }

        void AddFlightRows(Sprites spt, IniContext ic, GridContext gc, bool includeClose)
        {
            int row = 1;
            spt.Add("Flight Systems");
            AddRow(spt, ic, "Fly to GPS", ref row);
            AddRow(spt, ic, "Cruise control", ref row);
            AddRow(spt, ic, "Circumnavigate", ref row);
            AddRow(spt, ic, "Vertical land", ref row);
            if (gc.ShipType != ShipType.Atmo)
                AddRow(spt, ic, "Fly to orbit", ref row);
            if (includeClose)
                AddRow(spt, ic, BackLabel, ref row);
        }

        void PaintToggles(IniContext ic, GridContext gc)
        {
            IsDefaultScreen = false;
            Sprites spt = new Sprites(ic);
            int row = 1;
            spt.Add(IniContext.ToggleSection);
            spt.Add(IniContext.FLIGHT_SYSTEMS, BoolSpriteColor(SelectedRow == row++, ic.AllowFlightSystems), Color.Black);
            spt.Add(IniContext.ANALOG_THROTLE, BoolSpriteColor(SelectedRow == row++, ic.AnalogThrotle), Color.Black);
            spt.Add(IniContext.LOW_FUEL_LAND, BoolSpriteColor(SelectedRow == row++, ic.AllowLowFuelLand), Color.Black);
            spt.Add(IniContext.DOCK_MODE, BoolSpriteColor(SelectedRow == row++, ic.AllowDockMode), Color.Black);
            spt.Add(IniContext.CONTROL_ANTENNAS, BoolSpriteColor(SelectedRow == row++, ic.ControlAntennas), Color.Black);
            spt.Add(IniContext.RENAME_SUBGRIDS, BoolSpriteColor(SelectedRow == row++, ic.RenameSubgrids), Color.Black);
            spt.Add(IniContext.PAINT_SURFACES, BoolSpriteColor(SelectedRow == row++, ic.PaintSurfaces), Color.Black);
            spt.Add(IniContext.TRANSPARENTLCD, BoolSpriteColor(SelectedRow == row++, ic.TransparentLCD), Color.Black);
            spt.Add(IniContext.TEXT_PANELS, BoolSpriteColor(SelectedRow == row++, ic.TextPanels), Color.Black);
            AddRow(spt, ic, BackLabel, ref row);
            spt.KeepVisible(SelectedRow);
            spt.DrawTo(gc.LcdsMenu);
        }

        void PaintNumbers(IniContext ic, GridContext gc)
        {
            IsDefaultScreen = false;
            Sprites spt = new Sprites(ic);
            int row = 1;
            spt.Add(IniContext.ParamsSection);
            AddRow(spt, ic, IniContext.MAX_SPEED + ": " + ic.MaxSpeed, ref row);
            AddRow(spt, ic, IniContext.CRUISE_SPEED + ": " + ic.CruiseSpeed, ref row);
            AddRow(spt, ic, IniContext.CNAV_ALTITUDE + ": " + ic.SafeAltitude, ref row);
            AddRow(spt, ic, IniContext.DISTANCE_TO_GPS + ": " + ic.DistanceToGPS, ref row);
            AddRow(spt, ic, IniContext.MINIMUM_ACCEPTED_FUEL + ": " + ic.MinimumAcceptedFuel, ref row);
            AddRow(spt, ic, BackLabel, ref row);
            spt.KeepVisible(SelectedRow);
            spt.DrawTo(gc.LcdsMenu);
        }

        void PaintColors(IniContext ic, GridContext gc)
        {
            Sprites spt = new Sprites(ic);
            int row = 1;
            spt.Add(IniContext.SurfaceColorsSection);
            AddColorRow(spt, ic, ref row, IniContext.LCDBACKGROUNDCOLOR, draftLcdBg);
            AddColorRow(spt, ic, ref row, IniContext.LCDFONTCOLOR, draftLcdFg);
            AddColorRow(spt, ic, ref row, IniContext.SPRITEMENUCOLOR, draftPlate);
            AddColorRow(spt, ic, ref row, IniContext.SPRITEBACKGROUNDCOLOR, draftBar);
            AddColorRow(spt, ic, ref row, IniContext.SPRITEFONTCOLOR, draftText);
            AddRow(spt, ic, "Confirm", ref row);
            AddRow(spt, ic, "Cancel", ref row);
            AddRow(spt, ic, BackLabel, ref row);
            spt.KeepVisible(SelectedRow);
            spt.DrawTo(gc.LcdsMenu);
        }

        void PaintColorChannels(IniContext ic, GridContext gc)
        {
            Color edited = DraftColor(), sampleBg, sampleFg;
            SamplePair(out sampleBg, out sampleFg);

            Sprites spt = new Sprites(ic);
            spt.Add(ColorKey());
            int row = 1;
            AddRow(spt, ic, "R: " + edited.R, ref row);
            AddRow(spt, ic, "G: " + edited.G, ref row);
            AddRow(spt, ic, "B: " + edited.B, ref row);
            spt.Add("Sample", sampleBg, sampleFg);
            spt.Add(BackLabel, RowColor(row, ic.SpriteBackgroundColor), RowColor(row, ic.SpriteFontColor));
            // Sample is not a choice, so Back is one line below its row number.
            int mark = SelectedRow;
            if (mark > 3)
                mark++;
            spt.KeepVisible(mark);
            spt.DrawTo(gc.LcdsMenu);
        }

        void SamplePair(out Color background, out Color text)
        {
            if (colorRow <= 2)
            {
                background = draftLcdBg;
                text = draftLcdFg;
                return;
            }

            if (colorRow == 3)
            {
                background = draftPlate;
                text = draftText;
                return;
            }

            background = draftBar;
            text = draftText;
        }

        string ColorKey()
        {
            if (colorRow == 2)
                return IniContext.LCDFONTCOLOR;
            if (colorRow == 3)
                return IniContext.SPRITEMENUCOLOR;
            if (colorRow == 4)
                return IniContext.SPRITEBACKGROUNDCOLOR;
            if (colorRow == 5)
                return IniContext.SPRITEFONTCOLOR;
            return IniContext.LCDBACKGROUNDCOLOR;
        }

        void CopyColors(IniContext ic)
        {
            draftLcdBg = ic.LcdBackgroundColor;
            draftLcdFg = ic.LcdFontColor;
            draftPlate = ic.SpriteMenuColor;
            draftBar = ic.SpriteBackgroundColor;
            draftText = ic.SpriteFontColor;
        }

        void AddColorRow(Sprites spt, IniContext ic, ref int row, string key, Color color)
        {
            spt.Add(key + ": " + IniContext.FormatRgb(color), RowColor(row, ic.SpriteBackgroundColor), RowColor(row, ic.SpriteFontColor));
            row++;
        }

        void GoBack()
        {
            if (view == MenuView.DockBlocks)
                BackToDockKinds();
            else if (view == MenuView.ScreenSurfaces)
                BackToScreenSlots();
            else if (view == MenuView.ColorChannels)
            {
                view = MenuView.Colors;
                SelectedRow = colorRow < 1 ? 1 : colorRow;
            }
            else
                ReturnHome();
        }

        bool CycleSibling(int dir, IniContext ic)
        {
            if (view == MenuView.ColorChannels)
            {
                colorRow += dir;
                if (colorRow < 1)
                    colorRow = ColorValueRows;
                else if (colorRow > ColorValueRows)
                    colorRow = 1;
                return true;
            }

            if (view == MenuView.DockBlocks)
            {
                CycleDockKind(dir);
                return true;
            }

            if (view == MenuView.ScreenSurfaces)
            {
                CycleScreenSlot(dir);
                return true;
            }

            int index = SectionIndex();
            if (index < 0)
                return false;

            index += dir;
            if (index < 0)
                index = 5;
            else if (index > 5)
                index = 0;
            OpenSection(index, ic);
            return true;
        }

        int SectionIndex()
        {
            if (view == MenuView.Flight) return 0;
            if (view == MenuView.Toggles) return 1;
            if (view == MenuView.Numbers) return 2;
            if (view == MenuView.Colors) return 3;
            if (view == MenuView.DockKinds) return 4;
            if (view == MenuView.ScreenSlots) return 5;
            return -1;
        }

        void OpenSection(int index, IniContext ic)
        {
            if (index == 0)
                view = MenuView.Flight;
            else if (index == 1)
                view = MenuView.Toggles;
            else if (index == 2)
                view = MenuView.Numbers;
            else if (index == 3)
            {
                CopyColors(ic);
                view = MenuView.Colors;
            }
            else if (index == 4)
                view = MenuView.DockKinds;
            else
                view = MenuView.ScreenSlots;
        }

        void CycleDockKind(int dir)
        {
            int index = 0;
            if (dockKind == DockBlockKind.TriggerConnectors)
                index = 1;
            else if (dockKind == DockBlockKind.HomeConnector)
                index = 2;
            else if (dockKind == DockBlockKind.PadConnectors)
                index = 3;

            index += dir;
            if (index < 0)
                index = 3;
            else if (index > 3)
                index = 0;

            if (index == 0)
                dockKind = DockBlockKind.TriggerGears;
            else if (index == 1)
                dockKind = DockBlockKind.TriggerConnectors;
            else if (index == 2)
                dockKind = DockBlockKind.HomeConnector;
            else
                dockKind = DockBlockKind.PadConnectors;
            dockKindRow = index + 1;
        }

        void CycleScreenSlot(int dir)
        {
            int index = 0;
            if (screenSlot == ScreenSlot.Lcd2)
                index = 1;
            else if (screenSlot == ScreenSlot.Menu)
                index = 2;

            index += dir;
            if (index < 0)
                index = 2;
            else if (index > 2)
                index = 0;

            if (index == 0)
                screenSlot = ScreenSlot.Lcd1;
            else if (index == 1)
                screenSlot = ScreenSlot.Lcd2;
            else
                screenSlot = ScreenSlot.Menu;
            screenSlotRow = index + 1;
        }

        void ReturnHome()
        {
            if (view == MenuView.Flight)
                SelectedRow = 1;
            else if (view == MenuView.Toggles)
                SelectedRow = 2;
            else if (view == MenuView.Numbers)
                SelectedRow = 3;
            else if (view == MenuView.Colors)
                SelectedRow = 4;
            else if (view == MenuView.DockKinds)
                SelectedRow = 5;
            else if (view == MenuView.ScreenSlots)
                SelectedRow = 6;
            else
                SelectedRow = 1;
            view = MenuView.Home;
        }

        void ClampFor(GridContext gc, IniContext ic)
        {
            int max = 7;
            if (view == MenuView.Flight)
                max = FlightBackRow(gc);
            else if (view == MenuView.Toggles)
                max = ToggleValueRows + 1;
            else if (view == MenuView.Numbers)
                max = NumberValueRows + 1;
            else if (view == MenuView.Colors)
                max = ColorValueRows + 3;
            else if (view == MenuView.ColorChannels)
                max = 4;
            else if (view == MenuView.DockKinds)
                max = DockKindRows + 1;
            else if (view == MenuView.DockBlocks)
            {
                FillShown(gc, ic);
                max = shownBlocks.Count + 1;
            }
            else if (view == MenuView.ScreenSlots)
                max = 4;
            else if (view == MenuView.ScreenSurfaces)
            {
                FillSurfaces(gc);
                max = surfaceBlocks.Count + 1;
            }
            ClampRow(1, max);
        }

        static int RunningFlightRow(GridContext gc, SystemBools sb)
        {
            if (sb.GpsToggle) return 1;
            if (sb.CruiseToggle) return 2;
            if (sb.CNavToggle) return 3;
            if (sb.LandToggle) return 4;
            if (gc.ShipType != ShipType.Atmo && sb.OrbitToggle) return 5;
            return 0;
        }

        // Back is the last row of the Flight page. Rows: 1 GPS, 2 Cruise, 3 CNav, 4 Land, 5 Orbit (not Atmo).
        static int FlightBackRow(GridContext gc)
        {
            if (gc.ShipType != ShipType.Atmo)
                return 6;
            return 5;
        }

        void ClampRow(int min, int max)
        {
            if (SelectedRow < min) SelectedRow = max;
            else if (SelectedRow > max) SelectedRow = min;
        }

        // One selectable menu row: highlight follows SelectedRow, then the row number advances.
        void AddRow(Sprites spt, IniContext ic, string text, ref int row)
        {
            spt.Add(text, RowColor(row, ic.SpriteBackgroundColor), RowColor(row++, ic.SpriteFontColor));
        }

        Color RowColor(int row, Color color)
        {
            var DarkenFactor = 0.2;
            return SelectedRow == row ? ColorMap.SelectedColor(color, DarkenFactor) : color;
        }

        static double IncrementedValue(double value, PlayerInput pi, Action lockInput)
        {
            double increment;
            if (value < 1) increment = 0.1;
            else if (value < 10) increment = 1;
            else if (value < 50) increment = 5;
            else if (value < 100) increment = 10;
            else if (value < 500) increment = 50;
            else if (value < 1000) increment = 100;
            else if (value < 5000) increment = 500;
            else increment = 1000;

            if (pi.D())
            {
                lockInput();
                value += increment;
            }

            if (pi.A())
            {
                lockInput();
                value -= increment;
            }

            return value < 0 ? 0 : value;
        }

        static Color BoolSpriteColor(bool isSelected, bool toggle)
        {
            return (isSelected ?
                toggle ? Color.LightGreen : Color.Orange :
                toggle ? Color.Green : Color.Red);
        }

        bool ActivateDockKinds()
        {
            if (SelectedRow == DockKindRows + 1)
            {
                ReturnHome();
                return true;
            }

            if (SelectedRow == 1)
                dockKind = DockBlockKind.TriggerGears;
            else if (SelectedRow == 2)
                dockKind = DockBlockKind.TriggerConnectors;
            else if (SelectedRow == 3)
                dockKind = DockBlockKind.HomeConnector;
            else if (SelectedRow == 4)
                dockKind = DockBlockKind.PadConnectors;
            else
                return false;

            dockKindRow = SelectedRow;
            view = MenuView.DockBlocks;
            SelectedRow = 1;
            return true;
        }

        bool ActivateDockBlock(IniContext ic, GridContext gc)
        {
            FillShown(gc, ic);
            int index = SelectedRow - 1;
            if (index < 0 || index >= shownBlocks.Count)
            {
                BackToDockKinds();
                return true;
            }

            ToggleShown(shownBlocks[index], ic, gc);
            return true;
        }

        void BackToDockKinds()
        {
            view = MenuView.DockKinds;
            SelectedRow = dockKindRow < 1 ? 1 : dockKindRow;
        }

        void PaintDockKinds(IniContext ic, GridContext gc)
        {
            Sprites spt = new Sprites(ic);
            spt.Add("Dock blocks");
            int row = 1;
            AddRow(spt, ic, "Dock trigger gears", ref row);
            AddRow(spt, ic, "Dock trigger connectors", ref row);
            AddRow(spt, ic, "Home connector", ref row);
            AddRow(spt, ic, "Landing pad connectors", ref row);
            AddRow(spt, ic, BackLabel, ref row);
            spt.KeepVisible(SelectedRow);
            spt.DrawTo(gc.LcdsMenu);
        }

        void PaintDockBlocks(IniContext ic, GridContext gc)
        {
            FillShown(gc, ic);
            Sprites spt = new Sprites(ic);
            spt.Add(DockKindTitle(dockKind));
            int row = 1;
            for (int i = 0; i < shownBlocks.Count; i++)
            {
                var block = shownBlocks[i];
                var name = block == null || block.CustomName == null ? "" : block.CustomName;
                var marked = block != null && BlockMarked(block, ic);
                spt.Add(name, BoolSpriteColor(SelectedRow == row, marked), Color.Black);
                row++;
            }
            AddRow(spt, ic, BackLabel, ref row);
            spt.KeepVisible(SelectedRow);
            spt.DrawTo(gc.LcdsMenu);
        }

        static string DockKindTitle(DockBlockKind kind)
        {
            if (kind == DockBlockKind.TriggerConnectors)
                return "Dock trigger connectors";
            if (kind == DockBlockKind.PadConnectors)
                return "Landing pad connectors";
            if (kind == DockBlockKind.HomeConnector)
                return "Home connector";
            return "Dock trigger gears";
        }

        void ToggleShown(IMyTerminalBlock block, IniContext ic, GridContext gc)
        {
            if (Hlp.D(block))
                return;

            if (dockKind == DockBlockKind.HomeConnector)
            {
                ToggleHome(block as IMyShipConnector, gc);
                return;
            }

            if (dockKind == DockBlockKind.PadConnectors)
            {
                if (InConnectorGroup(block.EntityId))
                    return;
                TogglePad(block, ic, gc);
                return;
            }

            if (dockKind == DockBlockKind.TriggerGears)
            {
                if (InGearGroup(block.EntityId))
                    return;
            }
            else if (InConnectorGroup(block.EntityId))
                return;

            var line = ic.DockTriggerTag ?? "";
            if (line.Length == 0)
                return;
            if (StaticConnectorStamp.HasExactLine(Hlp.Cd(block), line))
                StaticConnectorStamp.RemoveLine(block, line);
            else
                StaticConnectorStamp.AppendLine(block, line);
        }

        void TogglePad(IMyTerminalBlock block, IniContext ic, GridContext gc)
        {
            string pad = ic.LandingPadTag ?? "", trigger = ic.DockTriggerTag ?? "";
            if (pad.Length == 0)
                return;

            var hasPad = StaticConnectorStamp.HasExactLine(Hlp.Cd(block), pad);
            if (!hasPad)
            {
                StaticConnectorStamp.AppendLine(block, pad);
                if (trigger.Length > 0 && trigger != pad)
                    StaticConnectorStamp.RemoveLine(block, trigger);
                return;
            }

            StaticConnectorStamp.RemoveLine(block, pad);
        }

        void ToggleHome(IMyShipConnector chosen, GridContext gc)
        {
            if (Hlp.D(chosen) || gc == null || gc.GridTS == null || gc.Me == null)
                return;

            var line = IniContext.HomeConnectorTag;
            var clear = StaticConnectorStamp.HasExactLine(Hlp.Cd(chosen), line);
            connectorScan.Clear();
            gc.GridTS.GetBlocksOfType(connectorScan);
            for (int i = 0; i < connectorScan.Count; i++)
            {
                var connector = connectorScan[i];
                if (Hlp.D(connector) || !connector.IsSameConstructAs(gc.Me))
                    continue;
                if (clear || connector.EntityId != chosen.EntityId)
                    StaticConnectorStamp.RemoveLine(connector, line);
            }
            if (!clear)
                StaticConnectorStamp.AppendLine(chosen, line);
        }

        bool BlockMarked(IMyTerminalBlock block, IniContext ic)
        {
            if (dockKind == DockBlockKind.HomeConnector)
                return StaticConnectorStamp.HasExactLine(Hlp.Cd(block), IniContext.HomeConnectorTag);
            if (dockKind == DockBlockKind.PadConnectors)
                return StaticConnectorStamp.HasExactLine(Hlp.Cd(block), ic.LandingPadTag);
            return StaticConnectorStamp.HasExactLine(Hlp.Cd(block), ic.DockTriggerTag);
        }

        void FillShown(GridContext gc, IniContext ic)
        {
            shownBlocks.Clear();
            if (gc == null || gc.GridTS == null || gc.Me == null || ic == null)
                return;

            var ignore = ic.IgnoreTag ?? "";
            if (dockKind == DockBlockKind.TriggerGears)
            {
                gearScan.Clear();
                gc.GridTS.GetBlocksOfType(gearScan);
                FillGearGroup(gc, ic.DockTriggerGroup);
                for (int i = 0; i < gearScan.Count; i++)
                {
                    var gear = gearScan[i];
                    if (!TakeBlock(gear, gc, ignore))
                        continue;
                    if (InGearGroup(gear.EntityId))
                        continue;
                    shownBlocks.Add(gear);
                }
                return;
            }

            connectorScan.Clear();
            gc.GridTS.GetBlocksOfType(connectorScan);
            var home = dockKind == DockBlockKind.HomeConnector;
            var groupName = dockKind == DockBlockKind.PadConnectors ? ic.LandingPadGroup : ic.DockTriggerGroup;
            if (!home)
                FillConnectorGroup(gc, groupName);
            for (int i = 0; i < connectorScan.Count; i++)
            {
                var connector = connectorScan[i];
                if (!TakeBlock(connector, gc, ignore))
                    continue;
                if (!home && InConnectorGroup(connector.EntityId))
                    continue;
                shownBlocks.Add(connector);
            }
        }

        bool TakeBlock(IMyTerminalBlock block, GridContext gc, string ignore)
        {
            if (Hlp.D(block) || gc.Me == null)
                return false;
            if (!block.IsSameConstructAs(gc.Me))
                return false;
            return !BlockIgnored(block, ignore);
        }

        static bool BlockIgnored(IMyTerminalBlock block, string tag)
        {
            if (Hlp.E(tag))
                return false;
            if (block.CustomName != null && Hlp.Has(block.CustomName, tag))
                return true;
            var data = block.CustomData;
            return data != null && Hlp.Has(data, tag);
        }

        void FillGearGroup(GridContext gc, string groupName)
        {
            gearGroup.Clear();
            if (gc.GridTS == null || Hlp.E(groupName))
                return;
            var group = gc.GridTS.GetBlockGroupWithName(groupName);
            if (group == null)
                return;
            group.GetBlocksOfType(gearGroup);
        }

        void FillConnectorGroup(GridContext gc, string groupName)
        {
            connectorGroup.Clear();
            if (gc.GridTS == null || Hlp.E(groupName))
                return;
            var group = gc.GridTS.GetBlockGroupWithName(groupName);
            if (group == null)
                return;
            group.GetBlocksOfType(connectorGroup);
        }

        bool InGearGroup(long entityId)
        {
            for (int i = 0; i < gearGroup.Count; i++)
            {
                var member = gearGroup[i];
                if (!Hlp.D(member) && member.EntityId == entityId)
                    return true;
            }
            return false;
        }

        bool InConnectorGroup(long entityId)
        {
            for (int i = 0; i < connectorGroup.Count; i++)
            {
                var member = connectorGroup[i];
                if (!Hlp.D(member) && member.EntityId == entityId)
                    return true;
            }
            return false;
        }

        public void ReleaseScreenMarker()
        {
            var previous = markedSurface;
            markedSurface = null;
            markedBlockId = 0;
            markedIndex = -1;
            Sprites.SetMarked(null);
            markSnap.ReleaseAll(markGts);
            if (previous == null)
                return;
            Sprites.RestoreUnmarked(previous);
        }

        bool ActivateScreenSlots()
        {
            if (SelectedRow == 4)
            {
                ReturnHome();
                return true;
            }

            if (SelectedRow == 1)
                screenSlot = ScreenSlot.Lcd1;
            else if (SelectedRow == 2)
                screenSlot = ScreenSlot.Lcd2;
            else if (SelectedRow == 3)
                screenSlot = ScreenSlot.Menu;
            else
                return false;

            screenSlotRow = SelectedRow;
            view = MenuView.ScreenSurfaces;
            SelectedRow = 1;
            return true;
        }

        bool ActivateScreenSurface(IniContext ic, GridContext gc)
        {
            FillSurfaces(gc);
            int index = SelectedRow - 1;
            if (index < 0 || index >= surfaceBlocks.Count)
            {
                BackToScreenSlots();
                return true;
            }

            AssignSurface(surfaceBlocks[index], surfaceIndexes[index], ic, gc);
            return true;
        }

        void BackToScreenSlots()
        {
            ReleaseScreenMarker();
            view = MenuView.ScreenSlots;
            SelectedRow = screenSlotRow < 1 ? 1 : screenSlotRow;
        }

        void PaintScreenSlots(IniContext ic, GridContext gc)
        {
            Sprites spt = new Sprites(ic);
            spt.Add("Screens");
            int row = 1;
            AddRow(spt, ic, "LCD 1", ref row);
            AddRow(spt, ic, "LCD 2", ref row);
            AddRow(spt, ic, "Menu", ref row);
            AddRow(spt, ic, BackLabel, ref row);
            spt.KeepVisible(SelectedRow);
            spt.DrawTo(gc.LcdsMenu);
        }

        void PaintScreenSurfaces(IniContext ic, GridContext gc)
        {
            FillSurfaces(gc);
            Sprites spt = new Sprites(ic);
            spt.Add(ScreenSlotTitle(screenSlot));
            int row = 1;
            for (int i = 0; i < surfaceBlocks.Count; i++)
            {
                var block = surfaceBlocks[i];
                var name = block == null || block.CustomName == null ? "" : block.CustomName;
                AddRow(spt, ic, SurfaceLabel(name, surfaceIndexes[i]), ref row);
            }
            AddRow(spt, ic, BackLabel, ref row);
            spt.KeepVisible(SelectedRow);

            IMyTextSurface current = null;
            long blockId = 0;
            int surfaceIndex = -1, picked = SelectedRow - 1;
            if (picked >= 0 && picked < surfaceBlocks.Count)
            {
                var block = surfaceBlocks[picked];
                surfaceIndex = surfaceIndexes[picked];
                if (!Hlp.D(block))
                {
                    blockId = block.EntityId;
                    current = SurfaceAt(block, surfaceIndex);
                }
            }

            var moved = markedIndex != surfaceIndex || markedBlockId != blockId;
            var previous = markedSurface;
            markedSurface = current;
            markedBlockId = blockId;
            markedIndex = surfaceIndex;
            markGts = gc.GridTS;
            markSnap.Borrow(blockId, surfaceIndex, current, markGts);
            Sprites.SetMarked(current);
            if (moved && previous != null && previous != current)
                Sprites.RestoreUnmarked(previous);

            spt.DrawTo(gc.LcdsMenu);
            if (current != null)
                spt.DrawPlainMarker(current);
        }

        static string ScreenSlotTitle(ScreenSlot slot)
        {
            if (slot == ScreenSlot.Lcd2)
                return "LCD 2";
            if (slot == ScreenSlot.Menu)
                return "Menu";
            return "LCD 1";
        }

        static string SurfaceLabel(string name, int index)
        {
            var num = index.ToString();
            if (Hlp.E(name))
                return num;
            return name + " " + num;
        }

        void AssignSurface(IMyTerminalBlock block, int surfaceIndex, IniContext ic, GridContext gc)
        {
            if (Hlp.D(block) || ic == null || gc == null)
                return;

            var cockpit = block as IMyCockpit;
            if (cockpit != null)
            {
                if (!Hlp.E(ic.CockpitTag))
                    AppendTag(cockpit, ic.CockpitTag);
                gc.WriteCockpitSlot(cockpit, CockpitKey(screenSlot), surfaceIndex);
                ScreensChanged = true;
                return;
            }

            var panel = block as IMyTextPanel;
            if (panel == null)
                return;

            var tag = SlotTag(ic, screenSlot);
            if (Hlp.E(tag))
                return;
            StripTag(gc, panel.EntityId, tag);
            AppendTag(panel, tag);
            ScreensChanged = true;
        }

        // Program rebuilt the LCD lists. FS owns the picked block now, so its old snapshot must not be put back.
        public void ScreensReloaded()
        {
            ScreensChanged = false;
            markSnap.Drop();
        }

        static string CockpitKey(ScreenSlot slot)
        {
            if (slot == ScreenSlot.Lcd2)
                return CockpitSpriteIni.LCD2;
            if (slot == ScreenSlot.Menu)
                return CockpitSpriteIni.MENU;
            return CockpitSpriteIni.LCD1;
        }

        static string SlotTag(IniContext ic, ScreenSlot slot)
        {
            if (slot == ScreenSlot.Lcd2)
                return ic.Lcd2Tag;
            if (slot == ScreenSlot.Menu)
                return ic.LcdMenuTag;
            return ic.Lcd1Tag;
        }

        void StripTag(GridContext gc, long keepId, string tag)
        {
            if (gc.GridTS == null || gc.Me == null || Hlp.E(tag))
                return;

            tagScan.Clear();
            gc.GridTS.GetBlocksOfType(tagScan);
            for (int i = 0; i < tagScan.Count; i++)
            {
                var block = tagScan[i];
                if (Hlp.D(block) || block.EntityId == keepId)
                    continue;
                if (block is IMyCockpit)
                    continue;
                if (!block.IsSameConstructAs(gc.Me))
                    continue;
                RemoveTag(block, tag);
            }
        }

        static void AppendTag(IMyTerminalBlock block, string tag)
        {
            var name = block.CustomName ?? "";
            if (Hlp.Has(name, tag))
                return;
            if (name.Length == 0)
                block.CustomName = tag;
            else
                block.CustomName = name + " " + tag;
        }

        static void RemoveTag(IMyTerminalBlock block, string tag)
        {
            var name = block.CustomName ?? "";
            var changed = false;
            int at = name.IndexOf(tag, Hlp.OC);
            while (at >= 0)
            {
                int cut = at, len = tag.Length;
                if (cut > 0 && name[cut - 1] == ' ')
                {
                    cut--;
                    len++;
                }
                name = name.Remove(cut, len);
                changed = true;
                at = name.IndexOf(tag, Hlp.OC);
            }
            if (changed)
                block.CustomName = name;
        }

        void FillSurfaces(GridContext gc)
        {
            surfaceBlocks.Clear();
            surfaceIndexes.Clear();
            if (gc == null || gc.GridTS == null || gc.Me == null)
                return;

            providerScan.Clear();
            gc.GridTS.GetBlocksOfType<IMyTextSurfaceProvider>(providerScan);
            for (int i = 0; i < providerScan.Count; i++)
            {
                var block = providerScan[i];
                if (Hlp.D(block) || block == gc.Me || !block.IsSameConstructAs(gc.Me))
                    continue;
                var provider = block as IMyTextSurfaceProvider;
                if (provider == null)
                    continue;
                for (int s = 0; s < provider.SurfaceCount; s++)
                {
                    if (provider.GetSurface(s) == null)
                        continue;
                    surfaceBlocks.Add(block);
                    surfaceIndexes.Add(s);
                }
            }
        }

        static IMyTextSurface SurfaceAt(IMyTerminalBlock block, int surfaceIndex)
        {
            var provider = block as IMyTextSurfaceProvider;
            if (provider == null || surfaceIndex < 0 || surfaceIndex >= provider.SurfaceCount)
                return null;
            return provider.GetSurface(surfaceIndex);
        }
    }
}
