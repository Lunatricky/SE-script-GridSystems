using System;
using Sandbox.ModAPI.Ingame;
using VRage;
using VRageMath;

namespace IngameScript
{
    partial class Program
    {
        // IGC. Binding: "launched <Dock Control PB id>" from Dock Pilot, or the first carrier call (ECAL) heard while unbound.
        // Bound: only that Dock Control's MSTA unicasts are read. Open: fleet status (ESTA, carries the carrier's PB id so
        // only that carrier keeps it) and enemy reports (EENY); the carrier's MotherShip/TargetControl target broadcasts on
        // TargetTag (SALVO|TGT, GPS, homing tuple) are read as shared targets.
        const string HomingTag = "IGC_MSL_HOM_MSG";
        IMyBroadcastListener _bl, _msl, _hom;
        readonly IgcDedup _dedup = new IgcDedup(64);
        long _mPb, _mGrid;
        Vector3D _mPos, _mVel, _pole = Vector3D.Up, _lastKnown, _boxC, _boxF = Vector3D.Forward, _boxU = Vector3D.Up, _boxH, _prefL;
        double _mRad;
        int _slot, _slots = 1, _mSeen = -99999, _staAt, _enyAt;
        bool _hasM, _recall, _hasBox, _hasPref, _slotLeg, _slotDetour, _waitBox, _pilotDocking;

        void Listen()
        {
            _bl = IGC.RegisterBroadcastListener(_cfg.Tag);
            _bl.SetMessageCallback("igc");
            IGC.UnicastListener.SetMessageCallback("igc");
            if (_cfg.TargetTag.Length > 0)
            {
                _msl = IGC.RegisterBroadcastListener(_cfg.TargetTag);
                _hom = IGC.RegisterBroadcastListener(HomingTag);
            }
        }

        void Bind(long pb, long grid)
        {
            if (pb == 0 || pb == _mPb) return;
            _mPb = pb;
            _mGrid = grid;
            _hasM = No;
            _hasBox = No;
            _hasPref = No;
            _recall = No;
            _staAt = 0;
            Note("Bound to carrier " + pb);
        }

        void ReadIgc()
        {
            while (_bl.HasPendingMessage)
            {
                var m = _bl.AcceptMessage();
                var d = m.Data as string;
                if (d != null) OnMsg(m.Source, d, No);
            }
            var u = IGC.UnicastListener;
            while (u.HasPendingMessage)
            {
                var m = u.AcceptMessage();
                var d = m.Data as string;
                if (d == null) continue;
                if (m.Tag == DockMsg.PilotTag)
                {
                    var hp = d.Split(FleetMsg.Sep);
                    if ((_pilot == null || m.Source == _pilot.EntityId) && FleetMsg.Is(hp, DockMsg.Heart, 4))
                    {
                        PilotHeard();
                        var pst = (int)DockMsg.D(hp, 3);
                        _pilotDocking = pst >= DockMsg.StRequest && pst <= DockMsg.StFinal;
                    }
                }
                else if (m.Tag == _cfg.Tag) OnMsg(m.Source, d, Yes);
            }
            if (_msl == null) return;
            while (_msl.HasPendingMessage)
            {
                var d = _msl.AcceptMessage().Data as string;
                if (d == null) continue;
                var p = d.Split('|');
                if (p[0] == "SALVO" && p.Length >= 5 && p[1] == "TGT") NoteTarget(0, DockMsg.V(p, 2), p.Length >= 8 ? DockMsg.V(p, 5) : Zero, No);
                else if (p[0] == "GPS" && p.Length >= 4) NoteTarget(0, DockMsg.V(p, 1), Zero, No);
            }
            while (_hom.HasPendingMessage)
            {
                var o = _hom.AcceptMessage().Data;
                if (!(o is MyTuple<Matrix3x3, Matrix3x3, float, long, long>)) continue;
                var h = (MyTuple<Matrix3x3, Matrix3x3, float, long, long>)o;
                NoteTarget(0, h.Item1.Col1, h.Item1.Col2, No);
            }
        }

        void OnMsg(long src, string d, bool uni)
        {
            var p = d.Split(FleetMsg.Sep);
            if (p.Length < 4 || _dedup.IsDuplicate(src, p[0], FleetMsg.Seq(p))) return;
            if (!uni && FleetMsg.Is(p, EscMsg.Call, 4)) { if (_mPb == 0) Bind(src, DockMsg.L(p, 3)); }
            else if (uni && src == _mPb && FleetMsg.Is(p, EscMsg.Mother, EscMsg.MotherFields))
            {
                long grid;
                Vector3D pos, vel, pole, boxF, boxU, boxH;
                double rad;
                int slot, slots;
                bool recall, hasBox;
                MotherRead.Read(p, out grid, out pos, out vel, out rad, out pole, out slot, out slots, out recall, out hasBox, out boxF, out boxU, out boxH);
                _mGrid = grid;
                _mPos = pos;
                _mVel = vel;
                _mRad = rad;
                if (pole.LengthSquared() > 0.5) _pole = Vector3D.Normalize(pole);
                _slot = slot;
                _slots = Max(1, slots);
                _recall = recall;
                _hasBox = hasBox;
                if (hasBox) { _boxF = boxF; _boxU = boxU; _boxH = boxH; }
                _mSeen = _tick;
                _lastKnown = _mPos;
                _hasM = Yes;
            }
            else if (!uni && FleetMsg.Is(p, EscMsg.Enemy, EscMsg.EnemyFields)) NoteTarget(DockMsg.L(p, 3), DockMsg.V(p, 4), DockMsg.V(p, 7), No);
        }

        // Fleet status at a low rate, and an enemy report once a second while this ship has its own lock.
        void TickSend()
        {
            if (_tick >= _staAt && _ctl != null)
            {
                _staAt = _tick + (int)(_cfg.StatusSec * 60);
                var sb = DockMsg.Start(EscMsg.Status, _tx.NextSeq());
                DockMsg.Add(sb, _mPb);
                DockMsg.Add(sb, Me.CubeGrid.EntityId);
                DockMsg.Add(sb, Me.CubeGrid.CustomName);
                DockMsg.Add(sb, MsName());
                DockMsg.Add(sb, _ctl.GetPosition());
                DockMsg.Add(sb, _ctl.Lv());
                DockMsg.Add(sb, Math.Round(_fuel));
                DockMsg.Add(sb, Math.Round(_ammo));
                _tx.EnqueueBroadcast("S", _cfg.Tag, sb.ToString(), _cfg.TxTicks);
            }
            if (_tick >= _enyAt)
            {
                var i = OwnNearest();
                if (i >= 0)
                {
                    _enyAt = _tick + 60;
                    var t = _tg[i];
                    var sb = DockMsg.Start(EscMsg.Enemy, _tx.NextSeq());
                    DockMsg.Add(sb, t.Id);
                    DockMsg.Add(sb, t.Pos);
                    DockMsg.Add(sb, t.Vel);
                    _tx.EnqueueBroadcast("E", _cfg.Tag, sb.ToString(), _cfg.TxTicks);
                }
            }
            _tx.Tick(IGC);
        }
    }
}
