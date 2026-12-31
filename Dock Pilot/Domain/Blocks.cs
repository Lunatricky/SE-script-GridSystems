using System.Collections.Generic;
using Sandbox.ModAPI.Ingame;
using VRage.Game.ModAPI.Ingame;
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
            // Hull = the construct's bounding box (GridGeom.ConstructBox, mechanical subgrids included) used per axis:
            // width, height and length along any direction (Half / Reach / Grow), never collapsed into one radius.
            // _bc = box centre in grid-local coordinates, _bh = half-extents in grid axes; _hullMin/_hullMax = the box in
            // the controller frame (X Right, Y Up, Z Backward) for the sensor path box.
            IMyCubeGrid _g;
            Vector3D _bc, _bh = new Vector3D(2), _hullMin = new Vector3D(-2), _hullMax = new Vector3D(2);
            public string Missing = "";
            readonly List<IMyShipController> _cs = new List<IMyShipController>();
            readonly List<IMyShipConnector> _cn = new List<IMyShipConnector>();
            readonly List<IMySensorBlock> _sn = new List<IMySensorBlock>();
            readonly List<IMyProgrammableBlock> _pb = new List<IMyProgrammableBlock>();

            public void Scan(IMyGridTerminalSystem gts, IMyProgrammableBlock me, DpSettings cfg, IMyGridProgramRuntimeInfo rt)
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
                Missing = (Controller == null ? "controller " : "") + (DockConnector == null ? "connector " : "")
                    + (Thrusters.Count == 0 ? "thrusters " : "") + (Gyros.Count == 0 ? "gyros " : "");
                _cs.Clear(); _cn.Clear(); _sn.Clear(); _pb.Clear();
                ScanBox(gts, me);
            }

            void ScanBox(IMyGridTerminalSystem gts, IMyProgrammableBlock me)
            {
                Vector3D c, h;
                double r;
                _g = me.CubeGrid;
                GridGeom.ConstructBox(gts, _g, _g, out c, out h, out r);
                var gm = _g.WorldMatrix;
                _bc = Vector3D.Transform(c, MatrixD.Invert(gm));
                _bh = h;
                var m = Controller != null ? Controller.Wm() : me.Wm();
                _hullMin = new Vector3D(DMax);
                _hullMax = new Vector3D(-DMax);
                for (var k = 0; k < 8; k++)
                {
                    var w = c + gm.Right * ((k & 1) == 0 ? -h.X : h.X) + gm.Up * ((k & 2) == 0 ? -h.Y : h.Y) + gm.Backward * ((k & 4) == 0 ? -h.Z : h.Z);
                    var rel = w - m.Translation;
                    var p = new Vector3D(Dot(rel, m.Right), Dot(rel, m.Up), Dot(rel, m.Backward));
                    _hullMin = Vector3D.Min(_hullMin, p);
                    _hullMax = Vector3D.Max(_hullMax, p);
                }
            }

            // Half-size of the hull box along a world direction (per axis).
            public double Half(Vector3D d) { return _g == null ? 2.5 : GridGeom.HalfAlong(_g.WorldMatrix, _bh, d); }

            Vector3D Centre() { return _g == null ? Zero : Vector3D.Transform(_bc, _g.WorldMatrix); }

            // How far the hull reaches from 'from' along d (box centre offset + half-size).
            public double Reach(Vector3D from, Vector3D d)
            {
                var l = d.Len();
                return l < 1e-6 ? 0 : Dot(Centre() - from, d / l) + Half(d);
            }

            // Per-axis grow of a box with axes f (forward) and u (up), half-extents X right, Y up, Z forward: our hull's half
            // width/height/length along each of its axes, plus pad.
            public Vector3D Grow(Vector3D f, Vector3D u, double pad) { return new Vector3D(Half(Crs(f, u)) + pad, Half(u) + pad, Half(f) + pad); }

            // Hull ahead of the connector face along its axis (toward the carrier when docked), at least 0.
            public double ConnFront()
            {
                if (DockConnector == null || DockConnector.Cls()) return Half(Controller != null ? Controller.Wm().Forward : VFw);
                return Max(0.0, Reach(DockConnector.Pos(), DockConnector.Wm().Forward));
            }

            // Sizes in the connector frame (X width along its right, Y height along its up, Z length along its axis) and in
            // the controller frame (X right, Y up, Z forward); half-sizes.
            public Vector3D ConnHalf()
            {
                var m = DockConnector != null && !DockConnector.Cls() ? DockConnector.Wm() : (Controller != null ? Controller.Wm() : MatrixD.Identity);
                return new Vector3D(Half(m.Right), Half(m.Up), Half(m.Forward));
            }

            public Vector3D CtrlHalf()
            {
                var m = Controller != null && !Controller.Cls() ? Controller.Wm() : MatrixD.Identity;
                return new Vector3D(Half(m.Right), Half(m.Up), Half(m.Forward));
            }

            public double HullLength { get { return Max(1.0, _hullMax.Z - _hullMin.Z); } }

            public bool SensorOk() { return Sensor != null && !Sensor.Cls() && Sensor.Fn(); }

            // Sensor box along the travel direction (AMSW SetSensorTravelBox / TravelFace / HullExitAlong): the face looking
            // along travel reaches 'reach', the back face 1 m, side faces just past the hull from the sensor + margin.
            MatrixD _tRef;
            double _tX, _tY, _tZ;

            public void SetTravelBox(Vector3D dir, double reach, double margin)
            {
                if (!SensorOk()) return;
                var sm = Sensor.Wm();
                _tRef = Controller != null && !Controller.Cls() ? Controller.Wm() : sm;
                var d = dir.Lsq() < 0.01 ? _tRef.Forward : Nrm(dir);
                var sRel = Sensor.Pos() - _tRef.Translation;
                _tX = Dot(sRel, _tRef.Right);
                _tY = Dot(sRel, _tRef.Up);
                _tZ = Dot(sRel, _tRef.Backward);
                var far = Clamp(reach, 1.0, 50.0);
                var w = Face(sm.Forward, d, far, margin); if (Abs(Sensor.FrontExtend - w) > 0.25f) Sensor.FrontExtend = w;
                w = Face(sm.Backward, d, far, margin); if (Abs(Sensor.BackExtend - w) > 0.25f) Sensor.BackExtend = w;
                w = Face(sm.Right, d, far, margin); if (Abs(Sensor.RightExtend - w) > 0.25f) Sensor.RightExtend = w;
                w = Face(sm.Left, d, far, margin); if (Abs(Sensor.LeftExtend - w) > 0.25f) Sensor.LeftExtend = w;
                w = Face(sm.Up, d, far, margin); if (Abs(Sensor.TopExtend - w) > 0.25f) Sensor.TopExtend = w;
                w = Face(sm.Down, d, far, margin); if (Abs(Sensor.BottomExtend - w) > 0.25f) Sensor.BottomExtend = w;
                if (!Sensor.Enabled) Sensor.Enabled = Yes;
                if (!Sensor.DetectPlayers) Sensor.DetectPlayers = Yes;
            }

            float Face(Vector3D face, Vector3D dir, double far, double margin)
            {
                var a = Dot(face, dir);
                var ext = a >= 0.45 ? far : (a <= -0.45 ? 1.0 : HullExitAlong(face) + margin);
                return (float)Clamp(ext, 1.0, 50.0);
            }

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

            // Forward extend of the sensor box (the face looking along the controller's forward), for the safe transit speed.
            public double SensorForwardExtend()
            {
                if (!SensorOk()) return 50.0;
                var sm = Sensor.Wm();
                var f = Controller != null && !Controller.Cls() ? Controller.Wm().Forward : sm.Forward;
                if (Dot(sm.Forward, f) > 0.5) return Sensor.FrontExtend;
                if (Dot(sm.Backward, f) > 0.5) return Sensor.BackExtend;
                if (Dot(sm.Left, f) > 0.5) return Sensor.LeftExtend;
                if (Dot(sm.Right, f) > 0.5) return Sensor.RightExtend;
                if (Dot(sm.Up, f) > 0.5) return Sensor.TopExtend;
                return Sensor.BottomExtend;
            }
        }
    }
}
