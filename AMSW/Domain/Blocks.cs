using System;
using System.Collections.Generic;
using Sandbox.ModAPI.Ingame;
using SpaceEngineers.Game.ModAPI.Ingame;
using VRage.Game;
using VRage.Game.ModAPI.Ingame;
using VRageMath;

namespace IngameScript
{
    sealed class WorkerBlocks
    {
        readonly List<IMyTerminalBlock> _scanBuf = new List<IMyTerminalBlock>(128);
        readonly List<IMyShipController> _allCtrls = new List<IMyShipController>(8);
        readonly List<IMyShipController> _filtCtrls = new List<IMyShipController>(8);
        readonly List<IMyShipDrill> _allDrills = new List<IMyShipDrill>(16);
        readonly List<IMyCargoContainer> _allCargo = new List<IMyCargoContainer>(16);
        readonly List<IMyShipConnector> _allConns = new List<IMyShipConnector>(8);
        readonly List<IMyShipConnector> _nonEjectConns = new List<IMyShipConnector>(8);
        readonly List<IMyShipConnector> _dockCandidates = new List<IMyShipConnector>(8);
        readonly List<IMySensorBlock> _allSensors = new List<IMySensorBlock>(4);
        readonly List<IMySensorBlock> _filtSensors = new List<IMySensorBlock>(4);
        readonly List<MyInventoryItemFilter> _filterBuf = new List<MyInventoryItemFilter>(16);

        public IMyShipController Controller;
        public IMyShipConnector DockConnector;
        public IMySensorBlock AvoidSensor;
        public IMyBatteryBlock BackupBattery;
        public IMyRadioAntenna Antenna;
        public long SavedDockConnId;
        public double MinerRadius = 4.0;
        public double SensorNoseOffset = 2.0;
        public double SensorDrillTipOffset = 2.0;

        public readonly List<IMyShipDrill> Drills = new List<IMyShipDrill>(16);
        // Drill-array geometric center in controller-local axes: X=Right, Y=Up, Z=Forward
        public Vector3D DrillCenterLocal;
        public readonly List<IMyCargoContainer> Cargo = new List<IMyCargoContainer>(16);
        public readonly List<IMyShipConnector> EjectConnectors = new List<IMyShipConnector>(4);
        public readonly List<IMyConveyorSorter> StoneSorters = new List<IMyConveyorSorter>(4);
        public readonly List<IMyThrust> Thrusters = new List<IMyThrust>(32);
        public readonly List<IMyGyro> Gyros = new List<IMyGyro>(8);
        public readonly List<IMyBatteryBlock> Batteries = new List<IMyBatteryBlock>(8);
        public readonly List<IMyGasTank> H2Tanks = new List<IMyGasTank>(8);
        public readonly List<IMyGasTank> AllGasTanks = new List<IMyGasTank>(8);
        public readonly List<IMyTextPanel> Lcds = new List<IMyTextPanel>(4);
        public readonly List<IMyFunctionalBlock> DockedOffBlocks = new List<IMyFunctionalBlock>(64);
        public readonly List<IMyShipToolBase> DockedToolBlocks = new List<IMyShipToolBase>(16);

        public struct SensorSubBox
        {
            public double MinX;
            public double MaxX;
            public double MinY;
            public double MaxY;
        }

        public double AutoShaftSpacing = 3.2;
        public double AutoSpacingX = 3.2;
        public double AutoSpacingY = 3.2;
        // Full hull size projected onto the controller's Right/Up, reported to the mother for active-miner separation.
        public double HullW = 3.2;
        public double HullH = 3.2;
        // How far the full hull (subgrids included) reaches from the drill center: left, right, down, up (controller axes).
        public double HullLeft, HullRight, HullDown, HullUp;
        // Offset of every other shaft row (sideways) / column (vertically) that covers strips the drill head leaves uncut.
        public double RowShiftX, ColShiftY;
        // Drill-cut spacing (ComputeInShaft / ComputeWide): reach of the hull part that enters the shaft from the drill center
        // (left, right, down, up), hull front reach along Forward, the depth range [WideF, WideB] behind the drill center where
        // the hull could touch a neighbour (none when WideB <= WideF) and the half-block clearance. Reported in REG.
        public double InL, InR, InD, InU, HullFwd, WideF, WideB, Gap;
        public bool HasInShaft;
        public bool IsHexDrillHead;
        public readonly SensorSubBox[] ApproachBoxes = new SensorSubBox[3];
        public int ApproachBoxCount = 1;
        readonly List<Vector2D> _drillLocalBuf = new List<Vector2D>(32);
        IMyGridTerminalSystem _gts;
        IMyCubeGrid _rootGrid;
        // Full construct box (main grid + mechanical subgrids) in the reference frame used for the sensor:
        // X = Right, Y = Up, Z = Backward, relative to that frame's origin (controller, or the PB without one).
        Vector3D _hullMin, _hullMax;
        // Distance from the drill center back to the rearmost point of the full construct along the controller Backward.
        public double HullRearExtent = 4.0;
        // Full construct length along the controller forward/drill axis (front of the drills to the rearmost point).
        public double HullLength = 0.0;
        public readonly double[] AxisForce = new double[6];

        public bool HasStoneEjector
        {
            get { return EjectConnectors.Cnt() > 0; }
        }

        public bool HasH2
        {
            get { return H2Tanks.Cnt() > 0; }
        }

        static bool HasTag(string text, string tag)
        {
            return !Mx.IsE(tag) && !Mx.IsE(text)
                && text.IxI(tag) >= 0;
        }

        static void ApplyTagFilter<T>(List<T> all, List<T> dest, string tag) where T : class, IMyTerminalBlock
        {
            dest.Clear();
            if (!Mx.IsE(tag))
            {
                for (int i = 0; i < all.Cnt(); i++)
                {
                    if (HasTag(all[i].CustomName, tag))
                        dest.Add(all[i]);
                }
                if (dest.Cnt() > 0) return;
            }
            for (int i = 0; i < all.Cnt(); i++)
                dest.Add(all[i]);
        }

        // Controllers facing the drill direction come first: spacing, hull size and shaft flight use the
        // controller's Right/Up, so a rotated seat (e.g. a standing cockpit) would put the hull length into
        // the shaft spacing. Within a pass: main cockpit, cockpit, remote, first.
        static IMyShipController PickController(List<IMyShipController> list, List<IMyShipDrill> drills)
        {
            Vector3D df = Vector3D.Zero;
            for (int i = 0; i < drills.Cnt() && df.Lsq() < 0.5; i++)
                if (drills[i] != null && !drills[i].Cls()) df = drills[i].WorldMatrix.Forward;
            for (int pass = df.Lsq() > 0.5 ? 0 : 1; pass < 2; pass++)
            {
                IMyShipController mainCockpit = null, cockpit = null, remote = null, first = null;
                for (int i = 0; i < list.Cnt(); i++)
                {
                    IMyShipController sc = list[i];
                    if (pass == 0 && Mx.Dot(sc.WorldMatrix.Forward, df) < 0.9) continue;
                    if (first == null) first = sc;
                    if (sc.IsMainCockpit && mainCockpit == null) mainCockpit = sc;
                    if (cockpit == null && (sc is IMyCockpit)) cockpit = sc;
                    if (remote == null && (sc is IMyRemoteControl)) remote = sc;
                }
                IMyShipController pick = mainCockpit ?? cockpit ?? remote ?? first;
                if (pick != null) return pick;
            }
            return null;
        }

        static bool IsDockedManagedType(IMyFunctionalBlock fb, bool isAmsLcd)
        {
            if (fb is IMyThrust) return true;
            if (fb is IMyGyro) return true;
            if (fb is IMyMechanicalConnectionBlock) return true;
            if (fb is IMyReflectorLight) return true;
            if (fb is IMySearchlight) return true;
            if (fb is IMySensorBlock) return true;
            if (fb is IMyLaserAntenna) return true;
            if (fb is IMyBeacon) return true;
            if (fb is IMyOreDetector) return true;
            if (fb is IMyEmotionControllerBlock) return true;
            if (fb is IMyProgrammableBlock) return true;
            if (fb is IMyTextPanel) return !isAmsLcd;
            return false;
        }

