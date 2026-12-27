using Sandbox.ModAPI.Ingame;
using System;
using VRageMath;

namespace IngameScript
{
    partial class Program
    {
        bool gyrosOverridden, hasPrev;
        Vector3D prevF, prevU;
        // Error in the reference frame: X pitch, Y yaw, Z roll (degrees), for the status screen.
        Vector3D errDeg;

        void GyroTick()
        {
            MatrixD r = reference.WorldMatrix, c = cockpit.WorldMatrix;
            // Rotation vector that turns the ship's forward/up onto the cockpit's.
            Vector3D axis = Vector3D.Cross(r.Forward, c.Forward) + Vector3D.Cross(r.Up, c.Up);
            double s = axis.Length();
            Vector3D err = Vector3D.Zero;
            if (s > 1e-9)
            {
                double cosA = MathHelper.Clamp((Vector3D.Dot(r.Forward, c.Forward) + Vector3D.Dot(r.Up, c.Up)) * 0.5, -1, 1);
                err = axis / s * Math.Acos(cosA);
            }
            errDeg = Vector3D.TransformNormal(err, MatrixD.Transpose(r)) * (180 / Math.PI);
            if (err.Length() < MathHelper.ToRadians(deadzoneDeg)) err = Vector3D.Zero;

            Vector3D w;
            if (refCtrl != null) w = refCtrl.GetShipVelocities().AngularVelocity;
            else
            {
                double dt = Math.Max(Runtime.TimeSinceLastRun.TotalSeconds, 1.0 / 60);
                w = hasPrev ? (Vector3D.Cross(prevF, r.Forward) + Vector3D.Cross(prevU, r.Up)) * 0.5 / dt : Vector3D.Zero;
            }
            prevF = r.Forward; prevU = r.Up; hasPrev = true;

            Vector3D cmd = err * kp - w * kd;
            double max = maxGyroRpm * Math.PI / 30;
            if (cmd.Length() > max) cmd = Vector3D.Normalize(cmd) * max;

            for (int i = 0; i < gyros.Count; i++)
            {
                var g = gyros[i];
                if (!Alive(g) || !g.Enabled) continue;
                Vector3D l = Vector3D.TransformNormal(cmd, MatrixD.Transpose(g.WorldMatrix));
                // Gyro override axes use the opposite sign to the right-hand world rate on all three axes.
                g.Pitch = (float)-l.X; g.Yaw = (float)-l.Y; g.Roll = (float)-l.Z;
                if (!g.GyroOverride) g.GyroOverride = true;
            }
            gyrosOverridden = true;
        }

        void ReleaseGyros()
        {
            errDeg = Vector3D.Zero;
            if (!gyrosOverridden) return;
            for (int i = 0; i < gyros.Count; i++)
            {
                var g = gyros[i];
                if (g == null || g.Closed) continue;
                g.Pitch = 0; g.Yaw = 0; g.Roll = 0;
                if (g.GyroOverride) g.GyroOverride = false;
            }
            gyrosOverridden = false;
        }
    }
}
