using Sandbox.ModAPI.Ingame;
using VRageMath;

namespace IngameScript
{
    partial class Program
    {
        long _motherPbId;
        long _motherConnId;
        long _motherGridId;
        int _activeJobId;
        int _lastRegTick = -9999;
        int _lastStatTick = -9999;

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

            if (kind == AmsProtocol.MsgJob && p.Length >= 13)
            {
                int jobId;
                long motherId, motherConnId;
                double hx, hy, hz, dx, dy, dz, maxDepth, standoff;
                if (!AmsProtocol.TryParseInt(p[2], out jobId)) return;
                if (!AmsProtocol.TryParseLong(p[3], out motherId)) return;
                if (!AmsProtocol.TryParseDouble(p[4], out hx)) return;
                if (!AmsProtocol.TryParseDouble(p[5], out hy)) return;
                if (!AmsProtocol.TryParseDouble(p[6], out hz)) return;
                if (!AmsProtocol.TryParseDouble(p[7], out dx)) return;
                if (!AmsProtocol.TryParseDouble(p[8], out dy)) return;
                if (!AmsProtocol.TryParseDouble(p[9], out dz)) return;
                if (!AmsProtocol.TryParseDouble(p[10], out maxDepth)) return;
                if (!AmsProtocol.TryParseDouble(p[11], out standoff)) return;
                AmsProtocol.TryParseLong(p[12], out motherConnId);

                if (_state != MinerState.Docked && _state != MinerState.Idle && _state != MinerState.Stopped)
                    return;

                _motherPbId = motherId != 0 ? motherId : msg.Source;
                _motherConnId = motherConnId;
                _activeJobId = jobId;

                Vector3D hit = new Vector3D(hx, hy, hz);
                Vector3D dir = new Vector3D(dx, dy, dz);
                if (dir.LengthSquared() < 0.01) return;

                bool hasBounds = false;
                Vector3D mCenter = Vector3D.Zero;
                double mRadius = 0.0;
                double mClear = _cfg.UndockDist;
                if (p.Length >= 19)
                {
                    double mcx, mcy, mcz, mRad, clr;
                    long mGid;
                    if (AmsProtocol.TryParseDouble(p[13], out mcx)
                        && AmsProtocol.TryParseDouble(p[14], out mcy)
                        && AmsProtocol.TryParseDouble(p[15], out mcz)
                        && AmsProtocol.TryParseDouble(p[16], out mRad)
                        && AmsProtocol.TryParseDouble(p[17], out clr))
                    {
                        mCenter = new Vector3D(mcx, mcy, mcz);
                        mRadius = mRad;
                        mClear = clr;
                        hasBounds = mRad > 0.5;
                        if (AmsProtocol.TryParseLong(p[18], out mGid) && mGid != 0)
                            _motherGridId = mGid;
                    }
                }
                Vector3D oF = Vector3D.Zero, oU = oF, oH = oF;
                bool hasObb = hasBounds && AmsProtocol.TryParseObb(p, 19, out oF, out oU, out oH);
                SetJobMotherBounds(hasBounds, mCenter, mRadius, mClear, hasObb, oF, oU, oH);
                if (!_blocks.SensorOk()) { Echo("Need Sensor: JOB refused"); _displayDirty = true; return; }
                Vector3D motherUp = Vector3D.Zero;
                double mux, muy, muz;
                if (p.Length >= 31 && AmsProtocol.TryParseDouble(p[28], out mux) && AmsProtocol.TryParseDouble(p[29], out muy) && AmsProtocol.TryParseDouble(p[30], out muz))
                    motherUp = new Vector3D(mux, muy, muz);
                BeginJob(hit, dir, standoff, maxDepth, motherUp);
                SendAck();
                Save();
                return;
            }

            if (kind == AmsProtocol.MsgDockBcn && p.Length >= 16)
            {
                double px, py, pz, fx, fy, fz, ux, uy, uz, vx, vy, vz, ang;
                int ready;
                if (!AmsProtocol.TryParseDouble(p[2], out px)) return;
                if (!AmsProtocol.TryParseDouble(p[3], out py)) return;
                if (!AmsProtocol.TryParseDouble(p[4], out pz)) return;
                if (!AmsProtocol.TryParseDouble(p[5], out fx)) return;
                if (!AmsProtocol.TryParseDouble(p[6], out fy)) return;
                if (!AmsProtocol.TryParseDouble(p[7], out fz)) return;
                if (!AmsProtocol.TryParseDouble(p[8], out ux)) return;
                if (!AmsProtocol.TryParseDouble(p[9], out uy)) return;
                if (!AmsProtocol.TryParseDouble(p[10], out uz)) return;
                if (!AmsProtocol.TryParseDouble(p[11], out vx)) return;
                if (!AmsProtocol.TryParseDouble(p[12], out vy)) return;
                if (!AmsProtocol.TryParseDouble(p[13], out vz)) return;
                if (!AmsProtocol.TryParseDouble(p[14], out ang)) return;
                AmsProtocol.TryParseInt(p[15], out ready);

                bool hasBounds = false;
                Vector3D mCenter = new Vector3D(px, py, pz);
                double mRadius = 0.0;
                double mClear = _cfg.ApproachDist;
                if (p.Length >= 22)
                {
                    double mcx, mcy, mcz, mRad, clr;
                    long mGid;
                    if (AmsProtocol.TryParseDouble(p[16], out mcx)
                        && AmsProtocol.TryParseDouble(p[17], out mcy)
                        && AmsProtocol.TryParseDouble(p[18], out mcz)
                        && AmsProtocol.TryParseDouble(p[19], out mRad)
                        && AmsProtocol.TryParseDouble(p[20], out clr))
                    {
                        mCenter = new Vector3D(mcx, mcy, mcz);
                        mRadius = mRad;
                        mClear = clr;
                        hasBounds = mRad > 0.5;
                        if (AmsProtocol.TryParseLong(p[21], out mGid) && mGid != 0)
                            _motherGridId = mGid;
                    }
                }
                Vector3D bF = Vector3D.Zero, bU = bF, bH = bF;
                bool bObb = hasBounds && AmsProtocol.TryParseObb(p, 22, out bF, out bU, out bH);
                _motherPbId = msg.Source;
                OnDockBeaconReceived(
                    new Vector3D(px, py, pz),
                    new Vector3D(fx, fy, fz),
                    new Vector3D(ux, uy, uz),
                    new Vector3D(vx, vy, vz),
                    ang,
                    ready,
                    hasBounds,
                    mCenter,
                    mRadius,
                    mClear,
                    bObb, bF, bU, bH);
                return;
            }