        public void Scan(IMyGridTerminalSystem gts, IMyProgrammableBlock me, WorkerSettings cfg)
        {
            _gts = gts;
            _rootGrid = me.CubeGrid;
            _scanBuf.Clear();
            _allCtrls.Clear();
            _filtCtrls.Clear();
            _allDrills.Clear();
            _allCargo.Clear();
            _allConns.Clear();
            _nonEjectConns.Clear();
            _dockCandidates.Clear();
            _allSensors.Clear();
            _filtSensors.Clear();

            Drills.Clear();
            Cargo.Clear();
            EjectConnectors.Clear();
            StoneSorters.Clear();
            Thrusters.Clear();
            Gyros.Clear();
            Batteries.Clear();
            H2Tanks.Clear();
            AllGasTanks.Clear();
            Lcds.Clear();
            DockedOffBlocks.Clear();
            DockedToolBlocks.Clear();

            Controller = null;
            DockConnector = null;
            AvoidSensor = null;
            BackupBattery = null;
            Antenna = null;

            gts.GetBlocksOfType<IMyTerminalBlock>(_scanBuf);

            for (int i = 0; i < _scanBuf.Cnt(); i++)
            {
                IMyTerminalBlock b = _scanBuf[i];
                if (b == null || b.Cls() || b.CubeGrid != me.CubeGrid) continue;

                bool isAmsLcd = false;
                IMyTextPanel lcd = b as IMyTextPanel;
                if (lcd != null && HasTag(lcd.CustomName, cfg.LcdTag))
                {
                    Lcds.Add(lcd);
                    isAmsLcd = true;
                }

                // Collect FS-style docked power-down blocks (never Me, never IMyRadioAntenna so IGC always wakes worker)
                IMyFunctionalBlock fb = b as IMyFunctionalBlock;
                if (fb != null && fb != me)
                {
                    bool ignored = HasTag(fb.CustomName, cfg.IgnoreTag) || HasTag(fb.CustomData, cfg.IgnoreTag);
                    if (!ignored)
                    {
                        if (Antenna == null) Antenna = fb as IMyRadioAntenna;
                        IMyShipToolBase tool = fb as IMyShipToolBase;
                        if (tool != null)
                            DockedToolBlocks.Add(tool);
                        else if (!(fb is IMyRadioAntenna) && IsDockedManagedType(fb, isAmsLcd))
                            DockedOffBlocks.Add(fb);
                    }
                }

                IMyShipController sc = b as IMyShipController;
                if (sc != null) { _allCtrls.Add(sc); continue; }

                IMyShipDrill d = b as IMyShipDrill;
                if (d != null) { _allDrills.Add(d); continue; }

                IMyCargoContainer cc = b as IMyCargoContainer;
                if (cc != null) { _allCargo.Add(cc); continue; }

                IMyShipConnector conn = b as IMyShipConnector;
                if (conn != null) { _allConns.Add(conn); continue; }

                IMyConveyorSorter sorter = b as IMyConveyorSorter;
                if (sorter != null)
                {
                    if (IsStoneSorter(sorter)) StoneSorters.Add(sorter);
                    continue;
                }

                IMyThrust th = b as IMyThrust;
                if (th != null) { Thrusters.Add(th); continue; }

                IMyGyro gy = b as IMyGyro;
                if (gy != null) { Gyros.Add(gy); continue; }

                IMyBatteryBlock bat = b as IMyBatteryBlock;
                if (bat != null)
                {
                    if (BackupBattery == null && HasTag(bat.CustomName, "backup"))
                        BackupBattery = bat;
                    else
                        Batteries.Add(bat);
                    continue;
                }

                IMyGasTank tank = b as IMyGasTank;
                if (tank != null)
                {
                    AllGasTanks.Add(tank);
                    if (tank.BlockDefinition.SubtypeName.IxI("Hydrogen") >= 0)
                        H2Tanks.Add(tank);
                    continue;
                }

                IMySensorBlock sens = b as IMySensorBlock;
                if (sens != null) { _allSensors.Add(sens); continue; }
            }

            // If only a backup battery exists on the grid, keep it in main Batteries list
            if (BackupBattery != null && Batteries.Cnt() == 0)
            {
                Batteries.Add(BackupBattery);
                BackupBattery = null;
            }

            ApplyTagFilter(_allCtrls, _filtCtrls, cfg.ReferenceTag);
            ApplyTagFilter(_allDrills, Drills, cfg.DrillTag);
            Controller = PickController(_filtCtrls, Drills);

            ApplyTagFilter(_allCargo, Cargo, cfg.CargoTag);

            ClassifyConnectors(cfg);
            TrimHull(_rootGrid);
            ComputeDrillSpacing(cfg);
            ComputeBoundsAndSensor(me, cfg);
            if (Controller != null)
                FlightMath.SumThrustAxes(Thrusters, Controller.Wm(), AxisForce);
        }

        bool IsStoneSorter(IMyConveyorSorter s)
        {
            if (s.Mode != MyConveyorSorterMode.Whitelist) return false;
            _filterBuf.Clear();
            s.GetFilterList(_filterBuf);
            for (int i = 0; i < _filterBuf.Cnt(); i++)
            {
                MyInventoryItemFilter f = _filterBuf[i];
                if (f.ItemId == (MyDefinitionId)MyItemType.MakeOre("Stone"))
                    return true;
            }
            return false;
        }

        void ClassifyConnectors(WorkerSettings cfg)
        {
            // First identify stone ejectors: explicit Ejector tag if any match, else ThrowOut / name heuristic
            if (!Mx.IsE(cfg.EjectorTag))
            {
                for (int i = 0; i < _allConns.Cnt(); i++)
                {
                    if (HasTag(_allConns[i].CustomName, cfg.EjectorTag))
                        EjectConnectors.Add(_allConns[i]);
                }
            }

            if (EjectConnectors.Cnt() == 0)
            {
                for (int i = 0; i < _allConns.Cnt(); i++)
                {
                    IMyShipConnector c = _allConns[i];
                    bool namedEject = c.CustomName.IxI("eject") >= 0
                        || c.CustomName.IxI("stone") >= 0
                        || c.CustomName.IxI("poop") >= 0;
                    if (c.ThrowOut || namedEject || (c.CollectAll && !c.IsConnected && c.EntityId != SavedDockConnId))
                        EjectConnectors.Add(c);
                }
            }

            for (int i = 0; i < _allConns.Cnt(); i++)
            {
                IMyShipConnector c = _allConns[i];
                if (!EjectConnectors.Contains(c))
                    _nonEjectConns.Add(c);
            }

            ApplyTagFilter(_nonEjectConns, _dockCandidates, cfg.DockConnectorTag);

            // Pick docking connector: saved ID > currently connected > first candidate
            if (SavedDockConnId != 0)
            {
                for (int i = 0; i < _dockCandidates.Cnt(); i++)
                {
                    if (_dockCandidates[i].EntityId == SavedDockConnId)
                    {
                        DockConnector = _dockCandidates[i];
                        break;
                    }
                }
            }

            if (DockConnector == null)
            {
                for (int i = 0; i < _dockCandidates.Cnt(); i++)
                {
                    if (_dockCandidates[i].IsConn())
                    {
                        DockConnector = _dockCandidates[i];
                        break;
                    }
                }
            }

            if (DockConnector == null && _dockCandidates.Cnt() > 0)
                DockConnector = _dockCandidates[0];

            if (DockConnector != null)
                SavedDockConnId = DockConnector.EntityId;
        }

        void ComputeDrillCenter()
        {
            DrillCenterLocal = Mx.Zero;
            if (Controller == null) return;
            MatrixD m = Controller.Wm();
            Vector3D sum = Mx.Zero;
            int n = 0;
            for (int i = 0; i < Drills.Cnt(); i++)
            {
                IMyShipDrill d = Drills[i];
                if (d == null || d.Cls() || !d.IsFunctional) continue;
                sum += d.Pos();
                n++;
            }
            if (n == 0) return;
            Vector3D off = sum / n - m.Translation;
            DrillCenterLocal = Mx.V3(Mx.Dot(off, m.Right), Mx.Dot(off, m.Up), Mx.Dot(off, m.Forward));
        }

        public Vector3D GetDrillCenterWorld()
        {
            if (Controller == null) return Mx.Zero;
            MatrixD m = Controller.Wm();
            return m.Translation + m.Right * DrillCenterLocal.X + m.Up * DrillCenterLocal.Y + m.Forward * DrillCenterLocal.Z;
        }

