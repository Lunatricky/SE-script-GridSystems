using System;
using System.Collections.Generic;
using Sandbox.ModAPI.Ingame;
using VRageMath;

namespace IngameScript
{
    partial class Program
    {
        sealed class TransitAvoidance
        {
            readonly List<MyDetectedEntityInfo> _buf = new List<MyDetectedEntityInfo>(16);

            bool _active;
            Vector3D _sideDir;
            int _dirIndex;
            int _clearTicks;
            int _activeTicks;
            int _cooldownTicks;
            Vector3D _clearStartPos;
            string _note = "";

            public bool IsAvoiding
            {
                get { return _active; }
            }

            public string StatusNote
            {
                get { return _note; }
            }

            // Closest threat this tick, only meaningful for asteroid voxels (never ships/grids).
            public bool LastThreatIsAsteroid;
            public Vector3D LastThreatPos;

            public void Reset()
            {
                _active = false;
                _clearTicks = 0;
                _activeTicks = 0;
                _cooldownTicks = 0;
                _note = "";
            }

            // Transit-only sensor collision avoidance: brakes forward speed to 0 and sidesteps around stray voxels/grids.
            public bool TickAvoid(
                WorkerBlocks b,
                WorkerFlight flight,
                Vector3D pos,
                Vector3D travelDir,
                double safeCruiseSpeed,
                long ownGridId,
                long ignoreMotherGridId,
                Vector3D motherCenter,
                double motherRadius,
                Vector3D targetEntry,
                bool suppressTargetAsteroid)
            {
                if (b.Controller == null || b.AvoidSensor == null || b.AvoidSensor.Cls() || !b.AvoidSensor.IsWorking)
                {
                    if (_active) Reset();
                    return false;
                }

                if (travelDir.Lsq() < 0.01)
                    travelDir = b.Controller.Wm().Forward;
                else
                    travelDir = Nrm(travelDir);

                var threatFound = false;
                var threatAsteroid = false;
                LastThreatIsAsteroid = false;
                var threatCenter = Zero;
                var bestDistSq = DMax;

                if (b.AvoidSensor.IsActive)
                {
                    _buf.Clear();
                    b.AvoidSensor.DetectedEntities(_buf);

                    for (var i = 0; i < _buf.Cnt(); i++)
                    {
                        var e = _buf[i];
                        if (e.IsEmpty()) continue;
                        if (e.EntityId == ownGridId) continue;
                        if (ignoreMotherGridId != 0 && e.EntityId == ignoreMotherGridId) continue;

                        // Ignore mothership / docked subgrids handled by deterministic mothership sphere router
                        if (motherRadius > 1.0 && e.Type != MyDetectedEntityType.Asteroid)
                        {
                            if (Dist(e.BoundingBox.Center, motherCenter) < motherRadius + 8.0)
                                continue;
                        }

                        // Ignore target asteroid when on final approach to standoff point
                        if (suppressTargetAsteroid && e.Type == MyDetectedEntityType.Asteroid)
                        {
                            var expanded = e.BoundingBox.Inflate(12.0);
                            var sample = e.HitPosition.HasValue ? e.HitPosition.Value : e.Position;
                            if (expanded.Contains(targetEntry) != ContainmentType.Disjoint
                                || Dist(sample, targetEntry) < 60.0)
                                continue;
                        }

                        var c = e.HitPosition.HasValue ? e.HitPosition.Value : e.BoundingBox.Center;
                        var dSq = Vector3D.DistanceSquared(pos, c);
                        if (!threatFound || dSq < bestDistSq)
                        {
                            threatFound = true;
                            bestDistSq = dSq;
                            threatCenter = c;
                            threatAsteroid = e.Type == MyDetectedEntityType.Asteroid;
                        }
                    }
                }

                if (threatFound)
                {
                    LastThreatIsAsteroid = threatAsteroid;
                    LastThreatPos = threatCenter;
                    _clearTicks = 0;
                    if (!_active)
                    {
                        _active = true;
                        _activeTicks = 0;
                        _sideDir = PickSideDirection(b.Controller.Wm(), pos, travelDir, threatCenter);
                    }
                    else
                    {
                        _activeTicks++;
                        if (_activeTicks >= 240)
                        {
                            _dirIndex = (_dirIndex + 1) & 3;
                            _sideDir = FallbackSideDirection(b.Controller.Wm(), travelDir, _dirIndex);
                            _activeTicks = 0;
                        }
                    }

                    var curSpd = b.Controller.GetShipVelocities().LinearVelocity.Len();
                    double sideSpeed;
                    if (curSpd > safeCruiseSpeed + 1.0)
                    {
                        // Faster than the stop-in-sensor-range speed: brake forward and burn hard sideways away from the obstacle
                        sideSpeed = Clamp(curSpd * 0.85, 6.5, 25.0);
                        _note = "Evading obstacle";
                    }
                    else
                    {
                        sideSpeed = Clamp(safeCruiseSpeed * 0.45, 3.5, 6.5);
                        _note = "Dodging obstacle";
                    }
                    var desVel = _sideDir * sideSpeed;
                    flight.FlyVelocity(b, desVel, b.Controller.Wm(), travelDir, b.Controller.Wm().Up, false, 2.4);
                    return true;
                }

                if (_active)
                {
                    if (_clearTicks == 0)
                        _clearStartPos = pos;
                    _clearTicks++;

                    var clearedM = Dist(pos, _clearStartPos);
                    if (clearedM >= 8.5 || _clearTicks >= 90)
                    {
                        _active = false;
                        _clearTicks = 0;
                        _activeTicks = 0;
                        _cooldownTicks = 20;
                        _note = "";
                        return false;
                    }

                    var desVel = _sideDir * 4.5;
                    flight.FlyVelocity(b, desVel, b.Controller.Wm(), travelDir, b.Controller.Wm().Up, false, 2.4);
                    _note = "Clearing +" + clearedM.ToString("0.0") + "m";
                    return true;
                }

                if (_cooldownTicks > 0) _cooldownTicks--;
                _note = "";
                return false;
            }

            Vector3D PickSideDirection(MatrixD ctrlMat, Vector3D pos, Vector3D travelDir, Vector3D threatCenter)
            {
                if (Vector3D.DistanceSquared(pos, threatCenter) > 1.0)
                {
                    var away = pos - threatCenter;
                    var lat = away - travelDir * Dot(away, travelDir);
                    if (lat.Lsq() > 0.25)
                        return Nrm(lat);
                }
                return FallbackSideDirection(ctrlMat, travelDir, _dirIndex);
            }

            static Vector3D FallbackSideDirection(MatrixD ctrlMat, Vector3D travelDir, int idx)
            {
                Vector3D cand;
                switch (idx & 3)
                {
                    case 0: cand = ctrlMat.Up; break;
                    case 1: cand = ctrlMat.Right; break;
                    case 2: cand = -ctrlMat.Up; break;
                    default: cand = -ctrlMat.Right; break;
                }
                var lat = cand - travelDir * Dot(cand, travelDir);
                if (lat.Lsq() < 0.04)
                    lat = Crs(travelDir, Vector3D.Up);
                if (lat.Lsq() < 0.04)
                    lat = Crs(travelDir, Vector3D.Right);
                return Nrm(lat);
            }
        }
    }
}
