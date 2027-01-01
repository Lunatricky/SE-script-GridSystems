using System;
using Sandbox.ModAPI.Ingame;
using VRageMath;

namespace IngameScript
{
    partial class Program
    {
        // Broadcast listener follows ChannelTag after a Custom Data change.
        string _lsnTag;
        void Listen()
        {
            var t = _cfg.ChannelTag;
            if (t == _lsnTag) return;
            if (_lsnTag != null) IGC.DisableBroadcastListener(_bcastListener);
            _bcastListener = IGC.RegisterBroadcastListener(t);
            _bcastListener.SetMessageCallback(t);
            _lsnTag = t;
        }

        void ProcessIncomingIgc()
        {
            while (_bcastListener.HasPendingMessage)
            {
                var msg = _bcastListener.AcceptMessage();
                HandleIgcMessage(msg);
            }
            while (_unicastListener.HasPendingMessage)
            {
                var msg = _unicastListener.AcceptMessage();
                if (msg.Tag == _cfg.ChannelTag) HandleIgcMessage(msg);
            }
        }

        // False drops the message and the registry entry. Dock frames on other workers stay as they are.
        bool ClaimWorker(long sender, long gridId, long bound, int docked, out IMyShipConnector mine)
        {
            mine = _blocks.FindConstructConnector(gridId);
            var onMine = mine != null;
            var foreign = bound != 0 && bound != Me.EntityId;
            if ((foreign && !onMine) || (bound == 0 && docked != 0 && !onMine))
            {
                if (_registry.Remove(sender)) _displayDirty = true;
                return false;
            }
            return true;
        }

        void SendBind(long workerPbId, IMyShipConnector conn, long bound)
        {
            if (workerPbId == 0 || conn == null || conn.Cls() || bound == Me.EntityId) return;
            var seq = _tx.NextSeq();
            var payload = EncodeBind(seq, Me.EntityId, Me.Gid(), conn.EntityId);
            _tx.EnqueueUnicast("BND_" + workerPbId, workerPbId, _cfg.ChannelTag, payload, _cfg.TxTicks);
        }