        // Controller position that puts the drill center on drillTarget once aligned to (shaftFwd, shaftUp); Cross(Fwd, Up) == Right
        public Vector3D ControllerTargetForDrillPoint(Vector3D drillTarget, Vector3D shaftFwd, Vector3D shaftUp)
        {
            Vector3D right = Mx.Nrm(Mx.Crs(shaftFwd, shaftUp));
            Vector3D up = Mx.Crs(right, shaftFwd);
            return drillTarget - (right * DrillCenterLocal.X + up * DrillCenterLocal.Y + shaftFwd * DrillCenterLocal.Z);
        }

        static SensorSubBox MakeSubBox(double minX, double maxX, double minY, double maxY)
        {
            SensorSubBox b;
            b.MinX = minX;
            b.MaxX = maxX;
            b.MinY = minY;
            b.MaxY = maxY;
            return b;
        }

        public IMyGridProgramRuntimeInfo Rt;
        long _trimId;
        bool _tCut;
        // True while the hull scan (add-on trim + cell profile) is unfinished (see TrimHull / ContinueTrim).
        public bool TrimPending;
        int _tSide, _tK, _tSkip = 2;
        Vector3I _trimKMin, _trimKMax;
        readonly int[] _tLo = new int[3], _tHi = new int[3];

        // Hull box without outer cell layers that look like add-ons (ladders): a small-grid ladder's 5x5x3 cell box reaches
        // ~2 m out from the hull, which widened the shaft lattice. The drill axis is not trimmed. See AddOnLayer.
        void TrimHull(IMyCubeGrid g)
        {
            if (g == null) { AmsProtocol.TrimGrid = null; TrimPending = false; return; }
            bool same = _trimId == g.EntityId && _trimKMin == g.Min && _trimKMax == g.Max;
            if (same && !TrimPending) return;
            if (!same)
            {
                // New grid or changed bounds: start over. Until the trim finishes the untrimmed box is used.
                AmsProtocol.TrimGrid = null;
                _trimId = g.EntityId;
                _trimKMin = g.Min;
                _trimKMax = g.Max;
                _pK = int.MinValue;
                HasProfile = false;
                _tLo[0] = g.Min.X; _tLo[1] = g.Min.Y; _tLo[2] = g.Min.Z;
                _tHi[0] = g.Max.X; _tHi[1] = g.Max.Y; _tHi[2] = g.Max.Z;
                _tSide = 0;
                _tK = 0;
                _tSkip = 2;
                if (Controller != null)
                {
                    Vector3D f = Vector3D.TransformNormal(Controller.Wm().Forward, MatrixD.Transpose(g.Wm()));
                    double ax = Mx.Abs(f.X), ay = Mx.Abs(f.Y), az = Mx.Abs(f.Z);
                    _tSkip = ax > ay ? (ax > az ? 0 : 2) : (ay > az ? 1 : 2);
                }
                TrimPending = true;
            }
            // Resumable: a layer scan can cost more than one run's instruction budget, so progress
            // (side, layers removed) is kept and the next run continues where this one stopped.
            _tCut = false;
            while (_tSide < 6)
            {
                int a = _tSide >> 1;
                bool hi = (_tSide & 1) != 0;
                if (a != _tSkip && _tK < 6 && _tLo[a] < _tHi[a])
                {
                    if (AddOnLayer(g, a, hi ? _tHi[a] : _tLo[a]))
                    {
                        if (hi) _tHi[a]--; else _tLo[a]++;
                        _tK++;
                        continue;
                    }
                    if (_tCut) return;
                }
                _tSide++;
                _tK = 0;
            }
            if (!ScanProfile(g)) return;
            double gs = g.GridSize;
            AmsProtocol.TrimMin = new Vector3D(_tLo[0] - 0.5, _tLo[1] - 0.5, _tLo[2] - 0.5) * gs;
            AmsProtocol.TrimMax = new Vector3D(_tHi[0] + 0.5, _tHi[1] + 0.5, _tHi[2] + 0.5) * gs;
            AmsProtocol.TrimGrid = g;
            TrimPending = false;
        }

        // Continues an unfinished hull trim (call at the start of a run for a fresh instruction budget).
        // Returns true once when the trim completes and hull size, spacing and hull reach were recomputed.
        public bool ContinueTrim(IMyProgrammableBlock me, WorkerSettings cfg)
        {
            if (!TrimPending || me == null) return false;
            TrimHull(_rootGrid);
            if (TrimPending) return false;
            ComputeDrillSpacing(cfg);
            ComputeBoundsAndSensor(me, cfg);
            return true;
        }

        int _pK = int.MinValue;
        int[] _pLy = new int[0];
        bool HasProfile;
        readonly List<double> _prof = new List<double>(96);
        readonly List<IMyCubeGrid> _profGrids = new List<IMyCubeGrid>(8);

        // Occupied cell range across the drill axis for every cell layer along it (inside the trimmed box, so ladders that
        // stick out are already gone), 4 ints per layer: min/max on the first and second cross axis. Resumable over runs.
        bool ScanProfile(IMyCubeGrid g)
        {
            int a = _tSkip, b = a == 0 ? 1 : 0, d = a == 2 ? 1 : 2;
            if (_pK == int.MinValue)
            {
                int n = (_tHi[a] - _tLo[a] + 1) * 4;
                if (_pLy.Length < n) _pLy = new int[n];
                _pK = _tLo[a];
            }
            for (; _pK <= _tHi[a]; _pK++)
            {
                int mnB = int.MaxValue, mxB = int.MinValue, mnD = int.MaxValue, mxD = int.MinValue;
                for (int i = _tLo[b]; i <= _tHi[b]; i++)
                {
                    if (Rt != null && Rt.CurrentInstructionCount > Rt.MaxInstructionCount / 2) return false;
                    for (int j = _tLo[d]; j <= _tHi[d]; j++)
                    {
                        if (i >= mnB && i <= mxB && j >= mnD && j <= mxD) continue;
                        Vector3I p = a == 0 ? new Vector3I(_pK, i, j) : a == 1 ? new Vector3I(i, _pK, j) : new Vector3I(i, j, _pK);
                        if (!g.CubeExists(p)) continue;
                        if (i < mnB) mnB = i;
                        if (i > mxB) mxB = i;
                        if (j < mnD) mnD = j;
                        if (j > mxD) mxD = j;
                    }
                }
                int o = (_pK - _tLo[a]) * 4;
                _pLy[o] = mnB;
                _pLy[o + 1] = mxB;
                _pLy[o + 2] = mnD;
                _pLy[o + 3] = mxD;
            }
            HasProfile = true;
            return true;
        }

        // Profile boxes in the controller frame relative to the drill center, 6 values each: f0, f1 (Forward), r0, r1 (Right),
        // u0, u1 (Up). One box per scanned layer of the main grid plus one per mechanical subgrid.
        bool BuildProfile()
        {
            _prof.Clear();
            IMyCubeGrid g = AmsProtocol.TrimGrid;
            if (!HasProfile || g == null || Controller == null || Controller.CubeGrid != g) return false;
            int a = _tSkip, b = a == 0 ? 1 : 0, d = a == 2 ? 1 : 2;
            double gs = g.GridSize;
            MatrixD gm = g.Wm();
            for (int k = _tLo[a]; k <= _tHi[a]; k++)
            {
                int o = (k - _tLo[a]) * 4;
                if (_pLy[o] > _pLy[o + 1]) continue;
                Vector3D lo = Mx.Zero, hi = Mx.Zero;
                lo.SetDim(a, (k - 0.5) * gs);
                hi.SetDim(a, (k + 0.5) * gs);
                lo.SetDim(b, (_pLy[o] - 0.5) * gs);
                hi.SetDim(b, (_pLy[o + 1] + 0.5) * gs);
                lo.SetDim(d, (_pLy[o + 2] - 0.5) * gs);
                hi.SetDim(d, (_pLy[o + 3] + 0.5) * gs);
                AddProfBox(lo, hi, gm);
            }
            AmsProtocol.CollectConstructGrids(_gts, _rootGrid, _profGrids);
            for (int i = 0; i < _profGrids.Cnt(); i++)
            {
                IMyCubeGrid s = _profGrids[i];
                if (s == null || s == g || s.Closed) continue;
                double ss = s.GridSize;
                AddProfBox(new Vector3D(s.Min.X - 0.5, s.Min.Y - 0.5, s.Min.Z - 0.5) * ss, new Vector3D(s.Max.X + 0.5, s.Max.Y + 0.5, s.Max.Z + 0.5) * ss, s.Wm());
            }
            _profGrids.Clear();
            return _prof.Cnt() > 0;
        }

