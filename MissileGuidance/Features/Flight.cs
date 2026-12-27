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
        S st = S.Idle;
        long tick, stTick, motherId, enemyId, launchGrid, motherGrid;
        double t, stT, launchT = -1;
        string armWhy = "";
        Vector3D launchPos, cruiseDir, desDir, gps, pos, vel, grav;
        bool useGps, hasDir, armed, camOn, hold, fOn, sampling, hasT, hasVel, aligned;
        long sampleStart, lastSample;
        Vector3D tPos, tVel;
        double tT, lastLockT, extT = -99;

        string msg = "";


        void Step()
        {
            if (st == S.Detach) { DoDetach(); return; }
            pos = ctrl.GetPosition();
            vel = ctrl.GetShipVelocities().LinearVelocity;
            grav = ctrl.GetNaturalGravity();
            UpdateGravWarn();
            if (st != S.Idle && st != S.Detach)
            {
                int fp = FlightFuelPct();
                if (FuelEmpty(fp))
                {
                    Arm(true);
                    Boom();
                    msg = "fuel out: detonate";
                    return;
                }
                if (st == S.Ring && fp < fuelLowPct)
                {
                    AttackFromRing();
                    msg = "fuel low: intercept";
                    return;
                }
            }
            string why = Unsafe();
            bool safe = why == null;
            if (!safe) { if (armed) Arm(false); bool needLidar = st == S.Guide && hasT && randomAim && Vector3D.DistanceSquared(pos, TEst()) <= lidarRange * lidarRange; if (camOn && !needLidar) Cams(false); armWhy = why; }
            if (Locked && combat.SearchEnemyComponent.FoundEnemyId.Value != enemyId) { enemyId = combat.SearchEnemyComponent.FoundEnemyId.Value; hasT = hasVel = false; ClearAim(); }
            if (Tracking) lastLockT = t;

            switch (st)
            {
                case S.Boost:
                    if (tick % steerTicks == 0) Steer(Aim(-Lateral(cruiseDir), cruiseDir));
                    if (t - stT >= boostTime)
                    {
                        // Designated direction (DIR from TargetControl) takes over only after the launch clear (detach + BoostTime).
                        if (hasDir) cruiseDir = desDir;
                        if (SpreadHold()) Go(S.Ring);
                        else Go(Tracking ? S.Guide : S.Cruise);
                    }
                    break;
                case S.Ring:
                    // Stealth fallback: release on the mother's eta (+ SelfGoMargin) if no SALVO|GO came first.
                    if (!go && selfEta >= 0 && t - launchT >= selfEta + selfGoMargin) { go = true; msg = "self go"; }
                    // Never hold or hover on the ring in natural gravity (intercepting in a gravity well is fine).
                    // Flight AI stays off on the ring: Track() must not sample here (it would fight the hold).
                    if (grav.LengthSquared() > 0.01)
                    {
                        if (hold) { Go(S.Brake); BrakeMode(); break; }
                        AttackFromRing();
                        msg = "gravity: leave ring";
                        break;
                    }
                    StepRing();
                    break;
                case S.Cruise:
                    if (Tracking) { Go(S.Guide); break; }
                    if (useGps)
                    {
                        if (Vector3D.Distance(pos, gps) <= BrakeDist()) { Go(S.Brake); BrakeMode(); break; }
                        if (tick % steerTicks == 0) Steer(Pn(gps, Vector3D.Zero));
                    }
                    else
                    {
                        if (Vector3D.Distance(pos, launchPos) >= maxRange - BrakeDist()) { Go(S.Brake); BrakeMode(); break; }
                        if (tick % steerTicks == 0) Steer(Aim(-Lateral(cruiseDir), cruiseDir));
                    }
                    break;
                case S.Guide:
                    Track();
                    if (!Tracking && t - lastLockT > lostLockTime)
                    {
                        FlightAi(false); sampling = false; ClearAim();
                        if (!useGps) cruiseDir = hasDir ? desDir : vel.LengthSquared() > 1 ? Vector3D.Normalize(vel) : ctrl.WorldMatrix.Forward;
                        Go(S.Cruise); msg = "lock lost"; break;
                    }
                    if (hasT && randomAim) LidarAim();
                    if (safe)
                    {
                        why = TargetBad();
                        if (why != null && armed) Arm(false);
                        if (why == null && Vector3D.DistanceSquared(pos, TEst()) > armRange * armRange) why = "target " + Vector3D.Distance(pos, TEst()).ToString("0") + " > " + armRange.ToString("0") + " m";
                        if (!armed && why == null) Arm(true);
                        armWhy = armed ? "armed" : why;
                        if (!camOn) Cams(true);
                        HitPulse();
                        Fuse();
                    }
                    if (tick % steerTicks == 0 && !sampling)
                        Steer(hasT ? Pn(AimPt(), AimVel()) : Aim(-Lateral(ctrl.WorldMatrix.Forward), ctrl.WorldMatrix.Forward));
                    break;
                case S.Brake:
                    if (Tracking) { Fly(); Go(S.Guide); break; }
                    double sp = vel.Length();
                    if (sp < stopSpeed) { EnterSleep(); break; }
                    Vector3D vd = vel / sp;
                    Steer(grav.LengthSquared() > 0.01 ? BrakeDir(vd) : (revs.Count > 0 ? vd : -vd));
                    break;
                case S.Sleep:
                    if (Tracking) { Fly(); Go(S.Guide); msg = "woke: target"; break; }
                    Vector3D up = grav.LengthSquared() > 0.01 ? -Vector3D.Normalize(grav) : Vector3D.Zero;
                    double ang = up == Vector3D.Zero ? 0 : Angle(ctrl.WorldMatrix.Forward, up);
                    if (up != Vector3D.Zero && (ang > 0.17 || (!aligned && ang > 0.05))) { aligned = false; Steer(up); Runtime.UpdateFrequency = UpdateFrequency.Update1; }
                    else { aligned = true; Gyro(Vector3D.Zero); Runtime.UpdateFrequency = UpdateFrequency.Update100; }
                    break;
            }
        }


        void DoDetach()
        {
            long n = tick - stTick;
            if (n < detachTicks) return;
            if (motherId != 0 && GridTerminalSystem.GetBlockWithId(motherId) != null)
            {
                if (n > detachTicks + 120) Stop("still attached to mother");
                return;
            }
            if (grp == null) { string err = Scan(); if (err != null) { Stop(err); return; } Launch(); }
            pos = ctrl.GetPosition(); cruiseDir = ctrl.WorldMatrix.Forward;
            SetupAi(); ClearAutoPilot(); Fly(); Go(S.Boost); launchT = t; msg = "launched";
        }


        void Stop(string why) { Arm(false); Cams(false); Release(); FlightAi(false); ClearAntennaHud(); st = S.Idle; Idle(); reported = ""; msg = "STOPPED: " + why; }


        void EnterSleep()
        {
            Release(); FlightAi(false); sampling = false; aligned = false;
            if (ctrl != null) ctrl.DampenersOverride = true;
            Go(S.Sleep); Runtime.UpdateFrequency = UpdateFrequency.Update1; msg = "sleeping";
        }


        bool Ext { get { return !hold && t - extT < 1; } }

        bool Tracking { get { return Locked || Ext; } }

        bool Locked { get { return combat != null && flight != null && combat.IsFunctional && combat.SearchEnemyComponent != null && combat.SearchEnemyComponent.FoundEnemyId.HasValue && !hold; } }
    }
}
