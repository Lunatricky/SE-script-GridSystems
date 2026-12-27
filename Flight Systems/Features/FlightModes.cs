using Sandbox.ModAPI.Ingame;
using SpaceEngineers.Game.ModAPI.Ingame;
using System;
using System.Collections.Generic;
using System.Linq;
using VRageMath;

namespace IngameScript
{
    partial class Program : MyGridProgram
    {
        void CruiseControlStateSwitch(GridContext gc, IniContext ic, Command command)
        {
            var CruiseSpeed = (command.Param.Number > 0 ? command.Param.Number : ic.CruiseSpeed);

            switch (command.Param.Step)
            {
                case Step.Toggle:
                    ToggleCommand(gc, command);
                    break;
                case Step.On:
                    CruiseControl(CruiseSpeed, timeSinceLastRun);
                    break;
                case Step.Off:
                    AbortShipContext(gc);
                    break;
            }
        }

        void OrbitStateSwitch(GridContext gc, IniContext ic, Command command)
        {
            var CruiseSpeed = (command.Param.Number > 0 ? command.Param.Number : ic.CruiseSpeed);

            switch (command.Param.Step)
            {
                case Step.Toggle:
                    ToggleCommand(gc, command);
                    break;
                case Step.On:
                    if (GravityAlignedOverride(gc))
                    {
                        command.Param.Step = Step.Preclimb;
                        return;
                    }
                    break;
                case Step.Off:
                    AbortShipContext(gc);
                    break;
                case Step.Preclimb:
                    if (GravityAlignedOverride(gc, pc.ForwardVelocity == 0))
                    {
                        SoftAbort(gc);
                        BeginClimbOrLift(gc, command);
                    }
                    break;
                case Step.Lift:
                    LiftClearance(gc, command);
                    break;
                case Step.Climb:
                    if (pc.Gravity > 0 && ForwardTerrainClose(gc, ic.CruiseSpeed))
                        ArmClimbBoost();
                    Climb(gc, ic.CruiseSpeed);
                    break;
            }
        }

        void CircumNavigateStateSwitch(GridContext gc, IniContext ic, Command command)
        {
            var CruiseSpeed = (command.Param.Number > 0 ? command.Param.Number : ic.CruiseSpeed);
            switch (command.Param.Step)
            {
                case Step.Toggle:
                    ToggleCommand(gc, command);
                    break;
                case Step.On:
                    if (pc.GroundLevel < ic.SafeAltitude)
                    {
                        SoftAbort(gc);
                        command.Param.Step = Step.Preclimb;
                    }
                    else
                    {
                        if (pc.Gravity > 0 && ForwardTerrainClose(gc, CruiseSpeed))
                        {
                            SoftAbort(gc);
                            command.Param.Step = Step.Preclimb;
                            break;
                        }
                        GravityAlignedOverride(gc);
                        CruiseControl(CruiseSpeed, timeSinceLastRun);
                    }
                    break;
                case Step.Off:
                    AbortShipContext(gc);
                    break;
                case Step.Preclimb:
                    if (GravityAlignedOverride(gc, pc.ForwardVelocity == 0))
                        BeginClimbOrLift(gc, command);
                    break;
                case Step.Lift:
                    LiftClearance(gc, command);
                    break;
                case Step.Climb:
                    if (pc.Gravity > 0 && ForwardTerrainClose(gc, CruiseSpeed))
                        ArmClimbBoost();
                    if (pc.GroundLevel > ic.SafeAltitude && !climbBoost && !rayBlocksLevel)
                    {
                        gc.ResetThrusters(gc.ForwardThrusters);
                        command.State = MainState.CNav;
                        command.Param.Step = Step.On;
                    }
                    Climb(gc, CruiseSpeed);
                    break;
            }
        }