        void AddProfBox(Vector3D lo, Vector3D hi, MatrixD gm)
        {
            MatrixD m = Controller.Wm();
            Vector3D dc = GetDrillCenterWorld();
            double f0 = Mx.DMax, f1 = Mx.DMin, r0 = Mx.DMax, r1 = Mx.DMin, u0 = Mx.DMax, u1 = Mx.DMin;
            for (int c = 0; c < 8; c++)
            {
                Vector3D p = Vector3D.Transform(new Vector3D((c & 1) == 0 ? lo.X : hi.X, (c & 2) == 0 ? lo.Y : hi.Y, (c & 4) == 0 ? lo.Z : hi.Z), gm) - dc;
                double f = Mx.Dot(p, m.Forward), r = Mx.Dot(p, m.Right), u = Mx.Dot(p, m.Up);
                if (f < f0) f0 = f;
                if (f > f1) f1 = f;
                if (r < r0) r0 = r;
                if (r > r1) r1 = r;
                if (u < u0) u0 = u;
                if (u > u1) u1 = u;
            }
            _prof.Add(f0);
            _prof.Add(f1);
            _prof.Add(r0);
            _prof.Add(r1);
            _prof.Add(u0);
            _prof.Add(u1);
        }

        // The hull ahead of the frontmost profile box that is wider than the drill cut (cL..cU: cut reach from the drill
        // center) enters the shaft; its reach floors the shaft pitch. False until the profile scan has finished.
        bool ComputeInShaft(double cL, double cR, double cD, double cU)
        {
            if (!BuildProfile()) return false;
            double top = Mx.DMin;
            for (int i = 0; i < _prof.Cnt(); i += 6)
            {
                bool wider = -_prof[i + 2] > cL + 0.05 || _prof[i + 3] > cR + 0.05 || -_prof[i + 4] > cD + 0.05 || _prof[i + 5] > cU + 0.05;
                if (wider && _prof[i + 1] > top) top = _prof[i + 1];
            }
            InL = InR = InD = InU = 0.0;
            bool any = false;
            for (int i = 0; i < _prof.Cnt(); i += 6)
            {
                if (top > Mx.DMin && _prof[i] < top - 0.01) continue;
                any = true;
                InL = Mx.Max(InL, -_prof[i + 2]);
                InR = Mx.Max(InR, _prof[i + 3]);
                InD = Mx.Max(InD, -_prof[i + 4]);
                InU = Mx.Max(InU, _prof[i + 5]);
            }
            if (!any) { InL = cL; InR = cR; InD = cD; InU = cU; }
            return true;
        }

        // Depth range of the profile boxes that could touch a neighbour's hull with both drill centers at the same depth
        // (neighbours: sideways one pitch, diagonal half a pitch sideways and one row up/down). Pass 1 checks against the
        // in-shaft reach; pass 2 against the reach of every box pass 1 found narrow, so two narrow boxes never touch either.
        void ComputeWide(double gap)
        {
            WideF = 0.0;
            WideB = 0.0;
            if (!HasInShaft || _prof.Cnt() == 0) return;
            double eL = InL, eR = InR, eD = InD, eU = InU;
            for (int pass = 0; pass < 2; pass++)
            {
                double nL = 0.0, nR = 0.0, nD = 0.0, nU = 0.0, wf = Mx.DMax, wb = Mx.DMin;
                for (int i = 0; i < _prof.Cnt(); i += 6)
                {
                    if (NbTouch(i, eL, eR, eD, eU, gap - 0.01))
                    {
                        if (-_prof[i + 1] < wf) wf = -_prof[i + 1];
                        if (-_prof[i] > wb) wb = -_prof[i];
                        continue;
                    }
                    nL = Mx.Max(nL, -_prof[i + 2]);
                    nR = Mx.Max(nR, _prof[i + 3]);
                    nD = Mx.Max(nD, -_prof[i + 4]);
                    nU = Mx.Max(nU, _prof[i + 5]);
                }
                if (pass == 1 && wb > wf) { WideF = wf; WideB = wb; }
                eL = Mx.Max(eL, nL);
                eR = Mx.Max(eR, nR);
                eD = Mx.Max(eD, nD);
                eU = Mx.Max(eU, nU);
            }
        }

        bool NbTouch(int i, double eL, double eR, double eD, double eU, double c)
        {
            double px = AutoSpacingX, hx = px * 0.5, dy = IsHexDrillHead ? AutoSpacingY * 0.8660254 : AutoSpacingY;
            return BoxTouch(i, px, 0.0, eL, eR, eD, eU, c) || BoxTouch(i, -px, 0.0, eL, eR, eD, eU, c)
                || BoxTouch(i, hx, dy, eL, eR, eD, eU, c) || BoxTouch(i, -hx, dy, eL, eR, eD, eU, c)
                || BoxTouch(i, hx, -dy, eL, eR, eD, eU, c) || BoxTouch(i, -hx, -dy, eL, eR, eD, eU, c);
        }

        // Profile box i within c of a neighbour reach box (eL..eU around a drill center at dx, dy).
        bool BoxTouch(int i, double dx, double dy, double eL, double eR, double eD, double eU, double c)
        {
            return _prof[i + 3] + c > dx - eL && _prof[i + 2] - c < dx + eR && _prof[i + 5] + c > dy - eD && _prof[i + 4] - c < dy + eU;
        }

        // True when the outer cell layer at coordinate c on axis a looks like an add-on sticking out of the hull (a ladder):
        // no PB-visible block in it and at most an eighth of the layer filled. A script cannot read a ladder's type:
        // IMyCubeGrid.GetCubeBlock only returns terminal blocks the PB may access (null for armor, windows and ladders),
        // while CubeExists is true for every occupied cell. A full armor side wall fills far more than that.
        bool AddOnLayer(IMyCubeGrid g, int a, int c)
        {
            int b = a == 0 ? 1 : 0, d = a == 2 ? 1 : 2;
            int filled = 0, cap = (_tHi[b] - _tLo[b] + 1) * (_tHi[d] - _tLo[d] + 1) / 8;
            for (int i = _tLo[b]; i <= _tHi[b]; i++)
            {
                if (Rt != null && Rt.CurrentInstructionCount > Rt.MaxInstructionCount / 2) { _tCut = true; return false; }
                for (int j = _tLo[d]; j <= _tHi[d]; j++)
                {
                    Vector3I p = a == 0 ? new Vector3I(c, i, j) : a == 1 ? new Vector3I(i, c, j) : new Vector3I(i, j, c);
                    if (!g.CubeExists(p)) continue;
                    if (++filled > cap || g.GetCubeBlock(p) != null) return false;
                }
            }
            return true;
        }

        // Hull scan progress for the LCD: add-on trim (6 sides) 0-30 %, cell profile 30-100 %.
        public int HullScanPct()
        {
            if (!TrimPending) return 100;
            if (_tSide < 6) return _tSide * 5;
            int a = _tSkip, n = _tHi[a] - _tLo[a] + 1;
            int k = _pK == int.MinValue ? 0 : _pK - _tLo[a];
            return n > 0 ? 30 + Mx.Min(69, k * 70 / n) : 30;
        }

        // Full hull size projected onto the controller's Right/Up (add-on layers trimmed once the scan is done, see TrimHull).
        void ComputeHullSize()
        {
            double hullW = 0.0, hullH = 0.0;
            IMyCubeGrid hullGrid = Controller != null ? Controller.CubeGrid : _rootGrid;
            if (hullGrid != null)
            {
                Vector3D hullCenter, halfExt;
                double hullRadius;
                // Whole construct: main grid plus rotor/hinge/piston/wheel subgrids, armor included.
                AmsProtocol.ComputeConstructBounds(_gts, _rootGrid != null ? _rootGrid : hullGrid, hullGrid, out hullCenter, out halfExt, out hullRadius);
                // halfExt is in grid-local axes: X = Right, Y = Up, Z = Backward.
                MatrixD gwm = hullGrid.Wm();
                MatrixD m = Controller != null ? Controller.Wm() : gwm;
                Vector3D gx = gwm.Right, gy = gwm.Up, gz = gwm.Backward;
                Vector3D cRight = m.Right, cUp = m.Up;
                hullW = 2.0 * (Mx.Abs(Mx.Dot(gx, cRight)) * halfExt.X + Mx.Abs(Mx.Dot(gy, cRight)) * halfExt.Y + Mx.Abs(Mx.Dot(gz, cRight)) * halfExt.Z);
                hullH = 2.0 * (Mx.Abs(Mx.Dot(gx, cUp)) * halfExt.X + Mx.Abs(Mx.Dot(gy, cUp)) * halfExt.Y + Mx.Abs(Mx.Dot(gz, cUp)) * halfExt.Z);
            }
            HullW = hullW > 0.5 ? hullW : AutoSpacingX;
            HullH = hullH > 0.5 ? hullH : AutoSpacingY;
        }

