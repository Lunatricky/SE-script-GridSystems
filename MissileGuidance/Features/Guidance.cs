using System;
using System.Collections.Generic;
using System.Text;
using Sandbox.ModAPI.Ingame;
using Sandbox.ModAPI.Interfaces;
using SpaceEngineers.Game.ModAPI.Ingame;
using VRage;
using VRage.Game;
using VRage.Game.ModAPI.Ingame;
using VRage.Game.ModAPI.Ingame.Utilities;
using VRageMath;

namespace IngameScript
{
    partial class Program
    {
        // lidar aim: surface = validated HitPosition; seeking = no hull lock yet
        string aimSt = "center";
        bool hasAim;
        long aimId;
        Vector3D aimLocal, aimOrigin, aimVel;
        MatrixD aimOri;
        double aimT, lastLidar = -99;
        uint rng;


        // ---------- targeting ----------
        // Aim states: center (AI estimate), seeking (lidar trying for a hull hit), surface (raycast-validated HitPosition).
        // Proximity fuse only runs on surface. PN may use the AI center while seeking.
        const double VelNoise = 0.5, MaxCoast = 0.5, MaxTSpeed = 200;


        void ClearAim() { hasAim = false; aimSt = "center"; aimId = 0; lastLidar = -99; }

        void InvalidateAim() { hasAim = false; if (aimSt != "no cam") aimSt = "seeking"; }


        Vector3D AimPt()
        {
            if (!hasAim) return TEst();
            return aimOrigin + Vector3D.TransformNormal(aimLocal, aimOri) + aimVel * Math.Min(t - aimT, MaxCoast);
        }

        Vector3D AimVel() { return hasAim ? (Vector3D)aimVel : tVel; }


        double Rnd() { rng = rng * 1664525u + 1013904223u; return (rng >> 8) * (1.0 / 16777216.0); }


        Vector3D RandInBox(BoundingBoxD bb)
        {
            Vector3D half = (bb.Max - bb.Min) * 0.5 * aimBoxScale;
            return bb.Center + new Vector3D(half.X * (Rnd() * 2 - 1), half.Y * (Rnd() * 2 - 1), half.Z * (Rnd() * 2 - 1));
        }


        bool GoodHit(MyDetectedEntityInfo h, Vector3D est)
        {
            if (h.IsEmpty()) return false;
            if (h.Type != MyDetectedEntityType.LargeGrid && h.Type != MyDetectedEntityType.SmallGrid) return false;
            if (h.EntityId == Me.CubeGrid.EntityId || h.EntityId == launchGrid || h.EntityId == motherGrid) return false;
            if (h.Relationship == MyRelationsBetweenPlayerAndBlock.Owner || h.Relationship == MyRelationsBetweenPlayerAndBlock.FactionShare || h.Relationship == MyRelationsBetweenPlayerAndBlock.Friends || h.Relationship == MyRelationsBetweenPlayerAndBlock.NoOwnership) return false;
            if (Locked && enemyId != 0 && h.EntityId == enemyId) return true;
            if (aimId != 0 && h.EntityId == aimId) return true;
            return h.Relationship == MyRelationsBetweenPlayerAndBlock.Enemies && Vector3D.DistanceSquared(h.Position, est) < 200 * 200;
        }


        Vector3D ClampVel(Vector3D v)
        {
            double s2 = v.LengthSquared();
            if (s2 < VelNoise * VelNoise) return Vector3D.Zero;
            if (s2 > MaxTSpeed * MaxTSpeed) return Vector3D.Normalize(v) * MaxTSpeed;
            return v;
        }


        void SetAimFromHit(MyDetectedEntityInfo h, Vector3D worldPt)
        {
            aimId = h.EntityId;
            aimOrigin = h.Position;
            aimOri = h.Orientation;
            aimVel = ClampVel(h.Velocity);
            aimT = t;
            aimLocal = Vector3D.TransformNormal(worldPt - h.Position, MatrixD.Transpose(h.Orientation));
            hasAim = true;
            aimSt = "surface";
            Sample(h.Position);
            tVel = aimVel; hasVel = true;
        }


