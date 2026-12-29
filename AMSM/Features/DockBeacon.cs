using System;
using Sandbox.ModAPI.Ingame;
using VRageMath;

namespace IngameScript
{
    partial class Program
    {
        void ProcessIncomingIgc()
        {
            while (_bcastListener.HasPendingMessage)
            {
                MyIGCMessage msg = _bcastListener.AcceptMessage();
                HandleIgcMessage(msg);
            }
            while (_unicastListener.HasPendingMessage)
            {
                MyIGCMessage msg = _unicastListener.AcceptMessage();
                HandleIgcMessage(msg);
            }
        }

        // False drops the message and the registry entry. Dock frames on other workers stay as they are.
        bool ClaimWorker(long sender, long gridId, long bound, int docked, out IMyShipConnector mine)
        {
            mine = _blocks.FindConstructConnector(gridId);
            bool onMine = mine != null;
            bool foreign = bound != 0 && bound != Me.EntityId;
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
            int seq = _tx.NextSeq();
            string payload = AmsProtocol.EncodeBind(seq, Me.EntityId, Me.CubeGrid.EntityId, conn.EntityId);
            _tx.EnqueueUnicast("BND_" + workerPbId, workerPbId, _cfg.ChannelTag, payload, _cfg.TxTicks);
        }

