using System;
using System.Collections.Generic;
using Sandbox.ModAPI.Ingame;
using SpaceEngineers.Game.ModAPI.Ingame;
using VRage.Game.ModAPI.Ingame;
using VRageMath;

namespace IngameScript
{
    partial class Program
    {
        sealed class MotherBlocks
        {
            readonly List<IMyTerminalBlock> _scanBuf = new List<IMyTerminalBlock>(128);
            readonly List<IMyShipController> _allCtrls = new List<IMyShipController>(8);
            readonly List<IMyShipController> _filtCtrls = new List<IMyShipController>(8);
            readonly List<IMyCameraBlock> _allCams = new List<IMyCameraBlock>(16);
            readonly List<IMyCameraBlock> _filtCams = new List<IMyCameraBlock>(16);
            readonly List<IMyShipConnector> _allConns = new List<IMyShipConnector>(16);
            IMyGridTerminalSystem _gts;
            IMyCubeGrid _rootGrid;

            // Mother bounds: whole main grid plus rotor/hinge/piston/wheel subgrids (armor included), never connector-docked ships.
            // OBB in Me.CubeGrid axes, same convention as AmsProtocol.ComputeGridBounds.
            public void ComputeMotherBounds(IMyCubeGrid fallbackGrid, out Vector3D center, out Vector3D half, out double radius)
            {
                var root = _rootGrid != null ? _rootGrid : fallbackGrid;
                ComputeConstructBounds(_gts, root, root, out center, out half, out radius);
            }

            public IMyShipController Controller;
            public IMyCameraBlock LidarCamera;
            public readonly List<IMyShipConnector> Connectors = new List<IMyShipConnector>(16);
            public readonly List<IMyShipConnector> AllConnectors = new List<IMyShipConnector>(16);
            public readonly List<IMyShipConnector> ConstructConnectors = new List<IMyShipConnector>(16);
            public readonly List<IMyShipConnector> Emergency = new List<IMyShipConnector>(8);
            // True while no main-grid connector is explicitly marked job: every non-emergency, non-ejector connector is then a job dock.
            public bool UsingFallbackJobDocks;
            public readonly List<IMyTextPanel> Lcds = new List<IMyTextPanel>(8);
            public readonly List<IMyTextPanel> QuotaLcds = new List<IMyTextPanel>(4);
            public readonly List<IMyShipController> Controllers = new List<IMyShipController>(8);
            public readonly List<IMyBroadcastController> Broadcasts = new List<IMyBroadcastController>(2);
            public readonly List<IMyThrust> Thrusters = new List<IMyThrust>(64);
            public readonly List<IMyCargoContainer> MotherCargo = new List<IMyCargoContainer>(8);
            public readonly List<IMySoundBlock> SoundBlocks = new List<IMySoundBlock>(4);
            public readonly double[] AxisForce = new double[6];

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

