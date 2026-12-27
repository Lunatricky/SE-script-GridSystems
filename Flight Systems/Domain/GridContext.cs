using Sandbox.ModAPI.Ingame;
using Sandbox.ModAPI.Interfaces;
using SpaceEngineers.Game.ModAPI.Ingame;
using System;
using System.Collections.Generic;
using System.Text;
using VRage.Game;
using VRage.Game.ModAPI.Ingame.Utilities;
using VRage.Game.GUI.TextPanel;
using VRageMath;

namespace IngameScript
{
    public class GridContext
    {
        // While text panels are on, reload must not put a painted surface back on script.
        public static bool PaintAsText;

        IMyGridTerminalSystem gridTS;
        IMyProgrammableBlock me;

        string gridName,
            ignoreTag,
            lcd1Tag,
            lcd2Tag,
            lcdMenuTag,
            cockpitTag,
            backupTag;
        bool useBackup;

        Dictionary<long, CockpitSpriteIni> cockpitSpriteInis = new Dictionary<long, CockpitSpriteIni>();
        bool cockpitIniChanged;
        public SurfaceSnap Snaps;

        StringBuilder errorMessage;

        double gridHeight,
            gridLength;

        IMyRemoteControl controller;
        IMyBatteryBlock backupBattery;

        ShipType shipType;

        List<IMyFunctionalBlock> controlledBlocks = new List<IMyFunctionalBlock>(),
            controlledToolBlocks = new List<IMyFunctionalBlock>();
        List<IMyShipConnector> connectors = new List<IMyShipConnector>();
        List<IMyLandingGear> gears = new List<IMyLandingGear>();
        List<IMyGasTank> tanks = new List<IMyGasTank>(),
            h2Tanks = new List<IMyGasTank>();
        List<IMyBatteryBlock> batteries = new List<IMyBatteryBlock>();
        List<IMyRadioAntenna> antennas = new List<IMyRadioAntenna>();
        List<IMyShipController> controllers = new List<IMyShipController>(),
            cockpits = new List<IMyShipController>();

        List<IMyThrust> thrusters = new List<IMyThrust>(),
            breakingThrusters = new List<IMyThrust>(),
            forwardThrusters = new List<IMyThrust>(),
            upwardThrusters = new List<IMyThrust>(),
            ionThrusters = new List<IMyThrust>(),
            atmoThrusters = new List<IMyThrust>(),
            hydroThrusters = new List<IMyThrust>();

        List<IMyGyro> gyros = new List<IMyGyro>();
        List<IMyCameraBlock> cameras = new List<IMyCameraBlock>();
        List<long> ownGridIds = new List<long>();
        IMyCameraBlock rayCamera;



        List<IMyTextSurface> lcds1 = new List<IMyTextSurface>(),
            lcds2 = new List<IMyTextSurface>(),
            lcdsMenu = new List<IMyTextSurface>();
        // PB second surface, bars only. Null when the PB is tagged for LCD 1, LCD 2 or the menu.
        public IMyTextSurface PbBars;
        IniContext screenIni;
        bool sawMenuColor,
            sawLcd1Color;
        Color menuFont,
            menuBack,
            lcd1Font,
            lcd1Back;

        List<IMyTextSurface> surfaces = new List<IMyTextSurface>();

        public GridContext(IMyGridTerminalSystem grid, IMyProgrammableBlock me)
        {
            errorMessage = new StringBuilder();
            GridTS = grid;
            Me = me;
            IsLG = Me.CubeGrid.GridSizeEnum == MyCubeSize.Large;
            var tempGridName = Me.CubeGrid.CustomName;
            if (!Hlp.W(tempGridName) && !tempGridName.Contains(" Grid "))
                GridName = tempGridName;
            else GridName = "temp";
        }

