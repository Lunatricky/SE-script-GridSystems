using System;
using Sandbox.ModAPI.Ingame;
using VRageMath;

namespace IngameScript
{
    partial class Program
    {
        // IGC: broadcast listener for the first request of an unbound Dock Pilot and the escorts' fleet status (ESTA, kept only
        // when it names this PB); everything else is unicast.
        IMyBroadcastListener _bl;
        readonly IgcDedup _dedup = new IgcDedup(64);

        void Listen()
        {
            _bl = IGC.RegisterBroadcastListener(_cfg.Tag);
            _bl.SetMessageCallback("igc");
            IGC.UnicastListener.SetMessageCallback("igc");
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
                if (d != null && m.Tag == _cfg.Tag) OnMsg(m.Source, d, Yes);
            }
        }

        void OnMsg(long src, string d, bool uni)
        {
            var p = d.Split(FleetMsg.Sep);
            if (p.Length < 4 || _dedup.IsDuplicate(src, p[0], FleetMsg.Seq(p))) return;
            if (FleetMsg.Is(p, EscMsg.Status, EscMsg.StatusFields)) { OnEscortStatus(src, p); return; }
            if (FleetMsg.Is(p, DockMsg.Req, 6))
            {
                var s = GetShipMsg(src, DockMsg.L(p, 3));
                s.Grid = DockMsg.L(p, 3);
                s.Radius = Clamp(DockMsg.D(p, 4), 1, 200);
                s.Name = p[5];
                if (p.Length >= 12) { s.CH = DockMsg.V(p, 6); s.KH = DockMsg.V(p, 9); }
                s.Seen = _tick;
                if (uni) s.Bound = Yes;
                if (s.State < DockMsg.StRequest || s.State > DockMsg.StFinal) s.State = DockMsg.StRequest;
                s.LastGrant = -99999;
                if (!s.Bound) SendGrant(s);
                _echoAt = 0;
            }
            else if (uni && FleetMsg.Is(p, DockMsg.Status, 13))
            {
                var s = GetShipMsg(src, DockMsg.L(p, 11));
                var st = (int)DockMsg.D(p, 3);
                if (s.State != st) _echoAt = 0;
                s.State = st;
                s.Pos = DockMsg.V(p, 4);
                s.Vel = DockMsg.V(p, 7);
                s.Radius = Clamp(DockMsg.D(p, 10), 1, 200);
                s.Grid = DockMsg.L(p, 11);
                s.Name = p[12];
                if (p.Length >= 25) { s.CH = DockMsg.V(p, 13); s.KH = DockMsg.V(p, 16); s.Fw = DockMsg.V(p, 19); s.Up = DockMsg.V(p, 22); }
                s.Seen = _tick;
                if (!s.Bound) { s.Bound = Yes; s.LastGrant = -99999; }
            }
            else if (uni && FleetMsg.Is(p, DockMsg.Release, 4))
            {
                var s = FindShip(src);
                if (s == null) return;
                s.Seen = _tick;
                s.Cleared = No;
                s.Queue = -1;
                s.BestDist = -1;
                if (p[3] == "D") s.State = DockMsg.StDocked;
                else if (p[3] == "B") { s.State = DockMsg.StIdle; s.Launching = No; s.DeferGrant = Yes; s.DeferAt = _tick; s.Queue = _tick; }
                else { s.State = DockMsg.StIdle; s.Launching = No; }
                _echoAt = 0;
            }
        }

        // Box-local face direction (X right, Y up, Z forward) least aligned with any connector's approach lane.
        Vector3D SpotDir()
        {
            var best = new Vector3D(0, 1, 0);
            var bestScore = 2.0;
            for (var i = 0; i < 6; i++)
            {
                var sg = i % 2 == 0 ? 1 : -1;
                var l = i < 2 ? new Vector3D(0, sg, 0) : (i < 4 ? new Vector3D(sg, 0, 0) : new Vector3D(0, 0, sg));
                var w = _wm.Right * l.X + _wm.Up * l.Y + _wm.Forward * l.Z;
                var score = -1.0;
                foreach (var c in _conns) if (!c.Cls()) score = Math.Max(score, Dot(w, Approach(c, null)));
                if (score < bestScore - 0.01) { bestScore = score; best = l; }
            }
            return best;
        }

        static double Clamp(double v, double lo, double hi) { return v < lo ? lo : (v > hi ? hi : v); }

        // Grant / offer: connector and slot. Waiting spots sit off the hull face that no connector lane points along
        // (Up first on a tie), spaced sideways by the largest hull radius.
        void SendGrant(Ship s)
        {
            var conn = s.Bound && s.Cleared ? s.Conn : 0;
            var slot = s.Bound ? s.Slot : -1;
            var spot = Vector3D.Zero;
            if (slot > 0)
            {
                MotherBox();
                // Waiting ships hold her forward/up, so their controller-frame half-sizes line up with her box axes:
                // spacing uses the largest half along the sideways axis, the distance off the face the half along it.
                var d = SpotDir();
                var lat = d.Y != 0 || d.Z != 0 ? new Vector3D(1, 0, 0) : new Vector3D(0, 0, 1);
                var maxLat = 0.0;
                foreach (var o in _ships) maxLat = Math.Max(maxLat, lat.X != 0 ? KH(o).X : KH(o).Z);
                var k = (slot + 1) / 2 * (slot % 2 == 1 ? 1 : -1) * (2 * maxLat + 5);
                var kh = KH(s);
                var offFace = d.Y != 0 ? kh.Y : (d.X != 0 ? kh.X : kh.Z);
                var along = Math.Abs(d.X) * _boxH.X + Math.Abs(d.Y) * _boxH.Y + Math.Abs(d.Z) * _boxH.Z;
                spot = d * (along + offFace + _cfg.Hover) + lat * k;
            }
            var sb = DockMsg.Start(DockMsg.Grant, _tx.NextSeq());
            DockMsg.Add(sb, conn);
            DockMsg.Add(sb, (long)slot);
            DockMsg.Add(sb, spot);
            _tx.EnqueueUnicast("G" + s.Pb, s.Pb, _cfg.Tag, sb.ToString(), _cfg.TxTicks);
            s.SentConn = conn;
            s.SentSlot = slot;
            s.LastGrant = _tick;
        }
    }
}