            static IMyShipController PickController(List<IMyShipController> list)
            {
                IMyShipController mainCockpit = null;
                IMyShipController cockpit = null;
                IMyShipController remote = null;
                IMyShipController first = null;

                for (var i = 0; i < list.Cnt(); i++)
                {
                    var sc = list[i];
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
                _gts = gts;
                _rootGrid = me.CubeGrid;
                _scanBuf.Clear();
                _allCtrls.Clear();
                _filtCtrls.Clear();
                _allCams.Clear();
                _filtCams.Clear();
                _allConns.Clear();
                Connectors.Clear();
                AllConnectors.Clear();
                ConstructConnectors.Clear();
                Emergency.Clear();
                Lcds.Clear();
                QuotaLcds.Clear();
                Controllers.Clear();
                Broadcasts.Clear();
                Thrusters.Clear();
                SoundBlocks.Clear();
                MotherCargo.Clear();
                Controller = null;
                LidarCamera = null;

                gts.GetBlocksOfType<IMyTerminalBlock>(_scanBuf);

                for (var i = 0; i < _scanBuf.Cnt(); i++)
                {
                    var b = _scanBuf[i];
                    if (b == null || b.Cls() || !b.IsSameConstructAs(me)) continue;

                    // Broadcast controllers on subgrids count too (ore catalog GPS).
                    var bc = b as IMyBroadcastController;
                    if (bc != null) { Broadcasts.Add(bc); continue; }

                    // Allow LIDAR cameras on rotor/hinge/piston subgrids (IsSameConstructAs excludes docked grids)
                    var cam = b as IMyCameraBlock;
                    if (cam != null) { _allCams.Add(cam); continue; }

                    var conn = b as IMyShipConnector;
                    if (conn != null)
                    {
                        // Dock lists stay on this grid. Binding also sees rotor, hinge, and piston connectors.
                        ConstructConnectors.Add(conn);
                        if (b.CubeGrid == me.CubeGrid) _allConns.Add(conn);
                        continue;
                    }

                    // Menu seat lookup and spare main seat: controllers on rotor/hinge/piston subgrids count too (as in Flight Systems).
                    var sc = b as IMyShipController;
                    if (sc != null)
                    {
                        Controllers.Add(sc);
                        if (b.CubeGrid == me.CubeGrid) _allCtrls.Add(sc);
                        continue;
                    }

                    if (b.CubeGrid != me.CubeGrid) continue;

                    var cargo = b as IMyCargoContainer;
                    if (cargo != null) { if (cargo.HasInventory) MotherCargo.Add(cargo); continue; }

                    var thr = b as IMyThrust;
                    if (thr != null) { Thrusters.Add(thr); continue; }

                    var snd = b as IMySoundBlock;
                    if (snd != null && HasTag(snd.CustomName, cfg.SoundTag)) { SoundBlocks.Add(snd); continue; }

                    var lcd = b as IMyTextPanel;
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

                for (var i = 0; i < _allConns.Cnt(); i++)
                    AllConnectors.Add(_allConns[i]);
                // Explicit roles: job connectors are regular docks, emergency connectors are overflow docks.
                // Zero-setup fallback: while no connector is explicitly marked job, every unmarked
                // connector that is not an ejector (ThrowOut) counts as a job dock. As soon as one
                // connector is marked job, strict mode applies and unmarked connectors are off.
                var jobTag = JobTag(cfg);
                var explicitJob = false;
                for (var i = 0; i < _allConns.Cnt(); i++)
                {
                    var c = _allConns[i];
                    if (c == null) continue;
                    var role = RoleOf(c, jobTag, cfg.EmergencyTag);
                    if (role == 2) Emergency.Add(c);
                    else if (role == 1)
                    {
                        Connectors.Add(c);
                        explicitJob = true;
                    }
                }
                UsingFallbackJobDocks = !explicitJob;
                if (!explicitJob)
                {
                    for (var i = 0; i < _allConns.Cnt(); i++)
                    {
                        var c = _allConns[i];
                        if (c == null || c.Cls() || c.ThrowOut) continue;
                        if (RoleOf(c, jobTag, cfg.EmergencyTag) == 0) Connectors.Add(c);
                    }
                }

                ApplyTagFilter(_allCams, _filtCams, cfg.CameraTag);
                LidarCamera = PickCamera(_filtCams);

                if (LidarCamera == null) return MotherAlert.NoCamera;
                // No job connector is reported separately as NO JOB DOCK.
                if (Controller == null) return MotherAlert.NoController;
                return MotherAlert.None;
            }

            IMyCameraBlock PickCamera(List<IMyCameraBlock> cams)
            {
                IMyCameraBlock lidarNamed = null;
                IMyCameraBlock activeCam = null;
                IMyCameraBlock forwardCam = null;
                IMyCameraBlock firstWorking = null;
                var bestDot = -2.0;

                for (var i = 0; i < cams.Cnt(); i++)
                {
                    var c = cams[i];
                    if (!c.IsWorking) continue;
                    if (firstWorking == null) firstWorking = c;
                    if (c.IsActive && activeCam == null) activeCam = c;

                    if (c.CustomName.IxI("LIDAR") >= 0)
                    {
                        if (lidarNamed == null) lidarNamed = c;
                    }
                    if (Controller != null)
                    {
                        var dot = Dot(c.Wm().Forward, Controller.Wm().Forward);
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
                return cams.Cnt() > 0 ? cams[0] : null;
            }

            // Job tag line in a connector's Custom Data. An empty Connector setting means the default.
            public static string JobTag(MotherSettings cfg)
            {
                if (cfg == null) return "[AMS Dock]";
                var tag = cfg.ConnectorTag;
                if (IsE(tag)) tag = "[AMS Dock]";
                // The job line must differ from the emergency line.
                if (EqI(tag, cfg.EmergencyTag))
                    tag = EqI(tag, "[AMS Dock]") ? "[AMS Job]" : "[AMS Dock]";
                return tag;
            }

            // Connector role from its Custom Data lines: 0 off, 1 job, 2 emergency.
            // Emergency wins if both lines are present, so a connector never counts as both.
            public static int RoleOf(IMyShipConnector c, string jobTag, string emergencyTag)
            {
                if (c == null || c.Cls()) return 0;
                var data = c.CustomData ?? "";
                if (ConnectorStamp.HasExactLine(data, emergencyTag)) return 2;
                if (ConnectorStamp.HasExactLine(data, jobTag)) return 1;
                return 0;
            }

            public static string RoleLabel(int role)
            {
                if (role == 2) return "emerg";
                if (role == 1) return "job";
                return "off";
            }

            // True when the connector may be used as a dock now: a job connector, or an emergency
            // connector while emergency mode is on.
            public bool IsDockAllowed(IMyShipConnector c, bool emergency)
            {
                if (IsRegularDock(c)) return true;
                return emergency && IsEmergency(c);
            }

            public bool IsEmergency(IMyShipConnector c)
            {
                return ContainsConn(Emergency, c);
            }

            public bool IsRegularDock(IMyShipConnector c)
            {
                return ContainsConn(Connectors, c);
            }

            static bool ContainsConn(List<IMyShipConnector> list, IMyShipConnector c)
            {
                if (c == null) return false;
                for (var i = 0; i < list.Cnt(); i++)
                    if (list[i] == c) return true;
                return false;
            }

            static IMyShipConnector FindId(List<IMyShipConnector> list, long id)
            {
                for (var i = 0; i < list.Cnt(); i++)
                {
                    var c = list[i];
                    if (c != null && !c.Cls() && c.EntityId == id)
                        return c;
                }
                return null;
            }

            static IMyShipConnector FindGrid(List<IMyShipConnector> list, long otherGridId)
            {
                for (var i = 0; i < list.Cnt(); i++)
                {
                    var c = list[i];
                    if (c == null || c.Cls() || c.NotConn()) continue;
                    if (c.OtherConnector != null && c.OtherConnector.CubeGrid.EntityId == otherGridId)
                        return c;
                }
                return null;
            }

            public IMyShipConnector FindConnectorById(long id)
            {
                if (id == 0) return null;
                var c = FindId(Connectors, id);
                if (c != null) return c;
                c = FindId(Emergency, id);
                if (c != null) return c;
                return FindId(AllConnectors, id);
            }

            public IMyShipConnector FindConnectorForGrid(long otherGridId)
            {
                if (otherGridId == 0) return null;
                var c = FindGrid(Connectors, otherGridId);
                if (c != null) return c;
                return FindGrid(Emergency, otherGridId);
            }

            public IMyShipConnector FindConstructConnector(long workerGridId)
            {
                if (workerGridId == 0) return null;
                return FindGrid(ConstructConnectors, workerGridId);
            }

            public IMyShipConnector FindFallbackFreeConnector()
            {
                for (var i = 0; i < Connectors.Cnt(); i++)
                {
                    var c = Connectors[i];
                    if (c != null && !c.Cls() && c.IsWorking && c.Status == MyShipConnectorStatus.Unconnected && !c.ThrowOut)
                        return c;
                }
                return null;
            }
        }

        // One exact Custom Data line. The rest of the connector block is left alone.
        static class ConnectorStamp
        {
            public static bool HasExactLine(string data, string line)
            {
                if (IsE(data) || IsE(line)) return false;
                var i = 0;
                while (i <= data.Length)
                {
                    var nl = data.IndexOf('\n', i);
                    var end = nl < 0 ? data.Length : nl;
                    var contentEnd = end;
                    if (contentEnd > i && data[contentEnd - 1] == '\r') contentEnd--;
                    if (contentEnd - i == line.Length && LineEquals(data, i, line))
                        return true;
                    if (nl < 0) break;
                    i = nl + 1;
                }
                return false;
            }

            public static void AppendLine(IMyTerminalBlock block, string line)
            {
                if (block == null || block.Cls() || IsE(line)) return;
                var data = block.CustomData ?? "";
                if (HasExactLine(data, line)) return;
                if (data.Length == 0) block.CustomData = line;
                else if (data[data.Length - 1] == '\n') block.CustomData = data + line;
                else block.CustomData = data + "\n" + line;
            }

            public static void RemoveLine(IMyTerminalBlock block, string line)
            {
                if (block == null || block.Cls() || IsE(line)) return;
                var data = block.CustomData ?? "";
                if (!HasExactLine(data, line)) return;
                var stripped = data;
                while (HasExactLine(stripped, line))
                    stripped = RemoveExact(stripped, line);
                if (stripped != data) block.CustomData = stripped;
            }

            static string RemoveExact(string data, string line)
            {
                var i = 0;
                while (i <= data.Length)
                {
                    var nl = data.IndexOf('\n', i);
                    var end = nl < 0 ? data.Length : nl;
                    var contentEnd = end;
                    if (contentEnd > i && data[contentEnd - 1] == '\r') contentEnd--;
                    if (contentEnd - i == line.Length && LineEquals(data, i, line))
                    {
                        if (nl < 0)
                        {
                            var cut = i;
                            if (cut > 0 && data[cut - 1] == '\n')
                            {
                                cut--;
                                if (cut > 0 && data[cut - 1] == '\r') cut--;
                            }
                            return data.Substring(0, cut);
                        }
                        return data.Substring(0, i) + data.Substring(nl + 1);
                    }
                    if (nl < 0) break;
                    i = nl + 1;
                }
                return data;
            }

            static bool LineEquals(string data, int start, string line)
            {
                for (var c = 0; c < line.Length; c++)
                {
                    if (char.ToUpperInvariant(data[start + c]) != char.ToUpperInvariant(line[c]))
                        return false;
                }
                return true;
            }
        }
    }
}
