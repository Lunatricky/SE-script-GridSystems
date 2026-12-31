using Sandbox.ModAPI.Ingame;
using VRageMath;

namespace IngameScript
{
    partial class Program
    {
        // Point flight and docked power mode (copied from AMSW WorkerFlight, mining parts removed; math in Shared/FlightMath.cs).
        sealed class PilotFlight
        {
            public double LastAlignErrRad, LastFwdErrRad, LastRollErrRad;

            double ShipMass(DpBlocks b) { var m = b.Controller.CalculateShipMass(); return m.PhysicalMass > 1.0 ? m.PhysicalMass : (m.TotalMass > 1.0 ? m.TotalMass : 1000.0); }

            // Weakest axis thrust / mass: what the ship can brake with in any direction.
            public double SafeBrakeAccel(DpBlocks b)
            {
                if (b.Controller == null) return 2.0;
                var mass = ShipMass(b);
                SumThrustAxes(b.Thrusters, b.Controller.Wm(), b.AxisForce);
                var minF = DMax;
                for (var i = 0; i < 6; i++)
                    if (b.AxisForce[i] > 1.0 && b.AxisForce[i] < minF) minF = b.AxisForce[i];
                if (minF == DMax) return 1.0;
                return Clamp(minF / mass, 0.5, 25.0);
            }

            public void FlyPointTo(DpBlocks b, Vector3D refPos, Vector3D targetPos, Vector3D targetVel, double maxSpeed,
                MatrixD alignRefMatrix, Vector3D desiredFwd, Vector3D desiredUp, bool matchRoll, double posGain, double velGain)
            {
                if (b.Controller == null || b.Controller.Cls()) return;
                b.Controller.DampOn();
                var mass = ShipMass(b);
                var brakeAccel = SafeBrakeAccel(b);
                var curVel = b.Controller.Lv();
                var grav = b.Controller.GetNaturalGravity();
                var desVel = ComputeApproachVelocity(refPos, targetPos, targetVel, maxSpeed, brakeAccel, posGain);
                ApplyVelocityControl(b.Thrusters, b.Controller.Wm(), mass, curVel, desVel, grav, b.AxisForce, velGain, 1.0, 0.0);
                LastAlignErrRad = ApplyGyroAlignment(b.Gyros, alignRefMatrix, desiredFwd, desiredUp, matchRoll, 2.2, 18.0, b.Controller.Av(), out LastFwdErrRad, out LastRollErrRad);
            }

            public void EnterDockedPowerMode(DpBlocks b)
            {
                ClearThrustOverrides(b.Thrusters);
                ClearGyroOverrides(b.Gyros);
                foreach (var bat in b.Batteries)
                    if (!bat.Cls() && bat.ChargeMode != ChargeMode.Recharge) bat.ChargeMode = ChargeMode.Recharge;
                foreach (var t in b.Tanks)
                    if (!t.Cls() && t.Fn() && !t.Stockpile) t.Stockpile = Yes;
            }

            public void ExitDockedPowerMode(DpBlocks b)
            {
                foreach (var bat in b.Batteries)
                    if (!bat.Cls() && bat.ChargeMode != ChargeMode.Auto) bat.ChargeMode = ChargeMode.Auto;
                foreach (var t in b.Tanks)
                    if (!t.Cls() && t.Fn() && t.Stockpile) t.Stockpile = No;
                foreach (var t in b.Thrusters)
                    if (!t.Cls() && !t.Enabled) t.Enabled = Yes;
                foreach (var g in b.Gyros)
                    if (!g.Cls() && !g.Enabled) g.Enabled = Yes;
                ClearThrustOverrides(b.Thrusters);
                ClearGyroOverrides(b.Gyros);
            }

            public void StopAllMotion(DpBlocks b)
            {
                ClearThrustOverrides(b.Thrusters);
                ClearGyroOverrides(b.Gyros);
                if (b.Controller != null && !b.Controller.Cls()) b.Controller.DampOn();
            }
        }
    }
}
