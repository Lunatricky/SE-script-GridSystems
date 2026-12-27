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
        ////////////////////////////////////////////////////////
        /// SAFE DEscENT
        ////////////////////////////////////////////////////////
        double SafeFall(double decel, double altitude)
        {
            if (decel <= 0 || altitude <= 0)
                return 0;
            return Math.Sqrt(2.0 * decel * altitude);
        }

        double LandFall(double decel, double altitude)
        {
            var safe = SafeFall(decel, altitude);
            if (safe <= 0)
                return 0;
            var speed = 0.60 * safe;
            if (speed < 2)
                speed = 2;
            if (speed > ic.CruiseSpeed)
                speed = ic.CruiseSpeed;
            if (speed > safe)
                speed = safe;
            return -speed;
        }

        int stillTicks = 0;
        double lockEntryAgl = -1;

        // Down already: a gear is ready to lock, or we ask to descend and nothing moves for ~3 s.
        bool Touched(GridContext gc, double above, double target)
        {
            for (int i = 0; i < gc.Gears.Count; i++)
            {
                var gear = gc.Gears[i];
                if (!Hlp.D(gear) && gear.LockMode == LandingGearMode.ReadyToLock)
                    return true;
            }
            return OnGround(gc, above, target);
        }

        // Counts ticks where we ask to go down, are near the ground, and vertical speed stays near 0.
        // The height check stops a mid-air hover from counting as landed.
        bool OnGround(GridContext gc, double above, double target)
        {
            if (target <= -1 && above <= 0.5 * gc.GridHeight
                && Math.Abs(VectorHelper.GetGravityAlignedVerticalVelocity(gc, pc)) < 0.3)
                stillTicks++;
            else
                stillTicks = 0;
            return stillTicks >= 180;
        }

        void ProjectFall(double decel, double altitude, out double projected)
        {
            projected = decel;
            if (haveFall && altitude < fallAlt && decel > fallDecel)
            {
                var drop = fallAlt - altitude;
                if (drop > 1)
                {
                    var rise = (decel - fallDecel) / drop * altitude;
                    if (rise > 0)
                        projected = decel + rise;
                }
            }
            fallAlt = altitude;
            fallDecel = decel;
            haveFall = true;
        }

        bool AutoLand(GridContext gc, PhysicsContext pc)
        {
            double projected;
            ProjectFall(pc.MaxYDecel, SurfaceLeft(gc, pc.GroundLevel), out projected);
            var gate = projected;
            // A climb that cannot clear gravity lands even when it cannot brake. Orbit would only abort again.
            if (gc.ShipType != ShipType.Atmo && !landNoClear)
                if (gate - 0.25 < 0)
                {
                    AbortShipContext(gc);
                    this.command.State = MainState.Orbit;
                    return false;
                }
            gc.Controller.DampenersOverride = false;
            GravityAlignedOverride(gc);

            double agl = DescentAgl(gc), above = SurfaceLeft(gc, agl), target = LandFall(pc.MaxYDecel, above);
            if (above <= SlowToTwo(gc))
                target = -2;
            VectorHelper.MatchVerticalSpeed(gc, pc, target, false, 0.5);
            // Stay in Drop at -2 m/s until we really touch: a gear is ready to lock, or we are down and still.
            return Touched(gc, above, target);
        }

        // Remote altitude minus the block that touches first. Not written down.
        double SurfaceLeft(GridContext grid, double agl)
        {
            var above = agl - TouchDrop(grid);
            if (above < 0)
                return 0;
            return above;
        }

        double TouchDrop(GridContext grid)
        {
            if (pc == null || pc.Gravity <= 0 || grid == null || grid.Controller == null)
                return 0;
            Vector3D down = Hlp.N(pc.NaturalGravity), remote = grid.Controller.GetPosition();
            var home = IniContext.HomeConnector(grid);
            if (!Hlp.D(home))
            {
                var drop = (remote - home.GetPosition()).Dot(down);
                if (drop < 0)
                    return 0;
                return drop;
            }

            double lowest = 0;
            for (int i = 0; i < grid.Gears.Count; i++)
            {
                var gear = grid.Gears[i];
                if (Hlp.D(gear))
                    continue;
                var drop = (remote - gear.GetPosition()).Dot(down);
                if (drop > lowest)
                    lowest = drop;
            }
            return lowest;
        }

        double SlowToTwo(GridContext grid)
        {
            double early = 1 * grid.GridHeight, speed = -pc.ClimbRate;
            if (speed <= 2)
                return early;
            var net = pc.NetDecel;
            if (double.IsNaN(net) || net <= 1e-6)
                return Hlp.Inf;
            var need = (speed * speed - 4.0) / (2.0 * net);
            if (need > early)
                return need;
            return early;
        }

        // Land and the GPS handoff into Land. No camera leaves planet altitude.
        double DescentAgl(GridContext grid)
        {
            var planet = pc.GroundLevel;
            if (pc == null || pc.Gravity <= 0 || grid == null || grid.Controller == null)
                return planet;

            var cam = grid.FindDownCamera(ic.RayCameraTag, pc.NaturalGravity);
            if (cam == null)
            {
                DisarmDown();
                return planet;
            }

            if (downCam != null && downCam != cam)
                DisarmDown();
            downCam = cam;
            cam.EnableRaycast = true;

            if (tick - lastDownTick >= 10)
            {
                double reach = cam.AvailableScanRange, cast = reach < planet ? reach : planet;
                if (cast >= 1 && cam.CanScan(cast))
                {
                    lastDownTick = tick;
                    ReadDownHit(grid, cam.Raycast(cast), planet);
                }
            }

            if (!downHave)
                return planet;

            var agl = (downPoint - grid.Controller.GetPosition()).Dot(Hlp.N(pc.NaturalGravity));
            if (agl <= 0 || agl >= planet)
            {
                downHave = false;
                return planet;
            }
            return agl;
        }

        void ReadDownHit(GridContext grid, MyDetectedEntityInfo hit, double planet)
        {
            if (hit.IsEmpty() || hit.Type == MyDetectedEntityType.None || !hit.HitPosition.HasValue)
                return;
            if (hit.Type == MyDetectedEntityType.Planet || hit.Type == MyDetectedEntityType.Asteroid)
                return;
            if (hit.Type != MyDetectedEntityType.LargeGrid && hit.Type != MyDetectedEntityType.SmallGrid)
                return;
            if (grid.IsOwnGrid(hit.EntityId))
                return;

            var point = hit.HitPosition.Value;
            var agl = (point - grid.Controller.GetPosition()).Dot(Hlp.N(pc.NaturalGravity));
            if (agl <= 0 || agl >= planet)
                return;
            downHave = true;
            downPoint = point;
        }

        void DisarmDown()
        {
            downHave = false;
            lastDownTick = -10;
            if (Hlp.D(downCam))
            {
                downCam = null;
                return;
            }
            downCam.EnableRaycast = false;
            downCam = null;
        }
    }
}
