using System;
using System.Collections.Generic;
using IngameScript;
using Sandbox.ModAPI.Ingame;
using VRageMath;
using Xunit;
using Xunit.Abstractions;

namespace GridSystems.GameTests
{
    [InvariantCulture]
    public class HighApproachTests
    {
        // Carrier box from the fix round 3 brief: 150 x 30 x 70 m, half-extents 75 x 15 x 35.
        // Grid axes: X right, Y up, Z backward. World matches that grid, Forward = -Z.
        static readonly Vector3D Center = new Vector3D(-6.25, 43.75, 76.25);
        static readonly Vector3D Fwd = new Vector3D(0, 0, -1);
        static readonly Vector3D Up = new Vector3D(0, 1, 0);
        static readonly Vector3D Half = new Vector3D(75, 15, 35);
        // Fighter hull 11.5 x 3.5 x 13.5 m, upright: half width, half height, half length.
        static readonly Vector3D HullHalf = new Vector3D(5.75, 1.75, 6.75);
        const double HoverClearance = 25;
        const double ConnFront = 1.75;
        const double TransitSpeed = 10;
        const double Mass = 40000;
        const float AxisThrust = 800000f;

        readonly Program _math = new Program();
        readonly ITestOutputHelper _out;

        public HighApproachTests(ITestOutputHelper output) { _out = output; }

        [Fact]
        public void Top_connector_high_point_is_clear_and_reachable()
        {
            CheckGeometry("top", new Vector3D(-20, 45, 90), Up);
        }

        [Fact]
        public void Rear_connector_high_point_is_clear_and_reachable()
        {
            CheckGeometry("rear", new Vector3D(-20, 45, 55), Up);
        }

        [Fact]
        public void Left_tip_connector_high_point_is_clear_and_reachable()
        {
            CheckGeometry("left-tip", new Vector3D(-72.5, 45, 72.5), Up);
        }

        [Fact]
        public void Right_tip_connector_high_point_is_clear_and_reachable()
        {
            // Mirror of the left-tip connector across the box centre. The save has no right-tip block.
            CheckGeometry("right-tip", new Vector3D(60.0, 45, 72.5), Up);
        }

        [Fact]
        public void Inward_facing_connector_high_point_is_clear_and_reachable()
        {
            // Side connector whose block faces into the hull. The outward normal is +X, away from the box.
            CheckGeometry("inward", new Vector3D(Center.X + Half.X, Center.Y, Center.Z), new Vector3D(1, 0, 0));
        }

        [Fact]
        public void Rear_approach_from_650m_closes_with_real_flight_math()
        {
            CheckSim("rear identity", new Vector3D(-20, 45, 55), Up, MatrixD.Identity);
        }

        [Fact]
        public void Rear_approach_closes_with_non_identity_ship_orientation()
        {
            var orient = MatrixD.CreateFromYawPitchRoll(1.1, 0.35, -0.4);
            CheckSim("rear yaw-pitch-roll", new Vector3D(-20, 45, 55), Up, orient);
        }

        [Fact]
        public void Bottom_connector_forward_down_approach_closes()
        {
            // Fighter dock connector on the bottom, block Forward = Down. Controller stays level.
            // Connector Forward = Down is the ship orientation used for ConnFront; thrust uses the controller.
            var ship = MatrixD.Identity;
            Assert.True(ship.Down.Y < -0.9);
            CheckSim("bottom connector Forward=Down", new Vector3D(-20, 45, 55), Up, ship);
        }

        [Fact]
        public void Top_left_right_and_inward_approaches_from_650m_close()
        {
            CheckSim("top", new Vector3D(-20, 45, 90), Up, MatrixD.Identity);
            CheckSim("left-tip", new Vector3D(-72.5, 45, 72.5), Up, MatrixD.CreateRotationY(0.7));
            CheckSim("right-tip", new Vector3D(60.0, 45, 72.5), Up, MatrixD.Identity);
            CheckSim("inward", new Vector3D(Center.X + Half.X, Center.Y, Center.Z), new Vector3D(1, 0, 0), MatrixD.CreateFromYawPitchRoll(-0.8, 0.2, 0.5));
        }