        public void Setup(IniContext ic)
        {
            screenIni = ic;
            var blocks = new List<IMyTerminalBlock>();

            Controllers.Clear();
            Cockpits.Clear();
            Controller = null;
            ErrorMessage.Clear();

            Thrusters.Clear();
            ionThrusters.Clear();
            atmoThrusters.Clear();
            hydroThrusters.Clear();
            Gyros.Clear();
            Gears.Clear();
            cameras.Clear();
            ownGridIds.Clear();
            rayCamera = null;

            Antennas.Clear();

            ignoreTag = ic.IgnoreTag;
            lcd1Tag = ic.Lcd1Tag;
            lcd2Tag = ic.Lcd2Tag;
            lcdMenuTag = ic.LcdMenuTag;
            cockpitTag = ic.CockpitTag;
            backupTag = ic.BackupBatteryTag;
            useBackup = ic.UseBackupBattery;

            GetSameConstructBlocks(blocks, ignoreTag);

            foreach (var block in blocks)
            {
                RememberGrid(block.CubeGrid.EntityId);

                if (IsBlockType<IMyRemoteControl>(block) != null)
                {
                    var remote = (IMyRemoteControl)block;
                    remote.SetValueBool("ControlThrusters", true);
                    remote.SetValueBool("MainCockpit", false);
                    var remoteName = remote.CustomName;
                    if (Controller == null && remoteName != null && remoteName.IndexOf(ic.ControllerTag, Hlp.OC) >= 0)
                        Controller = remote;
                    Controllers.Add(remote);
                }
                else if (IsBlockType<IMyCockpit>(block) != null)
                {
                    var cockpit = (IMyCockpit)block;
                    if (cockpit.CanControlShip)
                    {
                        cockpit.SetValueBool("ControlThrusters", true);
                        cockpit.SetValueBool("MainCockpit", false);
                        Cockpits.Add(cockpit);
                        Controllers.Add(cockpit);
                    }
                }
                else if (IsBlockType<IMyThrust>(block) != null)
                {
                    if (block.CubeGrid != Me.CubeGrid) continue;
                    Add(Thrusters, block); 
                    
                    var subtypeName = block.BlockDefinition.SubtypeName.ToLower();
                    if (subtypeName.Contains("ion")) Add(ionThrusters, block);
                    else if (subtypeName.Contains("atmo")) Add(atmoThrusters, block);
                    else if (subtypeName.Contains("hydro")) Add(hydroThrusters, block);
                }
                else if (IsBlockType<IMyGyro>(block) != null)
                {
                    if (block.CubeGrid != Me.CubeGrid) continue;
                    Add(Gyros, block);
                }
                else if (IsBlockType<IMyLandingGear>(block) != null)
                    Add(Gears, block);
                else if (IsBlockType<IMyCameraBlock>(block) != null)
                    cameras.Add((IMyCameraBlock)block);
                // Main grid, terminal-visible only: subgrid and hidden missile antennas are never touched.
                else if (ic.ControlAntennas && block is IMyRadioAntenna && block.CubeGrid == Me.CubeGrid && block.ShowInTerminal)
                {
                    var antenna = (IMyRadioAntenna)block;
                    Antennas.Add(antenna);
                    if (Hlp.E(antenna.HudText)) antenna.HudText = GridName;
                }
            }

            if (Controller == null)
            {
                foreach (IMyTerminalBlock c in Controllers)
                {
                    if (IsBlockType<IMyRemoteControl>(c) != null)
                    {
                        Controller = (IMyRemoteControl)c;
                        break;
                    }
                }
            }

            if (Controller == null)
            {
                ControllerErrorMessage();
                return;
            }

            if (AtmoThrusters.Count + HydroThrusters.Count + IonThrusters.Count == 0)
            {
                ThrusterErrorMessage();
                return;
            }
            else if (HydroThrusters.Count + IonThrusters.Count == 0) ShipType = ShipType.Atmo;
            else if (AtmoThrusters.Count + HydroThrusters.Count == 0) ShipType = ShipType.Space;
            else ShipType = ShipType.Interplanetary;

            var tempGridName = Me.CubeGrid.CustomName;
            if (!Hlp.W(tempGridName) && !tempGridName.Contains(" Grid "))
                GridName = tempGridName;
            else GridName = ShipType.ToString();

            ReloadGridHeight();
            if (Thrusters.Count > 0) ReloadThrusters();
            RememberGrid(Me.CubeGrid.EntityId);
            PickRayCamera(ic.RayCameraTag);
        }

        void RememberGrid(long id)
        {
            for (int i = 0; i < ownGridIds.Count; i++)
            {
                if (ownGridIds[i] == id)
                    return;
            }
            ownGridIds.Add(id);
        }

