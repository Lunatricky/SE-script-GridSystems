using System;
using VRageMath;

namespace IngameScript
{
    partial class Program
    {
        // Own flight (patrol, intercept, to last known): thrust overrides through FlightMath velocity control, nose toward
        // the travel direction on long legs. Coast = overrides and gyros released, dampeners off: no fuel is used while the
        // ship keeps the carrier's velocity.
        bool _ovr, _coast;

        void ReleaseFlight()
        {
            if (!_ovr) return;
            ClearThrustOverrides(_thrs);
            ClearGyroOverrides(_gyrs);
            _ovr = No;
        }

        // Hand-over: clear every thruster and gyro on this ship, even when our own _ovr is false (after a restart).
        void ClearAllOverrides()
        {
            GridTerminalSystem.GetBlocksOfType(_thrs, b => Mine(b));
            foreach (var t in _thrs) if (t.ThrustOverride > 0) t.ThrustOverride = 0;
            GridTerminalSystem.GetBlocksOfType(_gyrs, b => Mine(b));
            foreach (var g in _gyrs) if (g.GyroOverride) g.GyroOverride = false;
            _ovr = No;
        }

        void Coast()
        {
            ReleaseFlight();
            if (_ctl.DampenersOverride) _ctl.DampenersOverride = No;
        }

        void Brake()
        {
            ReleaseFlight();
            _ctl.DampOn();
        }

        // Fly toward goal (moving with goalVel) at up to cap m/s relative to it, around known rocks, within the look-ahead's
        // confirmed clear distance.
        void FlyTo(Vector3D goal, Vector3D goalVel, double cap)
        {
            var pos = _ctl.GetPosition();
            var flyGoal = goal;
            _slotDetour = No;
            if (_slotLeg && _hasBox)
            {
                var padH = SlotRoute.PadHalf(_boxH, SlotRoute.DroneRadius(_bh), _cfg.HullMargin);
                bool det;
                Vector3D pref;
                flyGoal = SlotRoute.NextWaypoint(pos, goal, _boxC, _boxF, _boxU, padH, _hasPref, _prefL, out det, out pref);
                if (det) { _slotDetour = Yes; _hasPref = Yes; _prefL = pref; }
                else _hasPref = No;
                var straightClear = !SlotRoute.SegmentHitsBox(pos, goal, _boxC, _boxF, _boxU, padH);
                cap = SlotRoute.CapSpeed(cap, SlotRoute.InSafetyZone(pos, _boxC, _boxF, _boxU, padH, _cfg.MotherSafeMargin), straightClear, _cfg.MotherSafeSpeed);
            }
            var wp = RockDetour(pos, flyGoal);
            cap = Min(LookCap(Min(cap, _cfg.SpeedLimit)), _cfg.SpeedLimit);
            var wm = _ctl.WorldMatrix;
            var vel = _ctl.Lv();
            var want = ComputeApproachVelocity(pos, wp, goalVel, cap, _brake, 0.85);
            if (want.LengthSquared() > _cfg.SpeedLimit * _cfg.SpeedLimit) want = Vector3D.Normalize(want) * _cfg.SpeedLimit;
            _ctl.DampOn();
            ApplyVelocityControl(_thrs, wm, _mass, vel, want, _ctl.GetNaturalGravity(), _axis, 1.2, 1.0, 0.0);
            var to = wp - pos;
            if (to.LengthSquared() > 200 * 200)
            {
                double fe, re;
                ApplyGyroAlignment(_gyrs, wm, Vector3D.Normalize(to), wm.Up, No, 2.2, 18.0, _ctl.Av(), out fe, out re);
            }
            else ClearGyroOverrides(_gyrs);
            _ovr = Yes;
        }

        // Fibonacci sphere slot direction: world-fixed frame around the carrier's patrol pole (her travel direction,
        // re-tilted only after a ~30 degree heading change held for 5 s); slot 0 sits nearest the pole.
        Vector3D SlotDir()
        {
            var n = Max(1, _slots);
            var i = Math.Max(0, Math.Min(n - 1, _slot));
            var z = 1 - (2.0 * i + 1) / n;
            var r = Sqrt(Max(0, 1 - z * z));
            var phi = i * 2.39996322972865;
            var u = Crs(_pole, VUp);
            if (u.LengthSquared() < 1e-4) u = Crs(_pole, Vector3D.Right);
            u = Nrm(u);
            var w = Crs(_pole, u);
            return _pole * z + (u * Math.Cos(phi) + w * Math.Sin(phi)) * r;
        }
    }
}
