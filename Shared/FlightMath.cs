using System;
using System.Collections.Generic;
using Sandbox.ModAPI.Ingame;
using VRageMath;

namespace IngameScript
{
    static class FlightMath
    {
        public static double Clamp(double v, double lo, double hi)
        {
            if (v < lo) return lo;
            if (v > hi) return hi;
            return v;
        }

        // Computes available effective thrust along each of the 6 local axes of refMatrix:
        // [0]=+Right, [1]=-Right, [2]=+Up, [3]=-Up, [4]=+Backward, [5]=-Backward (Forward)
        public static void SumThrustAxes(List<IMyThrust> thrusters, MatrixD refMatrix, double[] axisForce)
        {
            for (int i = 0; i < 6; i++) axisForce[i] = 0;
            for (int i = 0; i < thrusters.Count; i++)
            {
                IMyThrust t = thrusters[i];
                if (t == null || t.Closed || !t.IsFunctional || !t.Enabled) continue;
                double force = t.MaxEffectiveThrust;
                if (force <= 0) continue;
                // Thrust pushes the ship in -t.WorldMatrix.Forward direction
                Vector3D pushDir = -t.WorldMatrix.Forward;
                double dr = Vector3D.Dot(pushDir, refMatrix.Right);
                double du = Vector3D.Dot(pushDir, refMatrix.Up);
                double db = Vector3D.Dot(pushDir, refMatrix.Backward);

                if (dr > 0.7) axisForce[0] += force;
                else if (dr < -0.7) axisForce[1] += force;
                else if (du > 0.7) axisForce[2] += force;
                else if (du < -0.7) axisForce[3] += force;
                else if (db > 0.7) axisForce[4] += force;
                else if (db < -0.7) axisForce[5] += force;
            }
        }

        public static bool HasAllSixThrustAxes(double[] axisForce)
        {
            for (int i = 0; i < 6; i++)
                if (axisForce[i] <= 1.0) return false;
            return true;
        }

        // Computes safe target velocity toward targetPos given targetVel, maxSpeed, and real braking accel.
        public static Vector3D ComputeApproachVelocity(
            Vector3D currentPos,
            Vector3D targetPos,
            Vector3D targetVel,
            double maxSpeed,
            double brakeAccel,
            double gain)
        {
            Vector3D delta = targetPos - currentPos;
            double dist = delta.Length();
            if (dist < 0.02) return targetVel;

            double safeAccel = brakeAccel > 0.5 ? brakeAccel * 0.65 : 1.0;
            double brakeSpeed = Math.Sqrt(2.0 * safeAccel * dist);
            double propSpeed = dist * gain;
            double speed = Math.Min(maxSpeed, Math.Min(brakeSpeed, propSpeed));
            return targetVel + (delta / dist) * speed;
        }

        // Drives thruster overrides to achieve desiredWorldVel with gravity compensation.
        public static void ApplyVelocityControl(
            List<IMyThrust> thrusters,
            MatrixD refMatrix,
            double mass,
            Vector3D currentVel,
            Vector3D desiredVel,
            Vector3D gravity,
            double[] axisForce,
            double velGain)
        {
            if (mass <= 1.0) mass = 1.0;
            Vector3D dv = desiredVel - currentVel;
            Vector3D reqAccel = dv * velGain - gravity;
            Vector3D reqForce = reqAccel * mass;

            double fRight = Vector3D.Dot(reqForce, refMatrix.Right);
            double fUp = Vector3D.Dot(reqForce, refMatrix.Up);
            double fBack = Vector3D.Dot(reqForce, refMatrix.Backward);

            double pctPosR = fRight > 0 && axisForce[0] > 1 ? Clamp(fRight / axisForce[0], 0, 1) : 0;
            double pctNegR = fRight < 0 && axisForce[1] > 1 ? Clamp(-fRight / axisForce[1], 0, 1) : 0;
            double pctPosU = fUp > 0 && axisForce[2] > 1 ? Clamp(fUp / axisForce[2], 0, 1) : 0;
            double pctNegU = fUp < 0 && axisForce[3] > 1 ? Clamp(-fUp / axisForce[3], 0, 1) : 0;
            double pctPosB = fBack > 0 && axisForce[4] > 1 ? Clamp(fBack / axisForce[4], 0, 1) : 0;
            double pctNegB = fBack < 0 && axisForce[5] > 1 ? Clamp(-fBack / axisForce[5], 0, 1) : 0;

            for (int i = 0; i < thrusters.Count; i++)
            {
                IMyThrust t = thrusters[i];
                if (t == null || t.Closed || !t.IsFunctional) continue;
                Vector3D pushDir = -t.WorldMatrix.Forward;
                double dr = Vector3D.Dot(pushDir, refMatrix.Right);
                double du = Vector3D.Dot(pushDir, refMatrix.Up);
                double db = Vector3D.Dot(pushDir, refMatrix.Backward);

                float pct = 0f;
                if (dr > 0.7) pct = (float)pctPosR;
                else if (dr < -0.7) pct = (float)pctNegR;
                else if (du > 0.7) pct = (float)pctPosU;
                else if (du < -0.7) pct = (float)pctNegU;
                else if (db > 0.7) pct = (float)pctPosB;
                else if (db < -0.7) pct = (float)pctNegB;

                // Use tiny non-zero floor (0.0001f) when zero so dampeners don't fight override
                float targetPct = pct > 0.001f ? pct : 0.00001f;
                if (Math.Abs(t.ThrustOverridePercentage - targetPct) > 0.002f)
                    t.ThrustOverridePercentage = targetPct;
            }
        }

