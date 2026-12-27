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
            int prevLevel = _warnLevel;
            int bestLevel = 0;
            string bestName = "";
            double bestDist = 0;
            double bestStop = 0;
            double bestClose = 0;

            if (_blocks.Controller != null && !_blocks.Controller.Cls())
            {
                Vector3D mVel = _blocks.Controller.GetShipVelocities().LinearVelocity;
                Vector3D mCenter, mHalf;
                double mRad;
                _blocks.ComputeMotherBounds(Me.CubeGrid, out mCenter, out mHalf, out mRad);
                MatrixD mWm = Me.CubeGrid.Wm();
                MatrixD ctrlWm = _blocks.Controller.Wm();

                MyShipMass sm = _blocks.Controller.CalculateShipMass();
                double mass = sm.PhysicalMass > 1.0 ? sm.PhysicalMass : (sm.TotalMass > 1.0 ? sm.TotalMass : 10000.0);
                bool summedThrust = false;

                for (int i = 0; i < _registry.Workers.Cnt(); i++)
                {
                    WorkerEntry w = _registry.Workers[i];
                    if (!AmsProtocol.IsAirborneState(w.StateCode)) continue;
                    if (!w.HasTelemetry || (_tick - w.TelemetryTick) > 240) continue;

                    double age = (_tick - w.TelemetryTick) / 60.0;
                    if (age < 0) age = 0;
                    if (age > 2.0) age = 2.0;
                    Vector3D wPos = w.Pos + w.Vel * age;
                    double wRad = w.MinerRadius > 0.5 ? w.MinerRadius : 5.0;

                    Vector3D relPos = wPos - mCenter;
                    double centerDist = relPos.Length();
                    if (centerDist < 0.1) continue;

                    Vector3D relVel = mVel - w.Vel;
                    double relSpdSq = relVel.Lsq();
                    if (relSpdSq < 4.0) continue; // < 2 m/s relative speed

                    double vClose = Mx.Dot(relVel, relPos) / centerDist;
                    if (vClose <= 2.0) continue;

                    // Closest point of approach check: only warn if closing corridor actually threatens worker
                    double tCpa = Mx.Dot(relPos, relVel) / relSpdSq;
                    if (tCpa <= 0.0) continue;
                    Vector3D cpaPos = wPos - relVel * tCpa;
                    double cpaClearance = DistanceToObb(cpaPos, mCenter, mWm, mHalf);
                    if (cpaClearance > wRad + 15.0) continue;

                    if (!summedThrust)
                    {
                        SumMotherThrustAxes(ctrlWm);
                        summedThrust = true;
                    }

                    Vector3D brakeDir = -(relVel / Math.Sqrt(relSpdSq));
                    double aMother = ComputeMotherBrakeAccel(ctrlWm, mass, brakeDir);
                    double stopDist = (vClose * vClose) / (2.0 * aMother);
                    double dist = Mx.Max(0.0, DistanceToObb(wPos, mCenter, mWm, mHalf) - wRad);

                    int level = 0;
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
                    for (int i = 0; i < _blocks.SoundBlocks.Cnt(); i++)
                    {
                        IMySoundBlock sb = _blocks.SoundBlocks[i];
                        if (sb != null && !sb.Cls()) sb.Stop();
                    }
                }
                return;
            }

            if (curLevel > prevLevel || (_tick - _lastSoundPlayTick) >= 180)
            {
                _lastSoundPlayTick = _tick;
                for (int i = 0; i < _blocks.SoundBlocks.Cnt(); i++)
                {
                    IMySoundBlock sb = _blocks.SoundBlocks[i];
                    if (sb != null && !sb.Cls() && sb.IsFunctional)
                        sb.Play();
                }
            }
        }

        void SumMotherThrustAxes(MatrixD refMat)
        {
            double[] ax = _blocks.AxisForce;
            for (int i = 0; i < 6; i++) ax[i] = 0;
            for (int i = 0; i < _blocks.Thrusters.Cnt(); i++)
            {
                IMyThrust t = _blocks.Thrusters[i];
                if (t == null || t.Cls() || !t.IsWorking) continue;
                double f = t.MaxEffectiveThrust;
                if (f <= 0) continue;
                Vector3D push = -t.Wm().Forward;
                double r = Mx.Dot(push, refMat.Right);
                double u = Mx.Dot(push, refMat.Up);
                double b = Mx.Dot(push, refMat.Backward);
                double ar = Mx.Abs(r), au = Mx.Abs(u), ab = Mx.Abs(b);
                if (ar >= au && ar >= ab) ax[r > 0 ? 0 : 1] += f;
                else if (au >= ar && au >= ab) ax[u > 0 ? 2 : 3] += f;
                else ax[b > 0 ? 4 : 5] += f;
            }
        }

        double ComputeMotherBrakeAccel(MatrixD refMat, double mass, Vector3D brakeDir)
        {
            double[] ax = _blocks.AxisForce;
            double dr = Mx.Dot(brakeDir, refMat.Right);
            double du = Mx.Dot(brakeDir, refMat.Up);
            double db = Mx.Dot(brakeDir, refMat.Backward);

            double force = 0;
            if (dr > 0) force += dr * ax[0]; else if (dr < 0) force += (-dr) * ax[1];
            if (du > 0) force += du * ax[2]; else if (du < 0) force += (-du) * ax[3];
            if (db > 0) force += db * ax[4]; else if (db < 0) force += (-db) * ax[5];

            double a = force / mass;
            if (a < 0.25) a = 0.25;
            if (a > 30.0) a = 30.0;
            return a;
        }

        static double DistanceToObb(Vector3D pos, Vector3D center, MatrixD wm, Vector3D half)
        {
            Vector3D d = pos - center;
            double lx = Mx.Abs(Mx.Dot(d, wm.Right));
            double ly = Mx.Abs(Mx.Dot(d, wm.Up));
            double lz = Mx.Abs(Mx.Dot(d, wm.Backward));
            double dx = Mx.Max(0.0, lx - half.X);
            double dy = Mx.Max(0.0, ly - half.Y);
            double dz = Mx.Max(0.0, lz - half.Z);
            return Math.Sqrt(dx * dx + dy * dy + dz * dz);
        }
    }
}
