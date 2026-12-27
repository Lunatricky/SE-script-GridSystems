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
        const double             RayLookCap = 2000;
        int lastRayTick = -10,
            rayCacheTick = -1;
        bool rayDidScan,
            rayHitClose,
            rayBlocksLevel;
        int lastDownTick = -10;
        bool downHave;
        Vector3D downPoint;
        IMyCameraBlock downCam;

        double ThreatRange(double cruiseSpeed)
        {
            double threat = pc.StopZDist * 1.5, bySpeed = cruiseSpeed * 4;
            if (bySpeed > threat)
                threat = bySpeed;
            if (threat > RayLookCap || double.IsInfinity(threat) || double.IsNaN(threat))
                threat = RayLookCap;
            if (threat < 50)
                threat = 50;
            return threat;
        }

        bool ForwardTerrainClose(GridContext grid, double cruiseSpeed)
        {
            if (rayCacheTick == tick)
                return rayHitClose;

            rayCacheTick = tick;
            rayDidScan = false;
            rayHitClose = false;

            if (pc == null || pc.Gravity <= 0 || grid == null || grid.Controller == null)
                return false;
            if (command.Param.Step == Step.Lift || command.Param.Step == Step.Preclimb)
                return false;

            var cam = grid.RayCamera;
            if (Hlp.D(cam))
                return false;

            if (!cam.Enabled)
                cam.Enabled = true;
            // Leave raycast enabled so the camera keeps charging between casts.
            cam.EnableRaycast = true;

            if (tick - lastRayTick < 10)
            {
                rayHitClose = rayBlocksLevel;
                return rayHitClose;
            }

            double threat = ThreatRange(cruiseSpeed), charged = cam.AvailableScanRange;
            var cast = charged < threat ? charged : threat;
            if (cast < 20 || !cam.CanScan(cast))
            {
                rayHitClose = rayBlocksLevel;
                return rayHitClose;
            }

            lastRayTick = tick;
            rayDidScan = true;
            var hit = cam.Raycast(cast);

            if (hit.IsEmpty() || hit.Type == MyDetectedEntityType.None || !hit.HitPosition.HasValue)
            {
                rayBlocksLevel = false;
                return false;
            }
            if (grid.IsOwnGrid(hit.EntityId))
            {
                rayBlocksLevel = false;
                return false;
            }

            var distance = Vector3D.Distance(grid.Controller.GetPosition(), hit.HitPosition.Value);
            rayHitClose = distance < threat;
            rayBlocksLevel = rayHitClose;
            return rayHitClose;
        }

        void DisarmForwardRay(GridContext grid)
        {
            if (grid == null)
                return;
            var cam = grid.RayCamera;
            if (Hlp.D(cam))
                return;
            cam.EnableRaycast = false;
        }

        void BeginClimbOrLift(GridContext gc, Command command)
        {
            command.Param.Step = NeedsTailClearance(gc) ? Step.Lift : Step.Climb;
        }

        bool NeedsTailClearance(GridContext gc)
        {
            if (pc == null || pc.Gravity <= 0)
                return false;
            if (pc.GroundLevel >= ic.SafeAltitude)
                return false;

            var thetaDeg = pc.ClimbPitch;
            if (thetaDeg < 1.0)
                return false;
            // Up thrust alone cannot lift it level, so Lift would never finish. Pitch from the ground.
            if (!pc.UpHolds)
                return false;

            return pc.GroundLevel < TailClearance(gc, thetaDeg);
        }

        double TailClearance(GridContext gc, double thetaDeg)
        {
            double theta = thetaDeg * (Math.PI / 180.0), pad = gc.IsLG ? 2.5 : 0.5;
            var sweep = gc.GridLength * 0.5 * Math.Sin(theta);
            return gc.GridHeight + sweep + pad;
        }

        void LiftClearance(GridContext gc, Command command)
        {
            // Stay level until the tail can swing through the pitch Climb is about to use.
            GravityAlignedOverride(gc);
            gc.ResetThrusters(gc.ForwardThrusters);
            VectorHelper.MatchVerticalSpeed(gc, pc, 8, false);
            if (!NeedsTailClearance(gc))
                command.Param.Step = Step.Climb;
        }

        // Flight ticks in a row where thrust cannot hold the ship at the climb pitch. 40 is about 2 s.
        const int ClearTicks = 40;
        int noClearTicks,
            lastNoClearTick = -100;
        bool landNoClear;

        bool climbBoost;
        int climbDropStreak,
            climbRiseStreak,
            climbSampleTick = -1;
        bool climbReleasedThisTick;

        private void Climb(GridContext gc, double CruiseSpeed)
        {
            var inClimb = command.Param.Step == Step.Climb || command.Param.Step == Step.Orbit;
            if (inClimb && ClimbCannotClear(gc))
                return;
            if (!inClimb)
            {
                climbReleasedThisTick = false;
                if (climbBoost || climbDropStreak != 0 || climbRiseStreak != 0)
                    ClearClimbBoost(gc);
            }
            else
                SampleClimbBoost(gc, CruiseSpeed);

            VectorAlignedOverride(gc, gc.Controller.WorldMatrix.Up, false, pc.DesiredUpVector);

            if (inClimb && climbBoost)
            {
                BoostClimb(gc);
                return;
            }

            // The tick that ends the boost clears the up override. Cruise starts on the next climb tick.
            if (climbReleasedThisTick)
                return;

            CruiseControl(CruiseSpeed, timeSinceLastRun);
        }

        // Thrust cannot lift the ship at the climb pitch, so land rather than fall back onto the planet.
        // Same hand-off as a GPS arrival: abort, then the Land state.
        bool ClimbCannotClear(GridContext gc)
        {
            if (pc.CanClear)
            {
                noClearTicks = 0;
                return false;
            }

            // Only back-to-back flight ticks count, so an old count cannot finish a later stretch.
            noClearTicks = tick - lastNoClearTick == tickSplit ? noClearTicks + 1 : 1;
            lastNoClearTick = tick;
            if (noClearTicks < ClearTicks)
                return false;

            AbortShipContext(gc);
            command.State = MainState.Land;
            landNoClear = true;
            return true;
        }

        void ArmClimbBoost()
        {
            climbBoost = true;
            climbDropStreak = 0;
            climbRiseStreak = 0;
        }

        void SampleClimbBoost(GridContext grid, double cruiseSpeed)
        {
            if (climbSampleTick == tick)
                return;

            climbSampleTick = tick;
            climbReleasedThisTick = false;

            if (climbBoost)
            {
                ForwardTerrainClose(grid, cruiseSpeed);
                if (rayDidScan)
                {
                    if (rayHitClose || pc.ClimbRate <= 1)
                        climbRiseStreak = 0;
                    else
                        climbRiseStreak++;

                    if (climbRiseStreak >= 2)
                    {
                        ClearClimbBoost(grid);
                        climbReleasedThisTick = true;
                    }
                }
                return;
            }

            var dropping = pc.Gravity > 0 && pc.ClimbRate < -1 && pc.ForwardVelocity > 5;
            if (dropping)
                climbDropStreak++;
            else
                climbDropStreak = 0;

            if (climbDropStreak >= 5)
                ArmClimbBoost();
        }

        void BoostClimb(GridContext grid)
        {
            for (int i = 0; i < grid.UpwardThrusters.Count; i++)
            {
                var up = grid.UpwardThrusters[i];
                if (Hlp.D(up))
                    continue;
                up.Enabled = true;
                up.ThrustOverridePercentage = 1f;
            }

            currentOverride = 0;
            grid.ResetThrusters(grid.ForwardThrusters);
        }

        void ClearClimbBoost(GridContext grid)
        {
            var wasBoost = climbBoost;
            climbBoost = false;
            climbDropStreak = 0;
            climbRiseStreak = 0;
            if (wasBoost && grid != null)
                grid.ResetThrusters(grid.UpwardThrusters);
        }
    }
}
