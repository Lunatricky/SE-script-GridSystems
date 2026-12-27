using System;
using VRageMath;

namespace IngameScript
{
    class VectorHelper
    {
        public static Vector3D PitchUp(GridContext sc, Vector3D naturalGravity, double angleDeg)
        {
            if (sc.Controller == null || naturalGravity.LengthSquared() < 1e-12)
                return Vector3D.Up;

            Vector3D gDown = Hlp.N(naturalGravity), uSky = -gDown;
            var forward = sc.Controller.WorldMatrix.Forward;
            var fHoriz = forward - uSky * Vector3D.Dot(forward, uSky);

            if (fHoriz.LengthSquared() < 1e-12)
                fHoriz = Vector3D.Cross(sc.Controller.WorldMatrix.Right, uSky);

            if (fHoriz.LengthSquared() < 1e-12)
                return gDown;

            fHoriz.Normalize();
            var theta = MathHelper.ToRadians(angleDeg);

            // Passed into VectorAlignedOverride, which settles on the antipode:
            // θ=0 → +g (same as GravityAlignedOverride) → ship Up = -g
            // θ>0 → +g tilted toward horizon → ship Up = -g tilted aft (nose up)
            return Hlp.N(Math.Cos(theta) * gDown + Math.Sin(theta) * fHoriz);
        }

        public static void MatchVerticalSpeed(GridContext gc, PhysicsContext pc, double target, bool lockHover, double gain = 0.5)
        {
            var hover = (pc.Mass.PhysicalMass * pc.Gravity) / SumThrust(gc);

            double current = GetGravityAlignedVerticalVelocity(gc, pc), error = target - current;

            // Lock may sit on a 1% hover. Anywhere else a small error must be allowed to reach 0.
            var floor = 0.01;
            if (!lockHover && Math.Abs(error) < 1.0)
                floor = 0;

            var output = MathHelper.Clamp(hover + error * gain, floor, 1);

            foreach (var t in gc.UpwardThrusters)
                t.ThrustOverridePercentage = (float)output;
        }

        public static double GetGravityAlignedVerticalVelocity(GridContext gc, PhysicsContext pc)
        {
            var gNorm = Hlp.N(pc.NaturalGravity);

            return -gc.Controller.GetShipVelocities()
                .LinearVelocity.Dot(gNorm);
        }

        static double SumThrust(GridContext gc)
        {
            double total = 0;

            foreach (var t in gc.UpwardThrusters)
                total += t.MaxEffectiveThrust;

            return total;
        }

        public static bool IsWithinAngle(Vector3D planetCenter, Vector3D shipPosition, Vector3D gpsPosition, double angleDegrees)
        {
            var shipVector = Hlp.N(shipPosition - planetCenter);
            var gpsVector = Hlp.N(gpsPosition - planetCenter);
            var limit = Math.Cos(MathHelper.ToRadians(angleDegrees));

            return Vector3D.Dot(shipVector, gpsVector) > limit;
        }
    }
}