        // Lidar: only store an aim point that is a real HitPosition on the target (ray through a random AABB point).
        // Terminal miss discards the old point. PN uses AI center until surface is validated.
        void LidarAim()
        {
            if (cams.Count == 0) { if (!hasAim) aimSt = "no cam"; return; }
            Vector3D est = TEst();
            double d2 = Vector3D.DistanceSquared(pos, est);
            if (d2 > lidarRange * lidarRange) { if (!hasAim) aimSt = "center"; return; }
            if (!camOn) Cams(true);
            if (t - lastLidar < lidarPeriod) return;
            var cam = cams[0];
            double need = Math.Sqrt(d2) + 20;
            if (!cam.CanScan(need) && !cam.CanScan(est)) return;
            lastLidar = t;

            MyDetectedEntityInfo h;
            if (hasAim && d2 <= termRange * termRange)
            {
                Vector3D tgt = AimPt();
                if (cam.CanScan(tgt))
                {
                    h = cam.Raycast(tgt);
                    if (GoodHit(h, est) && h.HitPosition.HasValue && (aimId == 0 || h.EntityId == aimId))
                    {
                        SetAimFromHit(h, h.HitPosition.Value);
                        return;
                    }
                }
                // crater / miss: discard the in-air or stale point, then re-seek below
                InvalidateAim();
            }

            if (!cam.CanScan(est) && !cam.CanScan(need)) { if (!hasAim) aimSt = "seeking"; return; }
            h = cam.CanScan(est) ? cam.Raycast(est) : cam.Raycast(need);
            if (!GoodHit(h, est)) { if (!hasAim) aimSt = "seeking"; return; }
            aimId = h.EntityId;
            if (ClampVel(h.Velocity).LengthSquared() < 1e-8) { aimVel = Vector3D.Zero; tVel = Vector3D.Zero; hasVel = true; }
            rng ^= (uint)(Me.EntityId ^ (long)(t * 1000.0));
            if (rng == 0) rng = 1;
            BoundingBoxD bb = h.BoundingBox;
            for (int i = 0; i < aimRetries; i++)
            {
                Vector3D pt = RandInBox(bb);
                if (!cam.CanScan(pt)) break;
                var hit = cam.Raycast(pt);
                if (GoodHit(hit, est) && hit.HitPosition.HasValue && hit.EntityId == aimId)
                {
                    SetAimFromHit(hit, hit.HitPosition.Value);
                    return;
                }
            }
            if (!hasAim) aimSt = "seeking";
        }


        void Track()
        {
            if (flight == null) return;
            if (!sampling)
            {
                if (Locked && tick - lastSample >= sampleTicks) { FlightAi(true); sampling = true; sampleStart = tick; }
                return;
            }
            var wp = flight.CurrentWaypoint;
            if (wp != null && wp.Matrix.Translation != Vector3D.Zero) { Sample(wp.Matrix.Translation); EndSample(); }
            else if (tick - sampleStart > trackTicks) EndSample();
        }

        void EndSample() { FlightAi(false); sampling = false; lastSample = tick; }


        void Sample(Vector3D p)
        {
            if (hasT && t - tT > 0.05)
            {
                Vector3D raw = ClampVel((p - tPos) / (t - tT));
                tVel = hasVel ? Vector3D.Lerp(tVel, raw, 0.35) : raw; hasVel = true;
            }
            if (!hasVel) tVel = Vector3D.Zero;
            tPos = p; tT = t; hasT = true;
        }


        Vector3D TEst() { return tPos + tVel * Math.Min(t - tT, MaxCoast); }


        // ---------- guidance ----------
        // Proportional navigation: a = N * Vc * (Omega x LOS), Omega = (R x Vr) / |R|^2
        Vector3D Pn(Vector3D T, Vector3D Vt)
        {
            Vector3D R = T - pos;
            double d = R.Length();
            if (d < 1) return ctrl.WorldMatrix.Forward;
            Vector3D los = R / d, Vr = Vt - vel;
            Vector3D omega = Vector3D.Cross(R, Vr) / (d * d);
            double vc = Math.Max(-Vector3D.Dot(los, Vr), 1);
            return Aim(navN * vc * Vector3D.Cross(omega, los), los);
        }


