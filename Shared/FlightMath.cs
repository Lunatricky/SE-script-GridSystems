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
    
        // Distance along unit ray (origin + t * dir) needed to exit sphere (sphereCenter, radius).
        // Returns 0 if ray already starts outside and moves away.
        public static double RaySphereExitDist(Vector3D origin, Vector3D dir, Vector3D sphereCenter, double radius)
        {
            if (radius <= 0.1 || dir.LengthSquared() < 0.01) return 0.0;
            Vector3D f = Vector3D.Normalize(dir);
            Vector3D v = origin - sphereCenter;
            double b = Vector3D.Dot(v, f);
            double c = v.LengthSquared() - radius * radius;
            double disc = b * b - c;
            if (disc < 0.0) return 0.0;
            double tExit = -b + Math.Sqrt(disc);
            return tExit > 0.0 ? tExit : 0.0;
        }

        // Smooth perimeter detour around sphere (sphereCenter, avoidRadius) when segment pos -> goal intrudes.
        public static Vector3D ComputeSphereAvoidWaypoint(
            Vector3D pos,
            Vector3D goal,
            Vector3D sphereCenter,
            double avoidRadius,
            double orbitMargin,
            Vector3D fallbackUp,
            out bool isDetour)
        {
            isDetour = false;
            if (avoidRadius <= 1.0) return goal;

            Vector3D seg = goal - pos;
            double segLen = seg.Length();
            if (segLen < 0.05) return goal;

            Vector3D segDir = seg / segLen;
            double proj = Clamp(Vector3D.Dot(sphereCenter - pos, segDir), 0.0, segLen);
            Vector3D closest = pos + segDir * proj;
            double closestDist = Vector3D.Distance(closest, sphereCenter);
            if (closestDist >= avoidRadius)
                return goal;

            isDetour = true;
            double rOrbit = avoidRadius + Math.Max(4.0, orbitMargin);
            Vector3D fromM = pos - sphereCenter;
            double distP = fromM.Length();

            Vector3D dirG = goal - sphereCenter;
            if (dirG.LengthSquared() < 0.01) dirG = fallbackUp.LengthSquared() > 0.01 ? Vector3D.Normalize(fallbackUp) : Vector3D.Up;
            else dirG.Normalize();

            // If currently inside the avoidance sphere, push radially outward first
            if (distP < avoidRadius * 0.96)
            {
                Vector3D radial = distP > 0.1 ? (fromM / distP) : dirG;
                return sphereCenter + radial * rOrbit;
            }

            Vector3D dirP = fromM / distP;
            Vector3D tangent = dirG - dirP * Vector3D.Dot(dirG, dirP);
            if (tangent.LengthSquared() < 1e-4)
            {
                Vector3D up = fallbackUp.LengthSquared() > 0.01 ? Vector3D.Normalize(fallbackUp) : Vector3D.Up;
                tangent = Vector3D.Cross(dirP, up);
                if (tangent.LengthSquared() < 1e-4)
                    tangent = Vector3D.Cross(dirP, Vector3D.Right);
            }
            tangent.Normalize();

            // Max chord angle that keeps the straight segment from pos to waypoint strictly outside avoidRadius
            double ratio = Clamp(avoidRadius / rOrbit, 0.1, 0.99);
            double maxAngle = 2.0 * Math.Acos(ratio) * 0.85;
            double stepAngle = Math.Min(0.55, Math.Max(0.18, maxAngle));

            Vector3D nextDir = Vector3D.Normalize(dirP * Math.Cos(stepAngle) + tangent * Math.Sin(stepAngle));
            return sphereCenter + nextDir * rOrbit;
        }
}
}