        void PickRayCamera(string tag)
        {
            rayCamera = null;
            IMyCameraBlock forward = null;
            for (int i = 0; i < cameras.Count; i++)
            {
                var cam = cameras[i];
                if (Hlp.D(cam))
                    continue;

                var name = cam.CustomName ?? "";
                if (!Hlp.E(tag) && Hlp.Has(name, tag))
                {
                    rayCamera = cam;
                    break;
                }

                if (forward == null && Controller != null && cam.Orientation.Forward == Controller.Orientation.Forward)
                    forward = cam;
            }

            if (rayCamera == null)
                rayCamera = forward;
            if (rayCamera != null)
                rayCamera.Enabled = true;
        }

        // Same ray tag. Already facing gravity, within RaycastConeLimit radians. Do not aim the forward camera.
        public IMyCameraBlock FindDownCamera(string tag, Vector3D gravity)
        {
            if (Hlp.E(tag) || gravity.LengthSquared() < 1e-6)
                return null;

            var down = Hlp.N(gravity);
            for (int i = 0; i < cameras.Count; i++)
            {
                var cam = cameras[i];
                if (Hlp.D(cam) || !cam.Enabled || !cam.IsFunctional)
                    continue;
                var name = cam.CustomName ?? "";
                if (!Hlp.Has(name, tag))
                    continue;
                if (cam.WorldMatrix.Forward.Dot(down) + 1e-3 >= Math.Cos(cam.RaycastConeLimit))
                    return cam;
            }
            return null;
        }

        public bool IsOwnGrid(long entityId)
        {
            for (int i = 0; i < ownGridIds.Count; i++)
            {
                if (ownGridIds[i] == entityId)
                    return true;
            }
            return false;
        }

        private void ControllerErrorMessage()
        {
            ErrorMessage.AppendLine(Hlp.Sep);
            ErrorMessage.AppendLine("No Remote Control block found!");
            ErrorMessage.AppendLine("Place a RC on the grid facing forward, or name a RC with Reference in it's name,");
            ErrorMessage.AppendLine("facing forward, in case you need RCs in different directions.");
            ErrorMessage.AppendLine(Hlp.Sep);
        }

        private void ThrusterErrorMessage()
        {
            ErrorMessage.AppendLine(Hlp.Sep);
            ErrorMessage.AppendLine("No Thruster blocks found!");
            ErrorMessage.AppendLine("Place Thrusters on the grid.");
            ErrorMessage.AppendLine(Hlp.Sep);
        }

        private T IsBlockType<T>(IMyTerminalBlock block) where T : class
        {
            return block is T ? (T) block: null;
        }

        private void Add<T>(List<T>blocks, IMyTerminalBlock block)
        {
            blocks.Add((T)block);
        }

        void ReloadGridHeight()
        {
            var up = Base6Directions.GetIntVector(Controller.Orientation.Up);
            var size = Me.CubeGrid.Max - Me.CubeGrid.Min + Vector3I.One;
            int blocks = Math.Abs(size.X * up.X + size.Y * up.Y + size.Z * up.Z);
            GridHeight = blocks * Me.CubeGrid.GridSize;

            var gravity = Controller.GetNaturalGravity();
            if (gravity.LengthSquared() < 1e-6)
            {
                GridLength = 0;
                return;
            }

            // Length along forward, once per grid reload. Tick clearance must not rebuild the box.
            var fwd = Base6Directions.GetIntVector(Controller.Orientation.Forward);
            GridLength = Math.Abs(size.X * fwd.X + size.Y * fwd.Y + size.Z * fwd.Z) * Me.CubeGrid.GridSize;
        }

        void ReloadThrusters()
        {
            ForwardThrusters.Clear();
            BreakingThrusters.Clear();
            UpwardThrusters.Clear();

            foreach (var thruster in Thrusters)
            {
                // Thrusters that push the ship forward
                if (thruster.Orientation.Forward == Base6Directions.GetOppositeDirection(Controller.Orientation.Forward))
                    ForwardThrusters.Add(thruster);

                // Thrusters that push the ship backward
                else if (thruster.Orientation.Forward == Controller.Orientation.Forward)
                    BreakingThrusters.Add(thruster);

                // Thrusters that push the ship upwards
                else if (thruster.Orientation.Forward == Base6Directions.GetOppositeDirection(Controller.Orientation.Up))
                    UpwardThrusters.Add(thruster);
            }
        }

        List<IMyTerminalBlock> lcdProviders = new List<IMyTerminalBlock>();

