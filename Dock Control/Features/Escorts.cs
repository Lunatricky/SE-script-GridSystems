using System.Collections.Generic;
using VRageMath;

namespace IngameScript
{
    partial class Program
    {
        // Escorts (Combat Drone) bound to this carrier: they broadcast ESTA with this PB's id; we send each one MSTA once a
        // second (her box centre, velocity, radius, the patrol pole, its slot, the mode, and her box forward/up/half-extents). Slots = order of the escorts'
        // grid EntityIds. The pole is world-fixed and re-tilts to her travel direction only after a ~30 degree heading
        // change held for 5 s (at least 5 m/s), so small course changes do not move the slots.
        // Commands: "call" (unbound escorts bind), "recall [name]" (dock), "patrol [name]" (back to patrol).
        sealed class Escort
        {
            public long Pb, Grid;
            public string Name = "", Intent = "";
            public int Seen;
            public double Fuel, Ammo;
            public bool Recall;
        }

        readonly List<Escort> _esc = new List<Escort>();
        readonly List<long> _escIds = new List<long>();
        Vector3D _pole;
        int _poleOffSince = -1, _mstaAt;

        Escort FindEscort(long pb)
        {
            foreach (var e in _esc) if (e.Pb == pb) return e;
            return null;
        }

        Escort FindEscortGrid(long grid)
        {
            if (grid == 0) return null;
            foreach (var e in _esc) if (e.Grid == grid) return e;
            return null;
        }

        void OnEscortStatus(long src, string[] p)
        {
            if (DockMsg.L(p, 3) != Me.EntityId) return;
            var e = FindEscort(src);
            if (e == null) e = FindEscortGrid(DockMsg.L(p, 4));
            if (e == null) { e = new Escort { Pb = src }; _esc.Add(e); _mstaAt = 0; _echoAt = 0; }
            else e.Pb = src;
            e.Grid = DockMsg.L(p, 4);
            e.Name = p[5];
            if (e.Intent != p[6]) _echoAt = 0;
            e.Intent = p[6];
            e.Fuel = DockMsg.D(p, 13);
            e.Ammo = DockMsg.D(p, 14);
            e.Seen = _tick;
        }

        void CmdCall()
        {
            var sb = DockMsg.Start(EscMsg.Call, _tx.NextSeq());
            DockMsg.Add(sb, Me.CubeGrid.EntityId);
            _tx.EnqueueBroadcast("ECAL", _cfg.Tag, sb.ToString(), _cfg.TxTicks);
            _note = "Escort call sent";
        }

        int CmdEscorts(string who, bool recall)
        {
            var n = 0;
            foreach (var e in _esc) if (e.Name.Has(who)) { e.Recall = recall; n++; }
            _note = (recall ? "Recall: " : "Patrol: ") + n + " escort(s)";
            _mstaAt = 0;
            return n;
        }

        // A launched ship goes back to patrol (its recall flag is cleared).
        void EscortLaunched(long grid)
        {
            foreach (var e in _esc) if (e.Grid == grid) e.Recall = No;
        }

        void TickEscorts()
        {
            for (var i = _esc.Count - 1; i >= 0; i--) if (_tick - _esc[i].Seen > _cfg.ShipTimeout * 60) { _esc.RemoveAt(i); _echoAt = 0; }
            if (_esc.Count == 0) { _poleOffSince = -1; return; }
            TickPole();
            if (_tick < _mstaAt) return;
            _mstaAt = _tick + 60;
            MotherBox();
            _escIds.Clear();
            foreach (var e in _esc) _escIds.Add(e.Grid);
            _escIds.Sort();
            foreach (var e in _esc)
            {
                var sb = DockMsg.Start(EscMsg.Mother, _tx.NextSeq());
                DockMsg.Add(sb, Me.CubeGrid.EntityId);
                DockMsg.Add(sb, _boxC);
                DockMsg.Add(sb, MVel());
                DockMsg.Add(sb, _boxR);
                DockMsg.Add(sb, _pole);
                DockMsg.Add(sb, (long)_escIds.IndexOf(e.Grid));
                DockMsg.Add(sb, (long)_escIds.Count);
                DockMsg.Add(sb, e.Recall ? "R" : "P");
                DockMsg.Add(sb, _wm.Forward);
                DockMsg.Add(sb, _wm.Up);
                DockMsg.Add(sb, _boxH);
                _tx.EnqueueUnicast("M" + e.Pb, e.Pb, _cfg.Tag, sb.ToString(), _cfg.TxTicks);
            }
        }

        Vector3D MVel() { double a; return MotherVel(out a); }

        void TickPole()
        {
            var v = MVel();
            var spd = v.Length();
            if (_pole.LengthSquared() < 0.5) { _pole = spd > 5 ? v / spd : _wm.Up; return; }
            if (spd < 5 || Vector3D.Dot(v / spd, _pole) > 0.866) { _poleOffSince = -1; return; }
            if (_poleOffSince < 0) _poleOffSince = _tick;
            else if (_tick - _poleOffSince > 300) { _pole = v / spd; _poleOffSince = -1; _mstaAt = 0; }
        }
    }
}
