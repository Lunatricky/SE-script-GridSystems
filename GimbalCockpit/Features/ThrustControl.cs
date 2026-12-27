using Sandbox.ModAPI.Ingame;
using System;
using VRageMath;

namespace IngameScript
{
    partial class Program
    {
        bool thrustOverridden;
        readonly double[] cap = new double[6];
        readonly double[] need = new double[6];

        // Index of a reference-local push direction: 0..5 = +X,-X,+Y,-Y,+Z,-Z.
        static int Dir(Vector3D v)
        {
            double ax = Math.Abs(v.X), ay = Math.Abs(v.Y), az = Math.Abs(v.Z);
            if (ax >= ay && ax >= az) return v.X > 0 ? 0 : 1;
            if (ay >= az) return v.Y > 0 ? 2 : 3;
            return v.Z > 0 ? 4 : 5;
        }

        void ThrustTick()
        {
            MatrixD r = reference.WorldMatrix;
            MatrixD rt = MatrixD.Transpose(r);
            Vector3D move = cockpit.MoveIndicator;
            Vector3D moveW = Vector3D.TransformNormal(move, thrustShipFrame ? r : cockpit.WorldMatrix);
            Vector3D moveL = Vector3D.TransformNormal(moveW, rt);

            for (int i = 0; i < 6; i++) { cap[i] = 0; need[i] = 0; }
            for (int i = 0; i < thrusters.Count; i++)
            {
                var t = thrusters[i];
                if (Alive(t) && t.Enabled) cap[Dir(Vector3D.TransformNormal(t.WorldMatrix.Backward, rt))] += t.MaxEffectiveThrust;
            }

            if (cockpit.DampenersOverride && refCtrl != null)
            {
                var v = refCtrl.GetShipVelocities().LinearVelocity;
                double mass = refCtrl.CalculateShipMass().PhysicalMass;
                Vector3D f = (-v * dampenerGain - refCtrl.GetNaturalGravity()) * mass;
                Vector3D fl = Vector3D.TransformNormal(f, rt);
                // Leave the axes the pilot is pushing on to the manual input.
                if (Math.Abs(moveL.X) > 0.1) fl.X = 0;
                if (Math.Abs(moveL.Y) > 0.1) fl.Y = 0;
                if (Math.Abs(moveL.Z) > 0.1) fl.Z = 0;
                need[fl.X > 0 ? 0 : 1] = Math.Abs(fl.X);
                need[fl.Y > 0 ? 2 : 3] = Math.Abs(fl.Y);
                need[fl.Z > 0 ? 4 : 5] = Math.Abs(fl.Z);
            }

            Vector3D mDir = moveL.LengthSquared() > 0.01 ? Vector3D.Normalize(moveL) : Vector3D.Zero;
            for (int i = 0; i < thrusters.Count; i++)
            {
                var t = thrusters[i];
                if (!Alive(t)) continue;
                Vector3D push = Vector3D.TransformNormal(t.WorldMatrix.Backward, rt);
                int d = Dir(push);
                float pct = 0f;
                if (Vector3D.Dot(push, mDir) > 0.5) pct = 1f;
                else if (need[d] > 0 && cap[d] > 0) pct = (float)Math.Min(1.0, need[d] / cap[d]);
                if (pct <= 0f) pct = 0.000001f; // tiny override keeps the grid's own dampeners from firing this thruster
                if (t.ThrustOverridePercentage != pct) t.ThrustOverridePercentage = pct;
            }
            thrustOverridden = true;
        }

        void ReleaseThrust()
        {
            if (!thrustOverridden) return;
            for (int i = 0; i < thrusters.Count; i++)
            {
                var t = thrusters[i];
                if (t != null && !t.Closed && t.ThrustOverridePercentage != 0f) t.ThrustOverridePercentage = 0f;
            }
            thrustOverridden = false;
        }
    }
}
