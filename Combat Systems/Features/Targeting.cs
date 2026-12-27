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
            // IMPORTANT:
            //
            // We do absolutely nothing to any turret here.
            //
            // This means:
            //
            // - reference turret remains vanilla-controlled
            // - other turrets are not given new angles
            // - no Azimuth is written
            // - no Elevation is written
            //

            bool hasTarget = false;
            MyDetectedEntityInfo target = new MyDetectedEntityInfo();

            foreach (IMyLargeTurretBase referenceTurret in referenceTurrets)
            {
                hasTarget = referenceTurret.HasTarget;
                target = referenceTurret.GetTargetedEntity();
                if (hasTarget)
                {
                    this.referenceTurret = referenceTurret;
                    break;
                }
            }

            if (!hasTarget || target.IsEmpty())
            {
                Echo("NO TARGET");

                tracker.Initialized = false;

                return;
            }

            // ========================================================
            // DELTA TIME
            // ========================================================

            double deltaTime = Runtime.TimeSinceLastRun.TotalSeconds;

            if (deltaTime <= 0) deltaTime = 1.0 / 60.0;


            // ========================================================
            // READ CURRENT TARGET STATE
            // ========================================================
            Vector3D currentPosition = target.Position;
            Vector3D currentVelocity = target.Velocity;

            // ========================================================
            // CALCULATE LINEAR + ANGULAR
            // ========================================================
            Vector3D linearAcceleration = Vector3D.Zero;
            Vector3D angularVelocity = Vector3D.Zero;
            Vector3D angularAcceleration = Vector3D.Zero;

            if (tracker.Initialized)
            {
                double dt = deltaTime;

                // Linear acceleration
                linearAcceleration = (currentVelocity - tracker.LastVelocity) / dt;

                // Limit spikes
                const double MAX_ACCEL = 200.0;
                if (linearAcceleration.LengthSquared() > MAX_ACCEL * MAX_ACCEL)
                    linearAcceleration = Vector3D.Normalize(linearAcceleration) * MAX_ACCEL;

                // === ANGULAR VELOCITY ===
                // Change in direction of velocity
                if (currentVelocity.LengthSquared() > 0.01 && tracker.LastVelocity.LengthSquared() > 0.01)
                {
                    Vector3D v1 = Vector3D.Normalize(tracker.LastVelocity);
                    Vector3D v2 = Vector3D.Normalize(currentVelocity);

                    double angleChange = Math.Acos(MathHelper.Clamp(Vector3D.Dot(v1, v2), -1, 1));
                    Vector3D rotationAxis = Vector3D.Cross(v1, v2);

                    if (rotationAxis.LengthSquared() > 0.0001)
                    {
                        rotationAxis.Normalize();
                        angularVelocity = rotationAxis * (angleChange / dt);
                    }
                }

                // Angular acceleration (rate of change of turning)
                angularAcceleration = (angularVelocity - tracker.AngularVelocity) / dt;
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

            tracker.AngularVelocity = angularVelocity;
            tracker.AngularAcceleration = angularAcceleration;

            tracker.Initialized = true;

            // ========================================================
            // AIM ALL OTHER TURRETS
            // ========================================================

            for (int i = 0; i < controlledTurrets.Count; i++)
            {
                Vector3D predictedPosition = PredictTargetState(tracker, referenceTurret.Position, PROJECTILE_SPEED);
                    IMyLargeTurretBase turret = controlledTurrets[i];
                AimTurret(turret, PredictTargetState(tracker, turret.GetPosition(), PROJECTILE_SPEED));
            }
        }

        // ============================================================
        // AIM ONE TURRET
        // ============================================================

        void AimTurret(IMyLargeTurretBase turret, Vector3D predictedPosition)
        {
            if (turret == null || !turret.IsFunctional) return;

            Vector3D direction = predictedPosition - turret.GetPosition();
            if (direction.LengthSquared() < 0.01) return;
            direction.Normalize();

            MatrixD wm = turret.WorldMatrix;
            Vector3D localDir = Vector3D.TransformNormal(direction, MatrixD.Transpose(wm));

            // Get turret's local forward (most reliable way)
            Vector3D turretForward = Vector3D.TransformNormal(wm.Forward, MatrixD.Transpose(wm)); // should be (0,0,-1) or similar
            Vector3D turretRight = Vector3D.TransformNormal(wm.Right, MatrixD.Transpose(wm));

            // Project direction onto turret's local plane
            Vector3D localForward = new Vector3D(0, 0, -1); // Most turrets consider -Z as forward at 0 azimuth

            // Calculate azimuth using turret's own right/forward
            double targetAzimuth = Math.Atan2(Vector3D.Dot(localDir, turretRight), Vector3D.Dot(localDir, localForward));

            double targetElevation = Math.Asin(MathHelper.Clamp(localDir.Y, -1.0, 1.0));

            if (double.IsNaN(targetAzimuth) || double.IsInfinity(targetAzimuth) ||
                double.IsNaN(targetElevation) || double.IsInfinity(targetElevation))
                return;

            targetAzimuth = MathHelper.Clamp(targetAzimuth, -Math.PI, Math.PI);
            targetElevation = MathHelper.Clamp(targetElevation, -Math.PI / 2, Math.PI / 2);

            // Smoothing
            TurretData data = turretData[turret];
            const double SMOOTHING = 0.5;

            double newAzimuth = MathHelper.Lerp(data.LastAzimuth, targetAzimuth, 1.0 - SMOOTHING);
            double newElevation = MathHelper.Lerp(data.LastElevation, targetElevation, 1.0 - SMOOTHING);

            turret.Azimuth = (float)newAzimuth;
            turret.Elevation = (float)newElevation;

            data.LastAzimuth = newAzimuth;
            data.LastElevation = newElevation;
            turretData[turret] = data;

            // Shooting
            double error = Math.Abs(newElevation - targetElevation) * (180.0 / Math.PI);
            if (error <= 3.5)
            {
                turret.ShootOnce();
            }
        }


        // ============================================================
        // TARGET PREDICTION
        // ============================================================

        Vector3D PredictTargetState(TargetTracker tracker, Vector3D turretPosition, double projectileSpeed)
        {
            if (!tracker.Initialized)
                return tracker.Position;

            Vector3D predictedPos = tracker.Position;
            Vector3D predictedVel = tracker.Velocity;
            Vector3D predictedAccel = tracker.Acceleration;

            const int MAX_ITER = 8;
            for (int i = 0; i < MAX_ITER; i++)
            {
                Vector3D toTarget = predictedPos - turretPosition;
                double distance = toTarget.Length();

                if (distance < 10.0) break;

                // Time for projectile to reach predicted position
                double timeOfFlight = distance / projectileSpeed;

                // Predict where target will be in that time
                Vector3D futurePos = tracker.Position
                                   + tracker.Velocity * timeOfFlight
                                   + 0.5 * tracker.Acceleration * timeOfFlight * timeOfFlight;

                predictedPos = futurePos;

                // Optional: add angular contribution (turning)
                if (tracker.AngularVelocity.LengthSquared() > 0.0001)
                {
                    double angle = tracker.AngularVelocity.Length() * timeOfFlight * 0.7;
                    Vector3D axis = Vector3D.Normalize(tracker.AngularVelocity);
                    MatrixD rot = MatrixD.CreateFromAxisAngle(axis, angle);
                    predictedVel = Vector3D.TransformNormal(predictedVel, rot);
                }
            }

            return predictedPos;
        }
    }
}