        void FetchLcdProviders()
        {
            lcdProviders.Clear();
            foreach (var b in All) if (b is IMyTextSurfaceProvider) lcdProviders.Add(b);

            foreach (var block in lcdProviders)
            {
                var panel = block as IMyTextPanel;
                if (panel != null && !panel.Enabled)
                    panel.Enabled = true;
            }
        }

        public bool SyncTaggedCockpitIni()
        {
            cockpitIniChanged = false;
            FetchLcdProviders();

            var seenCockpits = new List<long>();
            foreach (var block in lcdProviders)
            {
                var cockpit = block as IMyCockpit;
                if (cockpit == null)
                    continue;

                var name = block.CustomName ?? "";
                if (Hlp.E(cockpitTag) || !Hlp.Has(name, cockpitTag))
                    continue;

                seenCockpits.Add(cockpit.EntityId);
                cockpitIniChanged |= GetCockpitSpriteIni(cockpit).Sync(cockpit);
            }

            PruneCockpitSpriteInis(seenCockpits);
            return cockpitIniChanged;
        }

        public GridContext ReloadLCDs()
        {
            Lcds1.Clear();
            Lcds2.Clear();
            lcdsMenu.Clear();
            sawMenuColor = false;
            sawLcd1Color = false;
            cockpitIniChanged = false;

            FetchLcdProviders();

            var seenCockpits = new List<long>();

            foreach (var block in lcdProviders)
            {
                var provider = (IMyTextSurfaceProvider)block;
                var name = block.CustomName ?? "";

                var cockpit = block as IMyCockpit;
                if (cockpit != null)
                {
                    if (!Hlp.E(cockpitTag) && Hlp.Has(name, cockpitTag))
                    {
                        seenCockpits.Add(cockpit.EntityId);
                        BindTaggedCockpit(cockpit);
                    }
                    continue;
                }

                var tagged1 = !Hlp.E(lcd1Tag) && Hlp.Has(name, lcd1Tag);
                var tagged2 = !Hlp.E(lcd2Tag) && Hlp.Has(name, lcd2Tag);
                var taggedS = !Hlp.E(lcdMenuTag) && Hlp.Has(name, lcdMenuTag);

                if (tagged1 || tagged2 || taggedS)
                {
                    if (tagged1) AddAllSurfaces(provider, Lcds1, true);
                    if (tagged2) AddAllSurfaces(provider, Lcds2, true);
                    if (taggedS) AddAllSurfaces(provider, lcdsMenu, true);
                }
            }

            PruneCockpitSpriteInis(seenCockpits);

            lcdsMenu.Add(Me.GetSurface(0));

            PbBars = null;
            var meName = Me.CustomName ?? "";
            if (Me.SurfaceCount > 1 && !((!Hlp.E(lcd1Tag) && Hlp.Has(meName, lcd1Tag)) || (!Hlp.E(lcd2Tag) && Hlp.Has(meName, lcd2Tag)) || (!Hlp.E(lcdMenuTag) && Hlp.Has(meName, lcdMenuTag))))
                PbBars = SetupSurface(Me.GetSurface(1));

            if (screenIni != null)
            {
                if (sawMenuColor)
                    screenIni.SeedScreenColors(menuFont, menuBack);
                else if (sawLcd1Color)
                    screenIni.SeedScreenColors(lcd1Font, lcd1Back);
            }

            CleanSurfaces(Lcds1);
            CleanSurfaces(Lcds2);
            CleanSurfaces(lcdsMenu);
            return this;
        }