        // Hull reach from the drill center (left, right, down, up) from the per-layer cell profile inside the trimmed box
        // (ladders sticking out removed) and subgrids add their cell box. Without a finished profile the construct box is used (set in
        // ComputeBoundsAndSensor). HullWidth / HullHeight in Custom Data replace the measured size, centred on the drills.
        bool _hullFixW, _hullFixH;
        void ApplyProfileHull(WorkerSettings cfg)
        {
            if (HasInShaft && _prof.Cnt() > 0)
            {
                double l = 0.0, r = 0.0, d = 0.0, u = 0.0;
                for (int i = 0; i < _prof.Cnt(); i += 6)
                {
                    l = Mx.Max(l, -_prof[i + 2]);
                    r = Mx.Max(r, _prof[i + 3]);
                    d = Mx.Max(d, -_prof[i + 4]);
                    u = Mx.Max(u, _prof[i + 5]);
                }
                HullLeft = l; HullRight = r; HullDown = d; HullUp = u;
                _hullFixW = _hullFixH = true;
            }
            if (cfg.HullWidthOverride > 0.5) { HullLeft = HullRight = cfg.HullWidthOverride * 0.5; _hullFixW = true; }
            if (cfg.HullHeightOverride > 0.5) { HullDown = HullUp = cfg.HullHeightOverride * 0.5; _hullFixH = true; }
            if (_hullFixW) HullW = HullLeft + HullRight;
            if (_hullFixH) HullH = HullDown + HullUp;
        }

        void ComputeDrillSpacing(WorkerSettings cfg)
        {
            _hullFixW = _hullFixH = false;
            ComputeDrillCenter();
            IsHexDrillHead = false;
            RowShiftX = 0.0;
            ColShiftY = 0.0;
            HasInShaft = false;
            WideF = 0.0;
            WideB = 0.0;
            ApproachBoxCount = 1;
            ApproachBoxes[0] = MakeSubBox(-0.6, 0.6, -0.6, 0.6);

            if (Controller == null || Drills.Cnt() == 0)
            {
                double defSp = cfg.ShaftSpacingOverride > 0.5 ? cfg.ShaftSpacingOverride : 3.2;
                AutoShaftSpacing = defSp;
                AutoSpacingX = defSp;
                AutoSpacingY = defSp;
                ComputeHullSize();
                return;
            }

            MatrixD m = Controller.Wm();
            Vector3D origin = Controller.Pos();
            _drillLocalBuf.Clear();
            double minR = Mx.DMax, maxR = Mx.DMin;
            double minU = Mx.DMax, maxU = Mx.DMin;

            for (int i = 0; i < Drills.Cnt(); i++)
            {
                IMyShipDrill d = Drills[i];
                if (d == null || d.Cls() || !d.IsFunctional) continue;
                Vector3D rel = d.Pos() - origin;
                double r = Mx.Dot(rel, m.Right);
                double u = Mx.Dot(rel, m.Up);
                _drillLocalBuf.Add(new Vector2D(r, u));
                if (r < minR) minR = r;
                if (r > maxR) maxR = r;
                if (u < minU) minU = u;
                if (u > maxU) maxU = u;
            }

            if (_drillLocalBuf.Cnt() == 0)
            {
                double defSp = cfg.ShaftSpacingOverride > 0.5 ? cfg.ShaftSpacingOverride : 3.2;
                AutoShaftSpacing = defSp;
                AutoSpacingX = defSp;
                AutoSpacingY = defSp;
                ComputeHullSize();
                return;
            }

            bool isLarge = Controller.CubeGrid.GridSizeEnum == VRage.Game.MyCubeSize.Large;
            double drillStep = isLarge ? 2.5 : 1.5;

            // Voxel cut diameter = 2 x the game's drill CutOutRadius (SmallBlockDrill 1.3 m, LargeBlockDrill 1.9 m).
            double cutDiam = isLarge ? 3.8 : 2.6;
            double spanR = (maxR - minR) + cutDiam;
            double spanU = (maxU - minU) + cutDiam;

            // Detect non-rectangular (e.g. 6-drill quasi-hex / cross / diamond) heads via missing bounding-box corners
            if (_drillLocalBuf.Cnt() >= 3 && (maxR - minR) > 0.25 && (maxU - minU) > 0.25)
            {
                double cornerThreshSq = (drillStep * 0.42) * (drillStep * 0.42);
                int missingCorners = 0;
                for (int cx = 0; cx < 2; cx++)
                {
                    double cr = cx == 0 ? minR : maxR;
                    for (int cy = 0; cy < 2; cy++)
                    {
                        double cu = cy == 0 ? minU : maxU;
                        double bestSq = Mx.DMax;
                        for (int i = 0; i < _drillLocalBuf.Cnt(); i++)
                        {
                            double dr = _drillLocalBuf[i].X - cr;
                            double du = _drillLocalBuf[i].Y - cu;
                            double dsq = dr * dr + du * du;
                            if (dsq < bestSq) bestSq = dsq;
                        }
                        if (bestSq > cornerThreshSq) missingCorners++;
                    }
                }
                IsHexDrillHead = (missingCorners >= 2);
            }

            ComputeHullSize();
            double gap = Controller.CubeGrid.GridSize * 0.5;
            Gap = gap;
            double cutR = cutDiam * 0.5;
            HasInShaft = ComputeInShaft(DrillCenterLocal.X - minR + cutR, maxR + cutR - DrillCenterLocal.X,
                DrillCenterLocal.Y - minU + cutR, maxU + cutR - DrillCenterLocal.Y);
            ApplyProfileHull(cfg);
            if (cfg.ShaftSpacingOverride > 0.5)
            {
                AutoShaftSpacing = cfg.ShaftSpacingOverride;
                AutoSpacingX = cfg.ShaftSpacingOverride;
                AutoSpacingY = cfg.ShaftSpacingOverride;
            }
            else
            {
                // Pitch = the larger of the drill cut and the full hull (ladders ignored), so neighbouring hulls just touch.
                // The mother adds its GapHorizontal / GapVertical to this when it locks a job.
                double spX = Mx.Max(spanR, HullW);
                double spY = Mx.Max(spanU, HullH);
                // Hex rows are 0.8660254 * SpacingY apart vertically.
                if (IsHexDrillHead) spY = spY / 0.8660254;
                AutoSpacingX = FlightMath.Clamp(spX, 2.2, 60.0);
                AutoSpacingY = FlightMath.Clamp(spY, 2.2, 60.0);
                AutoShaftSpacing = Mx.Min(AutoSpacingX, AutoSpacingY);
            }
            // Brick pattern: every other rect row shifts sideways by half the sideways spacing.
            // Hex rows are already offset by 0.5 * SpacingX, so no extra shift there.
            if (!IsHexDrillHead) RowShiftX = AutoSpacingX * 0.5;
            ComputeWide(gap);

            // Build inset approach sensor box(es) strictly inside the physical drill head silhouette (0.30m/0.40m inside outer drill faces)
            double insetRad = isLarge ? 0.85 : 0.45;
            if (!IsHexDrillHead)
            {
                ApproachBoxCount = 1;
                ApproachBoxes[0] = MakeSubBox(minR - insetRad, maxR + insetRad, minU - insetRad, maxU + insetRad);
            }
            else
            {
                double midR = (minR + maxR) * 0.5;
                double midU = (minU + maxU) * 0.5;
                double halfR = (maxR - minR) * 0.5;
                double halfU = (maxU - minU) * 0.5;

                // Box 0: wide-short middle band (drills near vertical middle)
                double b0MinR = Mx.DMax, b0MaxR = Mx.DMin, b0MinU = Mx.DMax, b0MaxU = Mx.DMin;
                int b0Count = 0;
                // Box 1: tall-narrow center band (drills near horizontal middle)
                double b1MinR = Mx.DMax, b1MaxR = Mx.DMin, b1MinU = Mx.DMax, b1MaxU = Mx.DMin;
                int b1Count = 0;

                for (int i = 0; i < _drillLocalBuf.Cnt(); i++)
                {
                    double r = _drillLocalBuf[i].X;
                    double u = _drillLocalBuf[i].Y;
                    if (Mx.Abs(u - midU) <= halfU * 0.65)
                    {
                        b0Count++;
                        if (r < b0MinR) b0MinR = r;
                        if (r > b0MaxR) b0MaxR = r;
                        if (u < b0MinU) b0MinU = u;
                        if (u > b0MaxU) b0MaxU = u;
                    }
                    if (Mx.Abs(r - midR) <= halfR * 0.65)
                    {
                        b1Count++;
                        if (r < b1MinR) b1MinR = r;
                        if (r > b1MaxR) b1MaxR = r;
                        if (u < b1MinU) b1MinU = u;
                        if (u > b1MaxU) b1MaxU = u;
                    }
                }

                if (b0Count > 0 && b1Count > 0)
                {
                    SensorSubBox b0 = MakeSubBox(b0MinR - insetRad, b0MaxR + insetRad, b0MinU - insetRad, b0MaxU + insetRad);
                    SensorSubBox b1 = MakeSubBox(b1MinR - insetRad, b1MaxR + insetRad, b1MinU - insetRad, b1MaxU + insetRad);
                    bool distinct = Mx.Abs(b0.MaxX - b1.MaxX) > 0.25 || Mx.Abs(b0.MinX - b1.MinX) > 0.25
                        || Mx.Abs(b0.MaxY - b1.MaxY) > 0.25 || Mx.Abs(b0.MinY - b1.MinY) > 0.25;
                    ApproachBoxes[0] = b0;
                    if (distinct)
                    {
                        ApproachBoxes[1] = b1;
                        ApproachBoxCount = 2;
                    }
                    else
                    {
                        ApproachBoxCount = 1;
                    }
                }
                else
                {
                    // Fallback: single conservative inner core box strictly inside the cluster
                    double coreHalfR = Mx.Max(insetRad, halfR * 0.65 + insetRad * 0.5);
                    double coreHalfU = Mx.Max(insetRad, halfU * 0.65 + insetRad * 0.5);
                    ApproachBoxes[0] = MakeSubBox(midR - coreHalfR, midR + coreHalfR, midU - coreHalfU, midU + coreHalfU);
                    ApproachBoxCount = 1;
                }
            }
        }

