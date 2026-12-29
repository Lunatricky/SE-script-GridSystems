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
            IMyShipConnector c = _blocks.DockConnector;
            if (c == null || c.Cls() || c.NotConn()) return null;
            IMyShipConnector o = c.OtherConnector;
            if (o == null || o.Cls()) return null;
            return o;
        }

        void Bind(long pbId, long gridId)
        {
            if (pbId == 0) return;
            bool changed = false;
            if (_motherPbId != pbId) { _motherPbId = pbId; changed = true; }
            if (gridId != 0 && _motherGridId != gridId) { _motherGridId = gridId; changed = true; }
            if (changed) Save();
        }

        // Bound workers take orders only from that mother. BND is the only rebind, and only while docked there.
        bool AcceptOrder(string kind, long sender)
        {
            bool order = kind == AmsProtocol.MsgJob || kind == AmsProtocol.MsgShaft || kind == AmsProtocol.MsgEnd
                || kind == AmsProtocol.MsgHover || kind == AmsProtocol.MsgDockBcn
                || kind == AmsProtocol.MsgRecall || kind == AmsProtocol.MsgStop || kind == AmsProtocol.MsgSkip || kind == AmsProtocol.MsgLim;
            if (!order) return true;
            if (_motherPbId != 0) return sender == _motherPbId;
            if (kind == AmsProtocol.MsgRecall || kind == AmsProtocol.MsgStop || kind == AmsProtocol.MsgSkip || kind == AmsProtocol.MsgLim) return false;
            if (DockedOther() != null
                && kind != AmsProtocol.MsgJob && kind != AmsProtocol.MsgHover && kind != AmsProtocol.MsgDockBcn
                && kind != AmsProtocol.MsgShaft && kind != AmsProtocol.MsgEnd)
                return false;
            if (kind == AmsProtocol.MsgJob || kind == AmsProtocol.MsgHover || kind == AmsProtocol.MsgDockBcn)
                Bind(sender, 0);
            return true;
        }

        void TakeBind(long sender, string[] p)
        {
            if (p.Length < 5) return;
            long pbId, gridId, connId;
            if (!AmsProtocol.TryParseLong(p[2], out pbId)) return;
            if (!AmsProtocol.TryParseLong(p[3], out gridId)) return;
            if (!AmsProtocol.TryParseLong(p[4], out connId)) return;
            IMyShipConnector other = DockedOther();
            if (other == null) return;
            bool connOk = connId != 0 && connId == other.EntityId;
            bool gridOk = gridId != 0 && other.CubeGrid != null && gridId == other.CubeGrid.EntityId;
            if (!connOk && !gridOk) return;
            long bindPb = sender != 0 ? sender : pbId;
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
            _hasHover = true;
            _lanePos = Mx.V3(lx, ly, lz);
            _hasLane = true;
            _shareConnectors = share != 0;
            if (hasFrame && half.X > 0.1 && fwd.Lsq() > 0.25 && up.Lsq() > 0.25)
            {
                _hovCenter = center;
                _hovFrameF = Mx.Nrm(fwd);
                _hovFrameU = Mx.Nrm(up);
                _hovFrameH = half;
                _hasHoverFrame = true;
            }
            if (hold == 0 || HoverBusy()) return;
            // A local stop, dock or reset just ran. Ignore a hover already in flight.
            if (_tick - _rejectHoverTick < 20) return;

            bool connected = _blocks.DockConnector != null
                && !_blocks.DockConnector.Cls()
                && _blocks.DockConnector.IsConn();
            if (InShadowPhase() && !connected)
            {
                ArmCommandedHover();
                if (_dockNote != "Holding hover") { _dockNote = "Holding hover"; _displayDirty = true; }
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
                    if (_dockNote != "Need Sensor")
                    {
                        Echo("Need Sensor");
                        _dockNote = "Need Sensor";
                        _displayDirty = true;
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
            _hoverCommand = true;
            _hoverHold = true;
            _wantDock = false;
            _awaitShaft = false;
            _endStayDock = -1;
            if (!_hasJobObb && _hasHoverFrame)
            {
                double rad = _hovFrameH.Len();
                if (rad < 0.5) rad = 1.0;
                SetJobMotherBounds(true, _hovCenter, rad, _cfg.UndockDist, true, _hovFrameF, _hovFrameU, _hovFrameH);
            }
        }

        bool HoverBusy()
        {
            if (_state >= MinerState.Undocking && _state <= MinerState.BackingOut) return true;
            if (_state == MinerState.Returning || _state == MinerState.FinalDocking)
                return true;
            if (_state == MinerState.DockApproach && (!_shadowPhase || _wantDock)) return true;
            return false;
        }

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
            if (Mx.IsE(data)) return;
            string[] p = data.Split('|');
            if (p.Length < 3) return;

            string kind = p[0];
            int seq;
            if (!AmsProtocol.TryParseInt(p[1], out seq)) return;
            if (_dedup.IsDuplicate(msg.Source, kind, seq)) return;

            if (kind == AmsProtocol.MsgBind)
            {
                TakeBind(msg.Source, p);
                return;
            }
            if (!AcceptOrder(kind, msg.Source)) return;
            if (!StuckTakesOrder(kind, p)) return;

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
                {
                    bool holdLaunch = _hoverCommand && !_wantDock
                        && (InShadowPhase() || _state == MinerState.Undocking);
                    if (!holdLaunch) return;
                }

                if (_motherPbId != 0 && msg.Source != _motherPbId) return;
                if (_motherPbId == 0) Bind(msg.Source != 0 ? msg.Source : motherId, 0);
                _motherConnId = motherConnId;
                _activeJobId = jobId;

                Vector3D hit = Mx.V3(hx, hy, hz);
                Vector3D dir = Mx.V3(dx, dy, dz);
                if (dir.Lsq() < 0.01) return;

                bool hasBounds = false;
                Vector3D mCenter = Mx.Zero;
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
                        mCenter = Mx.V3(mcx, mcy, mcz);
                        mRadius = mRad;
                        mClear = clr;
                        hasBounds = mRad > 0.5;
                        if (AmsProtocol.TryParseLong(p[18], out mGid) && mGid != 0
                            && (_motherPbId == 0 || msg.Source == _motherPbId))
                            Bind(msg.Source != 0 ? msg.Source : motherId, mGid);
                    }
                }
                Vector3D oF = Mx.Zero, oU = oF, oH = oF;
                bool hasObb = hasBounds && AmsProtocol.TryParseObb(p, 19, out oF, out oU, out oH);
                SetJobMotherBounds(hasBounds, mCenter, mRadius, mClear, hasObb, oF, oU, oH);
                if (!_blocks.SensorOk()) { Echo("Need Sensor: JOB refused"); _displayDirty = true; return; }
                Vector3D motherUp = Mx.Zero;
                double mux, muy, muz;
                if (p.Length >= 31 && AmsProtocol.TryParseDouble(p[28], out mux) && AmsProtocol.TryParseDouble(p[29], out muy) && AmsProtocol.TryParseDouble(p[30], out muz))
                    motherUp = Mx.V3(mux, muy, muz);
                bool hasShaft = true;
                int shaftIdx = 1;
                int sq = 0;
                int sr = 0;
                double spX = _blocks.AutoSpacingX;
                double spY = _blocks.AutoSpacingY;
                bool hex = _blocks.IsHexDrillHead;
                double oreStart = -9999;
                double oreEnd = -9999;
                double safe = standoff;
                int share = 0;
                double hr = 0, hu = 0, hb = 0, lx = 0, ly = 0, lz = 0;
                bool haveHover = false;
                if (p.Length >= 48)
                {
                    int hexI, hasI;
                    if (AmsProtocol.TryParseDouble(p[31], out spX)
                        && AmsProtocol.TryParseDouble(p[32], out spY)
                        && AmsProtocol.TryParseInt(p[33], out hexI)
                        && AmsProtocol.TryParseInt(p[34], out hasI)
                        && AmsProtocol.TryParseInt(p[35], out shaftIdx)
                        && AmsProtocol.TryParseInt(p[36], out sq)
                        && AmsProtocol.TryParseInt(p[37], out sr))
                    {
                        hex = hexI != 0;
                        hasShaft = hasI != 0;
                        AmsProtocol.TryParseDouble(p[38], out oreStart);
                        AmsProtocol.TryParseDouble(p[39], out oreEnd);
                        AmsProtocol.TryParseDouble(p[40], out safe);
                        if (AmsProtocol.TryParseDouble(p[41], out hr) && AmsProtocol.TryParseDouble(p[42], out hu) && AmsProtocol.TryParseDouble(p[43], out hb)
                            && AmsProtocol.TryParseDouble(p[44], out lx) && AmsProtocol.TryParseDouble(p[45], out ly) && AmsProtocol.TryParseDouble(p[46], out lz))
                            haveHover = true;
                        int shareI;
                        if (p.Length >= 48 && AmsProtocol.TryParseInt(p[47], out shareI)) share = shareI;
                        double rs, cs;
                        if (p.Length >= 50 && AmsProtocol.TryParseDouble(p[48], out rs) && AmsProtocol.TryParseDouble(p[49], out cs)) { _vein.RowShiftX = rs; _vein.ColShiftY = cs; }

                    }
                }
                _shareConnectors = share != 0;
                NoteMotherRx();
                BeginJob(hit, dir, standoff, maxDepth, motherUp, hasShaft, shaftIdx, sq, sr, spX, spY, hex, oreStart, oreEnd, safe);
                if (haveHover) ApplyHover(hr, hu, hb, lx, ly, lz, share, 0, false, Mx.Zero, Vector3D.Forward, Vector3D.Up, Mx.Zero);
                SendAck();
                Save();
                return;
            }

            if (kind == AmsProtocol.MsgShaft && p.Length >= 10)
            {
                NoteMotherRx();
                if (_state == MinerState.Stopped || _endStayDock >= 0) return;
                int jobId, idx, q, r;
                double oreStart, oreEnd, safe, maxD;
                if (!AmsProtocol.TryParseInt(p[2], out jobId)) return;
                if (jobId != 0 && _activeJobId != 0 && jobId != _activeJobId) return;
                if (_hoverCommand) return;
                if (!AmsProtocol.TryParseInt(p[3], out idx)) return;
                if (!AmsProtocol.TryParseInt(p[4], out q)) return;
                if (!AmsProtocol.TryParseInt(p[5], out r)) return;
                if (!AmsProtocol.TryParseDouble(p[6], out oreStart)) return;
                if (!AmsProtocol.TryParseDouble(p[7], out oreEnd)) return;
                if (!AmsProtocol.TryParseDouble(p[8], out safe)) return;
                if (!AmsProtocol.TryParseDouble(p[9], out maxD)) return;

                if (!_blocks.SensorOk()) { Echo("Need Sensor: shaft refused"); _displayDirty = true; return; }
                bool reportedOld = false;
                if (_state == MinerState.BackingOut && _vein.HasShaft && !_resultSentForShaft)
                {
                    CaptureShaftResult();
                    reportedOld = _sresPending;
                }
                bool same = _vein.HasShaft && _vein.CurrentQ == q && _vein.CurrentR == r
                    && (_state == MinerState.Digging || _state == MinerState.EjectingStone);
                if (maxD >= 5.0) _vein.MaxDepth = maxD;
                if (oreStart > -9000.0) _vein.NoteOreDepth(oreStart);
                if (oreEnd > -9000.0) _vein.NoteOreDepth(oreEnd);
                if (safe > _vein.SafeStandoff) _vein.SafeStandoff = safe;
                if (!same)
                {
                    _resumeShaftHadOre = false;
                    _resumeShaftDepth = 0;
                    _shaftFoundOre = false;
                    _currentDepth = 0;
                    _lastOreDepth = 0;
                }
                _vein.Assign(q, r, idx);
                _resultSentForShaft = false;
                if (!reportedOld) _sresPending = false;
                _awaitShaft = false;
                _hoverHold = false;
                _endStayDock = -1;
                if (jobId != 0) _activeJobId = jobId;
                Save();
                if (same) return;
                if (_state == MinerState.BackingOut) { _shaftQueued = true; return; }
                if (_state == MinerState.FinalDocking) return;
                if (_rtb == RtbReason.Recalled) return;
                // Still inside a shaft (digging, ejecting, or hull not fully out): back straight out first, then hop.
                if (HullInsideShaft() && (_state == MinerState.Digging || _state == MinerState.EjectingStone || _state == MinerState.TransitToStandoff))
                {
                    NoteExit("new shaft");
                    _shaftQueued = true;
                    _flight.SetDrills(_blocks, false);
                    ResetShaftRecovery(_currentDepth);
                    SetState(MinerState.BackingOut);
                    Save();
                    return;
                }
                StartAssignedShaft();
                return;
            }

            if (kind == AmsProtocol.MsgEnd && p.Length >= 4)
            {
                int jobId, stay;
                if (!AmsProtocol.TryParseInt(p[2], out jobId)) return;
                if (!AmsProtocol.TryParseInt(p[3], out stay)) return;
                if (jobId != 0 && _activeJobId != 0 && jobId != _activeJobId) return;
                OnJobEnd(stay);
                return;
            }

            if (kind == AmsProtocol.MsgLim)
            {
                NoteMotherRx();
                TakeLimits(p);
                return;
            }

            if (kind == AmsProtocol.MsgHover && p.Length >= 9)
            {
                NoteMotherRx();
                double hr, hu, hb, lx, ly, lz;
                int share;
                if (!AmsProtocol.TryParseDouble(p[2], out hr)) return;
                if (!AmsProtocol.TryParseDouble(p[3], out hu)) return;
                if (!AmsProtocol.TryParseDouble(p[4], out hb)) return;
                if (!AmsProtocol.TryParseDouble(p[5], out lx)) return;
                if (!AmsProtocol.TryParseDouble(p[6], out ly)) return;
                if (!AmsProtocol.TryParseDouble(p[7], out lz)) return;
                if (!AmsProtocol.TryParseInt(p[8], out share)) share = 0;
                int hold = 0;
                if (p.Length >= 10) AmsProtocol.TryParseInt(p[9], out hold);
                bool hasFrame = false;
                Vector3D center = Mx.Zero;
                Vector3D fwd = Vector3D.Forward;
                Vector3D up = Vector3D.Up;
                Vector3D half = Mx.Zero;
                double cx, cy, cz, fx, fy, fz, ux, uy, uz, hx, hy, hz;
                if (p.Length >= 22
                    && AmsProtocol.TryParseDouble(p[10], out cx)
                    && AmsProtocol.TryParseDouble(p[11], out cy)
                    && AmsProtocol.TryParseDouble(p[12], out cz)
                    && AmsProtocol.TryParseDouble(p[13], out fx)
                    && AmsProtocol.TryParseDouble(p[14], out fy)
                    && AmsProtocol.TryParseDouble(p[15], out fz)
                    && AmsProtocol.TryParseDouble(p[16], out ux)
                    && AmsProtocol.TryParseDouble(p[17], out uy)
                    && AmsProtocol.TryParseDouble(p[18], out uz)
                    && AmsProtocol.TryParseDouble(p[19], out hx)
                    && AmsProtocol.TryParseDouble(p[20], out hy)
                    && AmsProtocol.TryParseDouble(p[21], out hz))
                {
                    center = Mx.V3(cx, cy, cz);
                    fwd = Mx.V3(fx, fy, fz);
                    up = Mx.V3(ux, uy, uz);
                    half = Mx.V3(hx, hy, hz);
                    hasFrame = true;
                }
                ApplyHover(hr, hu, hb, lx, ly, lz, share, hold, hasFrame, center, fwd, up, half);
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
                Vector3D mCenter = Mx.V3(px, py, pz);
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
                        mCenter = Mx.V3(mcx, mcy, mcz);
                        mRadius = mRad;
                        mClear = clr;
                        hasBounds = mRad > 0.5;
                        if (AmsProtocol.TryParseLong(p[21], out mGid) && mGid != 0
                            && (_motherPbId == 0 || msg.Source == _motherPbId))
                            Bind(msg.Source, mGid);
                    }
                }
                Vector3D bF = Mx.Zero, bU = bF, bH = bF;
                bool bObb = hasBounds && AmsProtocol.TryParseObb(p, 22, out bF, out bU, out bH);
                if (_motherPbId != 0 && msg.Source != _motherPbId) return;
                if (_motherPbId == 0) Bind(msg.Source, 0);
                NoteMotherRx();
                OnDockBeaconReceived(
                    Mx.V3(px, py, pz),
                    Mx.V3(fx, fy, fz),
                    Mx.V3(ux, uy, uz),
                    Mx.V3(vx, vy, vz),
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

                NoteMotherRx();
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

                NoteMotherRx();
                SkipCurrentShaft();
                return;
            }

            if (kind == AmsProtocol.MsgStop && p.Length >= 3)
            {
                long target;
                AmsProtocol.TryParseLong(p[2], out target);
                if (target != 0 && target != Me.EntityId) return;

                NoteMotherRx();
                CancelResume();
                _awaitShaft = false;
                _hoverHold = false;
                _hoverCommand = false;
                RejectCommandedHover();
                _wantDock = false;
                _endStayDock = -1;
                _shaftQueued = false;
                _sresPending = false;
                _flight.StopAllMotion(_blocks);
                SetState(MinerState.Stopped);
            }
        }

        void OnJobEnd(int stay)
        {
            NoteMotherRx();
            if (_hoverCommand) return;
            _sresPending = false;
            _awaitShaft = false;
            _shaftQueued = false;
            _endStayDock = stay != 0 ? 1 : 0;
            _hoverHold = stay == 0;
            _wantDock = stay != 0;
            CancelResume();
            _flight.SetDrills(_blocks, false);
            bool docked = _state == MinerState.Docked
                || (_blocks.DockConnector != null && _blocks.DockConnector.IsConn());
            if (docked)
            {
                if (stay != 0)
                {
                    _endStayDock = -1;
                    _hoverHold = false;
                    return;
                }
                if (_blocks.SensorOk()) BeginUndock();
                else if (_dockNote != "Need Sensor") { _dockNote = "Need Sensor"; _displayDirty = true; }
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
            _resultSentForShaft = true;
            _sresPending = true;
            SendShaftResult();
        }

        void SendShaftResult()
        {
            if (_motherPbId == 0) return;
            int seq = _tx.NextSeq();
            string payload = AmsProtocol.EncodeResult(seq, _activeJobId, _sresIdx, _sresQ, _sresR, _sresExpand, _sresStart, _sresEnd, _sresSafe, _motherPbId);
            _tx.EnqueueUnicast("SRES", _motherPbId, _cfg.ChannelTag, payload, _cfg.TxTicks);
            _lastSresTick = _tick;
        }

        void TickContactWatch()
        {
            if (!_awaitShaft || !_sresPending || _motherPbId == 0) return;
            if (_tick - _lastMotherRxTick < 600) return;
            if (_tick - _lastSresTick < 180) return;
            _awaitShaft = false;
            _hoverHold = false;
            _wantDock = true;
            if (_state != MinerState.Docked && _state != MinerState.Returning
                && !(_state == MinerState.DockApproach && !_shadowPhase) && _state != MinerState.FinalDocking)
                BeginRequestDock();
        }

        void SendRegistration()
        {
            long dockId = _blocks.DockConnector != null ? _blocks.DockConnector.EntityId : 0;
            int batt = _inv.GetBatteryPct(_blocks);
            int h2 = _inv.GetH2Pct(_blocks);
            int drill = (int)(_inv.GetDrillFillRatio(_blocks) * 100.0);
            int seq = _tx.NextSeq();
            int docked = DockedOther() != null ? 1 : 0;
            string payload = AmsProtocol.EncodeReg(
                seq, Me.EntityId, Me.CubeGrid.EntityId, dockId, (int)_state, batt, h2, drill, Me.CubeGrid.CustomName,
                _blocks.AutoSpacingX, _blocks.AutoSpacingY, _blocks.IsHexDrillHead ? 1 : 0, _cfg.HoverClearance, _blocks.MinerRadius,
                _motherPbId, docked, _blocks.HullW, _blocks.HullH,
                _blocks.HullLeft, _blocks.HullRight, _blocks.HullDown, _blocks.HullUp, _blocks.RowShiftX, _blocks.ColShiftY);
            // Without the profile the in-shaft reach is the full hull and there is no wide section (mother keeps full-hull spacing).
            WorkerBlocks b = _blocks;
            payload += AmsProtocol.EncodeRegCut(b.HasInShaft ? b.InL : b.HullLeft, b.HasInShaft ? b.InR : b.HullRight,
                b.HasInShaft ? b.InD : b.HullDown, b.HasInShaft ? b.InU : b.HullUp, b.HullFwd, b.HullRearExtent,
                b.HasInShaft ? b.WideF : 0.0, b.HasInShaft ? b.WideB : 0.0, b.Gap);
            _tx.EnqueueBroadcast("REG", _cfg.ChannelTag, payload, _cfg.TxTicks);
            _lastRegTick = _tick;
        }

        void SendAck()
        {
            if (_motherPbId == 0) return;
            int seq = _tx.NextSeq();
            string payload = AmsProtocol.EncodeAck(seq, _activeJobId, Me.CubeGrid.EntityId, (int)_state, _motherPbId, _shadowPhase ? 1 : 0);
            _tx.EnqueueUnicast("ACK", _motherPbId, _cfg.ChannelTag, payload, _cfg.TxTicks);
        }

        void SendStatus()
        {
            if (_motherPbId == 0) return;
            int batt = _inv.GetBatteryPct(_blocks);
            int h2 = _inv.GetH2Pct(_blocks);
            int drill = (int)(_inv.GetDrillFillRatio(_blocks) * 100.0);
            int seq = _tx.NextSeq();
            Vector3D wPos = _blocks.Controller != null && !_blocks.Controller.Cls() ? _blocks.Controller.Pos() : Me.Pos();
            Vector3D wVel = _blocks.Controller != null && !_blocks.Controller.Cls() ? _blocks.Controller.GetShipVelocities().LinearVelocity : Mx.Zero;
            int ores = _inv.NoteFoundOre(_blocks);
            int docked = DockedOther() != null ? 1 : 0;
            string payload = AmsProtocol.EncodeStat(
                seq, Me.CubeGrid.EntityId, (int)_state, (int)_rtb, _vein.ShaftIndex, _currentDepth, drill, batt, h2,
                wPos, wVel, _blocks.MinerRadius, _wantDock ? 1 : 0, ores, _motherPbId, docked, _shadowPhase ? 1 : 0,
                _vein.HasPlan && _blocks.Controller != null ? DrillDepthNow() : -AmsProtocol.LimNone);
            _tx.EnqueueUnicast("STAT", _motherPbId, _cfg.ChannelTag, payload, _cfg.TxTicks);
            _lastStatTick = _tick;
        }

        void SendDockRequest()
        {
            int seq = _tx.NextSeq();
            string payload = AmsProtocol.EncodeDockReq(seq, Me.CubeGrid.EntityId, (int)_rtb, _motherPbId, DockedOther() != null ? 1 : 0);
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
                int statInterval = (_state >= MinerState.Undocking && _state <= MinerState.FinalDocking) ? 30 : 120;
                if (_tick - _lastStatTick >= statInterval)
                    SendStatus();
            }
        }
    }
}