            if (kind == AmsProtocol.MsgRecall && p.Length >= 3)
            {
                long target;
                AmsProtocol.TryParseLong(p[2], out target);
                if (target != 0 && target != Me.EntityId) return;

                CancelResume();
                bool inside = ShouldBackoutOnRecall();
                DoRecall(inside);
                return;
            }

            if (kind == AmsProtocol.MsgSkip && p.Length >= 3)
            {
                long target;
                AmsProtocol.TryParseLong(p[2], out target);
                if (target != 0 && target != Me.EntityId) return;

                SkipCurrentShaft();
                return;
            }

            if (kind == AmsProtocol.MsgStop && p.Length >= 3)
            {
                long target;
                AmsProtocol.TryParseLong(p[2], out target);
                if (target != 0 && target != Me.EntityId) return;

                CancelResume();
                _flight.StopAllMotion(_blocks);
                SetState(MinerState.Stopped);
            }
        }

        void SendRegistration()
        {
            long dockId = _blocks.DockConnector != null ? _blocks.DockConnector.EntityId : 0;
            int batt = _inv.GetBatteryPct(_blocks);
            int h2 = _inv.GetH2Pct(_blocks);
            int drill = (int)(_inv.GetDrillFillRatio(_blocks) * 100.0);
            int seq = _tx.NextSeq();
            string payload = AmsProtocol.EncodeReg(
                seq, Me.EntityId, Me.CubeGrid.EntityId, dockId, (int)_state, batt, h2, drill, Me.CubeGrid.CustomName);
            _tx.EnqueueBroadcast("REG", _cfg.ChannelTag, payload, _cfg.TxTicks);
            _lastRegTick = _tick;
        }

        void SendAck()
        {
            if (_motherPbId == 0) return;
            int seq = _tx.NextSeq();
            string payload = AmsProtocol.EncodeAck(seq, _activeJobId, Me.CubeGrid.EntityId, (int)_state);
            _tx.EnqueueUnicast("ACK", _motherPbId, _cfg.ChannelTag, payload, _cfg.TxTicks);
        }

        void SendStatus()
        {
            if (_motherPbId == 0) return;
            int batt = _inv.GetBatteryPct(_blocks);
            int h2 = _inv.GetH2Pct(_blocks);
            int drill = (int)(_inv.GetDrillFillRatio(_blocks) * 100.0);
            int seq = _tx.NextSeq();
            Vector3D wPos = _blocks.Controller != null && !_blocks.Controller.Closed ? _blocks.Controller.GetPosition() : Me.GetPosition();
            Vector3D wVel = _blocks.Controller != null && !_blocks.Controller.Closed ? _blocks.Controller.GetShipVelocities().LinearVelocity : Vector3D.Zero;
            string payload = AmsProtocol.EncodeStat(
                seq, Me.CubeGrid.EntityId, (int)_state, (int)_rtb, _vein.ShaftIndex, _currentDepth, drill, batt, h2,
                wPos, wVel, _blocks.MinerRadius);
            _tx.EnqueueUnicast("STAT", _motherPbId, _cfg.ChannelTag, payload, _cfg.TxTicks);
            _lastStatTick = _tick;
        }

        void SendDockRequest()
        {
            int seq = _tx.NextSeq();
            string payload = AmsProtocol.EncodeDockReq(seq, Me.CubeGrid.EntityId, (int)_rtb);
            if (_motherPbId != 0)
                _tx.EnqueueUnicast("DREQ", _motherPbId, _cfg.ChannelTag, payload, _cfg.TxTicks);
            else
                _tx.EnqueueBroadcast("DREQ", _cfg.ChannelTag, payload, _cfg.TxTicks);
        }

        void TickHeartbeats()
        {
            if (_state == MinerState.Docked || _state == MinerState.Idle)
            {
                if (_tick - _lastRegTick >= 240)
                    SendRegistration();
            }
            else
            {
                int statInterval = (_state >= MinerState.Undocking && _state <= MinerState.FinalDocking) ? 30 : 120;
                if (_tick - _lastStatTick >= statInterval)
                    SendStatus();
            }
        }
    }
}