        static float MapFaceExtent(
            Vector3D sensorFaceDir,
            MatrixD refMat,
            float extFwd,
            float extBack,
            float extLeft,
            float extRight,
            float extUp,
            float extDown)
        {
            if (Mx.Dot(sensorFaceDir, refMat.Forward) > 0.5) return extFwd;
            if (Mx.Dot(sensorFaceDir, refMat.Backward) > 0.5) return extBack;
            if (Mx.Dot(sensorFaceDir, refMat.Left) > 0.5) return extLeft;
            if (Mx.Dot(sensorFaceDir, refMat.Right) > 0.5) return extRight;
            if (Mx.Dot(sensorFaceDir, refMat.Up) > 0.5) return extUp;
            return extDown;
        }

        public float GetSensorForwardExtend()
        {
            if (AvoidSensor == null || AvoidSensor.Cls()) return 50.0f;
            MatrixD sm = AvoidSensor.Wm();
            Vector3D shipFwd = Controller != null && !Controller.Cls() ? Controller.Wm().Forward : sm.Forward;

            if (Mx.Dot(sm.Forward, shipFwd) > 0.5) return AvoidSensor.FrontExtend;
            if (Mx.Dot(sm.Backward, shipFwd) > 0.5) return AvoidSensor.BackExtend;
            if (Mx.Dot(sm.Left, shipFwd) > 0.5) return AvoidSensor.LeftExtend;
            if (Mx.Dot(sm.Right, shipFwd) > 0.5) return AvoidSensor.RightExtend;
            if (Mx.Dot(sm.Up, shipFwd) > 0.5) return AvoidSensor.TopExtend;
            return AvoidSensor.BottomExtend;
        }

        void ComputeBoundsAndSensor(IMyProgrammableBlock me, WorkerSettings cfg)
        {
            MatrixD refMat0 = Controller != null ? Controller.Wm() : me.Wm();
            IMyCubeGrid refGrid0 = Controller != null ? Controller.CubeGrid : me.CubeGrid;
            Vector3D gridCenter, halfExt, hullMinRef, hullMaxRef;
            AmsProtocol.ComputeConstructBox(_gts, me.CubeGrid, refGrid0, out gridCenter, out halfExt, out MinerRadius, out hullMinRef, out hullMaxRef);
            // Convert the construct box from refGrid0 axes into the reference (controller) frame.
            MatrixD gwm0 = refGrid0.Wm();
            _hullMin = Mx.V3(Mx.DMax);
            _hullMax = Mx.V3(Mx.DMin);
            for (int c = 0; c < 8; c++)
            {
                Vector3D corner = Mx.V3((c & 1) == 0 ? hullMinRef.X : hullMaxRef.X, (c & 2) == 0 ? hullMinRef.Y : hullMaxRef.Y, (c & 4) == 0 ? hullMinRef.Z : hullMaxRef.Z);
                Vector3D w = gwm0.Translation + gwm0.Right * corner.X + gwm0.Up * corner.Y + gwm0.Backward * corner.Z;
                Vector3D rel = w - refMat0.Translation;
                Vector3D p = Mx.V3(Mx.Dot(rel, refMat0.Right), Mx.Dot(rel, refMat0.Up), Mx.Dot(rel, refMat0.Backward));
                _hullMin = Vector3D.Min(_hullMin, p);
                _hullMax = Vector3D.Max(_hullMax, p);
            }
            HullRearExtent = Mx.Max(0.5, _hullMax.Z + DrillCenterLocal.Z);
            HullLength = Mx.Max(0.0, _hullMax.Z - _hullMin.Z);
            HullFwd = Mx.Max(0.1, -_hullMin.Z - DrillCenterLocal.Z);
            if (!_hullFixW)
            {
                HullLeft = Mx.Max(0.1, DrillCenterLocal.X - _hullMin.X);
                HullRight = Mx.Max(0.1, _hullMax.X - DrillCenterLocal.X);
            }
            if (!_hullFixH)
            {
                HullDown = Mx.Max(0.1, DrillCenterLocal.Y - _hullMin.Y);
                HullUp = Mx.Max(0.1, _hullMax.Y - DrillCenterLocal.Y);
            }
            SensorNoseOffset = 2.0;
            SensorDrillTipOffset = 2.0;

            ApplyTagFilter(_allSensors, _filtSensors, cfg.SensorTag);
            if (_filtSensors.Cnt() == 0) return;

            MatrixD refMat = Controller != null ? Controller.Wm() : me.Wm();

            // Accept ANY sensor orientation: prefer working > functional, tie-break by closest to nose
            IMySensorBlock best = null;
            bool bestWorking = false;
            double bestFwdPos = Mx.DMin;

            for (int i = 0; i < _filtSensors.Cnt(); i++)
            {
                IMySensorBlock s = _filtSensors[i];
                if (s == null || s.Cls() || !s.IsFunctional) continue;
                bool working = s.IsWorking;
                double fwdPos = Mx.Dot(s.Pos() - gridCenter, refMat.Forward);
                if (best == null || (working && !bestWorking) || (working == bestWorking && fwdPos > bestFwdPos))
                {
                    best = s;
                    bestWorking = working;
                    bestFwdPos = fwdPos;
                }
            }
            AvoidSensor = best;
            if (AvoidSensor == null) return;

            // Dirty-checked sensor detection flags (do not force Enabled here if docked power-down will turn it off)
            if (!AvoidSensor.DetectAsteroids) AvoidSensor.DetectAsteroids = true;
            if (!AvoidSensor.DetectSmallShips) AvoidSensor.DetectSmallShips = true;
            if (!AvoidSensor.DetectLargeShips) AvoidSensor.DetectLargeShips = true;
            if (!AvoidSensor.DetectStations) AvoidSensor.DetectStations = true;
            if (AvoidSensor.DetectSubgrids) AvoidSensor.DetectSubgrids = false;
            if (AvoidSensor.DetectPlayers) AvoidSensor.DetectPlayers = false;
            if (AvoidSensor.DetectFloatingObjects) AvoidSensor.DetectFloatingObjects = false;
            if (!AvoidSensor.DetectOwner) AvoidSensor.DetectOwner = true;
            if (!AvoidSensor.DetectFriendly) AvoidSensor.DetectFriendly = true;
            if (!AvoidSensor.DetectNeutral) AvoidSensor.DetectNeutral = true;
            if (!AvoidSensor.DetectEnemy) AvoidSensor.DetectEnemy = true;

            MatrixD sm = AvoidSensor.Wm();
            Vector3D sensorPos = AvoidSensor.Pos();

            // Compute full construct extents (main grid + mechanical subgrids) from the sensor position in the reference frame
            Vector3D sRel = sensorPos - refMat.Translation;
            double sX = Mx.Dot(sRel, refMat.Right);
            double sY = Mx.Dot(sRel, refMat.Up);
            double sZ = Mx.Dot(sRel, refMat.Backward);
            double distFwd = Mx.Max(0.0, sZ - _hullMin.Z);
            double distBack = Mx.Max(0.0, _hullMax.Z - sZ);
            double distRight = Mx.Max(0.0, _hullMax.X - sX);
            double distLeft = Mx.Max(0.0, sX - _hullMin.X);
            double distUp = Mx.Max(0.0, _hullMax.Y - sY);
            double distDown = Mx.Max(0.0, sY - _hullMin.Y);

            SensorNoseOffset = distFwd;
            double drillTipFwd = Mx.DMin;
            double drillHalfLen = (me.CubeGrid.GridSizeEnum == VRage.Game.MyCubeSize.Large) ? 2.5 : 1.5;
            for (int i = 0; i < Drills.Cnt(); i++)
            {
                IMyShipDrill d = Drills[i];
                if (d == null || d.Cls() || !d.IsFunctional) continue;
                double tip = Mx.Dot(d.Pos() - sensorPos, refMat.Forward) + drillHalfLen;
                if (tip > drillTipFwd) drillTipFwd = tip;
            }
            SensorDrillTipOffset = drillTipFwd > Mx.DMin ? Mx.Max(0.1, drillTipFwd) : Mx.Max(0.1, distFwd);

            _sB = distBack; _sL = distLeft; _sR = distRight; _sU = distUp; _sD = distDown;
            SetSensorBox(50, cfg.SensorMargin);
        }

