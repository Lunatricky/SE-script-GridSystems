using Sandbox.ModAPI.Ingame;
using System;
using System.Collections.Generic;
using VRageMath;

namespace IngameScript
{
    class PhysicsContext
    {
        GridContext gc;
        SpeedTimeTracker stt;

        double timeSinceLastRun = 0.00001,
            threshold = 0.1;

        MatrixD worldMatrix = new MatrixD();
        MyShipMass mass = new MyShipMass();

        Vector3D naturalGravity = new Vector3D(),
            velocity = new Vector3D(),
            accel = new Vector3D(),
            desiredUpVector = new Vector3D(),
            planetCenter = new Vector3D();

        H2Totals h2Cache = new H2Totals();
        BatTotals batCache = new BatTotals();

        double groundLevel,
            seaLevel,
            gravity,
            climbRate,
            stopYDist,
            stopZDist,
            maxYDecel,
            maxZDecel,
            timeToImpact,
            timeToStopY,
            timeToStopZ,
            timeToDistanceSmoothed,
            forwardVelocity,
            rightVelocity,
            upVelocity,
            netDecel,
            distanceToGPS;

        double pitchDeg;
        bool canClear = true,
            upHolds;

        bool isGpsOnPlanet,
            isStopped;

        Vector3D prevVelocity = new Vector3D();
        double smoothedSpeed = 0,
            prevH2Fill = 0;

        public struct H2Totals { public double Capacity,
    Filled,
    Percent; public string Time; public double Rate; }
        public struct BatTotals { public double Capacity,
    Filled,
    Percent; public string Time; public double Rate; }

        const double ALPHA = 0.2;

        public PhysicsContext(GridContext gc, SpeedTimeTracker stt, double timeSinceLastRun)
        {
            this.gc = gc;
            this.stt = stt;

            if (timeSinceLastRun > 0) this.timeSinceLastRun = timeSinceLastRun;
        }

        // Call at start of each Program.Run with Runtime.TimeSinceLastRun.TotalSeconds
        public void NewRun(double timeSinceLastRun, Vector3D targetCoordinates, Command command)
        {
            if (timeSinceLastRun > 0) this.timeSinceLastRun = timeSinceLastRun;

            naturalGravity = gc.Controller.GetNaturalGravity();
            gravity = NaturalGravity.Length();
            mass = gc.Controller.CalculateShipMass();
            worldMatrix = gc.Controller.WorldMatrix;
            velocity = gc.Controller.GetShipVelocities().LinearVelocity;
            accel = ((Velocity - prevVelocity) / timeSinceLastRun);

            forwardVelocity = Vector3D.Dot(Velocity, WorldMatrix.Forward);
            rightVelocity = Vector3D.Dot(Velocity, WorldMatrix.Right);
            upVelocity = Vector3D.Dot(Velocity, WorldMatrix.Up);

            maxZDecel = GetMaxDecel(gc.BreakingThrusters, WorldMatrix.Backward);
            stopZDist = MaxZDecel > 1e-6
                ? Math.Abs(forwardVelocity * forwardVelocity / (2 * MaxZDecel))
                : Hlp.Inf;
            timeToStopZ = MaxZDecel > 1e-6 ? Math.Abs(ForwardVelocity / MaxZDecel) : Hlp.Inf;

            if (Gravity > 0)
            {
                netDecel = ComputeNetDecel(gc);

                ComputeClimb(gc);
                desiredUpVector = VectorHelper.PitchUp(gc, NaturalGravity, pitchDeg);
                groundLevel = GetPlanetElevation(gc.Controller, MyPlanetElevation.Surface);
                seaLevel = GetPlanetElevation(gc.Controller, MyPlanetElevation.Sealevel);
                climbRate = VectorHelper.GetGravityAlignedVerticalVelocity(gc, this);

                maxYDecel = GetMaxDecel(gc.UpwardThrusters, WorldMatrix.Up);
                stopYDist = MaxYDecel > 1e-6
                    ? Math.Abs(upVelocity * upVelocity / (2 * MaxYDecel))
                    : Hlp.Inf;

                if (command.State == MainState.Land)
                    timeToImpact = Math.Abs(UpVelocity) < 0.1 ? 0 : GroundLevel / Math.Abs(UpVelocity);

                timeToStopY = MaxYDecel > 1e-6 ? Math.Abs(ClimbRate / MaxYDecel) : Hlp.Inf;

                if (command.State == MainState.Gps)
                {
                    isGpsOnPlanet = GetIsGpsOnPlanet(gc.Controller, targetCoordinates);
                    planetCenter = GetPlanetCenter(gc.Controller);
                }
            }
            else
                canClear = true;

            if (command.State == MainState.Gps)
            {
                distanceToGPS = IsGpsOnPlanet
                    ? GetDistanceToPlanetGps(gc.Controller, targetCoordinates)
                    : Vector3D.Distance(targetCoordinates, gc.Controller.GetPosition());
                timeToDistanceSmoothed = GetTimeToDistanceSmoothed(DistanceToGPS, timeSinceLastRun);
            }

            isStopped = threshold > UpVelocity
                && threshold >= Math.Abs(ForwardVelocity)
                && threshold >= Math.Abs(RightVelocity);
            h2Cache = ComputeH2Totals();
            batCache = ComputeBatTotals();
        }


