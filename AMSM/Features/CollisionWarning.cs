using System;
using Sandbox.ModAPI.Ingame;
using SpaceEngineers.Game.ModAPI.Ingame;
using VRageMath;

namespace IngameScript
{
    partial class Program
    {
        // 0 = None, 1 = Orange Caution (< 4x stopDist), 2 = Red Danger (< 2x stopDist)
        // Mirrors Flight Systems LCDInfo\Lcd2Display.cs ground-collision thresholds.
        int _warnLevel;
        string _warnWorkerName = "";
        double _warnDist;
        double _warnStopDist;
        double _warnCloseSpeed;
        int _lastSoundPlayTick = -9999;

        void TickCollisionWarning()
        {
            var prevLevel = _warnLevel;
            var bestLevel = 0;
            var bestName = "";
            double bestDist = 0;
            double bestStop = 0;
            double bestClose = 0;

            if (_blocks.Controller != null && !_blocks.Controller.Cls())
            {
                var mVel = _blocks.Controller.GetShipVelocities().LinearVelocity;
                Vector3D mCenter, mHalf;
                double mRad;
                _blocks.ComputeMotherBounds(Me.CubeGrid, out mCenter, out mHalf, out mRad);
                var mWm = Me.CubeGrid.Wm();
                var ctrlWm = _blocks.Controller.Wm();

                var sm = _blocks.Controller.CalculateShipMass();
                var mass = sm.PhysicalMass > 1.0 ? sm.PhysicalMass : (sm.TotalMass > 1.0 ? sm.TotalMass : 10000.0);
                var summedThrust = false;

                for (var i = 0; i < _registry.Workers.Cnt(); i++)
                {
                    var w = _registry.Workers[i];
                    if (!AmsProtocol.IsAirborneState(w.StateCode)) continue;
                    if (!w.HasTelemetry || (_tick - w.TelemetryTick) > 240) continue;

                    var age = (_tick - w.TelemetryTick) / 60.0;
                    if (age < 0) age = 0;
                    if (age > 2.0) age = 2.0;
                    var wPos = w.Pos + w.Vel * age;
                    var wRad = w.MinerRadius > 0.5 ? w.MinerRadius : 5.0;

                    var relPos = wPos - mCenter;
                    var centerDist = relPos.Length();
                    if (centerDist < 0.1) continue;

                    var relVel = mVel - w.Vel;
                    var relSpdSq = relVel.Lsq();
                    if (relSpdSq < 4.0) continue; // < 2 m/s relative speed

                    var vClose = Mx.Dot(relVel, relPos) / centerDist;
                    if (vClose <= 2.0) continue;

                    // Closest point of approach check: only warn if closing corridor actually threatens worker
                    var tCpa = Mx.Dot(relPos, relVel) / relSpdSq;
                    if (tCpa <= 0.0) continue;
                    var cpaPos = wPos - relVel * tCpa;
                    var cpaClearance = DistanceToObb(cpaPos, mCenter, mWm, mHalf);
                    if (cpaClearance > wRad + 15.0) continue;

                    if (!summedThrust)
                    {
                        SumMotherThrustAxes(ctrlWm);
                        summedThrust = true;
                    }

                    var brakeDir = -(relVel / Math.Sqrt(relSpdSq));
                    var aMother = ComputeMotherBrakeAccel(ctrlWm, mass, brakeDir);
                    var stopDist = (vClose * vClose) / (2.0 * aMother);
                    var dist = Mx.Max(0.0, DistanceToObb(wPos, mCenter, mWm, mHalf) - wRad);

                    var level = 0;
                    if (dist < 2.0 * stopDist)
                        level = 2;
                    else if (dist < 4.0 * stopDist)
                        level = 1;

                    if (level > bestLevel || (level == bestLevel && level > 0 && dist < bestDist))
                    {
                        bestLevel = level;
                        bestName = w.Name;
                        bestDist = dist;
                        bestStop = stopDist;
                        bestClose = vClose;
                    }
                }
            }

            _warnLevel = bestLevel;
            _warnWorkerName = bestName;
            _warnDist = bestDist;
            _warnStopDist = bestStop;
            _warnCloseSpeed = bestClose;

            if (_warnLevel != prevLevel)
                _displayDirty = true;

            UpdateWarningSounds(prevLevel, _warnLevel);
        }

        void UpdateWarningSounds(int prevLevel, int curLevel)
        {
            if (_blocks.SoundBlocks.Cnt() == 0) return;

            if (curLevel == 0)
            {
                if (prevLevel > 0)
                {
                    for (var i = 0; i < _blocks.SoundBlocks.Cnt(); i++)
                    {
                        var sb = _blocks.SoundBlocks[i];
                        if (sb != null && !sb.Cls()) sb.Stop();
                    }
                }
                return;
            }

            if (curLevel > prevLevel || (_tick - _lastSoundPlayTick) >= 180)
            {
                _lastSoundPlayTick = _tick;
                for (var i = 0; i < _blocks.SoundBlocks.Cnt(); i++)
                {
                    var sb = _blocks.SoundBlocks[i];
                    if (sb != null && !sb.Cls() && sb.IsFunctional)
                        sb.Play();
                }
            }
        }

        void SumMotherThrustAxes(MatrixD refMat)
        {
            var ax = _blocks.AxisForce;
            for (var i = 0; i < 6; i++) ax[i] = 0;
            for (var i = 0; i < _blocks.Thrusters.Cnt(); i++)
            {
                var t = _blocks.Thrusters[i];
                if (t == null || t.Cls() || !t.IsWorking) continue;
                double f = t.MaxEffectiveThrust;
                if (f <= 0) continue;
                var push = -t.Wm().Forward;
                var r = Mx.Dot(push, refMat.Right);
                var u = Mx.Dot(push, refMat.Up);
                var b = Mx.Dot(push, refMat.Backward);
                double ar = Mx.Abs(r), au = Mx.Abs(u), ab = Mx.Abs(b);
                if (ar >= au && ar >= ab) ax[r > 0 ? 0 : 1] += f;
                else if (au >= ar && au >= ab) ax[u > 0 ? 2 : 3] += f;
                else ax[b > 0 ? 4 : 5] += f;
            }
        }

        double ComputeMotherBrakeAccel(MatrixD refMat, double mass, Vector3D brakeDir)
        {
            var ax = _blocks.AxisForce;
            var dr = Mx.Dot(brakeDir, refMat.Right);
            var du = Mx.Dot(brakeDir, refMat.Up);
            var db = Mx.Dot(brakeDir, refMat.Backward);

            double force = 0;
            if (dr > 0) force += dr * ax[0]; else if (dr < 0) force += (-dr) * ax[1];
            if (du > 0) force += du * ax[2]; else if (du < 0) force += (-du) * ax[3];
            if (db > 0) force += db * ax[4]; else if (db < 0) force += (-db) * ax[5];

            var a = force / mass;
            if (a < 0.25) a = 0.25;
            if (a > 30.0) a = 30.0;
            return a;
        }

        static double DistanceToObb(Vector3D pos, Vector3D center, MatrixD wm, Vector3D half)
        {
            var d = pos - center;
            var lx = Mx.Abs(Mx.Dot(d, wm.Right));
            var ly = Mx.Abs(Mx.Dot(d, wm.Up));
            var lz = Mx.Abs(Mx.Dot(d, wm.Backward));
            var dx = Mx.Max(0.0, lx - half.X);
            var dy = Mx.Max(0.0, ly - half.Y);
            var dz = Mx.Max(0.0, lz - half.Z);
            return Math.Sqrt(dx * dx + dy * dy + dz * dz);
        }
    }
}