        double _sB, _sL, _sR, _sU, _sD;

        // Sensor is required for jobs; docked power-down may switch it off, so check functional, not working
        public bool SensorOk()
        {
            return AvoidSensor != null && !AvoidSensor.Cls() && AvoidSensor.IsFunctional;
        }

        // Sizes the sensor box in the controller frame (fwd = forward reach from sensor), mapped onto any sensor orientation
        public void SetSensorBox(double fwd, double margin)
        {
            if (AvoidSensor == null || AvoidSensor.Cls()) return;
            MatrixD sm = AvoidSensor.Wm();
            MatrixD refMat = Controller != null && !Controller.Cls() ? Controller.Wm() : sm;
            float extFwd = (float)FlightMath.Clamp(fwd, 1.0, 50.0);
            float extBack = (float)FlightMath.Clamp(Mx.Max(2.0, _sB + 1.0), 1.0, 50.0);
            float extLeft = (float)FlightMath.Clamp(_sL + margin, 1.0, 50.0);
            float extRight = (float)FlightMath.Clamp(_sR + margin, 1.0, 50.0);
            float extUp = (float)FlightMath.Clamp(_sU + margin, 1.0, 50.0);
            float extDown = (float)FlightMath.Clamp(_sD + margin, 1.0, 50.0);

            // Map ship-frame extents onto the sensor block's local faces (supports any sensor orientation)
            float wantFront = MapFaceExtent(sm.Forward, refMat, extFwd, extBack, extLeft, extRight, extUp, extDown);
            float wantBack = MapFaceExtent(sm.Backward, refMat, extFwd, extBack, extLeft, extRight, extUp, extDown);
            float wantLeft = MapFaceExtent(sm.Left, refMat, extFwd, extBack, extLeft, extRight, extUp, extDown);
            float wantRight = MapFaceExtent(sm.Right, refMat, extFwd, extBack, extLeft, extRight, extUp, extDown);
            float wantTop = MapFaceExtent(sm.Up, refMat, extFwd, extBack, extLeft, extRight, extUp, extDown);
            float wantBottom = MapFaceExtent(sm.Down, refMat, extFwd, extBack, extLeft, extRight, extUp, extDown);

            if (Mx.Abs(AvoidSensor.FrontExtend - wantFront) > 0.25f) AvoidSensor.FrontExtend = wantFront;
            if (Mx.Abs(AvoidSensor.BackExtend - wantBack) > 0.25f) AvoidSensor.BackExtend = wantBack;
            if (Mx.Abs(AvoidSensor.RightExtend - wantRight) > 0.25f) AvoidSensor.RightExtend = wantRight;
            if (Mx.Abs(AvoidSensor.LeftExtend - wantLeft) > 0.25f) AvoidSensor.LeftExtend = wantLeft;
            if (Mx.Abs(AvoidSensor.TopExtend - wantTop) > 0.25f) AvoidSensor.TopExtend = wantTop;
            if (Mx.Abs(AvoidSensor.BottomExtend - wantBottom) > 0.25f) AvoidSensor.BottomExtend = wantBottom;
        }

        Vector3D _tDir;
        MatrixD _tRef;
        double _tX, _tY, _tZ, _tMargin;
        float _tReach;

        // Travel box: long reach on the sensor face(s) pointing along travelDir, hull + margin on the sides,
        // and a tight 1 m extent behind, so the worker looks where it is flying and not back toward where it came from.
        public void SetSensorTravelBox(Vector3D travelDir, double reach, double margin)
        {
            if (AvoidSensor == null || AvoidSensor.Cls()) return;
            MatrixD sm = AvoidSensor.Wm();
            _tRef = Controller != null && !Controller.Cls() ? Controller.Wm() : sm;
            if (travelDir.Lsq() < 0.01) _tDir = _tRef.Forward;
            else _tDir = Mx.Nrm(travelDir);
            Vector3D sRel = AvoidSensor.Pos() - _tRef.Translation;
            _tX = Mx.Dot(sRel, _tRef.Right);
            _tY = Mx.Dot(sRel, _tRef.Up);
            _tZ = Mx.Dot(sRel, _tRef.Backward);
            _tReach = (float)FlightMath.Clamp(reach, 1.0, 50.0);
            _tMargin = margin;
            float w = TravelFace(sm.Forward);
            if (Mx.Abs(AvoidSensor.FrontExtend - w) > 0.25f) AvoidSensor.FrontExtend = w;
            w = TravelFace(sm.Backward);
            if (Mx.Abs(AvoidSensor.BackExtend - w) > 0.25f) AvoidSensor.BackExtend = w;
            w = TravelFace(sm.Right);
            if (Mx.Abs(AvoidSensor.RightExtend - w) > 0.25f) AvoidSensor.RightExtend = w;
            w = TravelFace(sm.Left);
            if (Mx.Abs(AvoidSensor.LeftExtend - w) > 0.25f) AvoidSensor.LeftExtend = w;
            w = TravelFace(sm.Up);
            if (Mx.Abs(AvoidSensor.TopExtend - w) > 0.25f) AvoidSensor.TopExtend = w;
            w = TravelFace(sm.Down);
            if (Mx.Abs(AvoidSensor.BottomExtend - w) > 0.25f) AvoidSensor.BottomExtend = w;
        }

        float TravelFace(Vector3D face)
        {
            double a = Mx.Dot(face, _tDir);
            double ext;
            if (a >= 0.45) ext = _tReach;
            else if (a <= -0.45) ext = 1.0;
            else ext = HullExitAlong(face) + _tMargin;
            return (float)FlightMath.Clamp(ext, 1.0, 50.0);
        }

