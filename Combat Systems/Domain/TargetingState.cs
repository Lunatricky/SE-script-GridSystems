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

            // Angular
            public Vector3D AngularVelocity = Vector3D.Zero;     // rad/s
            public Vector3D AngularAcceleration = Vector3D.Zero; // rad/s²

            public bool Initialized = false;
        }

        TargetTracker tracker = new TargetTracker();

        struct TurretData
        {
            public double LastAzimuth;
            public double LastElevation;

            public TurretData(double az, double el)
            {
                LastAzimuth = az;
                LastElevation = el;
            }
        }

        Dictionary<IMyLargeTurretBase, TurretData> turretData = new Dictionary<IMyLargeTurretBase, TurretData>();
    }
}