        void HandleIgcMessage(MyIGCMessage msg)
        {
            var data = msg.Data as string;
            if (IsE(data)) return;
            var p = data.Split('|');
            if (p.Length < 3) return;

            var kind = p[0];
            int seq;
            if (!TryParseInt(p[1], out seq)) return;
            if (_dedup.IsDuplicate(msg.Source, kind, seq)) return;

            if (kind == MsgReg && p.Length >= 10)
            {
                long pbId, gridId, dockConnId;
                int st, batt, h2, drill;
                if (!TryParseLong(p[2], out pbId)) return;
                if (!TryParseLong(p[3], out gridId)) return;
                if (!TryParseLong(p[4], out dockConnId)) return;
                TryParseInt(p[5], out st);
                TryParseInt(p[6], out batt);
                TryParseInt(p[7], out h2);
                TryParseInt(p[8], out drill);
                long bound = 0;
                var docked = st == 1 ? 1 : 0;
                if (p.Length >= 16) TryParseLong(p[15], out bound);
                int dockFlag;
                if (p.Length >= 17 && TryParseInt(p[16], out dockFlag)) docked = dockFlag;
                IMyShipConnector mine;
                if (!ClaimWorker(msg.Source, gridId, bound, docked, out mine)) return;

                var w = _registry.GetOrAdd(msg.Source);
                w.WorkerPbId = msg.Source;
                w.WorkerGridId = gridId;
                var prevState = w.StateCode;
                w.StateCode = st;
                w.BattPct = batt;
                w.H2Pct = h2;
                w.DrillPct = drill;
                w.Name = p[9];
                w.LastSeenTick = _tick;
                if (p.Length >= 15)
                {
                    double sx, sy, hc, rad;
                    int hex;
                    if (TryParseDouble(p[10], out sx)
                        && TryParseDouble(p[11], out sy)
                        && TryParseInt(p[12], out hex)
                        && TryParseDouble(p[13], out hc)
                        && TryParseDouble(p[14], out rad))
                        NoteWorkerHead(w, sx, sy, hex, hc, rad);
                }
                if (p.Length >= 19)
                {
                    double hw, hh;
                    if (TryParseDouble(p[17], out hw) && hw > 0.5 && hw < 160.0) w.HullW = hw;
                    if (TryParseDouble(p[18], out hh) && hh > 0.5 && hh < 160.0) w.HullH = hh;
                }
                if (p.Length >= 25)
                {
                    double hl, hr, hd, hu, rs, cs;
                    if (TryParseDouble(p[19], out hl) && TryParseDouble(p[20], out hr)
                        && TryParseDouble(p[21], out hd) && TryParseDouble(p[22], out hu))
                    { w.HullLeft = hl; w.HullRight = hr; w.HullDown = hd; w.HullUp = hu; }
                    if (TryParseDouble(p[23], out rs)) w.RowShiftX = rs;
                    if (TryParseDouble(p[24], out cs)) w.ColShiftY = cs;
                }
                if (p.Length >= 34)
                {
                    double a0, a1, a2, a3, a4, a5, a6, a7, a8;
                    if (TryParseDouble(p[25], out a0) && TryParseDouble(p[26], out a1)
                        && TryParseDouble(p[27], out a2) && TryParseDouble(p[28], out a3)
                        && TryParseDouble(p[29], out a4) && TryParseDouble(p[30], out a5)
                        && TryParseDouble(p[31], out a6) && TryParseDouble(p[32], out a7)
                        && TryParseDouble(p[33], out a8))
                    {
                        w.InL = a0; w.InR = a1; w.InD = a2; w.InU = a3;
                        w.HullFwd = a4; w.HullBack = a5; w.WideF = a6; w.WideB = a7; w.Gap = a8;
                    }
                }
                _registry.Dedupe(w, _tick);

                var c = _blocks.FindConstructConnector(gridId);
                if (c != null)
                {
                    var changed = (w.MotherConnId != c.EntityId);
                    w.MotherConnId = c.EntityId;
                    if (CaptureMotherDockFrame(w, c)) changed = true;
                    if (changed) Save();
                    if (st == 1) w.WantsBeacon = false;
                }
                NoteHoverRelease(w, prevState);
                _displayDirty = true;
                SendBind(msg.Source, mine, bound);
                return;
            }

            if (kind == MsgAck && p.Length >= 5)
            {
                long gridId;
                int jobId, st;
                TryParseInt(p[2], out jobId);
                TryParseLong(p[3], out gridId);
                TryParseInt(p[4], out st);
                long bound = 0;
                if (p.Length >= 6) TryParseLong(p[5], out bound);
                var ackShadow = 0;
                var hasAckShadow = p.Length >= 7 && TryParseInt(p[6], out ackShadow);
                IMyShipConnector mine;
                if (!ClaimWorker(msg.Source, gridId, bound, 0, out mine)) return;

                var w = _registry.GetOrAdd(msg.Source);
                w.WorkerGridId = gridId;
                w.ActiveJobId = jobId;
                var prevState = w.StateCode;
                w.StateCode = st;
                if (hasAckShadow) w.ShadowPhase = ackShadow != 0;
                w.LastSeenTick = _tick;
                _registry.Dedupe(w, _tick);
                NoteHoverRelease(w, prevState);
                _displayDirty = true;
                SendBind(msg.Source, mine, bound);
                return;
            }

            if (kind == MsgStat && p.Length >= 10)
            {
                long gridId;
                int st, rtb, shaft, drill, batt, h2;
                double depth;
                TryParseLong(p[2], out gridId);
                TryParseInt(p[3], out st);
                TryParseInt(p[4], out rtb);
                TryParseInt(p[5], out shaft);
                TryParseDouble(p[6], out depth);
                TryParseInt(p[7], out drill);
                TryParseInt(p[8], out batt);
                TryParseInt(p[9], out h2);
                long bound = 0;
                var docked = st == 1 ? 1 : 0;
                if (p.Length >= 20) TryParseLong(p[19], out bound);
                int dockFlag;
                if (p.Length >= 21 && TryParseInt(p[20], out dockFlag)) docked = dockFlag;
                IMyShipConnector mine;
                if (!ClaimWorker(msg.Source, gridId, bound, docked, out mine)) return;

                var w = _registry.GetOrAdd(msg.Source);
                w.WorkerGridId = gridId;
                var prevState = w.StateCode;
                w.StateCode = st;
                int stShadow;
                if (p.Length >= 22 && TryParseInt(p[21], out stShadow)) w.ShadowPhase = stShadow != 0;
                w.RtbCode = rtb;
                w.ShaftIdx = shaft;
                w.DepthM = depth;
                double pd;
                if (p.Length >= 23 && TryParseDouble(p[22], out pd) && pd > -LimNone) { w.PlaneDepth = pd; w.PlaneTick = _tick; }
                w.DrillPct = drill;
                w.BattPct = batt;
                w.H2Pct = h2;
                w.LastSeenTick = _tick;
                _registry.Dedupe(w, _tick);

                if (p.Length >= 17)
                {
                    double px, py, pz, vx, vy, vz, wrad;
                    if (TryParseDouble(p[10], out px)
                        && TryParseDouble(p[11], out py)
                        && TryParseDouble(p[12], out pz)
                        && TryParseDouble(p[13], out vx)
                        && TryParseDouble(p[14], out vy)
                        && TryParseDouble(p[15], out vz)
                        && TryParseDouble(p[16], out wrad))
                    {
                        w.Pos = V3(px, py, pz);
                        w.Vel = V3(vx, vy, vz);
                        w.MinerRadius = wrad > 0.5 ? wrad : 5.0;
                        w.HasTelemetry = true;
                        w.TelemetryTick = _tick;
                    }
                    int wantDock;
                    if (p.Length >= 18 && TryParseInt(p[17], out wantDock))
                    {
                        w.WantsDock = wantDock != 0;
                        if (w.WantsDock && w.DockQueueTick < 0) w.DockQueueTick = _tick;
                        if (!w.WantsDock)
                        {
                            w.DockCleared = false;
                            w.DockQueueTick = -1;
                        }
                    }
                }

                if (p.Length >= 19)
                {
                    int oreMask;
                    if (TryParseInt(p[18], out oreMask) && oreMask > 0)
                    {
                        oreMask &= (1 << OreCount) - 1;
                        if (oreMask > 0)
                            NoteReportedOre(w, oreMask);
                    }
                }

                if (IsParkedState(st))
                {
                    w.WantsBeacon = false;
                    w.WantsDock = false;
                    w.DockCleared = false;
                    w.DockQueueTick = -1;
                }
                else if (IsShaftState(st))
                {
                    w.WantsDock = false;
                    w.DockCleared = false;
                    w.DockQueueTick = -1;
                }
                else if (IsDockingState(st))
                    w.WantsBeacon = true;

                NoteHoverRelease(w, prevState);
                _displayDirty = true;
                SendBind(msg.Source, mine, bound);
                return;
            }

            if (kind == MsgResult && p.Length >= 10)
            {
                int jobId, idx, q, r, expand;
                double oreStart, oreEnd, safe;
                if (!TryParseInt(p[2], out jobId)) return;
                if (!TryParseInt(p[3], out idx)) return;
                if (!TryParseInt(p[4], out q)) return;
                if (!TryParseInt(p[5], out r)) return;
                if (!TryParseInt(p[6], out expand)) return;
                if (!TryParseDouble(p[7], out oreStart)) return;
                if (!TryParseDouble(p[8], out oreEnd)) return;
                if (!TryParseDouble(p[9], out safe)) return;
                long bound = 0;
                if (p.Length >= 11) TryParseLong(p[10], out bound);
                long gridId = 0;
                var prev = _registry.FindByPb(msg.Source);
                if (prev != null) gridId = prev.WorkerGridId;
                IMyShipConnector mine;
                if (!ClaimWorker(msg.Source, gridId, bound, 0, out mine)) return;

                var w = _registry.GetOrAdd(msg.Source);
                w.WorkerPbId = msg.Source;
                w.LastSeenTick = _tick;
                w.ShaftIdx = idx;
                OnShaftResult(w, jobId, q, r, expand, oreStart, oreEnd, safe);
                _displayDirty = true;
                SendBind(msg.Source, mine, bound);
                return;
            }

            if (kind == MsgDockReq && p.Length >= 4)
            {
                long gridId;
                int rtb;
                TryParseLong(p[2], out gridId);
                TryParseInt(p[3], out rtb);
                long bound = 0;
                if (p.Length >= 5) TryParseLong(p[4], out bound);
                var docked = 0;
                if (p.Length >= 6) TryParseInt(p[5], out docked);
                IMyShipConnector mine;
                if (!ClaimWorker(msg.Source, gridId, bound, docked, out mine)) return;

                var w = _registry.GetOrAdd(msg.Source);
                w.WorkerGridId = gridId;
                w.RtbCode = rtb;
                w.WantsBeacon = true;
                w.WantsDock = true;
                if (w.DockQueueTick < 0) w.DockQueueTick = _tick;
                w.LastSeenTick = _tick;
                _registry.Dedupe(w, _tick);
                _displayDirty = true;
                SendBind(msg.Source, mine, bound);
            }
        }

