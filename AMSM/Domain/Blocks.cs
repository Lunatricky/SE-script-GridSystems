using System;
using System.Collections.Generic;
using Sandbox.ModAPI.Ingame;
using SpaceEngineers.Game.ModAPI.Ingame;
using VRageMath;

namespace IngameScript
{
    sealed class MotherBlocks
    {
        readonly List<IMyTerminalBlock> _scanBuf = new List<IMyTerminalBlock>(128);
        readonly List<IMyShipController> _allCtrls = new List<IMyShipController>(8);
        readonly List<IMyShipController> _filtCtrls = new List<IMyShipController>(8);
        readonly List<IMyCameraBlock> _allCams = new List<IMyCameraBlock>(16);
        readonly List<IMyCameraBlock> _filtCams = new List<IMyCameraBlock>(16);
        readonly List<IMyShipConnector> _allConns = new List<IMyShipConnector>(16);

        public IMyShipController Controller;
        public IMyCameraBlock LidarCamera;
        public readonly List<IMyShipConnector> Connectors = new List<IMyShipConnector>(16);
        public readonly List<IMyTextPanel> Lcds = new List<IMyTextPanel>(8);
        public readonly List<IMyTextPanel> QuotaLcds = new List<IMyTextPanel>(4);
        public readonly List<IMyShipController> Controllers = new List<IMyShipController>(8);
        public readonly List<IMyBroadcastControllerBlock> Broadcasts = new List<IMyBroadcastControllerBlock>(2);
        public readonly List<IMyThrust> Thrusters = new List<IMyThrust>(64);
        public readonly List<IMySoundBlock> SoundBlocks = new List<IMySoundBlock>(4);
        public readonly double[] AxisForce = new double[6];

        static bool HasTag(string text, string tag)
        {
            return !string.IsNullOrEmpty(tag) && !string.IsNullOrEmpty(text)
                && text.IndexOf(tag, StringComparison.OrdinalIgnoreCase) >= 0;
        }

        static void ApplyTagFilter<T>(List<T> all, List<T> dest, string tag) where T : class, IMyTerminalBlock
        {
            dest.Clear();
            if (!string.IsNullOrEmpty(tag))
            {
                for (int i = 0; i < all.Count; i++)
                {
                    if (HasTag(all[i].CustomName, tag))
                        dest.Add(all[i]);
                }
                if (dest.Count > 0) return;
            }
            for (int i = 0; i < all.Count; i++)
                dest.Add(all[i]);
        }

        static IMyShipController PickController(List<IMyShipController> list)
        {
            IMyShipController mainCockpit = null;
            IMyShipController cockpit = null;
            IMyShipController remote = null;
            IMyShipController first = null;

            for (int i = 0; i < list.Count; i++)
            {
                IMyShipController sc = list[i];
                if (first == null) first = sc;
                if (sc.IsMainCockpit && mainCockpit == null) mainCockpit = sc;
                if (cockpit == null && (sc is IMyCockpit)) cockpit = sc;
                if (remote == null && (sc is IMyRemoteControl)) remote = sc;
            }

            if (mainCockpit != null) return mainCockpit;
            if (cockpit != null) return cockpit;
            if (remote != null) return remote;
            return first;
        }

        public MotherAlert Scan(IMyGridTerminalSystem gts, IMyProgrammableBlock me, MotherSettings cfg)
        {
            _scanBuf.Clear();
            _allCtrls.Clear();
            _filtCtrls.Clear();
            _allCams.Clear();
            _filtCams.Clear();
            _allConns.Clear();
            Connectors.Clear();
            Lcds.Clear();
            QuotaLcds.Clear();
            Controllers.Clear();
            Broadcasts.Clear();
            Thrusters.Clear();
            SoundBlocks.Clear();
            Controller = null;
            LidarCamera = null;

            gts.GetBlocksOfType<IMyTerminalBlock>(_scanBuf);

            for (int i = 0; i < _scanBuf.Count; i++)
            {
                IMyTerminalBlock b = _scanBuf[i];
                if (b == null || b.Closed || !b.IsSameConstructAs(me)) continue;

                // Broadcast controllers on subgrids count too (ore catalog GPS).
                IMyBroadcastControllerBlock bc = b as IMyBroadcastControllerBlock;
                if (bc != null) { Broadcasts.Add(bc); continue; }

                // Allow LIDAR cameras on rotor/hinge/piston subgrids (IsSameConstructAs excludes docked grids)
                IMyCameraBlock cam = b as IMyCameraBlock;
                if (cam != null) { _allCams.Add(cam); continue; }

                if (b.CubeGrid != me.CubeGrid) continue;

                IMyShipController sc = b as IMyShipController;
                if (sc != null) { _allCtrls.Add(sc); Controllers.Add(sc); continue; }

                IMyShipConnector conn = b as IMyShipConnector;
                if (conn != null) { _allConns.Add(conn); continue; }

                IMyThrust thr = b as IMyThrust;
                if (thr != null) { Thrusters.Add(thr); continue; }

                IMySoundBlock snd = b as IMySoundBlock;
                if (snd != null && HasTag(snd.CustomName, cfg.SoundTag)) { SoundBlocks.Add(snd); continue; }

                IMyTextPanel lcd = b as IMyTextPanel;
                if (lcd != null)
                {
                    if (HasTag(lcd.CustomName, cfg.QuotaTag))
                        QuotaLcds.Add(lcd);
                    else if (HasTag(lcd.CustomName, cfg.LcdTag))
                        Lcds.Add(lcd);
                }
            }

            ApplyTagFilter(_allCtrls, _filtCtrls, cfg.ReferenceTag);
            Controller = PickController(_filtCtrls);

            ApplyTagFilter(_allConns, Connectors, cfg.ConnectorTag);

            ApplyTagFilter(_allCams, _filtCams, cfg.CameraTag);
            LidarCamera = PickCamera(_filtCams);

            if (LidarCamera == null) return MotherAlert.NoCamera;
            if (Connectors.Count == 0) return MotherAlert.NoConnector;
            if (Controller == null) return MotherAlert.NoController;
            return MotherAlert.None;
        }

        IMyCameraBlock PickCamera(List<IMyCameraBlock> cams)
        {
            IMyCameraBlock lidarNamed = null;
            IMyCameraBlock activeCam = null;
            IMyCameraBlock forwardCam = null;
            IMyCameraBlock firstWorking = null;
            double bestDot = -2.0;

            for (int i = 0; i < cams.Count; i++)
            {
                IMyCameraBlock c = cams[i];
                if (!c.IsWorking) continue;
                if (firstWorking == null) firstWorking = c;
                if (c.IsActive && activeCam == null) activeCam = c;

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

            if (lidarNamed != null) return lidarNamed;
            if (activeCam != null) return activeCam;
            if (forwardCam != null && bestDot > 0.7) return forwardCam;
            if (firstWorking != null) return firstWorking;
            return cams.Count > 0 ? cams[0] : null;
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