        // Menu on the occupied seat only. Menu=: missing key = -1 auto (surface 0 while open),
        // n = that surface while open, empty = never on this seat. Replaces lcdsMenu for this
        // session when the seat is used (ReloadLCDs restores tags / PB screen).
        public bool BindOccupiedMenuSeat(IMyShipController seat)
        {
            var sp = seat as IMyTextSurfaceProvider;
            if (seat == null || sp == null || sp.SurfaceCount <= 0)
            {
                ReleaseBorrowed();
                if (lcdsMenu.Count == 0)
                    lcdsMenu.Add(Me.GetSurface(0));
                return false;
            }

            int menuVal = CockpitSpriteIni.ReadMenuSlot(Hlp.Cd(seat), sp.SurfaceCount);
            if (menuVal == -2)
            {
                ReleaseBorrowed();
                if (lcdsMenu.Count == 0)
                    lcdsMenu.Add(Me.GetSurface(0));
                CleanSurfaces(lcdsMenu);
                return lcdsMenu.Count > 0;
            }

            int slot = menuVal == -1 ? 0 : menuVal;
            var surface = (slot >= 0 && slot < sp.SurfaceCount) ? sp.GetSurface(slot) : null;
            if (surface == null)
            {
                ReleaseBorrowed();
                if (lcdsMenu.Count == 0)
                    lcdsMenu.Add(Me.GetSurface(0));
                return false;
            }

            if (Snaps != null)
                Snaps.Borrow(seat.EntityId, slot, surface, GridTS);

            lcdsMenu.Clear();
            AddSurface(sp, slot, lcdsMenu, true);
            if (lcdsMenu.Count == 0)
                lcdsMenu.Add(surface);
            // The PB's large screen mirrors the seated menu. It stays an FS screen: not borrowed, not set up as a seat surface.
            var pbScreen = Me != null ? Me.GetSurface(0) : null;
            if (pbScreen != null && !lcdsMenu.Contains(pbScreen))
                lcdsMenu.Add(pbScreen);
            CleanSurfaces(lcdsMenu);
            return lcdsMenu.Count > 0;
        }

        public void ReleaseBorrowed()
        {
            if (Snaps != null)
                Snaps.ReleaseAll(GridTS);
        }

        public void WriteCockpitSlot(IMyCockpit cockpit, string key, int index)
        {
            if (Hlp.D(cockpit))
                return;
            GetCockpitSpriteIni(cockpit).WriteSlot(cockpit, key, index);
        }

        CockpitSpriteIni GetCockpitSpriteIni(IMyCockpit cockpit)
        {
            CockpitSpriteIni cfg;
            if (!cockpitSpriteInis.TryGetValue(cockpit.EntityId, out cfg) || cfg == null)
            {
                cfg = new CockpitSpriteIni();
                cockpitSpriteInis[cockpit.EntityId] = cfg;
            }
            return cfg;
        }

        void BindTaggedCockpit(IMyCockpit cockpit)
        {
            CockpitSpriteIni cfg = GetCockpitSpriteIni(cockpit);
            cockpitIniChanged |= cfg.Sync(cockpit);

            int surfaceCount = cockpit.SurfaceCount, index;
            if (CockpitSpriteIni.TryParseSlot(cfg.Lcd1, surfaceCount, out index))
                AddSurface(cockpit, index, Lcds1, true);
            if (CockpitSpriteIni.TryParseSlot(cfg.Lcd2, surfaceCount, out index))
                AddSurface(cockpit, index, Lcds2, true);
            if (CockpitSpriteIni.TryParseSlot(cfg.LcdMenu, surfaceCount, out index))
                AddSurface(cockpit, index, lcdsMenu, true);
        }

        void PruneCockpitSpriteInis(List<long> seen)
        {
            if (cockpitSpriteInis.Count == seen.Count)
                return;

            var remove = new List<long>();
            foreach (var kv in cockpitSpriteInis)
            {
                if (!seen.Contains(kv.Key))
                    remove.Add(kv.Key);
            }

            for (int i = 0; i < remove.Count; i++)
                cockpitSpriteInis.Remove(remove[i]);
        }

        public GridContext PaintAllScreens(IniContext ic)
        {
            var providers = new List<IMyTextSurfaceProvider>();
            foreach (var b in All) if (b is IMyTextSurfaceProvider) providers.Add((IMyTextSurfaceProvider)b);

            foreach (var provider in providers)
            {
                var block = (IMyTerminalBlock)provider;
                string name = block.CustomName ?? "", data = Hlp.Cd(block);
                if (!Hlp.E(ignoreTag) && (Hlp.Has(name, ignoreTag) || Hlp.Has(data, ignoreTag)) && block != Me)
                    continue;

                var panel = block as IMyTextPanel;
                if (panel != null && !panel.Enabled)
                    panel.Enabled = true;
                for (int i = 0; i < provider.SurfaceCount; i++)
                {
                    var s = provider.GetSurface(i);
                    if (s == null) continue;
                    PaintLCD(s, ic);
                }
            }
            return this;
        }

        static void PaintLCD(IMyTextSurface s, IniContext ic)
        {
            var n = s.Name ?? "";
            var bg = (ic.TransparentLCD && n.ToLower().Contains("transparent"))
                ? Color.Black
                : ic.LcdBackgroundColor;
            var fg = ic.LcdFontColor;

            // Do not toggle ContentType: TEXT→SCRIPT→restore blanks cockpit/PB sprite surfaces.
            if (s.BackgroundColor != bg) s.BackgroundColor = bg;
            if (s.FontColor != fg) s.FontColor = fg;
            if (s.ScriptBackgroundColor != bg) s.ScriptBackgroundColor = bg;
            if (s.ScriptForegroundColor != fg) s.ScriptForegroundColor = fg;
        }

