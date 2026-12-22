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

        void HandleIgcMessage(MyIGCMessage msg)
        {
            string data = msg.Data as string;
            if (string.IsNullOrEmpty(data)) return;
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

                WorkerEntry w = _registry.GetOrAdd(msg.Source);
                w.WorkerPbId = msg.Source;
                w.WorkerGridId = gridId;
                w.StateCode = st;
                w.BattPct = batt;
                w.H2Pct = h2;
                w.DrillPct = drill;
                w.Name = p[9];
                w.LastSeenTick = _tick;

                IMyShipConnector c = _blocks.FindConnectorForGrid(gridId);
                if (c != null)
                {
                    if (w.MotherConnId != c.EntityId)
                    {
                        w.MotherConnId = c.EntityId;
                        Save();
                    }
                    if (st == 1) w.WantsBeacon = false;
                }
                _displayDirty = true;
                return;
            }

            if (kind == AmsProtocol.MsgAck && p.Length >= 5)
            {
                long gridId;
                int jobId, st;
                AmsProtocol.TryParseInt(p[2], out jobId);
                AmsProtocol.TryParseLong(p[3], out gridId);
                AmsProtocol.TryParseInt(p[4], out st);

                WorkerEntry w = _registry.GetOrAdd(msg.Source);
                w.WorkerGridId = gridId;
                w.ActiveJobId = jobId;
                w.StateCode = st;
                w.LastSeenTick = _tick;
                _displayDirty = true;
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

                WorkerEntry w = _registry.GetOrAdd(msg.Source);
                w.WorkerGridId = gridId;
                w.StateCode = st;
                w.RtbCode = rtb;
                w.ShaftIdx = shaft;
                w.DepthM = depth;
                w.DrillPct = drill;
                w.BattPct = batt;
                w.H2Pct = h2;
                w.LastSeenTick = _tick;

                if (st == 1 || st == 0 || st == 14)
                    w.WantsBeacon = false;
                else if (st >= 9 && st <= 13)
                    w.WantsBeacon = true;

                _displayDirty = true;
                return;
            }

            if (kind == AmsProtocol.MsgDockReq && p.Length >= 4)
            {
                long gridId;
                int rtb;
                AmsProtocol.TryParseLong(p[2], out gridId);
                AmsProtocol.TryParseInt(p[3], out rtb);

                WorkerEntry w = _registry.GetOrAdd(msg.Source);
                w.WorkerGridId = gridId;
                w.RtbCode = rtb;
                w.WantsBeacon = true;
                w.LastSeenTick = _tick;
                SendDockBeaconNow(w);
                _displayDirty = true;
            }
        }

        void TickDockBeacons()
        {
            for (int i = 0; i < _registry.Workers.Count; i++)
            {
                WorkerEntry w = _registry.Workers[i];
                if (!w.WantsBeacon) continue;

                IMyShipConnector connected = _blocks.FindConnectorForGrid(w.WorkerGridId);
                if (connected != null)
                {
                    w.MotherConnId = connected.EntityId;
                    w.WantsBeacon = false;
                    _displayDirty = true;
                    continue;
                }

                if (_tick - w.LastBeaconTick >= _cfg.BeaconIntervalTicks)
                    SendDockBeaconNow(w);
            }
        }

        void SendDockBeaconNow(WorkerEntry w)
        {
            IMyShipConnector conn = _blocks.FindConnectorById(w.MotherConnId);
            if (conn == null || !conn.IsWorking)
            {
                conn = _blocks.FindFallbackFreeConnector();
                if (conn != null) w.MotherConnId = conn.EntityId;
            }
            if (conn == null) return;

            Vector3D linVel = Vector3D.Zero;
            double angSpeed = 0;
            if (_blocks.Controller != null && !_blocks.Controller.Closed)
            {
                MyShipVelocities v = _blocks.Controller.GetShipVelocities();
                linVel = v.LinearVelocity;
                angSpeed = v.AngularVelocity.Length();
            }

            Vector3D motherCenter, halfExt;
            double motherRadius;
            AmsProtocol.ComputeGridBounds(Me.CubeGrid, out motherCenter, out halfExt, out motherRadius);
            double clearDist = AmsProtocol.ComputeClearApproachDist(Me.CubeGrid, conn.GetPosition(), conn.WorldMatrix.Forward, _cfg.MotherClearanceMargin);

            int ready = (conn.IsWorking && conn.Status != MyShipConnectorStatus.Connected) ? 1 : 0;
            int seq = _tx.NextSeq();
            string payload = AmsProtocol.EncodeDockBcn(
                seq,
                conn.GetPosition(),
                conn.WorldMatrix.Forward,
                conn.WorldMatrix.Up,
                linVel,
                angSpeed,
                ready,
                motherCenter,
                motherRadius,
                clearDist,
                Me.CubeGrid.EntityId);

            _tx.EnqueueUnicast("BCN_" + w.WorkerPbId, w.WorkerPbId, _cfg.ChannelTag, payload, _cfg.TxTicks);
            w.LastBeaconTick = _tick;
        }
    }
}