        void HandleIgcMessage(MyIGCMessage msg)
        {
            string data = msg.Data as string;
            if (Mx.IsE(data)) return;
            string[] p = data.Split('|');
            if (p.Length < 3) return;

            string kind = p[0];
            int seq;
            if (!AmsProtocol.TryParseInt(p[1], out seq)) return;
            if (_dedup.IsDuplicate(msg.Source, kind, seq)) return;

            if (kind == AmsProtocol.MsgReg && p.Length >= 10)
            {
                long pbId, gridId, dockConnId;
                int st, batt, h2, drill;
                if (!AmsProtocol.TryParseLong(p[2], out pbId)) return;
                if (!AmsProtocol.TryParseLong(p[3], out gridId)) return;
                if (!AmsProtocol.TryParseLong(p[4], out dockConnId)) return;
                AmsProtocol.TryParseInt(p[5], out st);
                AmsProtocol.TryParseInt(p[6], out batt);
                AmsProtocol.TryParseInt(p[7], out h2);
                AmsProtocol.TryParseInt(p[8], out drill);
                long bound = 0;
                int docked = st == 1 ? 1 : 0;
                if (p.Length >= 16) AmsProtocol.TryParseLong(p[15], out bound);
                int dockFlag;
                if (p.Length >= 17 && AmsProtocol.TryParseInt(p[16], out dockFlag)) docked = dockFlag;
                IMyShipConnector mine;
                if (!ClaimWorker(msg.Source, gridId, bound, docked, out mine)) return;

                WorkerEntry w = _registry.GetOrAdd(msg.Source);
                w.WorkerPbId = msg.Source;
                w.WorkerGridId = gridId;
                int prevState = w.StateCode;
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
                    if (AmsProtocol.TryParseDouble(p[10], out sx)
                        && AmsProtocol.TryParseDouble(p[11], out sy)
                        && AmsProtocol.TryParseInt(p[12], out hex)
                        && AmsProtocol.TryParseDouble(p[13], out hc)
                        && AmsProtocol.TryParseDouble(p[14], out rad))
                        NoteWorkerHead(w, sx, sy, hex, hc, rad);
                }
                if (p.Length >= 19)
                {
                    double hw, hh;
                    if (AmsProtocol.TryParseDouble(p[17], out hw) && hw > 0.5 && hw < 160.0) w.HullW = hw;
                    if (AmsProtocol.TryParseDouble(p[18], out hh) && hh > 0.5 && hh < 160.0) w.HullH = hh;
                }
                if (p.Length >= 25)
                {
                    double hl, hr, hd, hu, rs, cs;
                    if (AmsProtocol.TryParseDouble(p[19], out hl) && AmsProtocol.TryParseDouble(p[20], out hr)
                        && AmsProtocol.TryParseDouble(p[21], out hd) && AmsProtocol.TryParseDouble(p[22], out hu))
                    { w.HullLeft = hl; w.HullRight = hr; w.HullDown = hd; w.HullUp = hu; }
                    if (AmsProtocol.TryParseDouble(p[23], out rs)) w.RowShiftX = rs;
                    if (AmsProtocol.TryParseDouble(p[24], out cs)) w.ColShiftY = cs;
                }
                if (p.Length >= 34)
                {
                    double a0, a1, a2, a3, a4, a5, a6, a7, a8;
                    if (AmsProtocol.TryParseDouble(p[25], out a0) && AmsProtocol.TryParseDouble(p[26], out a1)
                        && AmsProtocol.TryParseDouble(p[27], out a2) && AmsProtocol.TryParseDouble(p[28], out a3)
                        && AmsProtocol.TryParseDouble(p[29], out a4) && AmsProtocol.TryParseDouble(p[30], out a5)
                        && AmsProtocol.TryParseDouble(p[31], out a6) && AmsProtocol.TryParseDouble(p[32], out a7)
                        && AmsProtocol.TryParseDouble(p[33], out a8))
                    {
                        w.InL = a0; w.InR = a1; w.InD = a2; w.InU = a3;
                        w.HullFwd = a4; w.HullBack = a5; w.WideF = a6; w.WideB = a7; w.Gap = a8;
                    }
                }
                _registry.Dedupe(w, _tick);

                IMyShipConnector c = _blocks.FindConstructConnector(gridId);
                if (c != null)
                {
                    bool changed = (w.MotherConnId != c.EntityId);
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

            if (kind == AmsProtocol.MsgAck && p.Length >= 5)
            {
                long gridId;
                int jobId, st;
                AmsProtocol.TryParseInt(p[2], out jobId);
                AmsProtocol.TryParseLong(p[3], out gridId);
                AmsProtocol.TryParseInt(p[4], out st);
                long bound = 0;
                if (p.Length >= 6) AmsProtocol.TryParseLong(p[5], out bound);
                int ackShadow = 0;
                bool hasAckShadow = p.Length >= 7 && AmsProtocol.TryParseInt(p[6], out ackShadow);
                IMyShipConnector mine;
                if (!ClaimWorker(msg.Source, gridId, bound, 0, out mine)) return;

                WorkerEntry w = _registry.GetOrAdd(msg.Source);
                w.WorkerGridId = gridId;
                w.ActiveJobId = jobId;
                int prevState = w.StateCode;
                w.StateCode = st;
                if (hasAckShadow) w.ShadowPhase = ackShadow != 0;
                w.LastSeenTick = _tick;
                _registry.Dedupe(w, _tick);
                NoteHoverRelease(w, prevState);
                _displayDirty = true;
                SendBind(msg.Source, mine, bound);
                return;
            }

            if (kind == AmsProtocol.MsgStat && p.Length >= 10)
            {
                long gridId;
                int st, rtb, shaft, drill, batt, h2;
                double depth;
                AmsProtocol.TryParseLong(p[2], out gridId);
                AmsProtocol.TryParseInt(p[3], out st);
                AmsProtocol.TryParseInt(p[4], out rtb);
                AmsProtocol.TryParseInt(p[5], out shaft);
                AmsProtocol.TryParseDouble(p[6], out depth);
                AmsProtocol.TryParseInt(p[7], out drill);
                AmsProtocol.TryParseInt(p[8], out batt);
                AmsProtocol.TryParseInt(p[9], out h2);
                long bound = 0;
                int docked = st == 1 ? 1 : 0;
                if (p.Length >= 20) AmsProtocol.TryParseLong(p[19], out bound);
                int dockFlag;
                if (p.Length >= 21 && AmsProtocol.TryParseInt(p[20], out dockFlag)) docked = dockFlag;
                IMyShipConnector mine;
                if (!ClaimWorker(msg.Source, gridId, bound, docked, out mine)) return;

                WorkerEntry w = _registry.GetOrAdd(msg.Source);
                w.WorkerGridId = gridId;
                int prevState = w.StateCode;
                w.StateCode = st;
                int stShadow;
                if (p.Length >= 22 && AmsProtocol.TryParseInt(p[21], out stShadow)) w.ShadowPhase = stShadow != 0;
                w.RtbCode = rtb;
                w.ShaftIdx = shaft;
                w.DepthM = depth;
                double pd;
                if (p.Length >= 23 && AmsProtocol.TryParseDouble(p[22], out pd) && pd > -AmsProtocol.LimNone) { w.PlaneDepth = pd; w.PlaneTick = _tick; }
                w.DrillPct = drill;
                w.BattPct = batt;
                w.H2Pct = h2;
                w.LastSeenTick = _tick;
                _registry.Dedupe(w, _tick);

                if (p.Length >= 17)
                {
                    double px, py, pz, vx, vy, vz, wrad;
                    if (AmsProtocol.TryParseDouble(p[10], out px)
                        && AmsProtocol.TryParseDouble(p[11], out py)
                        && AmsProtocol.TryParseDouble(p[12], out pz)
                        && AmsProtocol.TryParseDouble(p[13], out vx)
                        && AmsProtocol.TryParseDouble(p[14], out vy)
                        && AmsProtocol.TryParseDouble(p[15], out vz)
                        && AmsProtocol.TryParseDouble(p[16], out wrad))
                    {
                        w.Pos = new Vector3D(px, py, pz);
                        w.Vel = new Vector3D(vx, vy, vz);
                        w.MinerRadius = wrad > 0.5 ? wrad : 5.0;
                        w.HasTelemetry = true;
                        w.TelemetryTick = _tick;
                    }
                    int wantDock;
                    if (p.Length >= 18 && AmsProtocol.TryParseInt(p[17], out wantDock))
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
                    if (AmsProtocol.TryParseInt(p[18], out oreMask) && oreMask > 0)
                    {
                        oreMask &= (1 << AmsProtocol.OreCount) - 1;
                        if (oreMask > 0)
                            NoteReportedOre(w, oreMask);
                    }
                }

                if (AmsProtocol.IsParkedState(st))
                {
                    w.WantsBeacon = false;
                    w.WantsDock = false;
                    w.DockCleared = false;
                    w.DockQueueTick = -1;
                }
                else if (AmsProtocol.IsShaftState(st))
                {
                    w.WantsDock = false;
                    w.DockCleared = false;
                    w.DockQueueTick = -1;
                }
                else if (AmsProtocol.IsDockingState(st))
                    w.WantsBeacon = true;

                NoteHoverRelease(w, prevState);
                _displayDirty = true;
                SendBind(msg.Source, mine, bound);
                return;
            }

            if (kind == AmsProtocol.MsgResult && p.Length >= 10)
            {
                int jobId, idx, q, r, expand;
                double oreStart, oreEnd, safe;
                if (!AmsProtocol.TryParseInt(p[2], out jobId)) return;
                if (!AmsProtocol.TryParseInt(p[3], out idx)) return;
                if (!AmsProtocol.TryParseInt(p[4], out q)) return;
                if (!AmsProtocol.TryParseInt(p[5], out r)) return;
                if (!AmsProtocol.TryParseInt(p[6], out expand)) return;
                if (!AmsProtocol.TryParseDouble(p[7], out oreStart)) return;
                if (!AmsProtocol.TryParseDouble(p[8], out oreEnd)) return;
                if (!AmsProtocol.TryParseDouble(p[9], out safe)) return;
                long bound = 0;
                if (p.Length >= 11) AmsProtocol.TryParseLong(p[10], out bound);
                long gridId = 0;
                WorkerEntry prev = _registry.FindByPb(msg.Source);
                if (prev != null) gridId = prev.WorkerGridId;
                IMyShipConnector mine;
                if (!ClaimWorker(msg.Source, gridId, bound, 0, out mine)) return;

                WorkerEntry w = _registry.GetOrAdd(msg.Source);
                w.WorkerPbId = msg.Source;
                w.LastSeenTick = _tick;
                w.ShaftIdx = idx;
                OnShaftResult(w, jobId, q, r, expand, oreStart, oreEnd, safe);
                _displayDirty = true;
                SendBind(msg.Source, mine, bound);
                return;
            }

            if (kind == AmsProtocol.MsgDockReq && p.Length >= 4)
            {
                long gridId;
                int rtb;
                AmsProtocol.TryParseLong(p[2], out gridId);
                AmsProtocol.TryParseInt(p[3], out rtb);
                long bound = 0;
                if (p.Length >= 5) AmsProtocol.TryParseLong(p[4], out bound);
                int docked = 0;
                if (p.Length >= 6) AmsProtocol.TryParseInt(p[5], out docked);
                IMyShipConnector mine;
                if (!ClaimWorker(msg.Source, gridId, bound, docked, out mine)) return;

                WorkerEntry w = _registry.GetOrAdd(msg.Source);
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
            double motherSpd = (_blocks.Controller != null && !_blocks.Controller.Cls())
                ? _blocks.Controller.GetShipVelocities().LinearVelocity.Length() : 0.0;
            Vector3D motherPos = Me.CubeGrid.WorldVolume.Center;
            for (int i = 0; i < _registry.Workers.Cnt(); i++)
            {
                WorkerEntry w = _registry.Workers[i];
                bool airborne = AmsProtocol.IsAirborneState(w.StateCode);
                bool closeOrMoving = airborne && (motherSpd > 2.5 || (w.HasTelemetry && Vector3D.DistanceSquared(w.Pos, motherPos) < 250000.0));
                if (!w.WantsBeacon && !closeOrMoving) continue;

                IMyShipConnector connected = _blocks.FindConstructConnector(w.WorkerGridId);
                if (connected != null)
                {
                    bool changed = (w.MotherConnId != connected.EntityId);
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

            Vector3D rawOut = conn.OtherConnector.Pos() - conn.Pos();
            if (rawOut.Lsq() < 0.0025) return false;

            MatrixD wm = conn.Wm();
            int axis = AmsProtocol.SnapToCardinalAxis(wm, rawOut);
            double lx = Mx.Dot(rawOut, wm.Right);
            double ly = Mx.Dot(rawOut, wm.Up);
            double lz = Mx.Dot(rawOut, wm.Backward);

            bool changed = !w.HasDockFrame
                || w.LocalApproachAxis != axis
                || Mx.Abs(w.LocalOffX - lx) > 0.02
                || Mx.Abs(w.LocalOffY - ly) > 0.02
                || Mx.Abs(w.LocalOffZ - lz) > 0.02;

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

            MatrixD wm = conn.Wm();
            int axis = (w != null && w.HasDockFrame) ? w.LocalApproachAxis : AmsProtocol.GuessDefaultConnectorAxis(conn);
            int upAxis = AmsProtocol.GetPerpCardinalAxisIndex(axis);
            approachFwd = AmsProtocol.GetCardinalAxis(wm, axis);
            approachUp = AmsProtocol.GetCardinalAxis(wm, upAxis);

            if (w != null && w.HasDockFrame)
                dockPos = conn.Pos() + wm.Right * w.LocalOffX + wm.Up * w.LocalOffY + wm.Backward * w.LocalOffZ;
            else
                dockPos = conn.Pos() + approachFwd * 0.30;
        }

        void SendDockBeaconNow(WorkerEntry w)
        {
            IMyShipConnector conn = _blocks.FindConnectorById(w.MotherConnId);
            // Off/untagged connectors, and emergency connectors outside emergency mode, are never offered.
            if (!w.DockCleared && (conn == null || !conn.IsWorking || conn.ThrowOut || !_blocks.IsDockAllowed(conn, _emergency)))
            {
                IMyShipConnector alt = _blocks.FindFallbackFreeConnector();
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

            Vector3D linVel = Vector3D.Zero;
            double angSpeed = 0;
            if (_blocks.Controller != null && !_blocks.Controller.Cls())
            {
                MyShipVelocities v = _blocks.Controller.GetShipVelocities();
                linVel = v.LinearVelocity;
                angSpeed = v.AngularVelocity.Length();
            }

            Vector3D dockPos, approachFwd, approachUp;
            ResolveMotherDockPose(w, conn, out dockPos, out approachFwd, out approachUp);

            Vector3D motherCenter, halfExt;
            double motherRadius;
            _blocks.ComputeMotherBounds(Me.CubeGrid, out motherCenter, out halfExt, out motherRadius);
            double clearDist = AmsProtocol.ComputeClearApproachDist(Me.CubeGrid, motherCenter, halfExt, dockPos, approachFwd, _cfg.MotherClearanceMargin);

            int ready = (w.DockCleared && conn.IsWorking && !conn.ThrowOut && conn.NotConn()) ? 1 : 0;
            int seq = _tx.NextSeq();
            string payload = AmsProtocol.EncodeDockBcn(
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
                Me.CubeGrid.EntityId,
                Me.CubeGrid.Wm(),
                halfExt);

            _tx.EnqueueUnicast("BCN_" + w.WorkerPbId, w.WorkerPbId, _cfg.ChannelTag, payload, _cfg.TxTicks);
            w.LastBeaconTick = _tick;
        }
    }
}