        public void CacheValues()
        {
            prevVelocity = Velocity;
            prevH2Fill = H2Cache.Filled;
        }
        MatrixD WorldMatrix => worldMatrix;
        public MyShipMass Mass => mass;
        public Vector3D NaturalGravity => naturalGravity;
        Vector3D Velocity => velocity;
        public Vector3D Accel => accel;
        public Vector3D DesiredUpVector => desiredUpVector;
        public double ClimbPitch => pitchDeg;
        public bool CanClear => canClear;
        public bool UpHolds => upHolds;
        public Vector3D PlanetCenter => planetCenter;
        public double Gravity => gravity;
        public double GroundLevel => groundLevel;
        public double SeaLevel => seaLevel;
        public double StopYDist => stopYDist;
        public double StopZDist => stopZDist;
        public double ClimbRate => climbRate;
        public double MaxYDecel => maxYDecel;
        double MaxZDecel => maxZDecel;
        public double TimeToImpact => timeToImpact;
        public double TimeToStopY => timeToStopY;
        public double TimeToStopZ => timeToStopZ;
        public double TimeToDistanceSmoothed => timeToDistanceSmoothed;
        public double ForwardVelocity => forwardVelocity;
        public double RightVelocity => rightVelocity;
        public double UpVelocity => upVelocity;
        public double NetDecel => netDecel;
        public double DistanceToGPS => distanceToGPS;
        bool IsGpsOnPlanet => isGpsOnPlanet;
        public bool IsStopped => isStopped;
        public H2Totals H2Cache => h2Cache;
        public BatTotals BatCache => batCache;

        H2Totals ComputeH2Totals()
        {
            double cap = 0.0, filled = 0.0, percent, rate;
            var time = "";
            foreach (var tank in gc.H2Tanks)
            {
                cap += tank.Capacity;
                filled += tank.Capacity * tank.FilledRatio;
            }

            percent = 100 * filled / cap;
            rate = (filled - prevH2Fill) / timeSinceLastRun;

            if (Math.Abs(rate) > 1e-6)
            {
                if (rate > 0)
                    time = UtilsHelpder.FormatTime((cap - filled) / rate);
                else if (rate < 0)
                    time = UtilsHelpder.FormatTime(filled / -rate);
            }

            return new H2Totals { Capacity = cap, Filled = filled, Percent = percent, Time = time, Rate = rate };
        }

        BatTotals ComputeBatTotals()
        {
            double cap = 0, filled = 0, percent, batIn = 0, batOut = 0;

            foreach (var battery in gc.Batteries)
            {
                cap += battery.MaxStoredPower;
                filled += battery.CurrentStoredPower;
                batIn += battery.CurrentInput;
                batOut += battery.CurrentOutput;
            }

            percent = 100 * filled / cap;

            var rate = batIn - batOut;
            var batTime = "--";

            if (Math.Abs(rate) > 0.01)
            {
                if (rate > 0)
                    batTime = UtilsHelpder.FormatTime(3600 * (cap - filled) / rate);
                else if (rate < 0)
                    batTime = UtilsHelpder.FormatTime(3600 * filled / -rate);
            }

            return new BatTotals { Capacity = cap, Filled = filled, Percent = percent, Time = batTime, Rate = rate };
        }

        double GetPlanetElevation(IMyShipController controller, MyPlanetElevation elevation)
        {
            double alt;
            controller.TryGetPlanetElevation(elevation, out alt);
            return alt;
        }

