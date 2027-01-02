using Sandbox.ModAPI.Ingame;
using System;
using System.Collections.Generic;
using VRageMath;

namespace IngameScript
{
    partial class Program : MyGridProgram
    {
        // ============================================================
        // MAIN TARGETING LOGIC
        // ============================================================

        void Run()
        {
            // ========================================================
            // GET TARGET FROM REFERENCE TURRET
            // ========================================================
            //
            // The AIM REFERENCE turret stays under vanilla control.
            // Other turrets are given a scripted intercept point.
            //

            bool hasTarget = false;
            MyDetectedEntityInfo target = new MyDetectedEntityInfo();

            foreach (IMyLargeTurretBase candidate in referenceTurrets)
            {
                hasTarget = candidate.HasTarget;
                target = candidate.GetTargetedEntity();
                if (hasTarget)
                {
                    this.referenceTurret = candidate;
                    break;
                }
            }

            if (!hasTarget || target.IsEmpty())
            {
                Echo("NO TARGET");
                tracker.Initialized = false;
                ReleaseControlledTurrets();
                return;
            }

            // ========================================================
            // DELTA TIME
            // ========================================================

            double deltaTime = Runtime.TimeSinceLastRun.TotalSeconds;
            if (deltaTime <= 0) deltaTime = 1.0 / 60.0;
            if (deltaTime > 0.25) deltaTime = 0.25;

            // ========================================================
            // READ CURRENT TARGET STATE
            // ========================================================
            Vector3D currentPosition = target.HitPosition.HasValue ? target.HitPosition.Value : target.Position;
            Vector3D currentVelocity = target.Velocity;

            // ========================================================
            // FILTERED LINEAR ACCELERATION
            // ========================================================
            Vector3D linearAcceleration = tracker.Acceleration;

            if (tracker.Initialized)
            {
                Vector3D rawAcceleration = (currentVelocity - tracker.LastVelocity) / deltaTime;
                linearAcceleration = Vector3D.Lerp(tracker.Acceleration, rawAcceleration, ACCEL_BLEND);

                if (linearAcceleration.LengthSquared() > MAX_TARGET_ACCEL * MAX_TARGET_ACCEL)
                    linearAcceleration = Vector3D.Normalize(linearAcceleration) * MAX_TARGET_ACCEL;
            }
            else
            {
                linearAcceleration = Vector3D.Zero;
            }

            // ========================================================
            // UPDATE TRACKER
            // ========================================================
            tracker.LastPosition = tracker.Position;
            tracker.LastVelocity = tracker.Velocity;
            tracker.LastAcceleration = tracker.Acceleration;

            tracker.Position = currentPosition;
            tracker.Velocity = currentVelocity;
            tracker.Acceleration = linearAcceleration;
            tracker.Initialized = true;

            Vector3D shooterVelocity = Me.CubeGrid.LinearVelocity;
            Vector3D gravity = GetNaturalGravity();

            Echo("Target speed: " + currentVelocity.Length().ToString("0.0") + " m/s");
            Echo("Shooter speed: " + shooterVelocity.Length().ToString("0.0") + " m/s");

            // ========================================================
            // AIM ALL OTHER TURRETS
            // ========================================================

            for (int i = 0; i < controlledTurrets.Count; i++)
            {
                IMyLargeTurretBase turret = controlledTurrets[i];
                if (turret == null || !turret.IsFunctional) continue;

                WeaponProfile profile;
                if (!turretWeapons.TryGetValue(turret, out profile))
                {
                    profile = GetWeaponProfile(turret);
                    turretWeapons[turret] = profile;
                }

                Vector3D intercept = PredictIntercept(
                    tracker,
                    turret.GetPosition(),
                    shooterVelocity,
                    profile.Speed,
                    profile.AffectedByGravity ? gravity : Vector3D.Zero);

                AimTurret(turret, intercept);
            }
        }

        // ============================================================
        // AIM ONE TURRET
        // ============================================================

        void AimTurret(IMyLargeTurretBase turret, Vector3D predictedPosition)
        {
            if (turret == null || !turret.IsFunctional) return;

            // SetTarget uses the turret's own muzzle, angle conversion,
            // rotation limits, and fire-when-aimed logic.
            turret.SetTarget(predictedPosition);
        }

        // ============================================================
        // TARGET PREDICTION
        // ============================================================

        Vector3D PredictIntercept(TargetTracker tracker, Vector3D turretPosition, Vector3D shooterVelocity, double projectileSpeed, Vector3D gravity)
        {
            if (!tracker.Initialized)
                return tracker.Position;

            if (projectileSpeed < 1.0)
                projectileSpeed = DEFAULT_PROJECTILE_SPEED;

            Vector3D aimPoint = tracker.Position;
            double timeOfFlight = (tracker.Position - turretPosition).Length() / projectileSpeed;

            for (int i = 0; i < INTERCEPT_ITERATIONS; i++)
            {
                Vector3D futureTarget = tracker.Position
                    + tracker.Velocity * timeOfFlight
                    + 0.5 * tracker.Acceleration * timeOfFlight * timeOfFlight;

                // Projectiles inherit shooter velocity, so the barrel aims at
                // the future target minus the shooter's motion during flight.
                // Gravity drop is cancelled by raising the aim point.
                aimPoint = futureTarget
                    - shooterVelocity * timeOfFlight
                    - 0.5 * gravity * timeOfFlight * timeOfFlight;

                double distance = (aimPoint - turretPosition).Length();
                if (distance < 1.0) break;

                timeOfFlight = distance / projectileSpeed;
            }

            return aimPoint;
        }
    }
}