        void GPSStateSwitch(GridContext gc, IniContext ic, Command command)
        {
            var gps = command.Param.TargetCoordinates;
            var reach = ic.DistanceToGPS + pc.StopZDist;

            switch (command.Param.Step)
            {
                case Step.Toggle:
                    ToggleCommand(gc, command);
                    break;

                case Step.On:
                    if (pc.Gravity == 0)
                    {
                        if (ReachedGps(gc, command, reach))
                            return;
                        if (AimAtGps(gc, gps))
                            CruiseControl(ic.CruiseSpeed, timeSinceLastRun);
                        else
                            ReleaseForwardBurn(gc);
                    }
                    else
                    {
                        if (currentOverride != 0 || currentBrake != 0)
                            ReleaseForwardBurn(gc);
                        if (GravityAlignedOverride(gc))
                            command.Param.Step = Step.AimToGPS;
                    }
                    break;

                case Step.AimToGPS:
                    if (pc.Gravity == 0)
                    {
                        command.Param.Step = Step.On;
                        return;
                    }

                    if (AimHorizonToGps(gc, gps))
                    {
                        if (GetGravityRadius(planetRadius) < Vector3D.Distance(pc.PlanetCenter, gps) &&
                            VectorHelper.IsWithinAngle(pc.PlanetCenter, gc.Controller.GetPosition(), gps, 40))
                        {
                            command.Param.Step = Step.Orbit;
                            return;
                        }
                        command.Param.Step = Step.Cruise;
                    }
                    break;

                case Step.Cruise:
                    if (ReachedGps(gc, command, reach))
                        return;

                    if (pc.Gravity == 0)
                    {
                        if (AimAtGps(gc, gps))
                            CruiseControl(ic.CruiseSpeed, timeSinceLastRun);
                        else
                            ReleaseForwardBurn(gc);
                        break;
                    }

                    if (pc.Gravity > 0 && pc.GroundLevel < ic.SafeAltitude)
                    {
                        SoftAbort(gc);
                        command.Param.Step = Step.Preclimb;
                        return;
                    }
                    if (pc.Gravity > 0 && ForwardTerrainClose(gc, ic.CruiseSpeed))
                    {
                        SoftAbort(gc);
                        command.Param.Step = Step.Preclimb;
                        return;
                    }
                    AimHorizonToGps(gc, command.Param.TargetCoordinates);
                    CruiseControl(ic.CruiseSpeed, timeSinceLastRun);
                    break;

                case Step.Orbit:
                    if (ReachedGps(gc, command, reach))
                        return;
                    if (pc.Gravity == 0)
                    {
                        gc.ResetThrusters(gc.ForwardThrusters);
                        command.State = MainState.Gps;
                        command.Param.Step = Step.On;
                        return;
                    }
                    if (ForwardTerrainClose(gc, ic.CruiseSpeed))
                        ArmClimbBoost();
                    Climb(gc, ic.CruiseSpeed);
                    break;

                case Step.Off:
                    AbortShipContext(gc);
                    break;

                case Step.Preclimb:
                    if (LeaveClimbForSpace(gc, command))
                        break;
                    if (GravityAlignedOverride(gc, pc.ForwardVelocity == 0))
                        BeginClimbOrLift(gc, command);
                    break;

                case Step.Lift:
                    if (LeaveClimbForSpace(gc, command))
                        break;
                    LiftClearance(gc, command);
                    break;

                case Step.Climb:
                    if (LeaveClimbForSpace(gc, command))
                        break;
                    if (pc.Gravity > 0 && ForwardTerrainClose(gc, ic.CruiseSpeed))
                        ArmClimbBoost();
                    if (pc.GroundLevel > ic.SafeAltitude && !climbBoost && !rayBlocksLevel)
                    {
                        gc.ResetThrusters(gc.ForwardThrusters);
                        command.State = MainState.Gps;
                        command.Param.Step = Step.On;
                        ClearClimbBoost(gc);
                        return;
                    }
                    Climb(gc, ic.CruiseSpeed);
                    break;
            }
        }
        private void ToggleCommand(GridContext gc, Command command)
        {
            SoftAbort(gc);
            sb.SetActiveMode(command.State);
            if (sb.GetModeState(command.State)) command.Param.Step = Step.On;
            else command.Param.Step = Step.Off;
        }