        void AddAllSurfaces(IMyTextSurfaceProvider provider, List<IMyTextSurface> dest, bool setupSurface)
        {
            for (int i = 0; i < provider.SurfaceCount; i++)
                AddSurface(provider, i, dest, setupSurface);
        }

        void AddSurface(IMyTextSurfaceProvider provider, int index, List<IMyTextSurface> dest, bool setupSurface)
        {
            var surface = provider.GetSurface(index);
            if (surface == null) return;

            if (screenIni != null && screenIni.NeedsColorSeed)
            {
                if (dest == lcdsMenu && !sawMenuColor)
                {
                    menuFont = surface.FontColor;
                    menuBack = surface.BackgroundColor;
                    sawMenuColor = true;
                }
                else if (dest == lcds1 && !sawLcd1Color)
                {
                    lcd1Font = surface.FontColor;
                    lcd1Back = surface.BackgroundColor;
                    sawLcd1Color = true;
                }
            }

            if (setupSurface) SetupSurface(surface);
            dest.Add(surface);
        }

        static IMyTextSurface SetupSurface(IMyTextSurface surface, float fontSize = 1.7f)
        {
            if (PaintAsText)
            {
                if (surface.ContentType != ContentType.TEXT_AND_IMAGE)
                    surface.ContentType = ContentType.TEXT_AND_IMAGE;
                return surface;
            }

            if (surface.ContentType != ContentType.SCRIPT) surface.ContentType = ContentType.SCRIPT;
            if (surface.Script != "") surface.Script = "";
            if (surface.Font != "DEBUG") surface.Font = "DEBUG";
            if (surface.FontSize != fontSize) surface.FontSize = fontSize;
            if (surface.Alignment != TextAlignment.LEFT) surface.Alignment = TextAlignment.LEFT;
            return surface;
        }

        public GridContext ReloadConnectors()
        {
            // Connectors, Tanks & Batteries (own construct only)
            GetSameConstructBlocks(Connectors, ignoreTag);
            SetConnectors();

            return this;
        }

        public GridContext ReloadH2Tanks()
        {
            GetSameConstructBlocks(Tanks, ignoreTag);
            H2Tanks.Clear();

            foreach (var tank in Tanks)
            {
                if (IsHydrogenTank(tank))
                    H2Tanks.Add(tank);
            }
            return this;
        }

        public GridContext ReloadBatteries()
        {
            GetSameConstructBlocks(Batteries, ignoreTag);

            // Backup Battery. Off in the ini: no backup, every battery is a main.
            if (!useBackup)
            {
                BackupBattery = null;
                return this;
            }

            if (Hlp.D(BackupBattery))
            {
                foreach (var battery in Batteries)
                {
                    if (!Hlp.D(battery) && battery.CustomName.ToLower().Contains(backupTag.ToLower()))
                    {
                        BackupBattery = battery;
                        break;
                    }
                }
            }

            if ((Hlp.D(BackupBattery)) && Batteries.Count > 1)
            { 
                foreach (var battery in Batteries)
                {
                    if (Me.CubeGrid == battery.CubeGrid)
                    {
                        BackupBattery = battery;
                        BackupBattery.CustomName = BackupBattery.CustomName + " " + backupTag;
                        break;
                    }
                }
            }

            // The reload refills Batteries each time. The backup never counts as a main.
            Batteries.Remove(BackupBattery);
            return this;
        }

