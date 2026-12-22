using System;
using System.Collections.Generic;
using Sandbox.ModAPI.Ingame;
using VRageMath;

namespace IngameScript
{
    sealed class MotherBlocks
    {
        readonly List<IMyTerminalBlock> _scanBuf = new List<IMyTerminalBlock>(128);
        readonly List<IMyCameraBlock> _allCams = new List<IMyCameraBlock>(16);

        public IMyShipController Controller;
        public IMyCameraBlock LidarCamera;
        public readonly List<IMyShipConnector> Connectors = new List<IMyShipConnector>(16);
        public readonly List<IMyTextPanel> Lcds = new List<IMyTextPanel>(8);

        public MotherAlert Scan(IMyGridTerminalSystem gts, IMyProgrammableBlock me, MotherSettings cfg)
        {
            _scanBuf.Clear();
            _allCams.Clear();
            Connectors.Clear();
            Lcds.Clear();
            Controller = null;
            LidarCamera = null;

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
                    if (sc.IsMainCockpit || Controller == null)
                        Controller = sc;
                    continue;
                }

                IMyCameraBlock cam = b as IMyCameraBlock;
                if (cam != null)
                {
                    _allCams.Add(cam);
                    continue;
                }

                IMyShipConnector conn = b as IMyShipConnector;
                if (conn != null)
                {
                    Connectors.Add(conn);
                    continue;
                }

                IMyTextPanel lcd = b as IMyTextPanel;
                if (lcd != null && cfg.LcdTag.Length > 0 && lcd.CustomName.IndexOf(cfg.LcdTag, StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    Lcds.Add(lcd);
                }
            }

            if (Controller == null) Controller = firstCtrl;
            LidarCamera = PickCamera(cfg);
            if (LidarCamera != null && !LidarCamera.EnableRaycast)
                LidarCamera.EnableRaycast = true;

            if (LidarCamera == null) return MotherAlert.NoCamera;
            if (Connectors.Count == 0) return MotherAlert.NoConnector;
            if (Controller == null) return MotherAlert.NoController;
            return MotherAlert.None;
        }

        IMyCameraBlock PickCamera(MotherSettings cfg)
        {
            IMyCameraBlock tagged = null;
            IMyCameraBlock lidarNamed = null;
            IMyCameraBlock forwardCam = null;
            IMyCameraBlock firstWorking = null;
            double bestDot = -2.0;

            for (int i = 0; i < _allCams.Count; i++)
            {
                IMyCameraBlock c = _allCams[i];
                if (!c.IsWorking) continue;
                if (firstWorking == null) firstWorking = c;

                if (cfg.CameraTag.Length > 0 && c.CustomName.IndexOf(cfg.CameraTag, StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    if (tagged == null) tagged = c;
                }
                if (c.CustomName.IndexOf("LIDAR", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    if (lidarNamed == null) lidarNamed = c;
                }
                if (Controller != null)
                {
                    double dot = Vector3D.Dot(c.WorldMatrix.Forward, Controller.WorldMatrix.Forward);
                    if (dot > bestDot)
                    {
                        bestDot = dot;
                        forwardCam = c;
                    }
                }
            }

            if (tagged != null) return tagged;
            if (lidarNamed != null) return lidarNamed;
            if (forwardCam != null && bestDot > 0.7) return forwardCam;
            if (firstWorking != null) return firstWorking;
            return _allCams.Count > 0 ? _allCams[0] : null;
        }

        public IMyShipConnector FindConnectorById(long id)
        {
            if (id == 0) return null;
            for (int i = 0; i < Connectors.Count; i++)
            {
                IMyShipConnector c = Connectors[i];
                if (c != null && !c.Closed && c.EntityId == id)
                    return c;
            }
            return null;
        }

        public IMyShipConnector FindConnectorForGrid(long otherGridId)
        {
            if (otherGridId == 0) return null;
            for (int i = 0; i < Connectors.Count; i++)
            {
                IMyShipConnector c = Connectors[i];
                if (c == null || c.Closed || c.Status != MyShipConnectorStatus.Connected) continue;
                if (c.OtherConnector != null && c.OtherConnector.CubeGrid.EntityId == otherGridId)
                    return c;
            }
            return null;
        }

        public IMyShipConnector FindFallbackFreeConnector()
        {
            for (int i = 0; i < Connectors.Count; i++)
            {
                IMyShipConnector c = Connectors[i];
                if (c != null && !c.Closed && c.IsWorking && c.Status == MyShipConnectorStatus.Unconnected && !c.ThrowOut)
                    return c;
            }
            return null;
        }
    }
}
