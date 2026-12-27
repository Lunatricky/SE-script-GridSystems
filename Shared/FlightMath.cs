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
        public static void SumThrustAxes(List<IMyThrust> thrusters, MatrixD refMatrix, double[] axisForce, bool includeOff = false)
        {
            for (int i = 0; i < 6; i++) axisForce[i] = 0;
            for (int i = 0; i < thrusters.Count; i++)
            {
                IMyThrust t = thrusters[i];
                if (t == null || t.Closed || !t.IsFunctional || (!includeOff && !t.Enabled)) continue;
                double force = includeOff ? t.MaxThrust : t.MaxEffectiveThrust;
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

        static double AxisCap(double fAxis, double fGravAxis, double axisMaxForce, double maxThrustPct)
        {
            if (axisMaxForce <= 1.0 || fAxis <= 0.0) return 0.0;
            double cap = maxThrustPct;
            if (fGravAxis > 0.0)
            {
                double gravPct = fGravAxis / axisMaxForce;
                if (gravPct + 0.15 > cap) cap = Clamp(gravPct + 0.15, 0.0, 1.0);
            }
            return Clamp(fAxis / axisMaxForce, 0.0, cap);
        }

        // Drives thruster overrides to achieve desiredWorldVel with gravity compensation.
        // Optional maxThrustPct (0.05..1.0) and maxLinearAccel (m/s^2, <=0 means unlimited) cap thrust near voxels.
        public static void ApplyVelocityControl(
            List<IMyThrust> thrusters,
            MatrixD refMatrix,
            double mass,
            Vector3D currentVel,
            Vector3D desiredVel,
            Vector3D gravity,
            double[] axisForce,
            double velGain,
            double maxThrustPct = 1.0,
            double maxLinearAccel = 0.0)
        {
            if (mass <= 1.0) mass = 1.0;
            double capPct = Clamp(maxThrustPct, 0.05, 1.0);

            Vector3D dv = desiredVel - currentVel;
            Vector3D cmdAccel = dv * velGain;
            if (maxLinearAccel > 0.05)
            {
                double mag = cmdAccel.Length();
                if (mag > maxLinearAccel) cmdAccel *= (maxLinearAccel / mag);
            }
            Vector3D reqAccel = cmdAccel - gravity;
            Vector3D reqForce = reqAccel * mass;
            Vector3D gravForce = (-gravity) * mass;

            double fRight = Vector3D.Dot(reqForce, refMatrix.Right);
            double fUp = Vector3D.Dot(reqForce, refMatrix.Up);
            double fBack = Vector3D.Dot(reqForce, refMatrix.Backward);

            double gRight = Vector3D.Dot(gravForce, refMatrix.Right);
            double gUp = Vector3D.Dot(gravForce, refMatrix.Up);
            double gBack = Vector3D.Dot(gravForce, refMatrix.Backward);

            double pctPosR = AxisCap(fRight, gRight, axisForce[0], capPct);
            double pctNegR = AxisCap(-fRight, -gRight, axisForce[1], capPct);
            double pctPosU = AxisCap(fUp, gUp, axisForce[2], capPct);
            double pctNegU = AxisCap(-fUp, -gUp, axisForce[3], capPct);
            double pctPosB = AxisCap(fBack, gBack, axisForce[4], capPct);
            double pctNegB = AxisCap(-fBack, -gBack, axisForce[5], capPct);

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

                // Use tiny non-zero floor (0.00001f) when zero so dampeners don't fight override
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

        public static void ComputeAlignmentErrors(
            MatrixD refMatrix,
            Vector3D desiredForward,
            Vector3D desiredUp,
            bool matchRoll,
            out double fwdErrRad,
            out double rollErrRad)
        {
            Vector3D fwd = Vector3D.Normalize(desiredForward);
            Vector3D curFwd = refMatrix.Forward;
            Vector3D axisFwd = Vector3D.Cross(curFwd, fwd);
            double sinFwd = axisFwd.Length();
            double cosFwd = Clamp(Vector3D.Dot(curFwd, fwd), -1.0, 1.0);
            fwdErrRad = Math.Atan2(sinFwd, cosFwd);

            rollErrRad = 0.0;
            if (matchRoll && desiredUp.LengthSquared() > 0.01)
            {
                Vector3D projDesUp = desiredUp - curFwd * Vector3D.Dot(desiredUp, curFwd);
                if (projDesUp.LengthSquared() > 1e-4)
                {
                    projDesUp.Normalize();
                    Vector3D curUp = refMatrix.Up;
                    Vector3D axisRoll = Vector3D.Cross(curUp, projDesUp);
                    double sinRoll = Vector3D.Dot(axisRoll, curFwd);
                    double cosRoll = Clamp(Vector3D.Dot(curUp, projDesUp), -1.0, 1.0);
                    rollErrRad = Math.Abs(Math.Atan2(sinRoll, cosRoll));
                }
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
            double fwdErr, rollErr;
            return ApplyGyroAlignment(gyros, refMatrix, desiredForward, desiredUp, matchRoll, gain, maxRpm, out fwdErr, out rollErr);
        }

        public static double ApplyGyroAlignment(
            List<IMyGyro> gyros,
            MatrixD refMatrix,
            Vector3D desiredForward,
            Vector3D desiredUp,
            bool matchRoll,
            double gain,
            double maxRpm,
            out double fwdErrRad,
            out double rollErrRad)
        {
            Vector3D fwd = Vector3D.Normalize(desiredForward);
            Vector3D curFwd = refMatrix.Forward;

            Vector3D axisFwd = Vector3D.Cross(curFwd, fwd);
            double sinFwd = axisFwd.Length();
            double cosFwd = Clamp(Vector3D.Dot(curFwd, fwd), -1.0, 1.0);
            double angFwd = Math.Atan2(sinFwd, cosFwd);
            fwdErrRad = angFwd;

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
            rollErrRad = Math.Abs(rollErr);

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

            return angFwd + rollErrRad;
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

        // Oriented box (center c, forward f, up u, half-extents h: X=right, Y=up, Z=forward) helpers.
        static Vector3D ToBox(Vector3D p, Vector3D c, Vector3D f, Vector3D u)
        {
            Vector3D d = p - c;
            return new Vector3D(Vector3D.Dot(d, Vector3D.Cross(f, u)), Vector3D.Dot(d, u), Vector3D.Dot(d, f));
        }

        static Vector3D FromBox(Vector3D l, Vector3D c, Vector3D f, Vector3D u)
        {
            return c + Vector3D.Cross(f, u) * l.X + u * l.Y + f * l.Z;
        }

        public static bool IsInsideBox(Vector3D pos, Vector3D c, Vector3D f, Vector3D u, Vector3D h)
        {
            Vector3D lp = ToBox(pos, c, f, u);
            return Math.Abs(lp.X) <= h.X && Math.Abs(lp.Y) <= h.Y && Math.Abs(lp.Z) <= h.Z;
        }

        public static Vector3D ToBoxLocal(Vector3D p, Vector3D c, Vector3D f, Vector3D u)
        {
            return ToBox(p, c, f, u);
        }

        public static Vector3D FromBoxLocal(Vector3D l, Vector3D c, Vector3D f, Vector3D u)
        {
            return FromBox(l, c, f, u);
        }

        // Does world segment a -> b touch the oriented box (closed box: touching counts as a hit)?
        public static bool SegmentHitsBox(Vector3D a, Vector3D b, Vector3D c, Vector3D f, Vector3D u, Vector3D h)
        {
            return SegHitsLocalBox(ToBox(a, c, f, u), ToBox(b, c, f, u), h);
        }
        // Shortest distance from pos to the OBB surface (0 if inside).
        public static double DistanceToBox(Vector3D pos, Vector3D c, Vector3D f, Vector3D u, Vector3D h)
        {
            Vector3D lp = ToBox(pos, c, f, u);
            double dx = Math.Max(0.0, Math.Abs(lp.X) - h.X);
            double dy = Math.Max(0.0, Math.Abs(lp.Y) - h.Y);
            double dz = Math.Max(0.0, Math.Abs(lp.Z) - h.Z);
            return Math.Sqrt(dx * dx + dy * dy + dz * dz);
        }

        // How far the box reaches past 'from' along unit 'axis' (0 if entirely behind).
        public static double BoxExtentAlong(Vector3D from, Vector3D axis, Vector3D c, Vector3D f, Vector3D u, Vector3D h)
        {
            Vector3D r = Vector3D.Cross(f, u);
            return Math.Max(0.0, Vector3D.Dot(c - from, axis)
                + Math.Abs(Vector3D.Dot(r, axis)) * h.X
                + Math.Abs(Vector3D.Dot(u, axis)) * h.Y
                + Math.Abs(Vector3D.Dot(f, axis)) * h.Z);
        }

        // Slab test: does local segment a -> b touch local box [-h, h]?
        static bool SegHitsLocalBox(Vector3D a, Vector3D b, Vector3D h)
        {
            double t0 = 0.0, t1 = 1.0;
            for (int k = 0; k < 3; k++)
            {
                double pa = a.GetDim(k);
                double d = b.GetDim(k) - pa;
                double hk = h.GetDim(k);
                if (Math.Abs(d) < 1e-9)
                {
                    if (Math.Abs(pa) > hk) return false;
                    continue;
                }
                double ta = (-hk - pa) / d;
                double tb = (hk - pa) / d;
                if (ta > tb) { double t = ta; ta = tb; tb = t; }
                if (ta > t0) t0 = ta;
                if (tb < t1) t1 = tb;
                if (t0 > t1) return false;
            }
            return true;
        }

        // Returns goal when the straight segment pos -> goal stays clear of the (already inflated) box.
        // Otherwise returns the shortest single face-hop waypoint that clears the box; never orbits.
        // Waypoints sit clearPad outside the box face. When hasPrefer is set, candidates whose score is within
        // 1.5 m of the best (or exit faces within 0.75 m of the nearest) prefer the one nearest preferLocal,
        // so nearly tied detour sides do not flip back and forth.
        public static Vector3D ComputeBoxAvoidWaypoint(Vector3D pos, Vector3D goal, Vector3D c, Vector3D f, Vector3D u, Vector3D h, out bool isDetour, Vector3D avoidPushDir = default(Vector3D), double clearPad = 3.0, bool hasPrefer = false, Vector3D preferLocal = default(Vector3D))
        {
            isDetour = false;
            Vector3D lp = ToBox(pos, c, f, u);
            Vector3D lg = ToBox(goal, c, f, u);
            if (!SegHitsLocalBox(lp, lg, h)) return goal;
            isDetour = true;

            if (Math.Abs(lp.X) < h.X && Math.Abs(lp.Y) < h.Y && Math.Abs(lp.Z) < h.Z)
            {
                // Nearest exit face; if avoidPushDir is set, skip faces that push along it (into the asteroid) when another face exists.
                int bk = 0;
                double bs = 1.0;
                double bd = double.MaxValue;
                bool avoid = avoidPushDir.LengthSquared() > 0.25;
                int passes = avoid ? 2 : 1;
                for (int pass = 0; pass < passes; pass++)
                {
                    bd = double.MaxValue;
                    for (int k = 0; k < 3; k++)
                    {
                        double s = lp.GetDim(k) >= 0 ? 1.0 : -1.0;
                        double pen = h.GetDim(k) - Math.Abs(lp.GetDim(k));
                        if (pen >= bd) continue;
                        Vector3D o = lp;
                        o.SetDim(k, s * (h.GetDim(k) + clearPad));
                        if (pass == 0 && avoid && Vector3D.Dot(FromBox(o, c, f, u) - pos, avoidPushDir) > 0.0) continue;
                        bd = pen;
                    }
                    if (bd < double.MaxValue) break;
                }
                double bestPref = double.MaxValue;
                bool found = false;
                for (int pass = 0; pass < passes; pass++)
                {
                    for (int k = 0; k < 3; k++)
                    {
                        double s = lp.GetDim(k) >= 0 ? 1.0 : -1.0;
                        double pen = h.GetDim(k) - Math.Abs(lp.GetDim(k));
                        if (pen > bd + 0.75) continue;
                        Vector3D o = lp;
                        o.SetDim(k, s * (h.GetDim(k) + clearPad));
                        if (pass == 0 && avoid && Vector3D.Dot(FromBox(o, c, f, u) - pos, avoidPushDir) > 0.0) continue;
                        double dp = hasPrefer ? (o - preferLocal).LengthSquared() : pen;
                        if (found && dp >= bestPref) continue;
                        if (!hasPrefer && pen > bd + 1e-6) continue;
                        found = true; bestPref = dp; bk = k; bs = s;
                    }
                    if (found) break;
                }
                Vector3D ex = lp;
                ex.SetDim(bk, bs * (h.GetDim(bk) + clearPad));
                return FromBox(ex, c, f, u);
            }

            Vector3D best = lg;
            double bestScore = double.MaxValue;
            for (int src = 0; src < 2; src++)
                for (int k = 0; k < 3; k++)
                    for (int s = -1; s <= 1; s += 2)
                    {
                        Vector3D w = src == 0 ? lp : lg;
                        w.SetDim(k, s * (h.GetDim(k) + clearPad));
                        if (SegHitsLocalBox(lp, w, h)) continue;
                        double sc = (w - lp).Length() + (lg - w).Length();
                        if (SegHitsLocalBox(w, lg, h)) sc += 1e5;
                        if (sc < bestScore) bestScore = sc;
                    }
            double bestTie = double.MaxValue;
            for (int src = 0; src < 2; src++)
                for (int k = 0; k < 3; k++)
                    for (int s = -1; s <= 1; s += 2)
                    {
                        Vector3D w = src == 0 ? lp : lg;
                        w.SetDim(k, s * (h.GetDim(k) + clearPad));
                        if (SegHitsLocalBox(lp, w, h)) continue;
                        double sc = (w - lp).Length() + (lg - w).Length();
                        if (SegHitsLocalBox(w, lg, h)) sc += 1e5;
                        if (sc > bestScore + 1.5) continue;
                        double tie = hasPrefer ? (w - preferLocal).LengthSquared() : sc;
                        if (tie < bestTie) { bestTie = tie; best = w; }
                    }
            // Dead end: every reachable hop still leaves w -> goal blocked, and the chosen hop sits on the face
            // the worker is already in front of (e.g. straight below the mother with the goal straight above).
            // Flying there cannot get around, so take the best reachable hop on another axis instead.
            if (SegHitsLocalBox(best, lg, h))
            {
                int dom = -1;
                double domOut = 0.0;
                for (int k = 0; k < 3; k++)
                {
                    double o = Math.Abs(lp.GetDim(k)) - h.GetDim(k);
                    if (o > domOut) { domOut = o; dom = k; }
                }
                bool onDom = dom >= 0 && Math.Abs(Math.Abs(best.GetDim(dom)) - (h.GetDim(dom) + clearPad)) < 0.05;
                if (onDom)
                {
                    double altScore = double.MaxValue;
                    double altTie = double.MaxValue;
                    bool foundAlt = false;
                    Vector3D alt = best;
                    for (int src = 0; src < 2; src++)
                        for (int k = 0; k < 3; k++)
                        {
                            if (k == dom) continue;
                            for (int s = -1; s <= 1; s += 2)
                            {
                                Vector3D w = src == 0 ? lp : lg;
                                w.SetDim(k, s * (h.GetDim(k) + clearPad));
                                if (SegHitsLocalBox(lp, w, h)) continue;
                                double sc = (w - lp).Length() + (lg - w).Length();
                                if (SegHitsLocalBox(w, lg, h)) sc += 1e5;
                                double tie = hasPrefer ? (w - preferLocal).LengthSquared() : sc;
                                if (!foundAlt || sc < altScore - 1.5 || (sc <= altScore + 1.5 && tie < altTie))
                                {
                                    if (!foundAlt || sc < altScore) altScore = sc;
                                    altTie = tie; alt = w; foundAlt = true;
                                }
                            }
                        }
                    if (foundAlt) best = alt;
                }
            }
            return FromBox(best, c, f, u);
        }
    }
}