        // Turn a lateral accel request (+ gravity compensation) into a nose direction; the rest of the thrust goes along dir.
        Vector3D Aim(Vector3D aLat, Vector3D dir)
        {
            Vector3D a = aLat - grav;
            a -= Vector3D.Dot(a, dir) * dir;
            double amax = Accel(mains), l2 = a.LengthSquared();
            if (amax <= 0) return dir;
            if (l2 > amax * amax * 0.9) { a *= amax * 0.95 / Math.Sqrt(l2); l2 = a.LengthSquared(); }
            return Vector3D.Normalize(a + dir * Math.Sqrt(amax * amax - l2));
        }


        Vector3D Lateral(Vector3D dir) { return vel - Vector3D.Dot(vel, dir) * dir; }


        double Accel(List<IMyThrust> l)
        {
            double f = 0;
            foreach (var th in l) if (th.IsFunctional) f += th.MaxEffectiveThrust;
            return f / Math.Max(1, ctrl.CalculateShipMass().PhysicalMass);
        }


        // Missile-only forward accel: slim-block mass of the scanned group/construct, not the docked mother's ship mass.
        double MissileAccel()
        {
            double f = 0, mass = 0;
            foreach (var th in mains) if (th.IsFunctional) f += th.MaxEffectiveThrust;
            foreach (var b in all)
            {
                var slim = b.CubeGrid.GetCubeBlock(b.Position);
                if (slim != null) mass += slim.Mass;
            }
            return f / Math.Max(1, mass);
        }


        // Warn when |grav| is more than 90% of main thrust/mass. Does not block launch.
        void UpdateGravWarn()
        {
            gravWarn = "";
            Vector3D g = ctrl != null ? ctrl.GetNaturalGravity() : grav;
            double gLen = g.Length();
            if (gLen <= 0.01) return;
            double a = MissileAccel();
            if (a > 0 && gLen <= a * 0.9) return;
            gravWarn = "warning: low thrust for gravity (" + gLen.ToString("0.0") + " / " + a.ToString("0.0") + " m/s²)";
        }


        // Brake burn that also holds against gravity. Reserve hover thrust first (capped at 95% of available accel), leftover kills velocity.
        // No rear thrust: nose (mains) along the thrust vector. With rear thrust: nose opposite, so reverse/up components counter gravity.
        Vector3D BrakeDir(Vector3D vd)
        {
            bool rev = revs.Count > 0;
            double amax = Math.Max(Accel(rev ? revs : mains), 0.1);
            Vector3D hold = -grav;
            double g = hold.Length();
            Vector3D a;
            if (g >= amax * 0.95)
                a = g > 1e-9 ? hold * (amax * 0.95 / g) : hold;
            else
                a = hold - vd * Math.Sqrt(amax * amax - g * g);
            if (a.LengthSquared() < 1e-6) return rev ? vd : -vd;
            return Vector3D.Normalize(rev ? -a : a);
        }


        double BrakeDist()
        {
            double v = vel.Length(), ar = Accel(revs), a = ar > 0 ? ar : Accel(mains);
            return v * v / (2 * Math.Max(a, 0.1)) + (ar > 0 ? 0 : v * flipTime) + 20;
        }


        static double Angle(Vector3D a, Vector3D b) { return Math.Atan2(Vector3D.Cross(a, b).Length(), Vector3D.Dot(a, b)); }


        // Point the controller's forward along d using gyro overrides (world angular velocity -> each gyro's local axes).
        void Steer(Vector3D d)
        {
            Vector3D f = ctrl.WorldMatrix.Forward, axis = Vector3D.Cross(f, d);
            double s = axis.Length(), ang = Math.Atan2(s, Vector3D.Dot(f, d));
            Vector3D w = s > 1e-6 ? axis / s * Math.Min(ang * kp, maxRot) : (ang > 1 ? ctrl.WorldMatrix.Up * maxRot : Vector3D.Zero);
            Gyro(w);
        }


        void Gyro(Vector3D w)
        {
            foreach (var g in gyros)
            {
                // Ingame setters store -value in the gyro's local angular-velocity target (checked in MyGyro).
                Vector3D l = Vector3D.TransformNormal(w, MatrixD.Transpose(g.WorldMatrix));
                g.Pitch = -(float)l.X; g.Yaw = -(float)l.Y; g.Roll = -(float)l.Z;
                g.GyroOverride = true;
            }
        }
    }
}
