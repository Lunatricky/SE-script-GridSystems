using System;
using System.Collections.Generic;
using Sandbox.ModAPI.Ingame;
using VRage.Game;
using VRage.Game.ModAPI.Ingame;
using VRageMath;

namespace IngameScript
{
    sealed class WorkerBlocks
    {
        readonly List<IMyTerminalBlock> _scanBuf = new List<IMyTerminalBlock>(128);
        readonly List<IMyShipConnector> _allConns = new List<IMyShipConnector>(8);
        readonly List<MyInventoryItemFilter> _filterBuf = new List<MyInventoryItemFilter>(16);

        public IMyShipController Controller;
        public IMyShipConnector DockConnector;
        public long SavedDockConnId;

        public readonly List<IMyShipDrill> Drills = new List<IMyShipDrill>(16);
        public readonly List<IMyCargoContainer> Cargo = new List<IMyCargoContainer>(16);
        public readonly List<IMyShipConnector> EjectConnectors = new List<IMyShipConnector>(4);
        public readonly List<IMyConveyorSorter> StoneSorters = new List<IMyConveyorSorter>(4);
        public readonly List<IMyThrust> Thrusters = new List<IMyThrust>(32);
        public readonly List<IMyGyro> Gyros = new List<IMyGyro>(8);
        public readonly List<IMyBatteryBlock> Batteries = new List<IMyBatteryBlock>(8);
        public readonly List<IMyGasTank> H2Tanks = new List<IMyGasTank>(8);
        public readonly List<IMyTextPanel> Lcds = new List<IMyTextPanel>(4);

        public double AutoShaftSpacing = 3.2;
        public readonly double[] AxisForce = new double[6];

        public bool HasStoneEjector
        {
            get { return EjectConnectors.Count > 0; }
        }

        public bool HasH2
        {
            get { return H2Tanks.Count > 0; }
        }