        void CheckGeometry(string name, Vector3D conn, Vector3D axis)
        {
            axis = Vector3D.Normalize(axis);
            var point = HighPoint(conn, axis);
            var pad = Half + HullHalf;
            Assert.False(_math.IsInsideBox(point, Center, Fwd, Up, pad), name + " high point is inside the hull-padded box");
            var along = point - conn;
            var alongLen = along.Length();
            Assert.True(alongLen > 1.0, name + " high point is on the connector");
            var dir = along / alongLen;
            Assert.True(Vector3D.Dot(dir, axis) > 0.999, name + " high point is not on the outward normal");
            var start = point + axis * 650.0;
            Assert.False(_math.IsInsideBox(start, Center, Fwd, Up, pad), name + " start is inside the padded box");
            Assert.False(_math.SegmentHitsBox(start, point, Center, Fwd, Up, pad), name + " straight line enters the padded box");
        }

        void CheckSim(string name, Vector3D conn, Vector3D axis, MatrixD ship)
        {
            axis = Vector3D.Normalize(axis);
            var point = HighPoint(conn, axis);
            var pos = point + axis * 650.0;
            var vel = Vector3D.Zero;
            var thrusters = MakeThrusters(ship);
            var axisForce = new double[6];
            double closest = Vector3D.Distance(pos, point);
            double closeAt = 0;
            double reachedAt = -1;
            const double dt = 1.0 / 60.0;
            const int maxTicks = 120 * 60;
            for (var tick = 0; tick < maxTicks; tick++)
            {
                Program.SumThrustAxes(thrusters, ship, axisForce);
                var brake = WeakestBrake(axisForce);
                var desVel = Program.ComputeApproachVelocity(pos, point, Vector3D.Zero, TransitSpeed, brake, 0.85);
                Program.ApplyVelocityControl(thrusters, ship, Mass, vel, desVel, Vector3D.Zero, axisForce, 1.8, 1.0, 0.0);
                var force = Vector3D.Zero;
                for (var i = 0; i < thrusters.Count; i++)
                {
                    var t = (FakeThrust)thrusters[i];
                    force += t.PushDir * (t.MaxEffectiveThrust * t.ThrustOverridePercentage);
                }
                vel += (force / Mass) * dt;
                pos += vel * dt;
                var dist = Vector3D.Distance(pos, point);
                var now = (tick + 1) * dt;
                if (dist < closest) { closest = dist; closeAt = now; }
                if (dist < 6.0) { reachedAt = now; break; }
            }
            _out.WriteLine(name + ": closest " + closest.ToString("0.00") + " m at " + closeAt.ToString("0.00") + " s; within 6 m at " + reachedAt.ToString("0.00") + " s");
            Assert.True(reachedAt >= 0, name + " did not get within 6 m; closest " + closest.ToString("0.00") + " m");
            Assert.True(closest < 6.0);
        }

        Vector3D HighPoint(Vector3D conn, Vector3D axis)
        {
            var hover = _math.BoxExtentAlong(conn, axis, Center, Fwd, Up, Half) + ConnFront + HoverClearance;
            return conn + axis * hover;
        }

        static double WeakestBrake(double[] axisForce)
        {
            var minF = double.MaxValue;
            for (var i = 0; i < 6; i++)
                if (axisForce[i] > 1.0 && axisForce[i] < minF) minF = axisForce[i];
            if (minF == double.MaxValue) return 1.0;
            var a = minF / Mass;
            if (a < 0.5) a = 0.5;
            if (a > 25.0) a = 25.0;
            return a;
        }

        static List<IMyThrust> MakeThrusters(MatrixD ship)
        {
            // One thruster per controller axis. Push direction is -block Forward, matching SumThrustAxes.
            var list = new List<IMyThrust>();
            list.Add(Thruster(ship, ship.Right));
            list.Add(Thruster(ship, -ship.Right));
            list.Add(Thruster(ship, ship.Up));
            list.Add(Thruster(ship, -ship.Up));
            list.Add(Thruster(ship, ship.Backward));
            list.Add(Thruster(ship, -ship.Backward));
            return list;
        }

        static FakeThrust Thruster(MatrixD ship, Vector3D pushWorld)
        {
            // Block Forward is opposite the push direction.
            var forward = -Vector3D.Normalize(pushWorld);
            var up = Math.Abs(Vector3D.Dot(forward, ship.Up)) > 0.9 ? ship.Forward : ship.Up;
            var orient = MatrixD.CreateWorld(Vector3D.Zero, forward, up);
            return new FakeThrust(orient, AxisThrust);
        }
    }
}