        void AutoLandStateSwitch(GridContext gc, Command command)
        {

            switch (command.Param.Step)
            {
                case Step.Toggle:
                    ToggleCommand(gc, command);
                    break;
                case Step.On:
                    AutoLandSwitch(gc, command);
                    break;
                case Step.Off:
                    AbortShipContext(gc);
                    break;
            }
        }

        private void AutoLandSwitch(GridContext gc, Command command)
        {
            switch (command.Param.AutoLandState)
            {
                case AutoLandState.Align:
                    SoftAbort(gc);
                    if (GravityAlignedOverride(gc, true)) command.Param.AutoLandState = AutoLandState.Drop;
                    break;

                case AutoLandState.Drop:
                    if (AutoLand(gc, pc)) command.Param.AutoLandState = AutoLandState.LockGear;
                    break;

                case AutoLandState.LockGear:
                    HandleLockGear(gc);
                    break;
            }
        }
        double currentOverride = 0.0;   // 0..1 forward thrust command
        double currentBrake = 0.0;      // 0..1 braking command
        double integral = 0.0,
            lastError = 0.0;
        double OVERRIDE_STEP = 0.01;                  // max absolute change per tick (smoothness)
        const double MAX_INTEGRAL = 1.0;       // anti-windup clamp

        void CruiseControl(double cruiseSpeed, double dt)
        {
            if (pc.ForwardVelocity >= cruiseSpeed)
            {
                currentOverride = 0;
                currentBrake = 0;
                integral = 0;
                lastError = 0;
                gc.ResetThrusters(gc.ForwardThrusters);
                gc.ResetThrusters(gc.BreakingThrusters);
                return;
            }

            // error: positive => need more forward thrust
            var error = cruiseSpeed - pc.ForwardVelocity;

            // small deadzone: don't integrate or react strongly inside it
            if (Math.Abs(error) < 0.25)
            {
                // gently decay integral to avoid wind-up and reduce chatter
                integral *= 0.9;
                lastError = error;
                return;
            }

            // PID terms
            integral += error * dt;
            integral = Math.Max(-MAX_INTEGRAL, Math.Min(MAX_INTEGRAL, integral));
            double derivative = (error - lastError) / dt, pid = 0.4 * error + 0.03 * integral + 0.5 * derivative;

            // map pid to desired forward/brake targets (complementary)
            var desiredForward = Math.Max(0.0, Math.Min(1.0, pid));   // if pid>0 -> forward
            var desiredBrake = Math.Max(0.0, Math.Min(1.0, -pid));  // if pid<0 -> brake

            // step limiter per tick to keep smooth visuals (OVERRIDE_STEP controls smoothness)
            // The step is applied independently to forward and brake, but we keep them complementary.
            var step = OVERRIDE_STEP * tickSplit; // fixed per tick step (tune for desired smoothness)

            // move currentOverride toward desiredForward by at most step
            var diffF = desiredForward - currentOverride;
            if (diffF > step) diffF = step;
            else if (diffF < -step) diffF = -step;
            currentOverride += diffF;

            // move currentBrake toward desiredBrake by at most step
            var diffB = desiredBrake - currentBrake;
            if (diffB > step) diffB = step;
            else if (diffB < -step) diffB = -step;
            currentBrake += diffB;

            // Prevent both fighting: if both non-zero, reduce them proportionally so they don't sum >1
            if (currentOverride > 0 && currentBrake > 0)
            {
                var sum = currentOverride + currentBrake;
                if (sum > 1.0)
                {
                    currentOverride /= sum;
                    currentBrake /= sum;
                }
            }

            if (ic.MaxSpeed != Hlp.Inf && cruiseSpeed < ic.MaxSpeed)
            {
                // Apply thrusters: enable brake thrusters only when brake significant
                var useBrakes = currentBrake > 1e-4;

                foreach (var bt in gc.BreakingThrusters)
                {
                    bt.Enabled = useBrakes;
                    bt.ThrustOverridePercentage = (float)currentBrake;
                }
            }
            else gc.KillThrusters(gc.BreakingThrusters);

            // Apply forward thrusters
            var useForward = currentOverride > 1e-4;
            foreach (var ft in gc.ForwardThrusters)
            {
                ft.Enabled = useForward;
                ft.ThrustOverridePercentage = (float)currentOverride;
            }

            lastError = error;
        }
        ////////////////////////////////////////////////////////
        /// FLIGHT
        ////////////////////////////////////////////////////////

