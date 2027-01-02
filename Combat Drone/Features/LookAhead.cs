using System;
using System.Collections.Generic;
using Sandbox.ModAPI.Ingame;
using VRageMath;

namespace IngameScript
{
    partial class Program
    {
        // Asteroid look-ahead (plan B.11) with forward cameras, one raycast per tick at most:
        //   straight path (heading steady within 3 degrees): long scans at ScanRange on a rotating golden-angle cone
        //   (our hull's half-size along each ray's offset + 10 m, widening 1 % with distance); a miss confirms the path clear to that distance;
        //   curving path: short fanned scans (200-800 m, 4 directions); every 5th ray is a hull-edge ray (hull half-size ring, 600 m).
        // The confirmed clear distance shrinks as we fly. A hit voxel is kept as a rock (its bounding box, avoided whole);
        // a hit grid only shortens the clear distance. Speed is capped (safety net) only when the clear distance is shorter
        // than the stopping distance + 50 m, i.e. the scans fell behind. Camera charge capped just above ScanRange.
        struct Rock
        {
            public long Id;
            public Vector3D C;
            public double R;
        }

        readonly List<Rock> _rocks = new List<Rock>();
        readonly CappedLidar _lid = new CappedLidar();
        Vector3D _lastDir;
        double _clear;
        int _k;
        bool _looking;

        void LookOff()
        {
            if (!_looking) return;
            _looking = No;
            foreach (var c in _cams) _lid.Off(c);
        }

        void TickLook(int dt)
        {
            if (_cams.Count == 0) return;
            _looking = Yes;
            _lid.Cap = _cfg.ScanRange + 200;
            foreach (var c in _cams) _lid.Tick(c);
            var pos = _ctl.GetPosition();
            var v = _ctl.Lv();
            var spd = v.Length();
            _clear = Max(0, _clear - spd * dt / 60.0);
            for (var i = _rocks.Count - 1; i >= 0; i--) if (Dist(_rocks[i].C, pos) - _rocks[i].R > _cfg.ScanRange * 2) _rocks.RemoveAt(i);
            if (spd < 3) return;
            var dir = v / spd;
            var straight = Dot(dir, _lastDir) > 0.9986;
            _lastDir = dir;
            var u = Nrm(Crs(dir, Math.Abs(dir.Y) < 0.9 ? VUp : Vector3D.Right));
            var w = Crs(dir, u);
            _k++;
            double d;
            Vector3D off;
            if (_k % 5 == 0) { d = 600; off = u * Math.Cos(_k) + w * Math.Sin(_k); off *= Half(off) + 10; }
            else if (straight)
            {
                d = _cfg.ScanRange;
                var th = _k * 2.39996322972865;
                off = u * Math.Cos(th) + w * Math.Sin(th);
                off *= (Half(off) + 10 + d * 0.01) * Sqrt(((_k % 13) + 0.5) / 13.0);
            }
            else
            {
                d = Max(200, Min(800, spd * 6));
                var th = (_k % 4) * Math.PI / 2;
                off = u * Math.Cos(th) + w * Math.Sin(th);
                off *= Half(off) + 10 + d * 0.17;
            }
            var pt = pos + dir * d + off;
            IMyCameraBlock cam = null;
            foreach (var c in _cams) if (c.IsWorking && c.CanScan(pt)) { cam = c; break; }
            if (cam == null) return;
            var hit = cam.Raycast(pt);
            if (SlotRoute.LookHitClear(hit.IsEmpty() ? 0 : hit.EntityId, Me.CubeGrid.EntityId, _mGrid, _slotDetour)) { _clear = Max(_clear, d); return; }
            var hp = hit.HitPosition.HasValue ? hit.HitPosition.Value : hit.Position;
            _clear = Min(_clear, Max(0, Dot(hp - pos, dir)));
            if (!IsVox(hit.Type)) return;
            var bb = hit.BoundingBox;
            var rk = new Rock { Id = hit.EntityId, C = bb.Center, R = bb.Size.Length() / 2 };
            for (var i = 0; i < _rocks.Count; i++) if (_rocks[i].Id == rk.Id) { _rocks[i] = rk; return; }
            if (_rocks.Count >= 8) _rocks.RemoveAt(0);
            _rocks.Add(rk);
            Note("Rock ahead " + Dot(hp - pos, dir).F0() + " m");
        }

        // Safety net only: cap to what we can stop within the confirmed clear distance when the scans fell behind.
        double LookCap(double cap)
        {
            if (_cams.Count == 0) return cap;
            var v = _ctl.Lv().Length();
            if (v * v / (2 * _brake) + 50 < _clear) return cap;
            return Min(cap, Max(10, Sqrt(2 * _brake * Max(0, _clear - 50))));
        }

        // The first known rock whose box sphere (+ hull + 30 m) the straight line to goal passes through: go round it.
        Vector3D RockDetour(Vector3D pos, Vector3D goal)
        {
            var seg = goal - pos;
            var len = seg.Length();
            if (len < 1) return goal;
            var dir = seg / len;
            foreach (var r in _rocks)
            {
                var rel = r.C - pos;
                var along = Dot(rel, dir);
                var pad = r.R + Half(rel) + 30;
                if (along < -pad || along > len + pad) continue;
                var perp = rel - dir * along;
                if (perp.Length() > pad) continue;
                if (rel.Length() < pad) return pos - Nrm(rel) * 100;
                var side = -perp;
                if (side.LengthSquared() < 1) side = Crs(dir, Math.Abs(dir.Y) < 0.9 ? VUp : Vector3D.Right);
                return r.C + Nrm(side) * (pad + 30);
            }
            return goal;
        }
    }
}
