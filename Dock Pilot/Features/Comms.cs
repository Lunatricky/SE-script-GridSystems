using Sandbox.ModAPI.Ingame;

namespace IngameScript
{
    partial class Program
    {
        // IGC with Dock Control. Unbound: DREQ is broadcast on the dock tag and the first offer binds; after that only
        // unicasts from that Dock Control are read (other carriers' offers are ignored). Every send repeats (RepeatIgcSender).
        readonly IgcDedup _dedup = new IgcDedup(64);

        void Listen()
        {
            IGC.UnicastListener.SetMessageCallback("igc");
        }

        void ReadIgc()
        {
            var u = IGC.UnicastListener;
            while (u.HasPendingMessage)
            {
                var m = u.AcceptMessage();
                var d = m.Data as string;
                if (d == null || m.Tag != _cfg.Tag) continue;
                var p = d.Split(FleetMsg.Sep);
                if (p.Length < 4 || _dedup.IsDuplicate(m.Source, p[0], FleetMsg.Seq(p))) continue;
                if (FleetMsg.Is(p, DockMsg.Grant, 8)) OnGrant(m.Source, p);
                else if (FleetMsg.Is(p, DockMsg.Beacon, 33)) OnBeacon(m.Source, p);
            }
        }

        void OnGrant(long src, string[] p)
        {
            if ((_dcId != 0 && src != _dcId) || _st < DockMsg.StRequest || _st > DockMsg.StFinal) return;
            var bind = _dcId == 0;
            _dcId = src;
            _lastGrant = _tick;
            var conn = DockMsg.L(p, 3);
            var slot = (int)DockMsg.D(p, 4);
            _spot = DockMsg.V(p, 5);
            if (slot < 0) { if (bind) SendStatus(); return; }
            if (conn != _conn)
            {
                _conn = conn;
                _hasBeacon = No;
                if (_st == DockMsg.StFinal) { _note = "Connector reassigned"; SetState(DockMsg.StApproach); }
            }
            _slot = slot;
            if (slot > 0) { if (_st != DockMsg.StWait) SetState(DockMsg.StWait); ResetProgress(); }
            else if (_st == DockMsg.StRequest || _st == DockMsg.StWait) { _transit = Yes; _avoid.Reset(); ResetProgress(); SetState(DockMsg.StApproach); }
        }

        void OnBeacon(long src, string[] p)
        {
            if (_dcId == 0 && _st == DockMsg.StLaunch) _dcId = src; // docked by hand: bind to the carrier launching us
            if (src != _dcId) return;
            var cid = DockMsg.L(p, 3);
            if (_st != DockMsg.StLaunch && _slot == 0 && _conn != 0 && cid != _conn) return;
            if (cid != _bcnConn) _hasBeacon = No;
            _bcnConn = cid;
            _motherGridId = DockMsg.L(p, 23);
            OnDockBeaconReceived(DockMsg.V(p, 4), DockMsg.V(p, 7), DockMsg.V(p, 10), DockMsg.V(p, 13), DockMsg.D(p, 16), (int)DockMsg.D(p, 17),
                Yes, DockMsg.V(p, 18), DockMsg.D(p, 21), DockMsg.D(p, 22), Yes, DockMsg.V(p, 24), DockMsg.V(p, 27), DockMsg.V(p, 30));
        }

        long GridId()
        {
            var conn = _blocks.DockConnector;
            var live = conn != null && !conn.Cls() ? conn.CubeGrid.EntityId : 0;
            var id = OverrideOwn.ReportGrid(live, Me.CubeGrid.EntityId, _gridId);
            if (live != 0) _gridId = live;
            return id;
        }

        void SendRequest()
        {
            _lastReq = _tick;
            // Bound carrier silent for 10 s: unbind and ask everyone on the tag again.
            if (_dcId != 0 && _tick - _lastGrant > 600 && _tick - _reqStart > 600) _dcId = 0;
            var sb = DockMsg.Start(DockMsg.Req, _tx.NextSeq());
            DockMsg.Add(sb, GridId());
            var ch = _blocks.ConnHalf();
            DockMsg.Add(sb, Max(ch.X, Max(ch.Y, ch.Z)));
            DockMsg.Add(sb, Me.CubeGrid.CustomName);
            DockMsg.Add(sb, ch);
            DockMsg.Add(sb, _blocks.CtrlHalf());
            if (_dcId == 0) _tx.EnqueueBroadcast("R", _cfg.Tag, sb.ToString(), _cfg.TxTicks);
            else _tx.EnqueueUnicast("R", _dcId, _cfg.Tag, sb.ToString(), _cfg.TxTicks);
        }

        // Status to Dock Control and heartbeat to the drone script (its watchdog takes the ship back if these stop).
        void SendStatus()
        {
            _lastSta = _tick;
            var ctrl = _blocks.Controller;
            var ok = ctrl != null && !ctrl.Cls();
            if (_dcId != 0)
            {
                var sb = DockMsg.Start(DockMsg.Status, _tx.NextSeq());
                DockMsg.Add(sb, (long)_st);
                DockMsg.Add(sb, ok ? ctrl.Pos() : Me.Pos());
                DockMsg.Add(sb, ok ? ctrl.Lv() : Zero);
                var ch = _blocks.ConnHalf();
                DockMsg.Add(sb, Max(ch.X, Max(ch.Y, ch.Z)));
                DockMsg.Add(sb, GridId());
                DockMsg.Add(sb, Me.CubeGrid.CustomName);
                DockMsg.Add(sb, ch);
                DockMsg.Add(sb, _blocks.CtrlHalf());
                DockMsg.Add(sb, ok ? ctrl.Wm().Forward : Zero);
                DockMsg.Add(sb, ok ? ctrl.Wm().Up : Zero);
                _tx.EnqueueUnicast("S", _dcId, _cfg.Tag, sb.ToString(), _cfg.TxTicks);
            }
            var drone = _blocks.Drone;
            if (drone != null && !drone.Closed)
            {
                var hb = DockMsg.Start(DockMsg.Heart, _tx.NextSeq());
                DockMsg.Add(hb, (long)_st);
                _tx.EnqueueUnicast("H", drone.EntityId, DockMsg.PilotTag, hb.ToString(), _cfg.TxTicks);
            }
        }

        void SendRelease(string why)
        {
            if (_dcId == 0) return;
            var sb = DockMsg.Start(DockMsg.Release, _tx.NextSeq());
            DockMsg.Add(sb, why);
            _tx.EnqueueUnicast("L", _dcId, _cfg.Tag, sb.ToString(), _cfg.TxTicks);
        }
    }
}