        public GridContext ReloadControlledBlocks(string dockGroupTag, string overrideBlockTag = "")
        {
            ControlledBlocks.Clear();

            var group = GridTS.GetBlockGroupWithName(dockGroupTag);
            if (group != null)
            {
                var blocksGroup = new List<IMyFunctionalBlock>();
                // A group name is network wide. Docked, the host can have a group with the same name.
                group.GetBlocksOfType(blocksGroup, x => x.IsSameConstructAs(Me));
                ControlledBlocks.AddList(blocksGroup);
                return this;
            }

            // One scan for every controlled type and the override tag, then a type check per block.
            ControlledToolBlocks.Clear();
            var all = new List<IMyFunctionalBlock>();
            GetSameConstructBlocks(all);
            foreach (var b in all)
            {
                if (b == Me)
                    continue;

                var name = b.CustomName;
                var data = b.CustomData;
                bool ok = !Hlp.Has(name, ignoreTag) && !Hlp.Has(data, ignoreTag) && !Hlp.Has(name, lcdMenuTag),
                    tool = b is IMyShipToolBase,
                    ov = !data.Contains("Flight Systems") && (Hlp.Has(name, overrideBlockTag) || Hlp.Has(data, overrideBlockTag));
                if (ok && tool)
                    ControlledToolBlocks.Add(b);
                if (ov || ok && !tool && (b is IMyThrust || b is IMyMechanicalConnectionBlock || b is IMyReflectorLight
                    || b is IMySearchlight || b is IMySensorBlock || b is IMyLaserAntenna || b is IMyRadioAntenna
                    || b is IMyBeacon || b is IMyOreDetector || b is IMyTextPanel || b is IMyEmotionControllerBlock
                    || b is IMyProgrammableBlock))
                    ControlledBlocks.Add(b);
            }

            return this;
        }
        void SetConnectors()
        {
            foreach (var connector in Connectors)
            {
                connector.IsParkingEnabled = false;
                connector.PullStrength = 0.00005f;
            }
        }

        bool IsHydrogenTank(IMyGasTank tank)
        {
            return tank.BlockDefinition.SubtypeName
                .IndexOf("Hydrogen", Hlp.OC) >= 0;
        }

        public ShipType ShipType
        {
            get
            {
                return shipType;
            }

            set
            {
                shipType = value;
            }
        }

        public IMyGridTerminalSystem GridTS
        {
            get
            {
                return gridTS;
            }

            set
            {
                gridTS = value;
            }
        }

        public IMyProgrammableBlock Me
        {
            get
            {
                return me;
            }

            set
            {
                me = value;
            }
        }

        public bool IsLG { get; }

        public string GridName
        {
            get
            {
                return gridName;
            }

            set
            {
                gridName = value;
            }
        }

        public double GridHeight
        {
            get
            {
                return gridHeight;
            }

            set
            {
                gridHeight = value;
            }
        }

        public double GridLength
        {
            get
            {
                return gridLength;
            }

            set
            {
                gridLength = value;
            }
        }

        public IMyRemoteControl Controller
        {
            get
            {
                return controller;
            }

            set
            {
                controller = value;
            }
        }

        IMyBatteryBlock BackupBattery
        {
            get
            {
                return backupBattery;
            }

            set
            {
                backupBattery = value;
            }
        }

        List<IMyFunctionalBlock> ControlledBlocks => controlledBlocks;
        List<IMyFunctionalBlock> ControlledToolBlocks => controlledToolBlocks;
        public List<IMyShipConnector> Connectors => connectors;
        List<IMyGasTank> Tanks => tanks;
        public List<IMyGasTank> H2Tanks => h2Tanks;
        public List<IMyBatteryBlock> Batteries => batteries;
        public List<IMyRadioAntenna> Antennas => antennas;
        public List<IMyShipController> Controllers => controllers;
        public List<IMyShipController> Cockpits => cockpits;
        public List<IMyThrust> Thrusters => thrusters;
        public List<IMyThrust> BreakingThrusters => breakingThrusters;
        public List<IMyThrust> ForwardThrusters => forwardThrusters;
        public List<IMyThrust> UpwardThrusters => upwardThrusters;
        List<IMyThrust> IonThrusters => ionThrusters;
        List<IMyThrust> AtmoThrusters => atmoThrusters;
        List<IMyThrust> HydroThrusters => hydroThrusters;
        public List<IMyGyro> Gyros => gyros;
        public List<IMyLandingGear> Gears => gears;
        public IMyCameraBlock RayCamera => rayCamera;
        public List<IMyTextSurface> Lcds1 => lcds1;
        public List<IMyTextSurface> Lcds2 => lcds2;
        public List<IMyTextSurface> LcdsMenu => lcdsMenu;
        public StringBuilder ErrorMessage => errorMessage;

        // Same-construct blocks from the last Scan. Every reload phase reads this list instead of the grid terminal system.
        public List<IMyTerminalBlock> All = new List<IMyTerminalBlock>();
        List<IMyTerminalBlock> raw = new List<IMyTerminalBlock>();
        int si = -1;

