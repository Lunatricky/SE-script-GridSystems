using System.Collections.Generic;
using Sandbox.ModAPI.Ingame;
using VRageMath;

namespace IngameScript
{
    partial class Program
    {
        // Blocks on this ship (same construct, so a carrier we are docked to is never used).
        sealed class DpBlocks
        {
            public IMyShipController Controller;
            public IMyShipConnector DockConnector;
            public IMySensorBlock Sensor;
            public IMyProgrammableBlock Drone;
            public readonly List<IMyThrust> Thrusters = new List<IMyThrust>();
            public readonly List<IMyGyro> Gyros = new List<IMyGyro>();
            public readonly List<IMyBatteryBlock> Batteries = new List<IMyBatteryBlock>();
            public readonly List<IMyGasTank> Tanks = new List<IMyGasTank>();
            public readonly double[] AxisForce = new double[6];
            public double Radius = 4;
            public string Missing = "";
            readonly List<IMyShipController> _cs = new List<IMyShipController>();
            readonly List<IMyShipConnector> _cn = new List<IMyShipConnector>();
            readonly List<IMySensorBlock> _sn = new List<IMySensorBlock>();
            readonly List<IMyProgrammableBlock> _pb = new List<IMyProgrammableBlock>();

            public void Scan(IMyGridTerminalSystem gts, IMyProgrammableBlock me, DpSettings cfg)
            {
                _cs.Clear();
                gts.GetBlocksOfType(_cs, b => b.IsSameConstructAs(me) && b.CanControlShip && b.CustomName.Has(cfg.Controller));
                Controller = null;
                foreach (var c in _cs) if (Controller == null || (c is IMyRemoteControl && !(Controller is IMyRemoteControl))) Controller = c;
                _cn.Clear();
                gts.GetBlocksOfType(_cn, b => b.IsSameConstructAs(me) && !b.ThrowOut && b.CustomName.Has(cfg.Connector));
                DockConnector = null;
                foreach (var c in _cn)
                    if (DockConnector == null || (c.IsConn() && !DockConnector.IsConn()) || (c.CustomName.Has("Dock") && !DockConnector.CustomName.Has("Dock") && !DockConnector.IsConn()))
                        DockConnector = c;
                _sn.Clear();
                gts.GetBlocksOfType(_sn, b => b.IsSameConstructAs(me) && b.CustomName.Has(cfg.Sensor));
                Sensor = _sn.Count > 0 ? _sn[0] : null;
                _pb.Clear();
                var head = "[" + cfg.Drone + ":";
                gts.GetBlocksOfType(_pb, b => b != me && b.IsSameConstructAs(me) && b.CustomData.StartsWith(head));
                Drone = _pb.Count > 0 ? _pb[0] : null;
                gts.GetBlocksOfType(Thrusters, b => b.IsSameConstructAs(me));
                gts.GetBlocksOfType(Gyros, b => b.IsSameConstructAs(me));
                gts.GetBlocksOfType(Batteries, b => b.IsSameConstructAs(me));
                gts.GetBlocksOfType(Tanks, b => b.IsSameConstructAs(me) && b.BlockDefinition.SubtypeName.Contains("Hydrogen"));
                Vector3D c0, h;
                double r;
                GridGeom.ConstructBox(gts, me.CubeGrid, me.CubeGrid, out c0, out h, out r);
                Radius = Max(2.5, r);
                Missing = (Controller == null ? "controller " : "") + (DockConnector == null ? "connector " : "")
                    + (Thrusters.Count == 0 ? "thrusters " : "") + (Gyros.Count == 0 ? "gyros " : "");
                _cs.Clear(); _cn.Clear(); _sn.Clear(); _pb.Clear();
            }

            public bool SensorOk() { return Sensor != null && !Sensor.Cls() && Sensor.Fn(); }

            // Sensor box along the travel direction (simplified from AMSW SetSensorTravelBox: sideways = hull radius + margin).
            public void SetTravelBox(Vector3D dir, double reach, double margin)
            {
                if (!SensorOk()) return;
                var sm = Sensor.Wm();
                var d = dir.Lsq() < 0.01 ? (Controller != null ? Controller.Wm().Forward : sm.Forward) : Nrm(dir);
                var side = (float)Clamp(Radius + margin, 1.0, 50.0);
                var far = (float)Clamp(reach, 1.0, 50.0);
                var w = Face(sm.Forward, d, far, side); if (Abs(Sensor.FrontExtend - w) > 0.25f) Sensor.FrontExtend = w;
                w = Face(sm.Backward, d, far, side); if (Abs(Sensor.BackExtend - w) > 0.25f) Sensor.BackExtend = w;
                w = Face(sm.Right, d, far, side); if (Abs(Sensor.RightExtend - w) > 0.25f) Sensor.RightExtend = w;
                w = Face(sm.Left, d, far, side); if (Abs(Sensor.LeftExtend - w) > 0.25f) Sensor.LeftExtend = w;
                w = Face(sm.Up, d, far, side); if (Abs(Sensor.TopExtend - w) > 0.25f) Sensor.TopExtend = w;
                w = Face(sm.Down, d, far, side); if (Abs(Sensor.BottomExtend - w) > 0.25f) Sensor.BottomExtend = w;
                if (!Sensor.Enabled) Sensor.Enabled = Yes;
                if (!Sensor.DetectPlayers) Sensor.DetectPlayers = Yes;
            }

            static float Face(Vector3D face, Vector3D dir, float far, float side)
            {
                var a = Dot(face, dir);
                return a >= 0.45 ? far : (a <= -0.45 ? 1f : side);
            }
        }
    }
}