        bool GravityAlignedOverride(GridContext gc) => GravityAlignedOverride(gc, false);

        bool GravityAlignedOverride(GridContext gc, bool checkSpeed)
        {
            var shipUp = gc.Controller.WorldMatrix.Up;

            return VectorAlignedOverride(gc, shipUp, checkSpeed, Hlp.N(pc.NaturalGravity));
        }

        double PREV_RATE = 0.5,
            previousRate;

        bool ReachedGps(GridContext gc, Command command, double reach)
        {
            if (!sb.GpsToggle || pc.DistanceToGPS >= reach)
                return false;
            AbortShipContext(gc);
            if (pc.Gravity > 0)
            {
                command.State = MainState.Land;
                sb.GpsToggle = false;
                previousRate = PREV_RATE;
            }
            return true;
        }

        bool AimAtGps(GridContext gc, Vector3D gps)
        {
            var toGps = gps - gc.Controller.GetPosition();
            if (toGps.LengthSquared() < 1e-6)
                return true;
            return VectorAlignedOverride(gc, gc.Controller.WorldMatrix.Forward, false, Hlp.N(toGps), true);
        }

        bool LeaveClimbForSpace(GridContext gc, Command command)
        {
            if (pc.Gravity > 0)
                return false;
            ClearClimbBoost(gc);
            command.Param.Step = Step.Cruise;
            return true;
        }

        void ReleaseForwardBurn(GridContext gc)
        {
            currentOverride = 0;
            currentBrake = 0;
            integral = 0;
            lastError = 0;
            gc.ResetThrusters(gc.ForwardThrusters);
            gc.ResetThrusters(gc.BreakingThrusters);
        }

        bool VectorAlignedOverride(GridContext gc, Vector3D shipUp, bool checkSpeed, Vector3D desiredUpVector, bool precise = false)
        {
            if (previousRate == 0) previousRate = PREV_RATE;

            var axis = shipUp.Cross(desiredUpVector);
            double angle = axis.Length(), maxRate, RESPONSE, angleThreshold;

            if (precise)
            {
                var cosA = shipUp.Dot(desiredUpVector);
                if (cosA > 1) cosA = 1;
                else if (cosA < -1) cosA = -1;
                var sinA = angle;
                angle = Math.Atan2(sinA, cosA);
                if (sinA > 1e-8)
                    axis /= sinA;
                else if (cosA < 0)
                {
                    axis = shipUp.Cross(gc.Controller.WorldMatrix.Right);
                    if (axis.LengthSquared() < 1e-8)
                        axis = shipUp.Cross(gc.Controller.WorldMatrix.Up);
                    var side = axis.Length();
                    if (side > 1e-8)
                        axis /= side;
                }
            }

            if (pc.Gravity > 0 || precise)
            {
                angleThreshold = 0.005;
                maxRate = 1;
                RESPONSE = 1;
            }
            else
            {
                angleThreshold = 1;
                maxRate = PREV_RATE * (1.0 - Math.Exp(-angle / 40));
                maxRate = Math.Min(maxRate, previousRate);
                RESPONSE = 0.05;
            }

            if (angle < angleThreshold && (!checkSpeed || pc.IsStopped))
            {
                gc.ResetGyros();
                return true;
            }

            previousRate = maxRate;

            if (!precise)
                axis /= angle;

            var angVel = gc.Controller.GetShipVelocities().AngularVelocity;

            //-----------------------------------
            // ⭐ ANGULAR RATE LIMIT
            //-----------------------------------

            var desiredRate = axis * Math.Min(angle * RESPONSE, maxRate);

            //-----------------------------------
            // PD ShipContext.Controller on angular velocity
            //-----------------------------------

            var correction = desiredRate - angVel;
            //-----------------------------------
            foreach (var g in gc.Gyros)
            {
                var inv = MatrixD.Transpose(g.WorldMatrix);
                var local = Vector3D.TransformNormal(correction, inv);

                g.GyroOverride = true;

                g.Pitch = (float)MathHelper.Clamp(local.X / 2, -3, 3);
                g.Yaw = (float)MathHelper.Clamp(local.Y / 2, -3, 3);
                g.Roll = (float)MathHelper.Clamp(local.Z / 2, -3, 3);
            }

            return false;
        }