        void TickDockBeacons()
        {
            TickDockGrants();
            var motherSpd = (_blocks.Controller != null && !_blocks.Controller.Cls())
                ? _blocks.Controller.Lv().Length() : 0.0;
            var motherPos = MeGrid.WorldVolume.Center;
            for (var i = 0; i < _registry.Workers.Cnt(); i++)
            {
                var w = _registry.Workers[i];
                var airborne = IsAirborneState(w.StateCode);
                var closeOrMoving = airborne && (motherSpd > 2.5 || (w.HasTelemetry && Vector3D.DistanceSquared(w.Pos, motherPos) < 250000.0));
                if (!w.WantsBeacon && !closeOrMoving) continue;

                var connected = _blocks.FindConstructConnector(w.WorkerGridId);
                if (connected != null)
                {
                    var changed = (w.MotherConnId != connected.EntityId);
                    w.MotherConnId = connected.EntityId;
                    if (CaptureMotherDockFrame(w, connected)) changed = true;
                    if (changed) Save();
                    w.WantsBeacon = false;
                    _displayDirty = true;
                    continue;
                }

                if (_tick - w.LastBeaconTick >= _cfg.BeaconIntervalTicks)
                    SendDockBeaconNow(w);
            }
        }

        bool CaptureMotherDockFrame(WorkerEntry w, IMyShipConnector conn)
        {
            if (w == null || conn == null || conn.Cls()) return false;
            if (conn.NotConn() || conn.OtherConnector == null) return false;

            var rawOut = conn.OtherConnector.Pos() - conn.Pos();
            if (rawOut.Lsq() < 0.0025) return false;

            var wm = conn.Wm();
            var axis = SnapToCardinalAxis(wm, rawOut);
            var lx = Dot(rawOut, wm.Right);
            var ly = Dot(rawOut, wm.Up);
            var lz = Dot(rawOut, wm.Backward);

            var changed = !w.HasDockFrame
                || w.LocalApproachAxis != axis
                || Abs(w.LocalOffX - lx) > 0.02
                || Abs(w.LocalOffY - ly) > 0.02
                || Abs(w.LocalOffZ - lz) > 0.02;

            w.HasDockFrame = true;
            w.LocalApproachAxis = axis;
            w.LocalOffX = lx;
            w.LocalOffY = ly;
            w.LocalOffZ = lz;
            return changed;
        }

