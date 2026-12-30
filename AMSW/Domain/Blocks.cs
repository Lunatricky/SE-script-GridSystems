using System;
using System.Collections.Generic;
using Sandbox.ModAPI.Ingame;
using SpaceEngineers.Game.ModAPI.Ingame;
using VRage.Game;
using VRage.Game.ModAPI.Ingame;
using VRageMath;

namespace IngameScript
{
    partial class Program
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
                return !IsE(tag) && !IsE(text)
                    && text.IxI(tag) >= 0;
            }

            static void ApplyTagFilter<T>(List<T> all, List<T> dest, string tag) where T : class, IMyTerminalBlock
            {
                dest.Clear();
                if (!IsE(tag))
                {
                    for (var i = 0; i < all.Cnt(); i++)
                    {
                        if (HasTag(all[i].CustomName, tag))
                            dest.Add(all[i]);
                    }
                    if (dest.Cnt() > 0) return;
                }
                for (var i = 0; i < all.Cnt(); i++)
                    dest.Add(all[i]);
            }

            // Controllers facing the drill direction come first: spacing, hull size and shaft flight use the
            // controller's Right/Up, so a rotated seat (e.g. a standing cockpit) would put the hull length into
            // the shaft spacing. Within a pass: main cockpit, cockpit, remote, first.
            IMyShipController PickController(List<IMyShipController> list, List<IMyShipDrill> drills)
            {
                var df = Zero;
                for (var i = 0; i < drills.Cnt() && df.Lsq() < 0.5; i++)
                    if (drills[i] != null && !drills[i].Cls()) df = drills[i].WorldMatrix.Forward;
                for (var pass = df.Lsq() > 0.5 ? 0 : 1; pass < 2; pass++)
                {
                    IMyShipController mainCockpit = null, cockpit = null, remote = null, first = null;
                    for (var i = 0; i < list.Cnt(); i++)
                    {
                        var sc = list[i];
                        if (pass == 0 && Dot(sc.WorldMatrix.Forward, df) < 0.9) continue;
                        if (first == null) first = sc;
                        if (sc.IsMainCockpit && mainCockpit == null) mainCockpit = sc;
                        if (cockpit == null && (sc is IMyCockpit)) cockpit = sc;
                        if (remote == null && (sc is IMyRemoteControl)) remote = sc;
                    }
                    var pick = mainCockpit ?? cockpit ?? remote ?? first;
                    if (pick != null) return pick;
                }
                return null;
            }

            bool IsDockedManagedType(IMyFunctionalBlock fb, bool isAmsLcd)
            {
                return fb is IMyThrust
                    || fb is IMyGyro
                    || fb is IMyMechanicalConnectionBlock
                    || fb is IMyReflectorLight
                    || fb is IMySearchlight
                    || fb is IMySensorBlock
                    || fb is IMyLaserAntenna
                    || fb is IMyBeacon
                    || fb is IMyOreDetector
                    || fb is IMyEmotionControllerBlock
                    || fb is IMyProgrammableBlock
                    || (fb is IMyTextPanel && !isAmsLcd);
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

                for (var i = 0; i < _scanBuf.Cnt(); i++)
                {
                    var b = _scanBuf[i];
                    if (b == null || b.Cls() || b.CubeGrid != me.CubeGrid) continue;

                    var isAmsLcd = No;
                    var lcd = b as IMyTextPanel;
                    if (lcd != null && HasTag(lcd.CustomName, cfg.LcdTag))
                    {
                        Lcds.Add(lcd);
                        isAmsLcd = Yes;
                    }

                    // Collect FS-style docked power-down blocks (never Me, never IMyRadioAntenna so IGC always wakes worker)
                    var fb = b as IMyFunctionalBlock;
                    if (fb != null && fb != me)
                    {
                        var ignored = HasTag(fb.CustomName, cfg.IgnoreTag) || HasTag(fb.CustomData, cfg.IgnoreTag);
                        if (!ignored)
                        {
                            if (Antenna == null) Antenna = fb as IMyRadioAntenna;
                            var tool = fb as IMyShipToolBase;
                            if (tool != null)
                                DockedToolBlocks.Add(tool);
                            else if (!(fb is IMyRadioAntenna) && IsDockedManagedType(fb, isAmsLcd))
                                DockedOffBlocks.Add(fb);
                        }
                    }

                    var sc = b as IMyShipController;
                    if (sc != null) { _allCtrls.Add(sc); continue; }

                    var d = b as IMyShipDrill;
                    if (d != null) { _allDrills.Add(d); continue; }

                    var cc = b as IMyCargoContainer;
                    if (cc != null) { _allCargo.Add(cc); continue; }

                    var conn = b as IMyShipConnector;
                    if (conn != null) { _allConns.Add(conn); continue; }

                    var sorter = b as IMyConveyorSorter;
                    if (sorter != null)
                    {
                        if (IsStoneSorter(sorter)) StoneSorters.Add(sorter);
                        continue;
                    }

                    var th = b as IMyThrust;
                    if (th != null) { Thrusters.Add(th); continue; }

                    var gy = b as IMyGyro;
                    if (gy != null) { Gyros.Add(gy); continue; }

                    var bat = b as IMyBatteryBlock;
                    if (bat != null)
                    {
                        if (BackupBattery == null && HasTag(bat.CustomName, "backup"))
                            BackupBattery = bat;
                        else
                            Batteries.Add(bat);
                        continue;
                    }

                    var tank = b as IMyGasTank;
                    if (tank != null)
                    {
                        AllGasTanks.Add(tank);
                        if (tank.BlockDefinition.SubtypeName.IxI("Hydrogen") >= 0)
                            H2Tanks.Add(tank);
                        continue;
                    }

                    var sens = b as IMySensorBlock;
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
                    SumThrustAxes(Thrusters, Controller.Wm(), AxisForce);
            }

            bool IsStoneSorter(IMyConveyorSorter s)
            {
                if (s.Mode != MyConveyorSorterMode.Whitelist) return No;
                _filterBuf.Clear();
                s.GetFilterList(_filterBuf);
                for (var i = 0; i < _filterBuf.Cnt(); i++)
                {
                    var f = _filterBuf[i];
                    if (f.ItemId == (MyDefinitionId)MyItemType.MakeOre("Stone"))
                        return Yes;
                }
                return No;
            }

            void ClassifyConnectors(WorkerSettings cfg)
            {
                // First identify stone ejectors: explicit Ejector tag if any match, else ThrowOut / name heuristic
                if (!IsE(cfg.EjectorTag))
                {
                    for (var i = 0; i < _allConns.Cnt(); i++)
                    {
                        if (HasTag(_allConns[i].CustomName, cfg.EjectorTag))
                            EjectConnectors.Add(_allConns[i]);
                    }
                }

                if (EjectConnectors.Cnt() == 0)
                {
                    for (var i = 0; i < _allConns.Cnt(); i++)
                    {
                        var c = _allConns[i];
                        var namedEject = c.CustomName.IxI("eject") >= 0
                            || c.CustomName.IxI("stone") >= 0
                            || c.CustomName.IxI("poop") >= 0;
                        if (c.ThrowOut || namedEject || (c.CollectAll && !c.IsConnected && c.EntityId != SavedDockConnId))
                            EjectConnectors.Add(c);
                    }
                }

                for (var i = 0; i < _allConns.Cnt(); i++)
                {
                    var c = _allConns[i];
                    if (!EjectConnectors.Contains(c))
                        _nonEjectConns.Add(c);
                }

                ApplyTagFilter(_nonEjectConns, _dockCandidates, cfg.DockConnectorTag);

                // Pick docking connector: saved ID > currently connected > first candidate
                if (SavedDockConnId != 0)
                {
                    for (var i = 0; i < _dockCandidates.Cnt(); i++)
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
                    for (var i = 0; i < _dockCandidates.Cnt(); i++)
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
                DrillCenterLocal = Zero;
                if (Controller == null) return;
                var m = Controller.Wm();
                var sum = Zero;
                var n = 0;
                for (var i = 0; i < Drills.Cnt(); i++)
                {
                    var d = Drills[i];
                    if (d == null || d.Cls() || !d.Fn()) continue;
                    sum += d.Pos();
                    n++;
                }
                if (n == 0) return;
                var off = sum / n - m.Translation;
                DrillCenterLocal = V3(Dot(off, m.Right), Dot(off, m.Up), Dot(off, m.Forward));
            }

            public Vector3D GetDrillCenterWorld()
            {
                if (Controller == null) return Zero;
                var m = Controller.Wm();
                return m.Translation + m.Right * DrillCenterLocal.X + m.Up * DrillCenterLocal.Y + m.Forward * DrillCenterLocal.Z;
            }

            // Controller position that puts the drill center on drillTarget once aligned to (shaftFwd, shaftUp); Cross(Fwd, Up) == Right
            public Vector3D ControllerTargetForDrillPoint(Vector3D drillTarget, Vector3D shaftFwd, Vector3D shaftUp)
            {
                var right = Nrm(Crs(shaftFwd, shaftUp));
                var up = Crs(right, shaftFwd);
                return drillTarget - (right * DrillCenterLocal.X + up * DrillCenterLocal.Y + shaftFwd * DrillCenterLocal.Z);
            }

            SensorSubBox MakeSubBox(double minX, double maxX, double minY, double maxY)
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
                if (g == null) { TrimGrid = null; TrimPending = No; return; }
                var same = _trimId == g.EntityId && _trimKMin == g.Min && _trimKMax == g.Max;
                if (same && !TrimPending) return;
                if (!same)
                {
                    // New grid or changed bounds: start over. Until the trim finishes the untrimmed box is used.
                    TrimGrid = null;
                    _trimId = g.EntityId;
                    _trimKMin = g.Min;
                    _trimKMax = g.Max;
                    _pK = int.MinValue;
                    HasProfile = No;
                    _tLo[0] = g.Min.X; _tLo[1] = g.Min.Y; _tLo[2] = g.Min.Z;
                    _tHi[0] = g.Max.X; _tHi[1] = g.Max.Y; _tHi[2] = g.Max.Z;
                    _tSide = 0;
                    _tK = 0;
                    _tSkip = 2;
                    if (Controller != null)
                    {
                        var f = Tn(Controller.Wm().Forward, MatrixD.Transpose(g.Wm()));
                        double ax = Abs(f.X), ay = Abs(f.Y), az = Abs(f.Z);
                        _tSkip = ax > ay ? (ax > az ? 0 : 2) : (ay > az ? 1 : 2);
                    }
                    TrimPending = Yes;
                }
                // Resumable: a layer scan can cost more than one run's instruction budget, so progress
                // (side, layers removed) is kept and the next run continues where this one stopped.
                _tCut = No;
                while (_tSide < 6)
                {
                    var a = _tSide >> 1;
                    var hi = (_tSide & 1) != 0;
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
                TrimMin = V3(_tLo[0] - 0.5, _tLo[1] - 0.5, _tLo[2] - 0.5) * gs;
                TrimMax = V3(_tHi[0] + 0.5, _tHi[1] + 0.5, _tHi[2] + 0.5) * gs;
                TrimGrid = g;
                TrimPending = No;
            }

            // Continues an unfinished hull trim (call at the start of a run for a fresh instruction budget).
            // Returns true once when the trim completes and hull size, spacing and hull reach were recomputed.
            public bool ContinueTrim(IMyProgrammableBlock me, WorkerSettings cfg)
            {
                if (!TrimPending || me == null) return No;
                TrimHull(_rootGrid);
                if (TrimPending) return No;
                ComputeDrillSpacing(cfg);
                ComputeBoundsAndSensor(me, cfg);
                return Yes;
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
                    var n = (_tHi[a] - _tLo[a] + 1) * 4;
                    if (_pLy.Length < n) _pLy = new int[n];
                    _pK = _tLo[a];
                }
                for (; _pK <= _tHi[a]; _pK++)
                {
                    int mnB = int.MaxValue, mxB = int.MinValue, mnD = int.MaxValue, mxD = int.MinValue;
                    for (var i = _tLo[b]; i <= _tHi[b]; i++)
                    {
                        if (Rt != null && Rt.CurrentInstructionCount > Rt.MaxInstructionCount / 2) return No;
                        for (var j = _tLo[d]; j <= _tHi[d]; j++)
                        {
                            if (i >= mnB && i <= mxB && j >= mnD && j <= mxD) continue;
                            var p = a == 0 ? new Vector3I(_pK, i, j) : a == 1 ? new Vector3I(i, _pK, j) : new Vector3I(i, j, _pK);
                            if (!g.CubeExists(p)) continue;
                            if (i < mnB) mnB = i;
                            if (i > mxB) mxB = i;
                            if (j < mnD) mnD = j;
                            if (j > mxD) mxD = j;
                        }
                    }
                    var o = (_pK - _tLo[a]) * 4;
                    _pLy[o] = mnB;
                    _pLy[o + 1] = mxB;
                    _pLy[o + 2] = mnD;
                    _pLy[o + 3] = mxD;
                }
                HasProfile = Yes;
                return Yes;
            }

            // Profile boxes in the controller frame relative to the drill center, 6 values each: f0, f1 (Forward), r0, r1 (Right),
            // u0, u1 (Up). One box per scanned layer of the main grid plus one per mechanical subgrid.
            bool BuildProfile()
            {
                _prof.Clear();
                var g = TrimGrid;
                if (!HasProfile || g == null || Controller == null || Controller.CubeGrid != g) return No;
                int a = _tSkip, b = a == 0 ? 1 : 0, d = a == 2 ? 1 : 2;
                double gs = g.GridSize;
                var gm = g.Wm();
                for (var k = _tLo[a]; k <= _tHi[a]; k++)
                {
                    var o = (k - _tLo[a]) * 4;
                    if (_pLy[o] > _pLy[o + 1]) continue;
                    Vector3D lo = Zero, hi = Zero;
                    lo.SetDim(a, (k - 0.5) * gs);
                    hi.SetDim(a, (k + 0.5) * gs);
                    lo.SetDim(b, (_pLy[o] - 0.5) * gs);
                    hi.SetDim(b, (_pLy[o + 1] + 0.5) * gs);
                    lo.SetDim(d, (_pLy[o + 2] - 0.5) * gs);
                    hi.SetDim(d, (_pLy[o + 3] + 0.5) * gs);
                    AddProfBox(lo, hi, gm);
                }
                CollectConstructGrids(_gts, _rootGrid, _profGrids);
                for (var i = 0; i < _profGrids.Cnt(); i++)
                {
                    var s = _profGrids[i];
                    if (s == null || s == g || s.Closed) continue;
                    double ss = s.GridSize;
                    AddProfBox(V3(s.Min.X - 0.5, s.Min.Y - 0.5, s.Min.Z - 0.5) * ss, V3(s.Max.X + 0.5, s.Max.Y + 0.5, s.Max.Z + 0.5) * ss, s.Wm());
                }
                _profGrids.Clear();
                return _prof.Cnt() > 0;
            }

            void AddProfBox(Vector3D lo, Vector3D hi, MatrixD gm)
            {
                var m = Controller.Wm();
                var dc = GetDrillCenterWorld();
                double f0 = DMax, f1 = DMin, r0 = DMax, r1 = DMin, u0 = DMax, u1 = DMin;
                for (var c = 0; c < 8; c++)
                {
                    var p = Tf(V3((c & 1) == 0 ? lo.X : hi.X, (c & 2) == 0 ? lo.Y : hi.Y, (c & 4) == 0 ? lo.Z : hi.Z), gm) - dc;
                    double f = Dot(p, m.Forward), r = Dot(p, m.Right), u = Dot(p, m.Up);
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
                if (!BuildProfile()) return No;
                var top = DMin;
                for (var i = 0; i < _prof.Cnt(); i += 6)
                {
                    var wider = -_prof[i + 2] > cL + 0.05 || _prof[i + 3] > cR + 0.05 || -_prof[i + 4] > cD + 0.05 || _prof[i + 5] > cU + 0.05;
                    if (wider && _prof[i + 1] > top) top = _prof[i + 1];
                }
                InL = InR = InD = InU = 0.0;
                var any = No;
                for (var i = 0; i < _prof.Cnt(); i += 6)
                {
                    if (top > DMin && _prof[i] < top - 0.01) continue;
                    any = Yes;
                    InL = Max(InL, -_prof[i + 2]);
                    InR = Max(InR, _prof[i + 3]);
                    InD = Max(InD, -_prof[i + 4]);
                    InU = Max(InU, _prof[i + 5]);
                }
                if (!any) { InL = cL; InR = cR; InD = cD; InU = cU; }
                return Yes;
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
                for (var pass = 0; pass < 2; pass++)
                {
                    double nL = 0.0, nR = 0.0, nD = 0.0, nU = 0.0, wf = DMax, wb = DMin;
                    for (var i = 0; i < _prof.Cnt(); i += 6)
                    {
                        if (NbTouch(i, eL, eR, eD, eU, gap - 0.01))
                        {
                            if (-_prof[i + 1] < wf) wf = -_prof[i + 1];
                            if (-_prof[i] > wb) wb = -_prof[i];
                            continue;
                        }
                        nL = Max(nL, -_prof[i + 2]);
                        nR = Max(nR, _prof[i + 3]);
                        nD = Max(nD, -_prof[i + 4]);
                        nU = Max(nU, _prof[i + 5]);
                    }
                    if (pass == 1 && wb > wf) { WideF = wf; WideB = wb; }
                    eL = Max(eL, nL);
                    eR = Max(eR, nR);
                    eD = Max(eD, nD);
                    eU = Max(eU, nU);
                }
            }

            // Brick-row pitch: the next row (shifted p / 2 sideways) drops until its cut bottom meets this row's cut top, checked on
            // 48 columns over one pitch. Cut = discs of radius c around the drill centers (x0 = leftmost drill). Valleys between drills
            // are filled first (a head's own uncut strips are not a reason to pack rows tighter), columns with no cut are skipped.
            // Rectangular heads come out near the full cut height h; round or hex heads nest. Never above h.
            double NestPitch(double p, double c, double x0, double h)
            {
                const int N = 48;
                double[] t = new double[N], b = new double[N], u = new double[N], v = new double[N];
                var st = p / N;
                x0 -= c;
                for (var s = 0; s < N; s++) { t[s] = DMin; b[s] = DMax; }
                for (var i = 0; i < _drillLocalBuf.Cnt(); i++)
                {
                    var d = _drillLocalBuf[i];
                    for (var s = Max(0, (int)((d.X - c - x0) / st)); s < N && s * st + x0 < d.X + c; s++)
                    {
                        var e = s * st + x0 - d.X;
                        e = c * c - e * e;
                        if (e <= 0) continue;
                        e = Sqrt(e);
                        t[s] = Max(t[s], d.Y + e);
                        b[s] = Min(b[s], d.Y - e);
                    }
                }
                for (var s = 0; s < N; s++)
                {
                    u[s] = s > 0 ? Max(t[s], u[s - 1]) : t[s];
                    v[s] = s > 0 ? Min(b[s], v[s - 1]) : b[s];
                }
                double m = DMin, n = DMax;
                for (var s = N - 1; s >= 0; s--)
                {
                    m = Max(m, t[s]);
                    n = Min(n, b[s]);
                    t[s] = Min(u[s], m);
                    b[s] = Max(v[s], n);
                }
                for (var s = 0; s < N; s++)
                {
                    var k = (s + N / 2) % N;
                    if (t[s] > b[s] && t[k] > b[k]) h = Min(h, t[s] - b[k]);
                }
                return h;
            }

            bool NbTouch(int i, double eL, double eR, double eD, double eU, double c)
            {
                double px = AutoSpacingX, hx = px * 0.5, dy = AutoSpacingY;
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
                for (var i = _tLo[b]; i <= _tHi[b]; i++)
                {
                    if (Rt != null && Rt.CurrentInstructionCount > Rt.MaxInstructionCount / 2) { _tCut = Yes; return No; }
                    for (var j = _tLo[d]; j <= _tHi[d]; j++)
                    {
                        var p = a == 0 ? new Vector3I(c, i, j) : a == 1 ? new Vector3I(i, c, j) : new Vector3I(i, j, c);
                        if (!g.CubeExists(p)) continue;
                        if (++filled > cap || g.GetCubeBlock(p) != null) return No;
                    }
                }
                return Yes;
            }

            // Hull scan progress for the LCD: add-on trim (6 sides) 0-30 %, cell profile 30-100 %.
            public int HullScanPct()
            {
                if (!TrimPending) return 100;
                if (_tSide < 6) return _tSide * 5;
                int a = _tSkip, n = _tHi[a] - _tLo[a] + 1;
                var k = _pK == int.MinValue ? 0 : _pK - _tLo[a];
                return n > 0 ? 30 + Min(69, k * 70 / n) : 30;
            }

            // Full hull size projected onto the controller's Right/Up (add-on layers trimmed once the scan is done, see TrimHull).
            void ComputeHullSize()
            {
                double hullW = 0.0, hullH = 0.0;
                var hullGrid = Controller != null ? Controller.CubeGrid : _rootGrid;
                if (hullGrid != null)
                {
                    Vector3D hullCenter, halfExt;
                    double hullRadius;
                    // Whole construct: main grid plus rotor/hinge/piston/wheel subgrids, armor included.
                    ComputeConstructBounds(_gts, _rootGrid != null ? _rootGrid : hullGrid, hullGrid, out hullCenter, out halfExt, out hullRadius);
                    // halfExt is in grid-local axes: X = Right, Y = Up, Z = Backward.
                    var gwm = hullGrid.Wm();
                    var m = Controller != null ? Controller.Wm() : gwm;
                    Vector3D gx = gwm.Right, gy = gwm.Up, gz = gwm.Backward;
                    Vector3D cRight = m.Right, cUp = m.Up;
                    hullW = 2.0 * (Abs(Dot(gx, cRight)) * halfExt.X + Abs(Dot(gy, cRight)) * halfExt.Y + Abs(Dot(gz, cRight)) * halfExt.Z);
                    hullH = 2.0 * (Abs(Dot(gx, cUp)) * halfExt.X + Abs(Dot(gy, cUp)) * halfExt.Y + Abs(Dot(gz, cUp)) * halfExt.Z);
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
                    for (var i = 0; i < _prof.Cnt(); i += 6)
                    {
                        l = Max(l, -_prof[i + 2]);
                        r = Max(r, _prof[i + 3]);
                        d = Max(d, -_prof[i + 4]);
                        u = Max(u, _prof[i + 5]);
                    }
                    HullLeft = l; HullRight = r; HullDown = d; HullUp = u;
                    _hullFixW = _hullFixH = Yes;
                }
                if (cfg.HullWidthOverride > 0.5) { HullLeft = HullRight = cfg.HullWidthOverride * 0.5; _hullFixW = Yes; }
                if (cfg.HullHeightOverride > 0.5) { HullDown = HullUp = cfg.HullHeightOverride * 0.5; _hullFixH = Yes; }
                if (_hullFixW) HullW = HullLeft + HullRight;
                if (_hullFixH) HullH = HullDown + HullUp;
            }

            void ComputeDrillSpacing(WorkerSettings cfg)
            {
                _hullFixW = _hullFixH = No;
                ComputeDrillCenter();
                IsHexDrillHead = No;
                RowShiftX = 0.0;
                ColShiftY = 0.0;
                HasInShaft = No;
                WideF = 0.0;
                WideB = 0.0;
                ApproachBoxCount = 1;
                ApproachBoxes[0] = MakeSubBox(-0.6, 0.6, -0.6, 0.6);

                if (Controller == null || Drills.Cnt() == 0)
                {
                    var defSp = cfg.ShaftSpacingOverride > 0.5 ? cfg.ShaftSpacingOverride : 3.2;
                    AutoShaftSpacing = defSp;
                    AutoSpacingX = defSp;
                    AutoSpacingY = defSp;
                    ComputeHullSize();
                    return;
                }

                var m = Controller.Wm();
                var origin = Controller.Pos();
                _drillLocalBuf.Clear();
                double minR = DMax, maxR = DMin;
                double minU = DMax, maxU = DMin;

                for (var i = 0; i < Drills.Cnt(); i++)
                {
                    var d = Drills[i];
                    if (d == null || d.Cls() || !d.Fn()) continue;
                    var rel = d.Pos() - origin;
                    var r = Dot(rel, m.Right);
                    var u = Dot(rel, m.Up);
                    _drillLocalBuf.Add(new Vector2D(r, u));
                    if (r < minR) minR = r;
                    if (r > maxR) maxR = r;
                    if (u < minU) minU = u;
                    if (u > maxU) maxU = u;
                }

                if (_drillLocalBuf.Cnt() == 0)
                {
                    var defSp = cfg.ShaftSpacingOverride > 0.5 ? cfg.ShaftSpacingOverride : 3.2;
                    AutoShaftSpacing = defSp;
                    AutoSpacingX = defSp;
                    AutoSpacingY = defSp;
                    ComputeHullSize();
                    return;
                }

                var isLarge = Controller.IsLg();
                var drillStep = isLarge ? 2.5 : 1.5;

                // Voxel cut diameter = 2 x the game's drill CutOutRadius (SmallBlockDrill 1.3 m, LargeBlockDrill 1.9 m).
                var cutDiam = isLarge ? 3.8 : 2.6;
                var spanR = (maxR - minR) + cutDiam;
                var spanU = (maxU - minU) + cutDiam;

                // Detect non-rectangular (e.g. 6-drill quasi-hex / cross / diamond) heads via missing bounding-box corners
                if (_drillLocalBuf.Cnt() >= 3 && (maxR - minR) > 0.25 && (maxU - minU) > 0.25)
                {
                    var cornerThreshSq = (drillStep * 0.42) * (drillStep * 0.42);
                    var missingCorners = 0;
                    for (var cx = 0; cx < 2; cx++)
                    {
                        var cr = cx == 0 ? minR : maxR;
                        for (var cy = 0; cy < 2; cy++)
                        {
                            var cu = cy == 0 ? minU : maxU;
                            var bestSq = DMax;
                            for (var i = 0; i < _drillLocalBuf.Cnt(); i++)
                            {
                                var dr = _drillLocalBuf[i].X - cr;
                                var du = _drillLocalBuf[i].Y - cu;
                                var dsq = dr * dr + du * du;
                                if (dsq < bestSq) bestSq = dsq;
                            }
                            if (bestSq > cornerThreshSq) missingCorners++;
                        }
                    }
                    IsHexDrillHead = (missingCorners >= 2);
                }

                ComputeHullSize();
                var gap = Controller.CubeGrid.GridSize * 0.5;
                Gap = gap;
                var cutR = cutDiam * 0.5;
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
                    // Sideways pitch = the larger of the drill cut and the full hull (ladders ignored), so hulls in a row just touch.
                    // Row pitch = how far the next brick row nests into this row's cut (NestPitch), floored by the hull height.
                    // The mother adds its GapHorizontal / GapVertical to this when it locks a job.
                    var spX = Max(spanR, HullW);
                    var spY = Max(NestPitch(spX, cutR, minR, spanU), HullH);
                    AutoSpacingX = Clamp(spX, 2.2, 60.0);
                    AutoSpacingY = Clamp(spY, 2.2, 60.0);
                    AutoShaftSpacing = Min(AutoSpacingX, AutoSpacingY);
                }
                // Brick (honeycomb) rows for every head: every other row shifts sideways by half the sideways pitch.
                RowShiftX = AutoSpacingX * 0.5;
                ComputeWide(gap);

                // Build inset approach sensor box(es) strictly inside the physical drill head silhouette (0.30m/0.40m inside outer drill faces)
                var insetRad = isLarge ? 0.85 : 0.45;
                if (!IsHexDrillHead)
                {
                    ApproachBoxCount = 1;
                    ApproachBoxes[0] = MakeSubBox(minR - insetRad, maxR + insetRad, minU - insetRad, maxU + insetRad);
                }
                else
                {
                    var midR = (minR + maxR) * 0.5;
                    var midU = (minU + maxU) * 0.5;
                    var halfR = (maxR - minR) * 0.5;
                    var halfU = (maxU - minU) * 0.5;

                    // Box 0: wide-short middle band (drills near vertical middle)
                    double b0MinR = DMax, b0MaxR = DMin, b0MinU = DMax, b0MaxU = DMin;
                    var b0Count = 0;
                    // Box 1: tall-narrow center band (drills near horizontal middle)
                    double b1MinR = DMax, b1MaxR = DMin, b1MinU = DMax, b1MaxU = DMin;
                    var b1Count = 0;

                    for (var i = 0; i < _drillLocalBuf.Cnt(); i++)
                    {
                        var r = _drillLocalBuf[i].X;
                        var u = _drillLocalBuf[i].Y;
                        if (Abs(u - midU) <= halfU * 0.65)
                        {
                            b0Count++;
                            if (r < b0MinR) b0MinR = r;
                            if (r > b0MaxR) b0MaxR = r;
                            if (u < b0MinU) b0MinU = u;
                            if (u > b0MaxU) b0MaxU = u;
                        }
                        if (Abs(r - midR) <= halfR * 0.65)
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
                        var b0 = MakeSubBox(b0MinR - insetRad, b0MaxR + insetRad, b0MinU - insetRad, b0MaxU + insetRad);
                        var b1 = MakeSubBox(b1MinR - insetRad, b1MaxR + insetRad, b1MinU - insetRad, b1MaxU + insetRad);
                        var distinct = Abs(b0.MaxX - b1.MaxX) > 0.25 || Abs(b0.MinX - b1.MinX) > 0.25
                            || Abs(b0.MaxY - b1.MaxY) > 0.25 || Abs(b0.MinY - b1.MinY) > 0.25;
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
                        var coreHalfR = Max(insetRad, halfR * 0.65 + insetRad * 0.5);
                        var coreHalfU = Max(insetRad, halfU * 0.65 + insetRad * 0.5);
                        ApproachBoxes[0] = MakeSubBox(midR - coreHalfR, midR + coreHalfR, midU - coreHalfU, midU + coreHalfU);
                        ApproachBoxCount = 1;
                    }
                }
            }

            float MapFaceExtent(
                Vector3D sensorFaceDir,
                MatrixD refMat,
                float extFwd,
                float extBack,
                float extLeft,
                float extRight,
                float extUp,
                float extDown)
            {
                if (Dot(sensorFaceDir, refMat.Forward) > 0.5) return extFwd;
                if (Dot(sensorFaceDir, refMat.Backward) > 0.5) return extBack;
                if (Dot(sensorFaceDir, refMat.Left) > 0.5) return extLeft;
                if (Dot(sensorFaceDir, refMat.Right) > 0.5) return extRight;
                if (Dot(sensorFaceDir, refMat.Up) > 0.5) return extUp;
                return extDown;
            }

            // Maps the ship-frame extents onto the sensor's faces, then writes each face whose change is over tol
            // (all six wanted values first, then Front, Back, Right, Left, Top, Bottom - same order as before).
            void ApplySensorBox(MatrixD sm, MatrixD refMat, float extFwd, float extBack, float extLeft, float extRight, float extUp, float extDown, float tol)
            {
                var wantFront = MapFaceExtent(sm.Forward, refMat, extFwd, extBack, extLeft, extRight, extUp, extDown);
                var wantBack = MapFaceExtent(sm.Backward, refMat, extFwd, extBack, extLeft, extRight, extUp, extDown);
                var wantLeft = MapFaceExtent(sm.Left, refMat, extFwd, extBack, extLeft, extRight, extUp, extDown);
                var wantRight = MapFaceExtent(sm.Right, refMat, extFwd, extBack, extLeft, extRight, extUp, extDown);
                var wantTop = MapFaceExtent(sm.Up, refMat, extFwd, extBack, extLeft, extRight, extUp, extDown);
                var wantBottom = MapFaceExtent(sm.Down, refMat, extFwd, extBack, extLeft, extRight, extUp, extDown);

                if (Abs(AvoidSensor.FrontExtend - wantFront) > tol) AvoidSensor.FrontExtend = wantFront;
                if (Abs(AvoidSensor.BackExtend - wantBack) > tol) AvoidSensor.BackExtend = wantBack;
                if (Abs(AvoidSensor.RightExtend - wantRight) > tol) AvoidSensor.RightExtend = wantRight;
                if (Abs(AvoidSensor.LeftExtend - wantLeft) > tol) AvoidSensor.LeftExtend = wantLeft;
                if (Abs(AvoidSensor.TopExtend - wantTop) > tol) AvoidSensor.TopExtend = wantTop;
                if (Abs(AvoidSensor.BottomExtend - wantBottom) > tol) AvoidSensor.BottomExtend = wantBottom;
            }

            public float GetSensorForwardExtend()
            {
                if (AvoidSensor == null || AvoidSensor.Cls()) return 50.0f;
                var sm = AvoidSensor.Wm();
                var shipFwd = Controller != null && !Controller.Cls() ? Controller.Wm().Forward : sm.Forward;

                if (Dot(sm.Forward, shipFwd) > 0.5) return AvoidSensor.FrontExtend;
                if (Dot(sm.Backward, shipFwd) > 0.5) return AvoidSensor.BackExtend;
                if (Dot(sm.Left, shipFwd) > 0.5) return AvoidSensor.LeftExtend;
                if (Dot(sm.Right, shipFwd) > 0.5) return AvoidSensor.RightExtend;
                if (Dot(sm.Up, shipFwd) > 0.5) return AvoidSensor.TopExtend;
                return AvoidSensor.BottomExtend;
            }

            void ComputeBoundsAndSensor(IMyProgrammableBlock me, WorkerSettings cfg)
            {
                var refMat0 = Controller != null ? Controller.Wm() : me.Wm();
                var refGrid0 = Controller != null ? Controller.CubeGrid : me.CubeGrid;
                Vector3D gridCenter, halfExt, hullMinRef, hullMaxRef;
                ComputeConstructBox(_gts, me.CubeGrid, refGrid0, out gridCenter, out halfExt, out MinerRadius, out hullMinRef, out hullMaxRef);
                // Convert the construct box from refGrid0 axes into the reference (controller) frame.
                var gwm0 = refGrid0.Wm();
                _hullMin = V3(DMax);
                _hullMax = V3(DMin);
                for (var c = 0; c < 8; c++)
                {
                    var corner = V3((c & 1) == 0 ? hullMinRef.X : hullMaxRef.X, (c & 2) == 0 ? hullMinRef.Y : hullMaxRef.Y, (c & 4) == 0 ? hullMinRef.Z : hullMaxRef.Z);
                    var w = gwm0.Translation + gwm0.Right * corner.X + gwm0.Up * corner.Y + gwm0.Backward * corner.Z;
                    var rel = w - refMat0.Translation;
                    var p = V3(Dot(rel, refMat0.Right), Dot(rel, refMat0.Up), Dot(rel, refMat0.Backward));
                    _hullMin = Vector3D.Min(_hullMin, p);
                    _hullMax = Vector3D.Max(_hullMax, p);
                }
                HullRearExtent = Max(0.5, _hullMax.Z + DrillCenterLocal.Z);
                HullLength = Max(0.0, _hullMax.Z - _hullMin.Z);
                HullFwd = Max(0.1, -_hullMin.Z - DrillCenterLocal.Z);
                if (!_hullFixW)
                {
                    HullLeft = Max(0.1, DrillCenterLocal.X - _hullMin.X);
                    HullRight = Max(0.1, _hullMax.X - DrillCenterLocal.X);
                }
                if (!_hullFixH)
                {
                    HullDown = Max(0.1, DrillCenterLocal.Y - _hullMin.Y);
                    HullUp = Max(0.1, _hullMax.Y - DrillCenterLocal.Y);
                }
                SensorNoseOffset = 2.0;
                SensorDrillTipOffset = 2.0;

                ApplyTagFilter(_allSensors, _filtSensors, cfg.SensorTag);
                if (_filtSensors.Cnt() == 0) return;

                var refMat = Controller != null ? Controller.Wm() : me.Wm();

                // Accept ANY sensor orientation: prefer working > functional, tie-break by closest to nose
                IMySensorBlock best = null;
                var bestWorking = No;
                var bestFwdPos = DMin;

                for (var i = 0; i < _filtSensors.Cnt(); i++)
                {
                    var s = _filtSensors[i];
                    if (s == null || s.Cls() || !s.Fn()) continue;
                    var working = s.IsWorking;
                    var fwdPos = Dot(s.Pos() - gridCenter, refMat.Forward);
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
                if (!AvoidSensor.DetectAsteroids) AvoidSensor.DetectAsteroids = Yes;
                if (!AvoidSensor.DetectSmallShips) AvoidSensor.DetectSmallShips = Yes;
                if (!AvoidSensor.DetectLargeShips) AvoidSensor.DetectLargeShips = Yes;
                if (!AvoidSensor.DetectStations) AvoidSensor.DetectStations = Yes;
                if (AvoidSensor.DetectSubgrids) AvoidSensor.DetectSubgrids = No;
                if (AvoidSensor.DetectPlayers) AvoidSensor.DetectPlayers = No;
                if (AvoidSensor.DetectFloatingObjects) AvoidSensor.DetectFloatingObjects = No;
                if (!AvoidSensor.DetectOwner) AvoidSensor.DetectOwner = Yes;
                if (!AvoidSensor.DetectFriendly) AvoidSensor.DetectFriendly = Yes;
                if (!AvoidSensor.DetectNeutral) AvoidSensor.DetectNeutral = Yes;
                if (!AvoidSensor.DetectEnemy) AvoidSensor.DetectEnemy = Yes;

                var sm = AvoidSensor.Wm();
                var sensorPos = AvoidSensor.Pos();

                // Compute full construct extents (main grid + mechanical subgrids) from the sensor position in the reference frame
                var sRel = sensorPos - refMat.Translation;
                var sX = Dot(sRel, refMat.Right);
                var sY = Dot(sRel, refMat.Up);
                var sZ = Dot(sRel, refMat.Backward);
                var distFwd = Max(0.0, sZ - _hullMin.Z);
                var distBack = Max(0.0, _hullMax.Z - sZ);
                var distRight = Max(0.0, _hullMax.X - sX);
                var distLeft = Max(0.0, sX - _hullMin.X);
                var distUp = Max(0.0, _hullMax.Y - sY);
                var distDown = Max(0.0, sY - _hullMin.Y);

                SensorNoseOffset = distFwd;
                var drillTipFwd = DMin;
                var drillHalfLen = (me.IsLg()) ? 2.5 : 1.5;
                for (var i = 0; i < Drills.Cnt(); i++)
                {
                    var d = Drills[i];
                    if (d == null || d.Cls() || !d.Fn()) continue;
                    var tip = Dot(d.Pos() - sensorPos, refMat.Forward) + drillHalfLen;
                    if (tip > drillTipFwd) drillTipFwd = tip;
                }
                SensorDrillTipOffset = drillTipFwd > DMin ? Max(0.1, drillTipFwd) : Max(0.1, distFwd);

                _sB = distBack; _sL = distLeft; _sR = distRight; _sU = distUp; _sD = distDown;
                SetSensorBox(50, cfg.SensorMargin);
            }

            double _sB, _sL, _sR, _sU, _sD;
            readonly double[] _pe = new double[6];

            // Stuck probe box (controller frame, faces in Base6Directions order F B L R U D): face f at hull + g, its
            // opposite face at the sensor (0.1 m), the other four 0.5 m inside the hull, so only that side can see voxel.
            public void SetSensorProbe(int f, double g)
            {
                if (AvoidSensor == null || AvoidSensor.Cls() || Controller == null || Controller.Cls()) return;
                _pe[0] = SensorNoseOffset; _pe[1] = _sB; _pe[2] = _sL; _pe[3] = _sR; _pe[4] = _sU; _pe[5] = _sD;
                for (var i = 0; i < 6; i++) _pe[i] = Clamp(i == f ? _pe[i] + g : i == (f ^ 1) ? 0.1 : _pe[i] - 0.5, 0.1, 50.0);
                ApplySensorBox(AvoidSensor.Wm(), Controller.Wm(), (float)_pe[0], (float)_pe[1], (float)_pe[2], (float)_pe[3], (float)_pe[4], (float)_pe[5], 0.05f);
            }

            // Sensor is required for jobs; docked power-down may switch it off, so check functional, not working
            public bool SensorOk()
            {
                return AvoidSensor != null && !AvoidSensor.Cls() && AvoidSensor.Fn();
            }

            // Sizes the sensor box in the controller frame (fwd = forward reach from sensor), mapped onto any sensor orientation
            public void SetSensorBox(double fwd, double margin)
            {
                if (AvoidSensor == null || AvoidSensor.Cls()) return;
                var sm = AvoidSensor.Wm();
                var refMat = Controller != null && !Controller.Cls() ? Controller.Wm() : sm;
                var extFwd = (float)Clamp(fwd, 1.0, 50.0);
                var extBack = (float)Clamp(Max(2.0, _sB + 1.0), 1.0, 50.0);
                var extLeft = (float)Clamp(_sL + margin, 1.0, 50.0);
                var extRight = (float)Clamp(_sR + margin, 1.0, 50.0);
                var extUp = (float)Clamp(_sU + margin, 1.0, 50.0);
                var extDown = (float)Clamp(_sD + margin, 1.0, 50.0);

                // Map ship-frame extents onto the sensor block's local faces (supports any sensor orientation)
                ApplySensorBox(sm, refMat, extFwd, extBack, extLeft, extRight, extUp, extDown, 0.25f);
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
                var sm = AvoidSensor.Wm();
                _tRef = Controller != null && !Controller.Cls() ? Controller.Wm() : sm;
                if (travelDir.Lsq() < 0.01) _tDir = _tRef.Forward;
                else _tDir = Nrm(travelDir);
                var sRel = AvoidSensor.Pos() - _tRef.Translation;
                _tX = Dot(sRel, _tRef.Right);
                _tY = Dot(sRel, _tRef.Up);
                _tZ = Dot(sRel, _tRef.Backward);
                _tReach = (float)Clamp(reach, 1.0, 50.0);
                _tMargin = margin;
                var w = TravelFace(sm.Forward);
                if (Abs(AvoidSensor.FrontExtend - w) > 0.25f) AvoidSensor.FrontExtend = w;
                w = TravelFace(sm.Backward);
                if (Abs(AvoidSensor.BackExtend - w) > 0.25f) AvoidSensor.BackExtend = w;
                w = TravelFace(sm.Right);
                if (Abs(AvoidSensor.RightExtend - w) > 0.25f) AvoidSensor.RightExtend = w;
                w = TravelFace(sm.Left);
                if (Abs(AvoidSensor.LeftExtend - w) > 0.25f) AvoidSensor.LeftExtend = w;
                w = TravelFace(sm.Up);
                if (Abs(AvoidSensor.TopExtend - w) > 0.25f) AvoidSensor.TopExtend = w;
                w = TravelFace(sm.Down);
                if (Abs(AvoidSensor.BottomExtend - w) > 0.25f) AvoidSensor.BottomExtend = w;
            }

            float TravelFace(Vector3D face)
            {
                var a = Dot(face, _tDir);
                double ext;
                if (a >= 0.45) ext = _tReach;
                else if (a <= -0.45) ext = 1.0;
                else ext = HullExitAlong(face) + _tMargin;
                return (float)Clamp(ext, 1.0, 50.0);
            }

            // Distance from the sensor to the hull boundary along a world direction (controller-frame hull box).
            double HullExitAlong(Vector3D dir)
            {
                var dx = Dot(dir, _tRef.Right);
                var dy = Dot(dir, _tRef.Up);
                var dz = Dot(dir, _tRef.Backward);
                var t = 50.0;
                if (dx > 0.0001) t = Min(t, (_hullMax.X - _tX) / dx);
                else if (dx < -0.0001) t = Min(t, (_hullMin.X - _tX) / dx);
                if (dy > 0.0001) t = Min(t, (_hullMax.Y - _tY) / dy);
                else if (dy < -0.0001) t = Min(t, (_hullMin.Y - _tY) / dy);
                if (dz > 0.0001) t = Min(t, (_hullMax.Z - _tZ) / dz);
                else if (dz < -0.0001) t = Min(t, (_hullMin.Z - _tZ) / dz);
                return Max(0.0, t);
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
                var sm = AvoidSensor.Wm();
                var refMat = Controller != null && !Controller.Cls() ? Controller.Wm() : sm;
                var extFwd = (float)Clamp(SensorNoseOffset + margin, 1.0, 50.0);
                var extBack = (float)Clamp(_sB + margin, 1.0, 50.0);
                var extLeft = (float)Clamp(_sL + margin, 1.0, 50.0);
                var extRight = (float)Clamp(_sR + margin, 1.0, 50.0);
                var extUp = (float)Clamp(_sU + margin, 1.0, 50.0);
                var extDown = (float)Clamp(_sD + margin, 1.0, 50.0);

                ApplySensorBox(sm, refMat, extFwd, extBack, extLeft, extRight, extUp, extDown, 0.15f);
            }

            // Sizes the approach sensor to inset sub-box [boxIndex] (strictly inside the drill footprint) with forward lookahead;
            // rear = true mirrors it to reach lookahead past the hull rear instead (backout).
            public void SetSensorApproachBox(int boxIndex, double lookahead, bool rear = No)
            {
                if (AvoidSensor == null || AvoidSensor.Cls()) return;
                if (boxIndex < 0 || boxIndex >= ApproachBoxCount) boxIndex = 0;
                var box = ApproachBoxes[boxIndex];

                var sm = AvoidSensor.Wm();
                var refMat = Controller != null && !Controller.Cls() ? Controller.Wm() : sm;
                var sRel = AvoidSensor.Pos() - refMat.Translation;
                var sX = Dot(sRel, refMat.Right);
                var sY = Dot(sRel, refMat.Up);

                var extFwd = rear ? 0.1f : (float)Clamp(SensorDrillTipOffset + lookahead, 0.5, 50.0);
                var extBack = rear ? (float)Clamp(_sB + lookahead, 0.5, 50.0) : 0.1f;
                var extRight = (float)Clamp(box.MaxX - sX, 0.1, 50.0);
                var extLeft = (float)Clamp(sX - box.MinX, 0.1, 50.0);
                var extUp = (float)Clamp(box.MaxY - sY, 0.1, 50.0);
                var extDown = (float)Clamp(sY - box.MinY, 0.1, 50.0);

                ApplySensorBox(sm, refMat, extFwd, extBack, extLeft, extRight, extUp, extDown, 0.1f);
            }

            readonly double[] _dmgAxis = new double[6];

            public bool HasCriticalDamage()
            {
                if (Controller == null || Controller.Cls() || !Controller.Fn()) return Yes;
                if (DockConnector == null || DockConnector.Cls() || !DockConnector.Fn()) return Yes;

                var workingDrills = 0;
                for (var i = 0; i < Drills.Cnt(); i++)
                {
                    var d = Drills[i];
                    if (d == null || d.Cls() || !d.Fn()) return Yes;
                    workingDrills++;
                }
                if (workingDrills == 0) return Yes;
                if (!SensorOk()) return Yes;

                var workingGyros = 0;
                for (var i = 0; i < Gyros.Cnt(); i++)
                    if (Gyros[i] != null && !Gyros[i].Cls() && Gyros[i].Fn()) workingGyros++;
                if (workingGyros == 0) return Yes;

                SumThrustAxes(Thrusters, Controller.Wm(), AxisForce);
                // Damage check counts switched-off thrusters: docked power-down turns them off, which was cancelling the auto-resume
                SumThrustAxes(Thrusters, Controller.Wm(), _dmgAxis, Yes);
                if (!HasAllSixThrustAxes(_dmgAxis)) return Yes;

                return No;
            }
        }
    }
}