        bool AimHorizonToGps(GridContext gc, Vector3D targetGps)
        {
            Vector3D gDown = Hlp.N(pc.NaturalGravity), shipUp = gc.Controller.WorldMatrix.Up;
            Vector3D shipFwd = gc.Controller.WorldMatrix.Forward, levelAxis = shipUp.Cross(gDown);
            var levelErr = levelAxis.Length();

            var toTarget = targetGps - gc.Controller.GetPosition();
            var targetHoriz = toTarget - gDown * toTarget.Dot(gDown);
            var fwdHoriz = shipFwd - gDown * shipFwd.Dot(gDown);

            double yawErr = 0, yawSign = 0;
            if (targetHoriz.LengthSquared() > 1e-6 && fwdHoriz.LengthSquared() > 1e-6)
            {
                targetHoriz.Normalize();
                fwdHoriz.Normalize();
                var cosA = MathHelper.Clamp(fwdHoriz.Dot(targetHoriz), -1.0, 1.0);
                yawErr = Math.Acos(cosA);
                yawSign = -Math.Sign(fwdHoriz.Cross(targetHoriz).Dot(gDown));
            }

            const double LEVEL_EPS = 0.04; // ~2°
            const double YAW_EPS = 0.08; // ~4.5° — do not use 0.01
            if (levelErr < LEVEL_EPS && yawErr < YAW_EPS)
            {
                gc.ResetGyros();
                return true;
            }

            Vector3D angVel = gc.Controller.GetShipVelocities().AngularVelocity, desiredRate = Vector3D.Zero;

            if (levelErr > LEVEL_EPS)
            {
                levelAxis /= levelErr;
                desiredRate += levelAxis * Math.Min(levelErr * 0.8, 0.6);
            }

            if (yawErr > YAW_EPS)
            {
                // cap ~20°/s, and bleed off existing yaw rate so it doesn't flip
                var yawRate = Math.Min(yawErr * 0.5, 0.35);
                desiredRate += gDown * (yawSign * yawRate);
            }

            var correction = desiredRate - 1.8 * angVel; // heavier damp than before

            foreach (var g in gc.Gyros)
            {
                var local = Vector3D.TransformNormal(correction, MatrixD.Transpose(g.WorldMatrix));
                g.GyroOverride = true;
                g.Pitch = (float)MathHelper.Clamp(local.X / 2, -2, 2);
                g.Yaw = (float)MathHelper.Clamp(local.Y / 2, -2, 2);
                g.Roll = (float)MathHelper.Clamp(local.Z / 2, -2, 2);
            }
            return false;
        }

        double GetGravityRadius(double radius) => radius * 1.32;
    }
}
