using Sandbox.ModAPI.Ingame;
using System;
using System.Collections.Generic;
using VRageMath;

namespace IngameScript
{
    partial class Program : MyGridProgram
    {
        // ============================================================
        // TARGET TRACKING
        // ============================================================

        class TargetTracker
        {
            public Vector3D Position = Vector3D.Zero;
            public Vector3D Velocity = Vector3D.Zero;
            public Vector3D Acceleration = Vector3D.Zero;

            public Vector3D LastPosition = Vector3D.Zero;
            public Vector3D LastVelocity = Vector3D.Zero;
            public Vector3D LastAcceleration = Vector3D.Zero;

            public bool Initialized = false;
        }

        TargetTracker tracker = new TargetTracker();

        struct WeaponProfile
        {
            public double Speed;
            public bool AffectedByGravity;

            public WeaponProfile(double speed, bool affectedByGravity)
            {
                Speed = speed;
                AffectedByGravity = affectedByGravity;
            }
        }

        Dictionary<IMyLargeTurretBase, WeaponProfile> turretWeapons = new Dictionary<IMyLargeTurretBase, WeaponProfile>();

        List<IMyShipController> shipControllers = new List<IMyShipController>();
        IMyShipController gravityController;

        // Speeds taken from the current vanilla Ammos.sbc values.
        // Gatling LargeCaliber and autocannon shells are 800 m/s.
        // Rockets accelerate, so these are effective intercept speeds.
        const double DEFAULT_PROJECTILE_SPEED = 800.0;
        const double GATLING_SPEED = 800.0;
        const double AUTOCANNON_SPEED = 800.0;
        const double ASSAULT_ARTILLERY_SPEED = 500.0;
        const double INTERIOR_SPEED = 600.0;
        const double ROCKET_SPEED = 185.0;
        const double HOMING_MISSILE_SPEED = 144.0;
        const double MAX_TARGET_ACCEL = 40.0;
        const double ACCEL_BLEND = 0.2;
        const int INTERCEPT_ITERATIONS = 10;
    }
}