        double GetTimeToDistanceSmoothed(double distance, double dt)
        {
            stt.AddValue(ForwardVelocity, dt);

            if (dt <= 0) return Hlp.Inf;
            var avgSpeed = stt.GetAverageSpeed();

            if (avgSpeed <= 1e-6) avgSpeed = 0.0;

            // EMA smoothing
            smoothedSpeed = (ALPHA * avgSpeed) + ((1.0 - ALPHA) * smoothedSpeed);

            if (smoothedSpeed <= 1e-6) return Hlp.Inf;
            return distance / smoothedSpeed;
        }

        double GetMaxDecel(List<IMyThrust> thrusters, Vector3D decelDir)
        {
            if (Mass.PhysicalMass <= 1e-6)
                return 0;

            double thrust = 0;
            foreach (var t in thrusters)
                thrust += t.MaxEffectiveThrust;

            var thrustAccel = thrust / Mass.PhysicalMass;

            if (Gravity <= 0 || decelDir.LengthSquared() < 1e-12)
                return thrustAccel;

            Vector3D dir = Hlp.N(decelDir), gDir = Hlp.N(NaturalGravity);
            // +dot: gravity helps stop along this axis; -dot: gravity fights (up axis)
            var gravityAlongDecel = Vector3D.Dot(gDir, dir) * Gravity;

            return thrustAccel + gravityAlongDecel;
        }


        Vector3D GetPlanetCenter(IMyShipController controller)
        {
            Vector3D planetCenter;
            controller.TryGetPlanetPosition(out planetCenter);

            return planetCenter;
        }


        bool GetIsGpsOnPlanet(IMyShipController controller, Vector3D gps)
        {
            double sealevel;
            controller.TryGetPlanetElevation(MyPlanetElevation.Sealevel, out sealevel);

            return (planetCenter - gps).Length() > 2 * sealevel;
        }

        double GetDistanceToPlanetGps(IMyShipController controller, Vector3D gps)
        {
            var shipPos = controller.GetPosition();

            // Assume planet center is at origin
            Vector3D planetCenter;
            controller.TryGetPlanetPosition(out planetCenter);

            var planetRadius = (planetCenter - shipPos).Length();  // distance from ship to planet center

            // Normalize positions to unit sphere
            var shipDir = Hlp.N(shipPos - planetCenter);
            var gpsDir = Hlp.N(gps - planetCenter);

            // Angular distance between ship and GPS on the sphere (in radians)
            var cosAngle = Vector3D.Dot(shipDir, gpsDir);
            cosAngle = Math.Max(-1.0, Math.Min(1.0, cosAngle));
            var angle = Math.Acos(cosAngle);

            // Arc distance along planet surface
            var arcDistance = planetRadius * angle;

            return arcDistance;
        }

        double ComputeNetDecel(GridContext gc)
        {
            double maxThrustUp = 0;
            foreach (var t in gc.UpwardThrusters) maxThrustUp += t.MaxEffectiveThrust;

            var thrustAccel = maxThrustUp / Mass.PhysicalMass;
            return thrustAccel - Gravity;  // positive = can decelerate
        }

        // Nose raised by theta: up thrust lifts Up*cos(theta), forward thrust lifts Fwd*sin(theta).
        // The sum peaks at atan(Fwd/Up), under 45 when up is stronger and over 45 when forward is.
        // Gravity is not in the angle. It only decides whether the thrust is enough.
        // CanClear is false when the lift at that angle cannot hold the weight, at this altitude and thrust.
        void ComputeClimb(GridContext gc)
        {
            double up = 0, fwd = 0;
            foreach (var t in gc.UpwardThrusters)
                if (t.IsFunctional) up += t.MaxEffectiveThrust;
            foreach (var t in gc.ForwardThrusters)
                if (t.IsFunctional) fwd += t.MaxEffectiveThrust;

            // Spare thrust for dampeners and effective-thrust lag (atmo).
            const double UpReserve = 0.90;   // lift counts at most 90% of up thrust
            const double FwdReserve = 0.80;  // and at most 80% of forward thrust
            // Nose straight up leaves no heading to tilt toward, so stop short of 90.
            const double MaxPitch = 85;

            pitchDeg = Math.Min(MathHelper.ToDegrees(Math.Atan2(fwd, up)), MaxPitch);
            var weight = Mass.PhysicalMass * Gravity;
            var theta = MathHelper.ToRadians(pitchDeg);
            canClear = UpReserve * up * Math.Cos(theta) + FwdReserve * fwd * Math.Sin(theta) > weight;
            upHolds = UpReserve * up > weight;
        }
    }
}