        void ResolveMotherDockPose(WorkerEntry w, IMyShipConnector conn, out Vector3D dockPos, out Vector3D approachFwd, out Vector3D approachUp)
        {
            if (conn.IsConn() && conn.OtherConnector != null)
                CaptureMotherDockFrame(w, conn);

            var wm = conn.Wm();
            var axis = (w != null && w.HasDockFrame) ? w.LocalApproachAxis : GuessDefaultConnectorAxis(conn);
            var upAxis = GetPerpCardinalAxisIndex(axis);
            approachFwd = GetCardinalAxis(wm, axis);
            approachUp = GetCardinalAxis(wm, upAxis);

            if (w != null && w.HasDockFrame)
                dockPos = conn.Pos() + wm.Right * w.LocalOffX + wm.Up * w.LocalOffY + wm.Backward * w.LocalOffZ;
            else
                dockPos = conn.Pos() + approachFwd * 0.30;
        }

        void SendDockBeaconNow(WorkerEntry w)
        {
            var conn = _blocks.FindConnectorById(w.MotherConnId);
            // Off/untagged connectors, and emergency connectors outside emergency mode, are never offered.
            if (!w.DockCleared && (conn == null || !conn.IsWorking || conn.ThrowOut || !_blocks.IsDockAllowed(conn, _emergency)))
            {
                var alt = _blocks.FindFallbackFreeConnector();
                if (alt != null)
                {
                    if (w.MotherConnId != alt.EntityId) w.HasDockFrame = false;
                    w.MotherConnId = alt.EntityId;
                    conn = alt;
                }
                else if (conn != null && !_blocks.IsDockAllowed(conn, _emergency))
                    conn = null;
            }
            // No usable dock: no beacon. The worker keeps requesting and holds its hover slot.
            if (conn == null) return;

            var linVel = Zero;
            double angSpeed = 0;
            if (_blocks.Controller != null && !_blocks.Controller.Cls())
            {
                var v = _blocks.Controller.GetShipVelocities();
                linVel = v.LinearVelocity;
                angSpeed = v.AngularVelocity.Length();
            }

            Vector3D dockPos, approachFwd, approachUp;
            ResolveMotherDockPose(w, conn, out dockPos, out approachFwd, out approachUp);

            Vector3D motherCenter, halfExt;
            double motherRadius;
            _blocks.ComputeMotherBounds(MeGrid, out motherCenter, out halfExt, out motherRadius);
            var clearDist = ComputeClearApproachDist(MeGrid, motherCenter, halfExt, dockPos, approachFwd, _cfg.MotherClearanceMargin);

            var ready = (w.DockCleared && conn.IsWorking && !conn.ThrowOut && conn.NotConn()) ? 1 : 0;
            var seq = _tx.NextSeq();
            var payload = EncodeDockBcn(
                seq,
                dockPos,
                approachFwd,
                approachUp,
                linVel,
                angSpeed,
                ready,
                motherCenter,
                motherRadius,
                clearDist,
                Me.Gid(),
                MeGrid.Wm(),
                halfExt);

            _tx.EnqueueUnicast("BCN_" + w.WorkerPbId, w.WorkerPbId, _cfg.ChannelTag, payload, _cfg.TxTicks);
            w.LastBeaconTick = _tick;
        }
    }
}
