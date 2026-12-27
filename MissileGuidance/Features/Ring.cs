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
        // spread salvo: hold on a ring until the mother broadcasts GO (missiles do not transmit)
        bool spread, go, following, hasRing, hasSalvoTgt;
        int slot, slots = 1;
        double ringDist = 4000, engageDist = 2500, followDist = 4500, holdRadius = 200;
        bool ringSitting;

        Vector3D ringCenter, salvoTgt, salvoVel;


        // Ring wave uses the salvo GPS / ring center only, never the missile's own AI lock (TEst jitters the slot).
        bool RingAim(out Vector3D tgt, out Vector3D tv)
        {
            if (hasSalvoTgt) { tgt = salvoTgt; tv = salvoVel; return true; }
            if (useGps) { tgt = gps; tv = Vector3D.Zero; return true; }
            tgt = ringCenter; tv = Vector3D.Zero; return hasRing;
        }


        Vector3D SlotPos()
        {
            Vector3D axis = ringCenter - launchPos;
            if (axis.LengthSquared() < 1) axis = Vector3D.Up;
            axis = Vector3D.Normalize(axis);
            Vector3D u = Vector3D.Cross(axis, Vector3D.Up);
            if (u.LengthSquared() < 1e-4) u = Vector3D.Cross(axis, Vector3D.Right);
            u = Vector3D.Normalize(u);
            Vector3D v = Vector3D.Normalize(Vector3D.Cross(axis, u));
            double ang = 2 * Math.PI * slot / Math.Max(1, slots);
            return ringCenter + (Math.Cos(ang) * u + Math.Sin(ang) * v) * ringDist;
        }


        void AttackFromRing()
        {
            spread = false;
            ringSitting = false;
            if (flight != null) flight.Enabled = true;
            Fly();
            if (Tracking) Go(S.Guide);
            else
            {
                if (hasSalvoTgt) { gps = salvoTgt; useGps = true; }
                Go(S.Cruise);
            }
            msg = "salvo attack";
        }


        // True only while this missile should wait on the ring. Salvo of 1 and natural gravity both fly direct.
        bool SpreadHold()
        {
            if (!spread || go || hold) return false;
            if (slots <= 1) return false;
            if (grav.LengthSquared() > 0.01) return false;
            return true;
        }


        void StepRing()
        {
            FlightAi(false);
            ClearAutoPilot();
            if (hold) { Go(S.Brake); BrakeMode(); return; }
            if (go || !SpreadHold())
            {
                AttackFromRing();
                return;
            }
            Vector3D tgt, tv;
            bool have = RingAim(out tgt, out tv);
            if (have)
            {
                if (!hasRing) { ringCenter = tgt; hasRing = true; }
                double sep = Vector3D.Distance(tgt, ringCenter);
                double nearRing = Math.Abs(sep - ringDist);
                bool engage = Vector3D.Distance(pos, tgt) < engageDist || nearRing < engageDist;
                if (engage) { go = true; AttackFromRing(); return; }
                bool fleeing = Vector3D.Dot(tv, tgt - ringCenter) > 0;
                if (sep > followDist && (fleeing || tv.LengthSquared() < 0.25))
                {
                    ringCenter = tgt; following = true;
                }
                else if (following && sep > followDist) ringCenter = tgt;
                else if (sep < followDist * 0.5) following = false;
            }

            if (!have && !hasRing)
            {
                HoldIdle();
                if (tick % steerTicks == 0) Steer(Aim(-Lateral(cruiseDir), cruiseDir));
                msg = "ring: no target";
                return;
            }
            Vector3D slotP = SlotPos();
            Vector3D to = slotP - pos;
            double dist = to.Length();
            double sp = vel.Length();
            const double velBand = 0.5f;
            // Inside HoldRadius and slow (or already sitting): stay idle. A jittered slot that is still
            // within the radius does not restart the burn.
            if (dist <= holdRadius && (ringSitting || sp <= velBand))
            {
                ringSitting = true;
                HoldIdle();
                msg = "ring idle " + slot + "/" + slots + " " + dist.ToString("0") + " m " + sp.ToString("0.0") + " m/s";
                return;
            }
            ringSitting = false;
            // Inside the radius but still fast: brake to a stop (wanted velocity 0).
            // Outside: proportional cruise that brakes in time to stop inside the radius.
            Vector3D want;
            if (dist <= holdRadius) want = Vector3D.Zero;
            else
            {
                Vector3D dir = to / Math.Max(dist, 0.1);
                double aBr = Math.Max(RingBrakeAccel(), 0.1);
                const double cruise = 100, margin = 0.85;
                double stop = Math.Max(0, dist - holdRadius);
                double vLim = Math.Sqrt(2 * aBr * stop) * margin;
                if (vLim > cruise) vLim = cruise;
                want = dir * vLim;
                if (tick % steerTicks == 0) Steer(dir);
            }
            RingThrust(want);
            msg = "ring burn " + slot + "/" + slots + " " + dist.ToString("0") + " m " + sp.ToString("0.0") + " m/s";
        }


        // No thrust, dampeners off, Flight AI and Remote autopilot off. Gyros may hold attitude.
        void HoldIdle()
        {
            foreach (var th in thrusts) { th.ThrustOverridePercentage = 0f; th.Enabled = false; }
            ClearAutoPilot();
            Gyro(Vector3D.Zero);
        }


        // Proportional burn: wanted velocity, override = velocity error / thruster accel, per thruster, 0..100 %.
        // Includes side and reverse. Below a small cutoff the thruster is idled (no bang-bang near the slot).
        void RingThrust(Vector3D wantVel)
        {
            const double velTau = 1, cut = 0.03;
            Vector3D vErr = wantVel - vel;
            Vector3D aDes = vErr / velTau;
            double mass = RingMass();
            foreach (var th in thrusts)
            {
                if (!th.IsFunctional || th.CustomName.Contains(detachTag))
                {
                    th.ThrustOverridePercentage = 0f;
                    th.Enabled = false;
                    continue;
                }
                double aTh = th.MaxEffectiveThrust / mass;
                if (aTh < 0.01)
                {
                    th.ThrustOverridePercentage = 0f;
                    th.Enabled = false;
                    continue;
                }
                double o = Vector3D.Dot(aDes, th.WorldMatrix.Backward) / aTh;
                if (o < cut) { th.ThrustOverridePercentage = 0f; th.Enabled = false; }
                else
                {
                    if (o > 1) o = 1;
                    th.Enabled = true;
                    th.ThrustOverridePercentage = (float)o;
                }
            }
            if (ctrl != null) ctrl.DampenersOverride = false;
        }


        double RingMass()
        {
            double phys = ctrl != null ? ctrl.CalculateShipMass().PhysicalMass : 0;
            double slim = 0;
            for (int i = 0; i < all.Count; i++)
            {
                var sl = all[i].CubeGrid.GetCubeBlock(all[i].Position);
                if (sl != null) slim += sl.Mass;
            }
            return Math.Max(1, Math.Max(phys, slim));
        }


        double RingBrakeAccel()
        {
            double ar = 0, am = 0;
            for (int i = 0; i < revs.Count; i++) if (revs[i].IsFunctional) ar += revs[i].MaxEffectiveThrust;
            for (int i = 0; i < mains.Count; i++) if (mains[i].IsFunctional) am += mains[i].MaxEffectiveThrust;
            double mass = RingMass();
            double a = (ar > 0 ? ar : am) / mass;
            double g = grav.Length();
            if (g > 0.01) a = Math.Max(0.1, a - g);
            return Math.Max(a, 0.1);
        }
    }
}
