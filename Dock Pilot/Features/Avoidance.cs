using System.Collections.Generic;
using Sandbox.ModAPI.Ingame;
using VRageMath;

namespace IngameScript
{
    partial class Program
    {
        // Transit avoidance on the way in (copied from AMSW CollisionAvoidance.cs; the target-asteroid exception is mining-only
        // and dropped): the nearest sensor contact ahead brakes forward speed and sidesteps away from it; after 4 s on one
        // side it tries the next side; once clear it keeps sliding until 8.5 m or 1.5 s. Her grid and grids near her centre
        // are left to the route around her box.
        sealed class TransitAvoidance
        {
            readonly List<MyDetectedEntityInfo> _buf = new List<MyDetectedEntityInfo>(16);
            bool _active;
            Vector3D _sideDir, _clearStartPos;
            int _dirIndex, _clearTicks, _activeTicks;
            public string StatusNote = "";
            public bool LastThreatIsAsteroid;

            public void Reset() { _active = No; _clearTicks = 0; _activeTicks = 0; StatusNote = ""; }

            public bool TickAvoid(DpBlocks b, PilotFlight flight, Vector3D pos, Vector3D travelDir, double safeCruiseSpeed,
                long ownGridId, long ignoreMotherGridId, Vector3D motherCenter, double motherRadius)
            {
                if (b.Controller == null || !b.SensorOk() || !b.Sensor.IsWorking) { if (_active) Reset(); return No; }
                travelDir = travelDir.Lsq() < 0.01 ? b.Controller.Wm().Forward : Nrm(travelDir);
                var threatFound = No;
                var threatAsteroid = No;
                LastThreatIsAsteroid = No;
                var threatCenter = Zero;
                var bestDistSq = DMax;
                if (b.Sensor.IsActive)
                {
                    _buf.Clear();
                    b.Sensor.DetectedEntities(_buf);
                    foreach (var e in _buf)
                    {
                        if (e.IsEmpty() || e.EntityId == ownGridId || (ignoreMotherGridId != 0 && e.EntityId == ignoreMotherGridId)) continue;
                        if (motherRadius > 1.0 && e.Type != MyDetectedEntityType.Asteroid && Dist(e.BoundingBox.Center, motherCenter) < motherRadius + 8.0) continue;
                        var c = e.HitPosition.HasValue ? e.HitPosition.Value : e.BoundingBox.Center;
                        var dSq = Vector3D.DistanceSquared(pos, c);
                        if (!threatFound || dSq < bestDistSq)
                        {
                            threatFound = Yes;
                            bestDistSq = dSq;
                            threatCenter = c;
                            threatAsteroid = e.Type == MyDetectedEntityType.Asteroid;
                        }
                    }
                    _buf.Clear();
                }
                if (threatFound)
                {
                    LastThreatIsAsteroid = threatAsteroid;
                    _clearTicks = 0;
                    if (!_active)
                    {
                        _active = Yes;
                        _activeTicks = 0;
                        _sideDir = PickSideDirection(b.Controller.Wm(), pos, travelDir, threatCenter);
                    }
                    else if (++_activeTicks >= 240)
                    {
                        _dirIndex = (_dirIndex + 1) & 3;
                        _sideDir = FallbackSideDirection(b.Controller.Wm(), travelDir, _dirIndex);
                        _activeTicks = 0;
                    }
                    var curSpd = b.Controller.Lv().Len();
                    double sideSpeed;
                    if (curSpd > safeCruiseSpeed + 1.0) { sideSpeed = Clamp(curSpd * 0.85, 6.5, 25.0); StatusNote = "Evading obstacle"; }
                    else { sideSpeed = Clamp(safeCruiseSpeed * 0.45, 3.5, 6.5); StatusNote = "Dodging obstacle"; }
                    flight.FlyVelocity(b, _sideDir * sideSpeed, b.Controller.Wm(), travelDir, b.Controller.Wm().Up, No, 2.4);
                    return Yes;
                }
                if (_active)
                {
                    if (_clearTicks == 0) _clearStartPos = pos;
                    _clearTicks++;
                    var clearedM = Dist(pos, _clearStartPos);
                    if (clearedM >= 8.5 || _clearTicks >= 90) { Reset(); return No; }
                    flight.FlyVelocity(b, _sideDir * 4.5, b.Controller.Wm(), travelDir, b.Controller.Wm().Up, No, 2.4);
                    StatusNote = "Clearing +" + clearedM.F1() + "m";
                    return Yes;
                }
                StatusNote = "";
                return No;
            }

            Vector3D PickSideDirection(MatrixD ctrlMat, Vector3D pos, Vector3D travelDir, Vector3D threatCenter)
            {
                if (Vector3D.DistanceSquared(pos, threatCenter) > 1.0)
                {
                    var away = pos - threatCenter;
                    var lat = away - travelDir * Dot(away, travelDir);
                    if (lat.Lsq() > 0.25) return Nrm(lat);
                }
                return FallbackSideDirection(ctrlMat, travelDir, _dirIndex);
            }

            Vector3D FallbackSideDirection(MatrixD ctrlMat, Vector3D travelDir, int idx)
            {
                var cand = (idx & 3) == 0 ? ctrlMat.Up : (idx & 3) == 1 ? ctrlMat.Right : (idx & 3) == 2 ? -ctrlMat.Up : -ctrlMat.Right;
                var lat = cand - travelDir * Dot(cand, travelDir);
                if (lat.Lsq() < 0.04) lat = Crs(travelDir, VUp);
                if (lat.Lsq() < 0.04) lat = Crs(travelDir, Vector3D.Right);
                return Nrm(lat);
            }
        }
    }
}