        // One scan with no filter delegate, then a construct check per block under an instruction cap.
        // Docked to a carrier the network holds thousands of blocks, so this spans ticks. True when done.
        public bool Scan(IMyGridProgramRuntimeInfo rt)
        {
            if (si < 0)
            {
                raw.Clear();
                All.Clear();
                GridTS.GetBlocksOfType(raw);
                si = 0;
            }
            for (; si < raw.Count; si++)
            {
                if (rt.CurrentInstructionCount > 30000)
                    return false;
                if (raw[si].IsSameConstructAs(Me))
                    All.Add(raw[si]);
            }
            si = -1;
            raw.Clear();
            return true;
        }

        // own: this grid only, not subgrids.
        public void GetSameConstructBlocks<T>(List<T> list, string __ignoreTag = "", bool own = false) where T : class, IMyTerminalBlock
        {
            list.Clear();
            foreach (var b in All)
            {
                var t = b as T;
                if (t != null && !b.Closed && (!own || b.CubeGrid == Me.CubeGrid)
                    && (Hlp.E(__ignoreTag) || !Hlp.Has(b.CustomName, __ignoreTag) && !Hlp.Has(b.CustomData, __ignoreTag)))
                    list.Add(t);
            }
        }


        public bool IsAnyConnectorConnected()
        {
            foreach (var connector in Connectors)
            {
                if (connector.Status == MyShipConnectorStatus.Connected)
                    return true;
            }
            return false;
        }

        public void SetBlocks(bool enabled, out bool isDockMode)
        {
            //Always turn tools OFF when dock/undock
            ControlledToolBlocks.ForEach(b => { if (b.Enabled) b.Enabled = false; });

            //Toggle other blocks when dock/undock
            ControlledBlocks.ForEach(b => { if (b.Enabled != enabled) b.Enabled = enabled; });

            isDockMode = !enabled;
        }
        public void KillThrusters(List<IMyThrust> thrusters) => thrusters.ForEach(b => b.Enabled = false);
        public void ResetThrusters(List<IMyThrust> thrusters)
        {
            for (int i = 0; i < thrusters.Count; i++)
            {
                var t = thrusters[i];
                if (Hlp.D(t))
                    continue;
                t.ThrustOverridePercentage = 0f;
                t.Enabled = true;
            }
        }

        public void ResetGyros()
        {
            foreach (var g in gyros)
            {
                g.Pitch = 0f;
                g.Yaw = 0f;
                g.Roll = 0f;
                g.GyroOverride = false;
                g.Enabled = true;
            }
        }

        public void StockpileTanks(bool stockpile)
        {
            foreach (var tank in Tanks)
            {
                if (tank != null && tank.IsFunctional)
                    tank.Stockpile = stockpile;
            }
        }

        public void ChargeBatteries()
        {
            if (BackupBattery != null)
            {
                if (!BackupBattery.Enabled) BackupBattery.Enabled = true;
                BackupBattery.ChargeMode = ChargeMode.Auto;
                foreach (var battery in Batteries) battery.ChargeMode = ChargeMode.Recharge;
            }
        }

        public void AutoBatteries()
        {
            if (BackupBattery != null)
            {
                if (!BackupBattery.Enabled) BackupBattery.Enabled = true;
                BackupBattery.ChargeMode = ChargeMode.Recharge;
            }

            foreach (var battery in Batteries)
                battery.ChargeMode = ChargeMode.Auto;
        }
        public void GearDockBatteries()
        {
            // Gear lock with no connected connector: backup stays off as a reserve the player can turn on by hand.
            // Auto mode so it can supply power once the player enables it.
            if (BackupBattery != null)
            {
                if (BackupBattery.Enabled) BackupBattery.Enabled = false;
                if (BackupBattery.ChargeMode != ChargeMode.Auto) BackupBattery.ChargeMode = ChargeMode.Auto;
            }

            foreach (var battery in Batteries)
                battery.ChargeMode = ChargeMode.Auto;
        }
        void CleanSurfaces(List<IMyTextSurface> lcds)
        {
            if (PaintAsText)
                return;

            foreach (var lcd in lcds)
            {
                if (lcd.ContentType != ContentType.SCRIPT) lcd.ContentType = ContentType.SCRIPT;
                if (lcd.Script != "") lcd.Script = "";
            }
        }
    }
}