        public static void ClearThrustOverrides(List<IMyThrust> thrusters)
        {
            for (int i = 0; i < thrusters.Count; i++)
            {
                IMyThrust t = thrusters[i];
                if (t == null || t.Closed) continue;
                if (t.ThrustOverridePercentage != 0f)
                    t.ThrustOverridePercentage = 0f;
            }
        }

        // Aligns ship so refForward points toward desiredForward and refUp toward desiredUp.
        // Returns angular error magnitude in radians.
        public static double ApplyGyroAlignment(
            List<IMyGyro> gyros,
            MatrixD refMatrix,
            Vector3D desiredForward,
            Vector3D desiredUp,
            bool matchRoll,
            double gain,
            double maxRpm)
        {
            Vector3D fwd = Vector3D.Normalize(desiredForward);
            Vector3D curFwd = refMatrix.Forward;

            Vector3D axisFwd = Vector3D.Cross(curFwd, fwd);
            double sinFwd = axisFwd.Length();
            double cosFwd = Clamp(Vector3D.Dot(curFwd, fwd), -1.0, 1.0);
            double angFwd = Math.Atan2(sinFwd, cosFwd);

            Vector3D worldRot = Vector3D.Zero;
            if (sinFwd > 1e-5)
                worldRot += (axisFwd / sinFwd) * angFwd;
            else if (cosFwd < 0)
                worldRot += refMatrix.Up * Math.PI;

            double rollErr = 0;
            if (matchRoll && desiredUp.LengthSquared() > 0.01)
            {
                // Project desiredUp orthogonal to curFwd
                Vector3D projDesUp = desiredUp - curFwd * Vector3D.Dot(desiredUp, curFwd);
                if (projDesUp.LengthSquared() > 1e-4)
                {
                    projDesUp.Normalize();
                    Vector3D curUp = refMatrix.Up;
                    Vector3D axisRoll = Vector3D.Cross(curUp, projDesUp);
                    double sinRoll = Vector3D.Dot(axisRoll, curFwd);
                    double cosRoll = Clamp(Vector3D.Dot(curUp, projDesUp), -1.0, 1.0);
                    rollErr = Math.Atan2(sinRoll, cosRoll);
                    worldRot += curFwd * rollErr;
                }
            }

            Vector3D desiredAngVel = worldRot * gain;
            double maxRad = maxRpm * (Math.PI / 30.0);
            double mag = desiredAngVel.Length();
            if (mag > maxRad && mag > 1e-6)
                desiredAngVel *= (maxRad / mag);

            for (int i = 0; i < gyros.Count; i++)
            {
                IMyGyro g = gyros[i];
                if (g == null || g.Closed || !g.IsFunctional) continue;
                if (!g.GyroOverride) g.GyroOverride = true;

                // Transform world angular velocity into gyro local space
                MatrixD gm = g.WorldMatrix;
                // SE Gyro Pitch/Yaw/Roll signs in gyro local coords
                float pitch = (float)(-Vector3D.Dot(desiredAngVel, gm.Right));
                float yaw = (float)(-Vector3D.Dot(desiredAngVel, gm.Up));
                float roll = (float)(-Vector3D.Dot(desiredAngVel, gm.Backward));

                if (Math.Abs(g.Pitch - pitch) > 0.003f) g.Pitch = pitch;
                if (Math.Abs(g.Yaw - yaw) > 0.003f) g.Yaw = yaw;
                if (Math.Abs(g.Roll - roll) > 0.003f) g.Roll = roll;
            }

            return angFwd + Math.Abs(rollErr);
        }

        public static void ClearGyroOverrides(List<IMyGyro> gyros)
        {
            for (int i = 0; i < gyros.Count; i++)
            {
                IMyGyro g = gyros[i];
                if (g == null || g.Closed) continue;
                if (g.GyroOverride) g.GyroOverride = false;
                if (g.Pitch != 0f) g.Pitch = 0f;
                if (g.Yaw != 0f) g.Yaw = 0f;
                if (g.Roll != 0f) g.Roll = 0f;
            }
        }
    }
}
