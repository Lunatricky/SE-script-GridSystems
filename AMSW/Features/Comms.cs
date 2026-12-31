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
        int _lastMotherRxTick = -10000;
        bool _awaitShaft;
        bool _hoverHold;
        bool _hoverCommand;
        int _rejectHoverTick = -100000;
        bool _wantDock;
        bool _shareConnectors;
        bool _sresPending;
        bool _shaftQueued;
        bool _resultSentForShaft;
        int _endStayDock = -1;
        int _sresQ;
        int _sresR;
        int _sresIdx;
        int _sresExpand;
        double _sresStart = -9999;
        double _sresEnd = -9999;
        double _sresSafe;
        int _lastSresTick = -10000;
        bool _hasHover;
        double _hovR;
        double _hovU;
        double _hovB;
        bool _hasHoverFrame;
        Vector3D _hovCenter;
        Vector3D _hovFrameF;
        Vector3D _hovFrameU;
        Vector3D _hovFrameH;
        bool _hasLane;
        Vector3D _lanePos;

        void NoteMotherRx()
        {
            _lastMotherRxTick = _tick;
        }

        IMyShipConnector DockedOther()
        {
            var c = _blocks.DockConnector;
            if (c == null || c.Cls() || c.NotConn()) return null;
            var o = c.OtherConnector;
            if (o == null || o.Cls()) return null;
            return o;
        }

        // Broadcast listener follows ChannelTag (Custom Data change + reload, or recompile).
        // _bindTag is the channel the binding was made on; old saves have none and keep their binding.
        string _lsnTag, _bindTag;
        void Listen()
        {
            var t = _cfg.ChannelTag;
            if (t == _lsnTag) return;
            if (_lsnTag != null) IGC.DisableBroadcastListener(_bcastListener);
            _bcastListener = IGC.RegisterBroadcastListener(t);
            _bcastListener.SetMessageCallback(t);
            var live = _lsnTag != null;
            _lsnTag = t;
            if (_bindTag == t) return;
            // Bound on another channel: free, so the new channel's mother can bind it.
            if (_bindTag != null && _motherPbId != 0)
            {
                _motherPbId = _motherGridId = 0;
                if (live) SendRegistration();
            }
            _bindTag = t;
            Save();
        }

        void Bind(long pbId, long gridId)
        {
            if (pbId == 0) return;
            var changed = _bindTag != _cfg.ChannelTag;
            _bindTag = _cfg.ChannelTag;
            if (_motherPbId != pbId) { _motherPbId = pbId; changed = Yes; }
            if (gridId != 0 && _motherGridId != gridId) { _motherGridId = gridId; changed = Yes; }
            if (changed) Save();
        }

        // Bound workers take orders only from that mother. BND rebinds while docked there;
        // a free undocked worker binds to the mother whose recall (RCL) it hears on its channel.
        bool AcceptOrder(string kind, long sender)
        {
            var order = kind == MsgJob || kind == MsgShaft || kind == MsgEnd
                || kind == MsgHover || kind == MsgDockBcn
                || kind == MsgRecall || kind == MsgStop || kind == MsgSkip || kind == MsgLim;
            if (!order) return Yes;
            if (_motherPbId != 0) return sender == _motherPbId;
            if (kind == MsgRecall) return DockedOther() == null;
            if (kind == MsgStop || kind == MsgSkip || kind == MsgLim) return No;
            if (DockedOther() != null
                && kind != MsgJob && kind != MsgHover && kind != MsgDockBcn
                && kind != MsgShaft && kind != MsgEnd)
                return No;
            if (kind == MsgJob || kind == MsgHover || kind == MsgDockBcn)
                Bind(sender, 0);
            return Yes;
        }

        void TakeBind(long sender, string[] p)
        {
            if (p.Length < 5) return;
            long pbId, gridId, connId;
            if (!TryParseLong(p[2], out pbId)) return;
            if (!TryParseLong(p[3], out gridId)) return;
            if (!TryParseLong(p[4], out connId)) return;
            var other = DockedOther();
            if (other == null) return;
            var connOk = connId != 0 && connId == other.EntityId;
            var gridOk = gridId != 0 && other.CubeGrid != null && gridId == other.Gid();
            if (!connOk && !gridOk) return;
            var bindPb = sender != 0 ? sender : pbId;
            if (bindPb == 0) return;
            Bind(bindPb, gridId);
            NoteMotherRx();
            SendRegistration();
        }

        void ApplyHover(double hr, double hu, double hb, double lx, double ly, double lz, int share, int hold, bool hasFrame, Vector3D center, Vector3D fwd, Vector3D up, Vector3D half)
        {
            _hovR = hr;
            _hovU = hu;
            _hovB = hb;
            _hasHover = Yes;
            _lanePos = V3(lx, ly, lz);
            _hasLane = Yes;
            _shareConnectors = share != 0;
            if (hasFrame && half.X > 0.1 && fwd.Lsq() > 0.25 && up.Lsq() > 0.25)
            {
                _hovCenter = center;
                _hovFrameF = Nrm(fwd);
                _hovFrameU = Nrm(up);
                _hovFrameH = half;
                _hasHoverFrame = Yes;
            }
            if (hold == 0 || HoverBusy()) return;
            // A local stop, dock or reset just ran. Ignore a hover already in flight.
            if (_tick - _rejectHoverTick < 20) return;

            var connected = _blocks.DockConnector != null
                && !_blocks.DockConnector.Cls()
                && _blocks.DockConnector.IsConn();
            if (InShadowPhase() && !connected)
            {
                ArmCommandedHover();
                if (_dockNote != TxHoldingHover) { _dockNote = TxHoldingHover; _displayDirty = Yes; }
                return;
            }
            if (connected || _state == MinerState.Docked)
            {
                if (!connected)
                {
                    ArmCommandedHover();
                    _flight.ExitDockedPowerMode(_blocks);
                    EnterHoverHold();
                    return;
                }
                if (!_blocks.SensorOk())
                {
                    if (_dockNote != TxNeedSensor)
                    {
                        Echo(TxNeedSensor);
                        _dockNote = TxNeedSensor;
                        _displayDirty = Yes;
                    }
                    return;
                }
                ArmCommandedHover();
                BeginUndock();
                return;
            }

            ArmCommandedHover();
            _flight.ExitDockedPowerMode(_blocks);
            EnterHoverHold();
        }

        void RejectCommandedHover()
        {
            _rejectHoverTick = _tick;
        }

        void ArmCommandedHover()
        {
            _hoverCommand = Yes;
            _hoverHold = Yes;
            _wantDock = No;
            _awaitShaft = No;
            _endStayDock = -1;
            if (!_hasJobObb && _hasHoverFrame)
            {
                var rad = _hovFrameH.Len();
                if (rad < 0.5) rad = 1.0;
                SetJobMotherBounds(Yes, _hovCenter, rad, _cfg.UndockDist, Yes, _hovFrameF, _hovFrameU, _hovFrameH);
            }
        }

        bool HoverBusy()
        {
            if (_state >= MinerState.Undocking && _state <= MinerState.BackingOut) return Yes;
            if (_state == MinerState.Returning || _state == MinerState.FinalDocking)
                return Yes;
            if (_state == MinerState.DockApproach && (!_shadowPhase || _wantDock)) return Yes;
            return No;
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
                if (msg.Tag != _cfg.ChannelTag) continue;
                HandleIgcMessage(msg);
            }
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

            if (kind == MsgBind)
            {
                TakeBind(msg.Source, p);
                return;
            }
            if (!AcceptOrder(kind, msg.Source)) return;
            if (!StuckTakesOrder(kind, p)) return;

            if (kind == MsgJob && p.Length >= 13)
            {
                int jobId;
                long motherId, motherConnId;
                double hx, hy, hz, dx, dy, dz, maxDepth, standoff;
                if (!TryParseInt(p[2], out jobId)) return;
                if (!TryParseLong(p[3], out motherId)) return;
                if (!TryParseDouble(p[4], out hx)) return;
                if (!TryParseDouble(p[5], out hy)) return;
                if (!TryParseDouble(p[6], out hz)) return;
                if (!TryParseDouble(p[7], out dx)) return;
                if (!TryParseDouble(p[8], out dy)) return;
                if (!TryParseDouble(p[9], out dz)) return;
                if (!TryParseDouble(p[10], out maxDepth)) return;
                if (!TryParseDouble(p[11], out standoff)) return;
                TryParseLong(p[12], out motherConnId);

                if (_state != MinerState.Docked && _state != MinerState.Idle && _state != MinerState.Stopped)
                {
                    var holdLaunch = _hoverCommand && !_wantDock
                        && (InShadowPhase() || _state == MinerState.Undocking);
                    if (!holdLaunch) return;
                }

                if (_motherPbId != 0 && msg.Source != _motherPbId) return;
                if (_motherPbId == 0) Bind(msg.Source != 0 ? msg.Source : motherId, 0);
                _motherConnId = motherConnId;
                _activeJobId = jobId;

                var hit = V3(hx, hy, hz);
                var dir = V3(dx, dy, dz);
                if (dir.Lsq() < 0.01) return;

                var hasBounds = No;
                var mCenter = Zero;
                var mRadius = 0.0;
                var mClear = _cfg.UndockDist;
                if (p.Length >= 19)
                {
                    double mcx, mcy, mcz, mRad, clr;
                    long mGid;
                    if (TryParseDouble(p[13], out mcx)
                        && TryParseDouble(p[14], out mcy)
                        && TryParseDouble(p[15], out mcz)
                        && TryParseDouble(p[16], out mRad)
                        && TryParseDouble(p[17], out clr))
                    {
                        mCenter = V3(mcx, mcy, mcz);
                        mRadius = mRad;
                        mClear = clr;
                        hasBounds = mRad > 0.5;
                        if (TryParseLong(p[18], out mGid) && mGid != 0
                            && (_motherPbId == 0 || msg.Source == _motherPbId))
                            Bind(msg.Source != 0 ? msg.Source : motherId, mGid);
                    }
                }
                Vector3D oF = Zero, oU = oF, oH = oF;
                var hasObb = hasBounds && TryParseObb(p, 19, out oF, out oU, out oH);
                SetJobMotherBounds(hasBounds, mCenter, mRadius, mClear, hasObb, oF, oU, oH);
                if (!_blocks.SensorOk()) { Echo("Need Sensor: JOB refused"); _displayDirty = Yes; return; }
                var motherUp = Zero;
                double mux, muy, muz;
                if (p.Length >= 31 && TryParseDouble(p[28], out mux) && TryParseDouble(p[29], out muy) && TryParseDouble(p[30], out muz))
                    motherUp = V3(mux, muy, muz);
                var hasShaft = Yes;
                var shaftIdx = 1;
                var sq = 0;
                var sr = 0;
                var spX = _blocks.AutoSpacingX;
                var spY = _blocks.AutoSpacingY;
                var hex = _blocks.IsHexDrillHead;
                double oreStart = -9999;
                double oreEnd = -9999;
                var safe = standoff;
                var share = 0;
                double hr = 0, hu = 0, hb = 0, lx = 0, ly = 0, lz = 0;
                var haveHover = No;
                if (p.Length >= 48)
                {
                    int hexI, hasI;
                    if (TryParseDouble(p[31], out spX)
                        && TryParseDouble(p[32], out spY)
                        && TryParseInt(p[33], out hexI)
                        && TryParseInt(p[34], out hasI)
                        && TryParseInt(p[35], out shaftIdx)
                        && TryParseInt(p[36], out sq)
                        && TryParseInt(p[37], out sr))
                    {
                        hex = hexI != 0;
                        hasShaft = hasI != 0;
                        TryParseDouble(p[38], out oreStart);
                        TryParseDouble(p[39], out oreEnd);
                        TryParseDouble(p[40], out safe);
                        if (TryParseDouble(p[41], out hr) && TryParseDouble(p[42], out hu) && TryParseDouble(p[43], out hb)
                            && TryParseDouble(p[44], out lx) && TryParseDouble(p[45], out ly) && TryParseDouble(p[46], out lz))
                            haveHover = Yes;
                        int shareI;
                        if (p.Length >= 48 && TryParseInt(p[47], out shareI)) share = shareI;
                        double rs, cs;
                        if (p.Length >= 50 && TryParseDouble(p[48], out rs) && TryParseDouble(p[49], out cs)) { _vein.RowShiftX = rs; _vein.ColShiftY = cs; }

                    }
                }
                _shareConnectors = share != 0;
                NoteMotherRx();
                BeginJob(hit, dir, standoff, maxDepth, motherUp, hasShaft, shaftIdx, sq, sr, spX, spY, hex, oreStart, oreEnd, safe);
                if (haveHover) ApplyHover(hr, hu, hb, lx, ly, lz, share, 0, No, Zero, VFw, VUp, Zero);
                SendAck();
                Save();
                return;
            }

            if (kind == MsgShaft && p.Length >= 10)
            {
                NoteMotherRx();
                if (_state == MinerState.Stopped || _endStayDock >= 0) return;
                int jobId, idx, q, r;
                double oreStart, oreEnd, safe, maxD;
                if (!TryParseInt(p[2], out jobId)) return;
                if (jobId != 0 && _activeJobId != 0 && jobId != _activeJobId) return;
                if (_hoverCommand) return;
                if (!TryParseInt(p[3], out idx)) return;
                if (!TryParseInt(p[4], out q)) return;
                if (!TryParseInt(p[5], out r)) return;
                if (!TryParseDouble(p[6], out oreStart)) return;
                if (!TryParseDouble(p[7], out oreEnd)) return;
                if (!TryParseDouble(p[8], out safe)) return;
                if (!TryParseDouble(p[9], out maxD)) return;

                if (!_blocks.SensorOk()) { Echo("Need Sensor: shaft refused"); _displayDirty = Yes; return; }
                var reportedOld = No;
                if (_state == MinerState.BackingOut && _vein.HasShaft && !_resultSentForShaft)
                {
                    CaptureShaftResult();
                    reportedOld = _sresPending;
                }
                var same = _vein.HasShaft && _vein.CurrentQ == q && _vein.CurrentR == r
                    && (_state == MinerState.Digging || _state == MinerState.EjectingStone);
                if (maxD >= 5.0) _vein.MaxDepth = maxD;
                if (oreStart > -9000.0) _vein.NoteOreDepth(oreStart);
                if (oreEnd > -9000.0) _vein.NoteOreDepth(oreEnd);
                if (safe > _vein.SafeStandoff) _vein.SafeStandoff = safe;
                if (!same)
                {
                    _resumeShaftHadOre = No;
                    _resumeShaftDepth = 0;
                    _shaftFoundOre = No;
                    _currentDepth = 0;
                    _lastOreDepth = 0;
                }
                _vein.Assign(q, r, idx);
                _resultSentForShaft = No;
                if (!reportedOld) _sresPending = No;
                _awaitShaft = No;
                _hoverHold = No;
                _endStayDock = -1;
                if (jobId != 0) _activeJobId = jobId;
                Save();
                if (same) return;
                if (_state == MinerState.BackingOut) { _shaftQueued = Yes; return; }
                if (_state == MinerState.FinalDocking) return;
                if (_rtb == RtbReason.Recalled) return;
                // Still inside a shaft (digging, ejecting, or hull not fully out): back straight out first, then hop.
                if (HullInsideShaft() && (_state == MinerState.Digging || _state == MinerState.EjectingStone || _state == MinerState.TransitToStandoff))
                {
                    _shaftQueued = Yes;
                    _flight.SetDrills(_blocks, No);
                    ResetShaftRecovery(_currentDepth);
                    SetState(MinerState.BackingOut);
                    Save();
                    return;
                }
                StartAssignedShaft();
                return;
            }

            if (kind == MsgEnd && p.Length >= 4)
            {
                int jobId, stay;
                if (!TryParseInt(p[2], out jobId)) return;
                if (!TryParseInt(p[3], out stay)) return;
                if (jobId != 0 && _activeJobId != 0 && jobId != _activeJobId) return;
                OnJobEnd(stay);
                return;
            }

            if (kind == MsgLim)
            {
                NoteMotherRx();
                TakeLimits(p);
                return;
            }

            if (kind == MsgHover && p.Length >= 9)
            {
                NoteMotherRx();
                double hr, hu, hb, lx, ly, lz;
                int share;
                if (!TryParseDouble(p[2], out hr)) return;
                if (!TryParseDouble(p[3], out hu)) return;
                if (!TryParseDouble(p[4], out hb)) return;
                if (!TryParseDouble(p[5], out lx)) return;
                if (!TryParseDouble(p[6], out ly)) return;
                if (!TryParseDouble(p[7], out lz)) return;
                if (!TryParseInt(p[8], out share)) share = 0;
                var hold = 0;
                if (p.Length >= 10) TryParseInt(p[9], out hold);
                var hasFrame = No;
                var center = Zero;
                var fwd = VFw;
                var up = VUp;
                var half = Zero;
                double cx, cy, cz, fx, fy, fz, ux, uy, uz, hx, hy, hz;
                if (p.Length >= 22
                    && TryParseDouble(p[10], out cx)
                    && TryParseDouble(p[11], out cy)
                    && TryParseDouble(p[12], out cz)
                    && TryParseDouble(p[13], out fx)
                    && TryParseDouble(p[14], out fy)
                    && TryParseDouble(p[15], out fz)
                    && TryParseDouble(p[16], out ux)
                    && TryParseDouble(p[17], out uy)
                    && TryParseDouble(p[18], out uz)
                    && TryParseDouble(p[19], out hx)
                    && TryParseDouble(p[20], out hy)
                    && TryParseDouble(p[21], out hz))
                {
                    center = V3(cx, cy, cz);
                    fwd = V3(fx, fy, fz);
                    up = V3(ux, uy, uz);
                    half = V3(hx, hy, hz);
                    hasFrame = Yes;
                }
                ApplyHover(hr, hu, hb, lx, ly, lz, share, hold, hasFrame, center, fwd, up, half);
                return;
            }

            if (kind == MsgDockBcn && p.Length >= 16)
            {
                double px, py, pz, fx, fy, fz, ux, uy, uz, vx, vy, vz, ang;
                int ready;
                if (!TryParseDouble(p[2], out px)) return;
                if (!TryParseDouble(p[3], out py)) return;
                if (!TryParseDouble(p[4], out pz)) return;
                if (!TryParseDouble(p[5], out fx)) return;
                if (!TryParseDouble(p[6], out fy)) return;
                if (!TryParseDouble(p[7], out fz)) return;
                if (!TryParseDouble(p[8], out ux)) return;
                if (!TryParseDouble(p[9], out uy)) return;
                if (!TryParseDouble(p[10], out uz)) return;
                if (!TryParseDouble(p[11], out vx)) return;
                if (!TryParseDouble(p[12], out vy)) return;
                if (!TryParseDouble(p[13], out vz)) return;
                if (!TryParseDouble(p[14], out ang)) return;
                TryParseInt(p[15], out ready);

                var hasBounds = No;
                var mCenter = V3(px, py, pz);
                var mRadius = 0.0;
                var mClear = _cfg.ApproachDist;
                if (p.Length >= 22)
                {
                    double mcx, mcy, mcz, mRad, clr;
                    long mGid;
                    if (TryParseDouble(p[16], out mcx)
                        && TryParseDouble(p[17], out mcy)
                        && TryParseDouble(p[18], out mcz)
                        && TryParseDouble(p[19], out mRad)
                        && TryParseDouble(p[20], out clr))
                    {
                        mCenter = V3(mcx, mcy, mcz);
                        mRadius = mRad;
                        mClear = clr;
                        hasBounds = mRad > 0.5;
                        if (TryParseLong(p[21], out mGid) && mGid != 0
                            && (_motherPbId == 0 || msg.Source == _motherPbId))
                            Bind(msg.Source, mGid);
                    }
                }
                Vector3D bF = Zero, bU = bF, bH = bF;
                var bObb = hasBounds && TryParseObb(p, 22, out bF, out bU, out bH);
                if (_motherPbId != 0 && msg.Source != _motherPbId) return;
                if (_motherPbId == 0) Bind(msg.Source, 0);
                NoteMotherRx();
                OnDockBeaconReceived(
                    V3(px, py, pz),
                    V3(fx, fy, fz),
                    V3(ux, uy, uz),
                    V3(vx, vy, vz),
                    ang,
                    ready,
                    hasBounds,
                    mCenter,
                    mRadius,
                    mClear,
                    bObb, bF, bU, bH);
                return;
            }

            if (kind == MsgRecall && p.Length >= 3)
            {
                long target;
                TryParseLong(p[2], out target);
                if (target != 0 && target != Me.EntityId) return;
                if (_motherPbId == 0) { Bind(msg.Source, 0); SendRegistration(); }

                NoteMotherRx();
                CancelResume();
                var inside = ShouldBackoutOnRecall();
                DoRecall(inside);
                return;
            }

            if (kind == MsgSkip && p.Length >= 3)
            {
                long target;
                TryParseLong(p[2], out target);
                if (target != 0 && target != Me.EntityId) return;

                NoteMotherRx();
                SkipCurrentShaft();
                return;
            }

            if (kind == MsgStop && p.Length >= 3)
            {
                long target;
                TryParseLong(p[2], out target);
                if (target != 0 && target != Me.EntityId) return;

                NoteMotherRx();
                CancelResume();
                _awaitShaft = No;
                _hoverHold = No;
                _hoverCommand = No;
                RejectCommandedHover();
                _wantDock = No;
                _endStayDock = -1;
                _shaftQueued = No;
                _sresPending = No;
                _flight.StopAllMotion(_blocks);
                SetState(MinerState.Stopped);
            }
        }

        void OnJobEnd(int stay)
        {
            NoteMotherRx();
            if (_hoverCommand) return;
            _sresPending = No;
            _awaitShaft = No;
            _shaftQueued = No;
            _endStayDock = stay != 0 ? 1 : 0;
            _hoverHold = stay == 0;
            _wantDock = stay != 0;
            CancelResume();
            _flight.SetDrills(_blocks, No);
            var docked = _state == MinerState.Docked
                || (_blocks.DockConnector != null && _blocks.DockConnector.IsConn());
            if (docked)
            {
                if (stay != 0)
                {
                    _endStayDock = -1;
                    _hoverHold = No;
                    return;
                }
                if (_blocks.SensorOk()) BeginUndock();
                else if (_dockNote != TxNeedSensor) { _dockNote = TxNeedSensor; _displayDirty = Yes; }
                return;
            }
            if (_state == MinerState.Stopped) return;
            if (ShouldBackoutOnRecall() && _vein.HasShaft) SetState(MinerState.BackingOut);
            else if (stay != 0) BeginRequestDock();
            else EnterHoverHold();
        }

        void CaptureShaftResult()
        {
            if (_resultSentForShaft || !_vein.HasShaft) return;
            _sresQ = _vein.CurrentQ;
            _sresR = _vein.CurrentR;
            _sresIdx = _vein.ShaftIndex;
            _sresExpand = (_shaftFoundOre || _resumeShaftHadOre) ? 1 : 0;
            _sresStart = _vein.HasOreStartDepth ? _vein.MinOreStartDepth : -9999;
            _sresEnd = _vein.HasOreEndDepth ? _vein.MaxOreEndDepth : -9999;
            _sresSafe = _vein.SafeStandoff;
            _resultSentForShaft = Yes;
            _sresPending = Yes;
            SendShaftResult();
        }

        void SendShaftResult()
        {
            if (_motherPbId == 0) return;
            var seq = _tx.NextSeq();
            var payload = EncodeResult(seq, _activeJobId, _sresIdx, _sresQ, _sresR, _sresExpand, _sresStart, _sresEnd, _sresSafe, _motherPbId);
            _tx.EnqueueUnicast("SRES", _motherPbId, _cfg.ChannelTag, payload, _cfg.TxTicks);
            _lastSresTick = _tick;
        }

        void TickContactWatch()
        {
            if (!_awaitShaft || !_sresPending || _motherPbId == 0) return;
            if (_tick - _lastMotherRxTick < 600) return;
            if (_tick - _lastSresTick < 180) return;
            _awaitShaft = No;
            _hoverHold = No;
            _wantDock = Yes;
            if (_state != MinerState.Docked && _state != MinerState.Returning
                && !(_state == MinerState.DockApproach && !_shadowPhase) && _state != MinerState.FinalDocking)
                BeginRequestDock();
        }

        void SendRegistration()
        {
            var dockId = _blocks.DockConnector != null ? _blocks.DockConnector.EntityId : 0;
            var batt = _inv.GetBatteryPct(_blocks);
            var h2 = _inv.GetH2Pct(_blocks);
            var drill = (int)(_inv.GetDrillFillRatio(_blocks) * 100.0);
            var seq = _tx.NextSeq();
            var docked = DockedOther() != null ? 1 : 0;
            var payload = EncodeReg(
                seq, Me.EntityId, Me.Gid(), dockId, (int)_state, batt, h2, drill, MeGrid.CustomName,
                _blocks.AutoSpacingX, _blocks.AutoSpacingY, _blocks.IsHexDrillHead ? 1 : 0, _cfg.HoverClearance, _blocks.MinerRadius,
                _motherPbId, docked, _blocks.HullW, _blocks.HullH,
                _blocks.HullLeft, _blocks.HullRight, _blocks.HullDown, _blocks.HullUp, _blocks.RowShiftX, _blocks.ColShiftY);
            // Without the profile the in-shaft reach is the full hull and there is no wide section (mother keeps full-hull spacing).
            var b = _blocks;
            payload += EncodeRegCut(b.HasInShaft ? b.InL : b.HullLeft, b.HasInShaft ? b.InR : b.HullRight,
                b.HasInShaft ? b.InD : b.HullDown, b.HasInShaft ? b.InU : b.HullUp, b.HullFwd, b.HullRearExtent,
                b.HasInShaft ? b.WideF : 0.0, b.HasInShaft ? b.WideB : 0.0, b.Gap);
            _tx.EnqueueBroadcast("REG", _cfg.ChannelTag, payload, _cfg.TxTicks);
            _lastRegTick = _tick;
        }

        void SendAck()
        {
            if (_motherPbId == 0) return;
            var seq = _tx.NextSeq();
            var payload = EncodeAck(seq, _activeJobId, Me.Gid(), (int)_state, _motherPbId, _shadowPhase ? 1 : 0);
            _tx.EnqueueUnicast("ACK", _motherPbId, _cfg.ChannelTag, payload, _cfg.TxTicks);
        }

        void SendStatus()
        {
            if (_motherPbId == 0) return;
            var batt = _inv.GetBatteryPct(_blocks);
            var h2 = _inv.GetH2Pct(_blocks);
            var drill = (int)(_inv.GetDrillFillRatio(_blocks) * 100.0);
            var seq = _tx.NextSeq();
            var wPos = _blocks.Controller != null && !_blocks.Controller.Cls() ? _blocks.Controller.Pos() : Me.Pos();
            var wVel = _blocks.Controller != null && !_blocks.Controller.Cls() ? _blocks.Controller.Lv() : Zero;
            var ores = _inv.NoteFoundOre(_blocks);
            var docked = DockedOther() != null ? 1 : 0;
            var payload = EncodeStat(
                seq, Me.Gid(), (int)_state, (int)_rtb, _vein.ShaftIndex, _currentDepth, drill, batt, h2,
                wPos, wVel, _blocks.MinerRadius, _wantDock ? 1 : 0, ores, _motherPbId, docked, _shadowPhase ? 1 : 0,
                _vein.HasPlan && _blocks.Controller != null ? DrillDepthNow() : -LimNone);
            _tx.EnqueueUnicast("STAT", _motherPbId, _cfg.ChannelTag, payload, _cfg.TxTicks);
            _lastStatTick = _tick;
        }

        void SendDockRequest()
        {
            var seq = _tx.NextSeq();
            var payload = EncodeDockReq(seq, Me.Gid(), (int)_rtb, _motherPbId, DockedOther() != null ? 1 : 0);
            if (_motherPbId != 0)
                _tx.EnqueueUnicast("DREQ", _motherPbId, _cfg.ChannelTag, payload, _cfg.TxTicks);
            else
                _tx.EnqueueBroadcast("DREQ", _cfg.ChannelTag, payload, _cfg.TxTicks);
        }

        void TickHeartbeats()
        {
            if (_sresPending && _motherPbId != 0 && _tick - _lastSresTick >= 90)
                SendShaftResult();
            TickContactWatch();
            if (_state == MinerState.Docked || _state == MinerState.Idle)
            {
                if (_tick - _lastRegTick >= 240)
                    SendRegistration();
            }
            else
            {
                var statInterval = (_state >= MinerState.Undocking && _state <= MinerState.FinalDocking) ? 30 : 120;
                if (_tick - _lastStatTick >= statInterval)
                    SendStatus();
            }
        }
    }
}
