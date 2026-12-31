using System.Collections.Generic;
using Sandbox.ModAPI.Ingame;
using Sandbox.ModAPI.Interfaces;
using SpaceEngineers.Game.ModAPI.Ingame;
using VRageMath;

namespace IngameScript
{
    partial class Program
    {
        // Targets: own locks (turrets, custom turret controllers, the Offensive block via the Flight block's waypoint) and
        // shared ones (other escorts' EENY, the carrier's target broadcasts; id 0 = one shared slot). Never this ship or the
        // carrier. Kept 5 s (10 s without velocity). Pick = nearest to this ship whose position is inside the leash.
        struct Tgt
        {
            public long Id;
            public Vector3D Pos, Vel;
            public int Seen;
            public bool Own;
        }

        readonly List<Tgt> _tg = new List<Tgt>();

        void NoteTarget(long id, Vector3D pos, Vector3D vel, bool own)
        {
            if ((id != 0 && (id == Me.CubeGrid.EntityId || id == _mGrid)) || pos.LengthSquared() < 1) return;
            var t = new Tgt { Id = id, Pos = pos, Vel = vel, Seen = _tick, Own = own };
            for (var i = 0; i < _tg.Count; i++)
            {
                if (_tg[i].Id != id) continue;
                if (!own && _tg[i].Own && _tick - _tg[i].Seen < 60) return;
                _tg[i] = t;
                return;
            }
            if (_tg.Count >= 16) _tg.RemoveAt(0);
            _tg.Add(t);
        }

        void ScanOwnTargets()
        {
            for (var i = _tg.Count - 1; i >= 0; i--)
                if (_tick - _tg[i].Seen > (_tg[i].Vel.LengthSquared() > 0 ? 300 : 600)) _tg.RemoveAt(i);
            foreach (var g in _guns)
            {
                var tu = g as IMyLargeTurretBase;
                if (tu == null || !tu.IsWorking || !tu.HasTarget) continue;
                var e = tu.GetTargetedEntity();
                if (!e.IsEmpty()) NoteTarget(e.EntityId, e.Position, e.Velocity, Yes);
            }
            foreach (var c in _ctcs)
            {
                if (!c.IsWorking || !c.HasTarget) continue;
                var e = c.GetTargetedEntity();
                if (!e.IsEmpty()) NoteTarget(e.EntityId, e.Position, e.Velocity, Yes);
            }
            var id = AiLock();
            if (id != 0 && _fai != null && _faiOn)
            {
                var wp = _fai.CurrentWaypoint;
                if (wp != null && wp.Matrix.Translation != Vector3D.Zero) NoteTarget(id, wp.Matrix.Translation, Zero, Yes);
            }
        }

        bool InLeash(Vector3D p, Vector3D mp) { return Vector3D.DistanceSquared(p, mp) <= _cfg.Leash * _cfg.Leash; }

        int PickTarget(Vector3D pos, Vector3D mp)
        {
            var best = -1;
            var bd = DMax;
            for (var i = 0; i < _tg.Count; i++)
            {
                var p = TgtPos(i);
                if (!InLeash(p, mp)) continue;
                var d = Vector3D.DistanceSquared(p, pos);
                if (d < bd) { bd = d; best = i; }
            }
            return best;
        }

        int OwnNearest()
        {
            var best = -1;
            var bd = DMax;
            var pos = _ctl != null ? _ctl.GetPosition() : Me.GetPosition();
            for (var i = 0; i < _tg.Count; i++)
            {
                if (!_tg[i].Own || _tg[i].Id == 0 || _tick - _tg[i].Seen > 60) continue;
                var d = Vector3D.DistanceSquared(_tg[i].Pos, pos);
                if (d < bd) { bd = d; best = i; }
            }
            return best;
        }

        Vector3D TgtPos(int i) { return _tg[i].Pos + _tg[i].Vel * ((_tick - _tg[i].Seen) / 60.0); }
    }
}