        public void Scan(IMyGridTerminalSystem gts, IMyProgrammableBlock me, WorkerSettings cfg)
        {
            _scanBuf.Clear();
            _allConns.Clear();
            Drills.Clear();
            Cargo.Clear();
            EjectConnectors.Clear();
            StoneSorters.Clear();
            Thrusters.Clear();
            Gyros.Clear();
            Batteries.Clear();
            H2Tanks.Clear();
            Lcds.Clear();
            Controller = null;
            DockConnector = null;

            IMyShipController firstCtrl = null;
            gts.GetBlocksOfType<IMyTerminalBlock>(_scanBuf);

            for (int i = 0; i < _scanBuf.Count; i++)
            {
                IMyTerminalBlock b = _scanBuf[i];
                if (b == null || b.Closed || b.CubeGrid != me.CubeGrid) continue;

                IMyShipController sc = b as IMyShipController;
                if (sc != null)
                {
                    if (firstCtrl == null) firstCtrl = sc;
                    if (sc.IsMainCockpit || Controller == null) Controller = sc;
                    continue;
                }

                IMyShipDrill d = b as IMyShipDrill;
                if (d != null) { Drills.Add(d); continue; }

                IMyCargoContainer cc = b as IMyCargoContainer;
                if (cc != null) { Cargo.Add(cc); continue; }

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
                if (bat != null) { Batteries.Add(bat); continue; }

                IMyGasTank tank = b as IMyGasTank;
                if (tank != null)
                {
                    if (tank.BlockDefinition.SubtypeName.IndexOf("Hydrogen", StringComparison.OrdinalIgnoreCase) >= 0)
                        H2Tanks.Add(tank);
                    continue;
                }

                IMyTextPanel lcd = b as IMyTextPanel;
                if (lcd != null && cfg.LcdTag.Length > 0 && lcd.CustomName.IndexOf(cfg.LcdTag, StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    Lcds.Add(lcd);
                }
            }

            if (Controller == null) Controller = firstCtrl;
            ClassifyConnectors();
            ComputeDrillSpacing(cfg);
            if (Controller != null)
                FlightMath.SumThrustAxes(Thrusters, Controller.WorldMatrix, AxisForce);
        }

        bool IsStoneSorter(IMyConveyorSorter s)
        {
            if (s.Mode != MyConveyorSorterMode.Whitelist) return false;
            _filterBuf.Clear();
            s.GetFilterList(_filterBuf);
            for (int i = 0; i < _filterBuf.Count; i++)
            {
                MyInventoryItemFilter f = _filterBuf[i];
                if (f.ItemId == (MyDefinitionId)MyItemType.MakeOre("Stone"))
                    return true;
            }
            return false;
        }

        void ClassifyConnectors()
        {
            // First identify stone ejectors
            for (int i = 0; i < _allConns.Count; i++)
            {
                IMyShipConnector c = _allConns[i];
                bool namedEject = c.CustomName.IndexOf("eject", StringComparison.OrdinalIgnoreCase) >= 0
                    || c.CustomName.IndexOf("stone", StringComparison.OrdinalIgnoreCase) >= 0;
                if (c.ThrowOut || namedEject)
                    EjectConnectors.Add(c);
            }

            // Pick docking connector: saved ID > currently connected non-ejector > first non-ejector
            if (SavedDockConnId != 0)
            {
                for (int i = 0; i < _allConns.Count; i++)
                {
                    if (_allConns[i].EntityId == SavedDockConnId && !EjectConnectors.Contains(_allConns[i]))
                    {
                        DockConnector = _allConns[i];
                        break;
                    }
                }
            }

            if (DockConnector == null)
            {
                for (int i = 0; i < _allConns.Count; i++)
                {
                    IMyShipConnector c = _allConns[i];
                    if (EjectConnectors.Contains(c)) continue;
                    if (c.Status == MyShipConnectorStatus.Connected)
                    {
                        DockConnector = c;
                        break;
                    }
                }
            }

            if (DockConnector == null)
            {
                for (int i = 0; i < _allConns.Count; i++)
                {
                    IMyShipConnector c = _allConns[i];
                    if (!EjectConnectors.Contains(c))
                    {
                        DockConnector = c;
                        break;
                    }
                }
            }

            if (DockConnector != null)
                SavedDockConnId = DockConnector.EntityId;
        }

        void ComputeDrillSpacing(WorkerSettings cfg)
        {
            if (cfg.ShaftSpacingOverride > 0.5)
            {
                AutoShaftSpacing = cfg.ShaftSpacingOverride;
                return;
            }
            if (Controller == null || Drills.Count == 0)
            {
                AutoShaftSpacing = 3.2;
                return;
            }

            MatrixD m = Controller.WorldMatrix;
            Vector3D origin = Controller.GetPosition();
            double minR = double.MaxValue, maxR = double.MinValue;
            double minU = double.MaxValue, maxU = double.MinValue;

            for (int i = 0; i < Drills.Count; i++)
            {
                Vector3D rel = Drills[i].GetPosition() - origin;
                double r = Vector3D.Dot(rel, m.Right);
                double u = Vector3D.Dot(rel, m.Up);
                if (r < minR) minR = r;
                if (r > maxR) maxR = r;
                if (u < minU) minU = u;
                if (u > maxU) maxU = u;
            }

            // Add single small-grid drill excavation radius (~1.5m each side)
            double drillDiam = (Controller.CubeGrid.GridSizeEnum == VRage.Game.MyCubeSize.Large) ? 4.5 : 2.6;
            double spanR = (maxR - minR) + drillDiam;
            double spanU = (maxU - minU) + drillDiam;
            double minSpan = Math.Min(spanR, spanU);
            AutoShaftSpacing = FlightMath.Clamp(minSpan * 0.80, 2.2, 20.0);
        }

        public bool HasCriticalDamage()
        {
            if (Controller == null || Controller.Closed || !Controller.IsFunctional) return true;
            if (DockConnector == null || DockConnector.Closed || !DockConnector.IsFunctional) return true;

            int workingDrills = 0;
            for (int i = 0; i < Drills.Count; i++)
            {
                IMyShipDrill d = Drills[i];
                if (d == null || d.Closed || !d.IsFunctional) return true;
                workingDrills++;
            }
            if (workingDrills == 0) return true;

            int workingGyros = 0;
            for (int i = 0; i < Gyros.Count; i++)
                if (Gyros[i] != null && !Gyros[i].Closed && Gyros[i].IsFunctional) workingGyros++;
            if (workingGyros == 0) return true;

            FlightMath.SumThrustAxes(Thrusters, Controller.WorldMatrix, AxisForce);
            if (!FlightMath.HasAllSixThrustAxes(AxisForce)) return true;

            return false;
        }
    }
}