        // Distance from the sensor to the hull boundary along a world direction (controller-frame hull box).
        double HullExitAlong(Vector3D dir)
        {
            double dx = Mx.Dot(dir, _tRef.Right);
            double dy = Mx.Dot(dir, _tRef.Up);
            double dz = Mx.Dot(dir, _tRef.Backward);
            double t = 50.0;
            if (dx > 0.0001) t = Mx.Min(t, (_hullMax.X - _tX) / dx);
            else if (dx < -0.0001) t = Mx.Min(t, (_hullMin.X - _tX) / dx);
            if (dy > 0.0001) t = Mx.Min(t, (_hullMax.Y - _tY) / dy);
            else if (dy < -0.0001) t = Mx.Min(t, (_hullMin.Y - _tY) / dy);
            if (dz > 0.0001) t = Mx.Min(t, (_hullMax.Z - _tZ) / dz);
            else if (dz < -0.0001) t = Mx.Min(t, (_hullMin.Z - _tZ) / dz);
            return Mx.Max(0.0, t);
        }
        public void SetSensorDetectPlayers(bool on)
        {
            if (AvoidSensor == null || AvoidSensor.Cls()) return;
            if (AvoidSensor.DetectPlayers != on) AvoidSensor.DetectPlayers = on;
        }
        // Sizes the sensor box tightly around the full ship hull + uniform margin on all 6 sides (shaft exit clearance check)
        public void SetSensorHullClearanceBox(double margin)
        {
            if (AvoidSensor == null || AvoidSensor.Cls()) return;
            MatrixD sm = AvoidSensor.Wm();
            MatrixD refMat = Controller != null && !Controller.Cls() ? Controller.Wm() : sm;
            float extFwd = (float)FlightMath.Clamp(SensorNoseOffset + margin, 1.0, 50.0);
            float extBack = (float)FlightMath.Clamp(_sB + margin, 1.0, 50.0);
            float extLeft = (float)FlightMath.Clamp(_sL + margin, 1.0, 50.0);
            float extRight = (float)FlightMath.Clamp(_sR + margin, 1.0, 50.0);
            float extUp = (float)FlightMath.Clamp(_sU + margin, 1.0, 50.0);
            float extDown = (float)FlightMath.Clamp(_sD + margin, 1.0, 50.0);

            float wantFront = MapFaceExtent(sm.Forward, refMat, extFwd, extBack, extLeft, extRight, extUp, extDown);
            float wantBack = MapFaceExtent(sm.Backward, refMat, extFwd, extBack, extLeft, extRight, extUp, extDown);
            float wantLeft = MapFaceExtent(sm.Left, refMat, extFwd, extBack, extLeft, extRight, extUp, extDown);
            float wantRight = MapFaceExtent(sm.Right, refMat, extFwd, extBack, extLeft, extRight, extUp, extDown);
            float wantTop = MapFaceExtent(sm.Up, refMat, extFwd, extBack, extLeft, extRight, extUp, extDown);
            float wantBottom = MapFaceExtent(sm.Down, refMat, extFwd, extBack, extLeft, extRight, extUp, extDown);

            if (Mx.Abs(AvoidSensor.FrontExtend - wantFront) > 0.15f) AvoidSensor.FrontExtend = wantFront;
            if (Mx.Abs(AvoidSensor.BackExtend - wantBack) > 0.15f) AvoidSensor.BackExtend = wantBack;
            if (Mx.Abs(AvoidSensor.RightExtend - wantRight) > 0.15f) AvoidSensor.RightExtend = wantRight;
            if (Mx.Abs(AvoidSensor.LeftExtend - wantLeft) > 0.15f) AvoidSensor.LeftExtend = wantLeft;
            if (Mx.Abs(AvoidSensor.TopExtend - wantTop) > 0.15f) AvoidSensor.TopExtend = wantTop;
            if (Mx.Abs(AvoidSensor.BottomExtend - wantBottom) > 0.15f) AvoidSensor.BottomExtend = wantBottom;
        }

        // Sizes the approach sensor to inset sub-box [boxIndex] (strictly inside the drill footprint) with forward lookahead;
        // rear = true mirrors it to reach lookahead past the hull rear instead (backout).
        public void SetSensorApproachBox(int boxIndex, double lookahead, bool rear = false)
        {
            if (AvoidSensor == null || AvoidSensor.Cls()) return;
            if (boxIndex < 0 || boxIndex >= ApproachBoxCount) boxIndex = 0;
            SensorSubBox box = ApproachBoxes[boxIndex];

            MatrixD sm = AvoidSensor.Wm();
            MatrixD refMat = Controller != null && !Controller.Cls() ? Controller.Wm() : sm;
            Vector3D sRel = AvoidSensor.Pos() - refMat.Translation;
            double sX = Mx.Dot(sRel, refMat.Right);
            double sY = Mx.Dot(sRel, refMat.Up);

            float extFwd = rear ? 0.1f : (float)FlightMath.Clamp(SensorDrillTipOffset + lookahead, 0.5, 50.0);
            float extBack = rear ? (float)FlightMath.Clamp(_sB + lookahead, 0.5, 50.0) : 0.1f;
            float extRight = (float)FlightMath.Clamp(box.MaxX - sX, 0.1, 50.0);
            float extLeft = (float)FlightMath.Clamp(sX - box.MinX, 0.1, 50.0);
            float extUp = (float)FlightMath.Clamp(box.MaxY - sY, 0.1, 50.0);
            float extDown = (float)FlightMath.Clamp(sY - box.MinY, 0.1, 50.0);

            float wantFront = MapFaceExtent(sm.Forward, refMat, extFwd, extBack, extLeft, extRight, extUp, extDown);
            float wantBack = MapFaceExtent(sm.Backward, refMat, extFwd, extBack, extLeft, extRight, extUp, extDown);
            float wantLeft = MapFaceExtent(sm.Left, refMat, extFwd, extBack, extLeft, extRight, extUp, extDown);
            float wantRight = MapFaceExtent(sm.Right, refMat, extFwd, extBack, extLeft, extRight, extUp, extDown);
            float wantTop = MapFaceExtent(sm.Up, refMat, extFwd, extBack, extLeft, extRight, extUp, extDown);
            float wantBottom = MapFaceExtent(sm.Down, refMat, extFwd, extBack, extLeft, extRight, extUp, extDown);

            if (Mx.Abs(AvoidSensor.FrontExtend - wantFront) > 0.1f) AvoidSensor.FrontExtend = wantFront;
            if (Mx.Abs(AvoidSensor.BackExtend - wantBack) > 0.1f) AvoidSensor.BackExtend = wantBack;
            if (Mx.Abs(AvoidSensor.RightExtend - wantRight) > 0.1f) AvoidSensor.RightExtend = wantRight;
            if (Mx.Abs(AvoidSensor.LeftExtend - wantLeft) > 0.1f) AvoidSensor.LeftExtend = wantLeft;
            if (Mx.Abs(AvoidSensor.TopExtend - wantTop) > 0.1f) AvoidSensor.TopExtend = wantTop;
            if (Mx.Abs(AvoidSensor.BottomExtend - wantBottom) > 0.1f) AvoidSensor.BottomExtend = wantBottom;
        }

        readonly double[] _dmgAxis = new double[6];

        public bool HasCriticalDamage()
        {
            if (Controller == null || Controller.Cls() || !Controller.IsFunctional) return true;
            if (DockConnector == null || DockConnector.Cls() || !DockConnector.IsFunctional) return true;

            int workingDrills = 0;
            for (int i = 0; i < Drills.Cnt(); i++)
            {
                IMyShipDrill d = Drills[i];
                if (d == null || d.Cls() || !d.IsFunctional) return true;
                workingDrills++;
            }
            if (workingDrills == 0) return true;
            if (!SensorOk()) return true;

            int workingGyros = 0;
            for (int i = 0; i < Gyros.Cnt(); i++)
                if (Gyros[i] != null && !Gyros[i].Cls() && Gyros[i].IsFunctional) workingGyros++;
            if (workingGyros == 0) return true;

            FlightMath.SumThrustAxes(Thrusters, Controller.Wm(), AxisForce);
            // Damage check counts switched-off thrusters: docked power-down turns them off, which was cancelling the auto-resume
            FlightMath.SumThrustAxes(Thrusters, Controller.Wm(), _dmgAxis, true);
            if (!FlightMath.HasAllSixThrustAxes(_dmgAxis)) return true;

            return false;
        }
    }
}
