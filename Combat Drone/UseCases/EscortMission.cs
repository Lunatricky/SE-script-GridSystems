using Sandbox.ModAPI.Ingame;
using VRageMath;

namespace IngameScript
{
    partial class Program
    {
        // Escort v1 (plan section H). Order each run:
        //   Dock Pilot holds the ship -> Docking (watchdog in DockHandoff).
        //   fuel or ammo under the limit, or the carrier's recall -> dock through Dock Pilot (retried every 30 s).
        //   unbound -> brake and wait for a carrier call; carrier silent LostSec (or not heard since a reload) -> fly to her last known position (own slot
        //   offset) and stop there.
        //   AI drone with its own lock inside the leash -> Engage: the Flight block flies, our overrides off.
        //   AI drone with a target (own turret, shared, other escort) inside the leash -> Intercept toward it (inside the
        //   leash) until the Offensive block locks.
        //   otherwise (turret-only drones always) -> Patrol: Fibonacci slot PatrolDist out, coast inside the dead band.
        bool _onStation;

        void TickMission()
        {
            if (_tick >= _scanAt) ScanBlocks();
            if (_tick >= _supAt) { _supAt = _tick + 60; ReadSupply(); ScanOwnTargets(); BuildStatus(); }
            else if (_dt > 0) ScanOwnTargets();
            var fly = No;
            if (_handed) { _ms = MsDocking; }
            else if (_ctl == null || _ctl.Closed) { _ms = MsNoCtl; FlightAi(No); }
            else fly = Mission();
            if (!fly) LookOff();
            else if (_dt > 0) TickLook(_dt);
            TickSend();
            Runtime.UpdateFrequency = fly || _tx.HasActive ? UpdateFrequency.Update1 : UpdateFrequency.Update10;
        }

        // Returns true while our own flight (overrides) is active.
        bool Mission()
        {
            var pos = _ctl.GetPosition();
            _waitBox = No;
            var low = _fuel < _cfg.FuelPct || (_hasAmmo && _ammo < _cfg.AmmoPct);
            if ((low || _recall) && _mPb != 0 && _tick >= _dockRetryAt) { GoDock(); return No; }
            if (_mPb == 0 || (!_hasM && _lastKnown.LengthSquared() < 1))
            {
                _ms = MsUnbound;
                FlightAi(No);
                Brake();
                return No;
            }
            if (!_hasM || _tick - _mSeen > _cfg.LostSec * 60)
            {
                _ms = MsLost;
                FlightAi(No);
                var goal = _lastKnown + SlotDir() * _cfg.PatrolDist;
                if (Dist(goal, pos) < _cfg.DeadBand) { Brake(); return No; }
                if (HoldForBox(pos, _lastKnown)) return No;
                _boxC = _lastKnown;
                _slotLeg = Yes;
                FlyTo(goal, _mVel, _cfg.SpeedLimit);
                _slotLeg = No;
                return Yes;
            }
            var mp = _mPos + _mVel * ((_tick - _mSeen) / 60.0);
            _boxC = mp;
            var inLeash = InLeash(pos, mp);
            if (AiDrone())
            {
                SetupAi();
                var lockId = AiLock();
                var lockOk = No;
                if (lockId != 0 && inLeash)
                {
                    lockOk = Yes;
                    for (var i = 0; i < _tg.Count; i++) if (_tg[i].Id == lockId && !InLeash(TgtPos(i), mp)) lockOk = No;
                }
                if (lockOk)
                {
                    _ms = MsEngage;
                    _coast = No;
                    ReleaseFlight();
                    _ctl.DampOn();
                    FlightAi(Yes);
                    return No;
                }
                FlightAi(No);
                var ti = PickTarget(pos, mp);
                if (ti >= 0 && inLeash)
                {
                    _ms = MsIntercept;
                    _coast = No;
                    var aim = TgtPos(ti);
                    FlyTo(aim - Nrm(aim - pos) * 300, _tg[ti].Vel, _cfg.SpeedLimit);
                    return Yes;
                }
            }
            _ms = MsPatrol;
            return Patrol(mp, pos);
        }

        bool Patrol(Vector3D mp, Vector3D pos)
        {
            var slot = mp + SlotDir() * _cfg.PatrolDist;
            var e = Dist(slot, pos);
            var r = (_ctl.Lv() - _mVel).Length();
            if (_coast) { if (e > _cfg.DeadBand * 2 || r > 2) _coast = No; }
            else if (e < _cfg.DeadBand && r < 0.5) _coast = Yes;
            _onStation = _coast;
            if (_coast) { Coast(); return No; }
            if (HoldForBox(pos, mp)) return No;
            _slotLeg = Yes;
            FlyTo(slot, _mVel, _cfg.PatrolSpeed);
            _slotLeg = No;
            return Yes;
        }

        bool HoldForBox(Vector3D pos, Vector3D center)
        {
            // After launch Storage has last known position but not _mRad. Unknown radius uses 250 m so the hover still holds.
            var rad = _mRad > 0 ? _mRad : 250;
            var hold = SlotRoute.ShouldHold(_hasBox, Dist(pos, center), rad, SlotRoute.DroneRadius(_bh), _cfg.MotherSafeMargin);
            _waitBox = hold;
            if (!hold) return No;
            FlightAi(No);
            Brake();
            return Yes;
        }
    }
}
