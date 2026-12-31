using System.Collections.Generic;
using Sandbox.ModAPI.Ingame;
using Sandbox.ModAPI.Interfaces;
using SpaceEngineers.Game.ModAPI.Ingame;
using VRage.Game;
using VRage.Game.ModAPI.Ingame;
using VRageMath;

namespace IngameScript
{
    partial class Program
    {
        // This ship's blocks (own construct only; never the carrier's while docked).
        IMyShipController _ctl;
        IMyOffensiveCombatBlock _combat;
        IMyFlightMovementBlock _fai;
        readonly List<IMyShipController> _ctls = new List<IMyShipController>();
        readonly List<IMyThrust> _thrs = new List<IMyThrust>();
        readonly List<IMyGyro> _gyrs = new List<IMyGyro>();
        readonly List<IMyBatteryBlock> _bats = new List<IMyBatteryBlock>();
        readonly List<IMyGasTank> _tanks = new List<IMyGasTank>();
        readonly List<IMyUserControllableGun> _guns = new List<IMyUserControllableGun>();
        readonly List<IMyTurretControlBlock> _ctcs = new List<IMyTurretControlBlock>();
        readonly List<IMyCameraBlock> _cams = new List<IMyCameraBlock>();
        readonly List<IMyOffensiveCombatBlock> _cbs = new List<IMyOffensiveCombatBlock>();
        readonly List<IMyFlightMovementBlock> _fbs = new List<IMyFlightMovementBlock>();
        readonly double[] _axis = new double[6];
        double _radius = 10, _mass = 1000, _brake = 2;
        bool _hullReal;
        int _scanAt;

        bool Mine(IMyTerminalBlock b) { return b.IsSameConstructAs(Me); }

        void ScanBlocks()
        {
            _scanAt = _tick + 600;
            GridTerminalSystem.GetBlocksOfType(_ctls, b => Mine(b) && b.CanControlShip);
            _ctl = null;
            foreach (var c in _ctls) if (c is IMyRemoteControl && c.IsFunctional) { _ctl = c; break; }
            if (_ctl == null && _ctls.Count > 0) _ctl = _ctls[0];
            GridTerminalSystem.GetBlocksOfType(_thrs, b => Mine(b));
            GridTerminalSystem.GetBlocksOfType(_gyrs, b => Mine(b));
            GridTerminalSystem.GetBlocksOfType(_bats, b => Mine(b));
            GridTerminalSystem.GetBlocksOfType(_tanks, b => Mine(b) && b.BlockDefinition.SubtypeId.Contains("Hydrogen"));
            GridTerminalSystem.GetBlocksOfType(_guns, b => Mine(b));
            GridTerminalSystem.GetBlocksOfType(_ctcs, b => Mine(b));
            GridTerminalSystem.GetBlocksOfType(_cbs, b => Mine(b));
            GridTerminalSystem.GetBlocksOfType(_fbs, b => Mine(b));
            _combat = _cbs.Count > 0 ? _cbs[0] : null;
            _fai = _fbs.Count > 0 ? _fbs[0] : null;
            var fw = _ctl != null ? _ctl.WorldMatrix.Forward : Vector3D.Forward;
            GridTerminalSystem.GetBlocksOfType(_cams, b => Mine(b) && b.CustomName.Has(_cfg.Camera) && Vector3D.Dot(b.WorldMatrix.Forward, fw) > 0.9);
            if (_ctl != null)
            {
                _mass = Max(1, _ctl.CalculateShipMass().PhysicalMass);
                SumThrustAxes(_thrs, _ctl.WorldMatrix, _axis);
                var a = DMax;
                for (var i = 0; i < 6; i++) a = Min(a, _axis[i] / _mass);
                _brake = Max(0.5, a);
            }
            if (!_hullReal)
            {
                Vector3D c, h;
                double r;
                _hullReal = GridGeom.Hull(GridTerminalSystem, Me.CubeGrid, Runtime, out c, out h, out r);
                if (!_hullReal) GridGeom.ConstructBox(GridTerminalSystem, Me.CubeGrid, Me.CubeGrid, out c, out h, out r);
                _radius = Max(2, r);
            }
            SetupAi();
        }

        // Grid AI (Offensive + Flight blocks): the Offensive block searches all the time (nearest enemy, enemies only);
        // the Flight block is switched on only while it has a lock inside the leash.
        void SetupAi()
        {
            if (_combat == null || _fai == null) return;
            if (!_combat.Enabled) _combat.Enabled = Yes;
            _combat.TargetPriority = OffensiveCombatTargetPriority.Closest;
            if (_combat.SearchEnemyComponent != null) _combat.SearchEnemyComponent.TargetingLockOptions = MyGridTargetingRelationFiltering.Enemy;
            if (!_combat.GetValueBool("ActivateBehavior")) _combat.SetValueBool("ActivateBehavior", Yes);
            _fai.CollisionAvoidance = Yes;
        }

        bool _faiOn = Yes;

        void FlightAi(bool on)
        {
            if (_fai == null || _faiOn == on) return;
            _faiOn = on;
            if (on) _fai.Enabled = Yes;
            _fai.SetValueBool("ActivateBehavior", on);
            if (!on) _fai.Enabled = No;
        }

        bool AiDrone() { return _combat != null && _fai != null && _combat.IsFunctional && _fai.IsFunctional; }

        // The Offensive block's lock (not on this ship or the carrier).
        long AiLock()
        {
            if (!AiDrone() || _combat.SearchEnemyComponent == null) return 0;
            var id = _combat.SearchEnemyComponent.FoundEnemyId;
            if (!id.HasValue || id.Value == 0 || id.Value == Me.CubeGrid.EntityId || id.Value == _mGrid) return 0;
            return id.Value;
        }
    }
}
