using System;
using System.Collections.Generic;
using Sandbox.ModAPI.Ingame;
using VRageMath;

namespace IngameScript
{
    partial class Program
    {
        readonly ShaftPlan _plan = new ShaftPlan();
        bool _jobClosing;
        bool _emergency;

        // True when every ore this job has found, and that has a quota, has reached it.
        bool JobShouldStop()
        {
            return _plan.Active && QuotaReached();
        }

        bool Seen(WorkerEntry w)
        {
            return w != null && w.LastSeenTick >= 0 && (_tick - w.LastSeenTick) <= 600;
        }

        // Regular docks only. Emergency overflow is not in Connectors, so it does not make connectors shared.
        bool ShareConnectors()
        {
            var alive = 0;
            for (var i = 0; i < _registry.Workers.Cnt(); i++)
                if (Seen(_registry.Workers[i])) alive++;
            var conns = 0;
            for (var i = 0; i < _blocks.Connectors.Cnt(); i++)
            {
                var c = _blocks.Connectors[i];
                if (c != null && !c.Cls() && c.IsWorking && !c.ThrowOut) conns++;
            }
            return alive > conns;
        }

        bool JobBlocksNewTarget()
        {
            return _plan.Active || _jobClosing;
        }

        void CancelJob()
        {
            PauseJob();
            _plan.Clear();
            ClearJobOres();
        }

        // recall / dock / stop: the job is kept (paused); 'mine' on the same target resumes it.
        void PauseJob()
        {
            _plan.Pause();
            _jobClosing = false;
            _stopForQuota = false;
            for (var i = 0; i < _registry.Workers.Cnt(); i++)
            {
                var w = _registry.Workers[i];
                w.SentJob = 0;
                w.SentQ = -999;
                w.SentR = -999;
                w.HeadExcluded = false;
                w.HoverCommanded = false;
                w.HoverLatched = false;
            }
        }

        // Clears a commanded hover once the worker has left it. A status that still shows the
        // state the command found them in is left alone, so a stale report cannot cancel the send.
        void NoteHoverRelease(WorkerEntry w, int prevState)
        {
            if (w == null || !w.HoverCommanded) return;
            var s = w.StateCode;
            if (s == StUndocking || IsShadowPhase(s, w.ShadowPhase))
            {
                w.HoverLatched = true;
                return;
            }
            var left = w.HoverLatched || (s != prevState && (IsParkedState(s) || IsDockingState(s)));
            if (!left) return;
            w.HoverCommanded = false;
            w.HoverLatched = false;
        }

        void NoteWorkerHead(WorkerEntry w, double sx, double sy, int hex, double hover, double radius)
        {
            if (w == null) return;
            if (sx > 1.5) w.SpacingX = sx;
            if (sy > 1.5) w.SpacingY = sy;
            w.HexHead = hex != 0;
            if (hover >= 5.0 && hover <= 150.0) w.HoverClearance = hover;
            if (radius > 0.5 && radius < 80.0) w.ReportedRadius = radius;
            w.HasHead = w.SpacingX > 1.5 && w.SpacingY > 1.5;
            EnsureSlot(w);
        }

        void EnsureSlot(WorkerEntry w)
        {
            if (w.HoverSlot >= 0)
            {
                // Two workers saved with the same slot would share one hover spot and lane: give this one a free slot.
                var dup = false;
                for (var i = 0; i < _registry.Workers.Cnt(); i++)
                {
                    var o = _registry.Workers[i];
                    if (o != w && o.HoverSlot == w.HoverSlot) { dup = true; break; }
                }
                if (!dup) return;
                w.HoverSlot = -1;
            }
            var n = _registry.Workers.Cnt() + 1;
            for (var s = 0; s < n; s++)
            {
                var used = false;
                for (var i = 0; i < _registry.Workers.Cnt(); i++)
                {
                    var o = _registry.Workers[i];
                    if (o != w && o.HoverSlot == s) { used = true; break; }
                }
                if (!used) { w.HoverSlot = s; return; }
            }
        }

        bool TryReadSpacing(out double sx, out double sy, out string why)
        {
            sx = 0;
            sy = 0;
            why = "";
            var any = false;
            // Widest reach on each side over all workers (asymmetric or mixed hulls): sideways pitch >= maxL + maxR,
            // row pitch >= maxD + maxU. Skipped for a worker whose own pitch is below its hull (ShaftSpacing override).
            double hl = 0.0, hr = 0.0, hd = 0.0, hu = 0.0;
            for (var i = 0; i < _registry.Workers.Cnt(); i++)
            {
                var w = _registry.Workers[i];
                if (!w.HasHead || !Seen(w)) continue;
                if (w.SpacingX > sx) sx = w.SpacingX;
                if (w.SpacingY > sy) sy = w.SpacingY;
                any = true;
                double wl = HullExt(w, 0), wr = HullExt(w, 1), wd = HullExt(w, 2), wu = HullExt(w, 3);
                if (w.SpacingX >= wl + wr - 0.05) { hl = Max(hl, wl); hr = Max(hr, wr); }
                if (w.SpacingY >= wd + wu - 0.05) { hd = Max(hd, wd); hu = Max(hu, wu); }
            }
            if (!any)
            {
                why = "No drill head reported yet";
                return false;
            }
            // Brick rows for every head: sy is the row pitch (worker's nested cut pitch, floored by the widest hull up + down).
            sx = Max(sx, hl + hr);
            sy = Max(sy, hd + hu);
            sx = Max(1.6, sx + _cfg.GapHorizontal);
            sy = Max(1.6, sy + _cfg.GapVertical);
            return true;
        }

        // Row-to-row distance of the plan.
        double PlanRowPitch()
        {
            return _plan.SpacingY;
        }

        // Largest head sets spacing. A later larger head is held off the lattice.
        void MarkHeads()
        {
            if (!_plan.Active) return;
            for (var i = 0; i < _registry.Workers.Cnt(); i++)
            {
                var w = _registry.Workers[i];
                if (!w.HasHead)
                {
                    w.HeadExcluded = false;
                    continue;
                }
                // Compared against the pitch before the mother's gaps, so a negative gap never holds a worker back.
                var bad = w.SpacingX > _plan.SpacingX - _plan.GapX + 0.05
                    || w.SpacingY > _plan.SpacingY - _plan.GapY + 0.05;
                if (bad && !w.HeadExcluded)
                {
                    w.HeadExcluded = true;
                    _lastAction = w.Name + " held: drill head does not fit this job";
                    _displayDirty = true;
                }
                else if (!bad)
                    w.HeadExcluded = false;
            }
        }

        void TryMine(bool setDepth, double depth)
        {
            if (!_lidar.HasTarget)
            {
                _lastAction = "Run scan first";
                return;
            }
            if (_jobClosing)
            {
                _lastAction = "Job finishing. dock or stop first.";
                return;
            }
            if (_plan.Active && !_plan.NearTarget(_lidar.HitPos, _lidar.DigDir))
            {
                _lastAction = TxJobRunningDockOr;
                return;
            }
            if (setDepth)
            {
                _cfg.MaxDepth = depth;
                if (_plan.Active) _plan.MaxDepth = depth;
            }

            var resumed = false;
            if (!_plan.Active && _plan.Paused && _plan.NearTarget(_lidar.HitPos, _lidar.DigDir) && Vector3D.DistanceSquared(Me.Pos(), _plan.Origin) <= 25e6)
            {
                _plan.Active = resumed = true;
                _plan.Paused = false;
            }
            if (!_plan.Active)
            {
                double sx, sy;
                string why;
                if (!TryReadSpacing(out sx, out sy, out why))
                {
                    _lastAction = why;
                    return;
                }
                _jobCounter++;
                var up = _lidar.ScanUp.Lsq() > 0.01 ? _lidar.ScanUp : ControllerUp();
                ClearJobOres();
                _plan.Begin(_jobCounter, _lidar.HitPos, _lidar.DigDir, up, sx, sy, _cfg.StandoffDist, _cfg.MaxDepth);
                _plan.GapX = _cfg.GapHorizontal; _plan.GapY = _cfg.GapVertical;
                // Brick rows: every other row shifts by half the locked pitch (hull maximum and gap included).
                _plan.RowShiftX = _plan.SpacingX * 0.5; _plan.ColShiftY = 0.0;
            }

            MarkHeads();
            SeedShaftsForReady();
            var sent = LaunchReady();
            if (sent <= 0)
                _lastAction = "No ready worker for this job";
            else
                _lastAction = "Launched " + sent + " workers (depth " + _cfg.MaxDepth.F0() + "m)";
            if (resumed) _lastAction = "Resumed job #" + _plan.JobId + ": " + _lastAction;
            Save();
        }

        Vector3D ControllerUp()
        {
            if (_blocks.Controller != null && !_blocks.Controller.Cls())
                return _blocks.Controller.Wm().Up;
            return VUp;
        }

        // Opens neighbour shafts so each ready worker can start on its own shaft right away.
        void SeedShaftsForReady()
        {
            if (!_plan.Active) return;
            var ready = 0;
            for (var i = 0; i < _registry.Workers.Cnt(); i++)
            {
                var w = _registry.Workers[i];
                if (!w.HasHead || w.HeadExcluded || !Seen(w)) continue;
                int q, r, idx;
                if (ReadyForLaunch(w) || _plan.TryGetOwner(w.WorkerPbId, out q, out r, out idx)) ready++;
            }
            _plan.SeedForWorkers(ready);
            SeedSeparatedShafts();
        }

        // Active-miner separation. The shaft grid is sized on the drill head, so two miners whose hulls are
        // wider than their drills must not dig shafts that are too close at the same time.
        // Margin between hulls: half a small-grid block; the worker pitch floor adds half its own block (0.25 m small, 1.25 m large).
        const double MinerSeparationGap = 0.25;
        // Full hulls that touch or nearly touch (clearance down to -TouchTol) count as clear: the sideways pitch is the full
        // hull width with no gap, so same-row neighbours may work side by side.
        const double TouchTol = 0.1;
        readonly List<double> _blkX = new List<double>(16);
        readonly List<double> _blkY = new List<double>(16);
        readonly List<WorkerEntry> _blkW = new List<WorkerEntry>(16);
        readonly List<long> _blkOwner = new List<long>(16);
        bool[] _shaftAllowed = new bool[0];

        double WorkerHullW(WorkerEntry w)
        {
            if (w == null) return 3.2;
            if (w.HullW > 0.5) return w.HullW;
            if (w.SpacingX > 1.5) return w.SpacingX;
            var rad = w.ReportedRadius > 0.5 ? w.ReportedRadius : w.MinerRadius;
            return rad > 0.5 ? 2.0 * rad : 3.2;
        }

        double WorkerHullH(WorkerEntry w)
        {
            if (w == null) return 3.2;
            if (w.HullH > 0.5) return w.HullH;
            if (w.SpacingY > 1.5) return w.SpacingY;
            var rad = w.ReportedRadius > 0.5 ? w.ReportedRadius : w.MinerRadius;
            return rad > 0.5 ? 2.0 * rad : 3.2;
        }

        // True while the worker still holds its assigned shaft and is not on the way home.
        // Docked/idle/undocking/transit/shadow workers that own a shaft are going to it or working it.
        bool OwnsShaftForWork(WorkerEntry o, out int q, out int r)
        {
            int idx;
            q = 0;
            r = 0;
            if (!_plan.TryGetOwner(o.WorkerPbId, out q, out r, out idx)) return false;
            var s = o.StateCode;
            if (s == StReturning || s == StFinalDock) return false;
            if (s == StDockApproach && !o.ShadowPhase) return false;
            return true;
        }

        // Hull reach from the drill center: side 0 left, 1 right, 2 down, 3 up. Falls back to half the hull size.
        double HullExt(WorkerEntry w, int side)
        {
            var e = w == null ? 0.0 : side == 0 ? w.HullLeft : side == 1 ? w.HullRight : side == 2 ? w.HullDown : w.HullUp;
            if (e > 0.05) return e;
            return 0.5 * (side < 2 ? WorkerHullW(w) : WorkerHullH(w));
        }

        void AddBlocker(WorkerEntry o, int q, int r)
        {
            double x, y;
            _plan.CellOffset(q, r, out x, out y);
            for (var i = 0; i < _blkOwner.Cnt(); i++)
            {
                if (_blkOwner[i] == o.WorkerPbId && Abs(_blkX[i] - x) < 0.01 && Abs(_blkY[i] - y) < 0.01) return;
            }
            _blkX.Add(x);
            _blkY.Add(y);
            _blkW.Add(o);
            _blkOwner.Add(o.WorkerPbId);
        }

        // Collects shafts held by every worker except 'self'.
        void CollectBlockers(WorkerEntry self)
        {
            _blkX.Clear();
            _blkY.Clear();
            _blkW.Clear();
            _blkOwner.Clear();
            for (var i = 0; i < _registry.Workers.Cnt(); i++)
            {
                var o = _registry.Workers[i];
                if (o == self) continue;
                if (!IsShaftState(o.StateCode)) o.HasPrevHold = false;
                int oq, orr;
                if (OwnsShaftForWork(o, out oq, out orr))
                    AddBlocker(o, oq, orr);
                // Still inside or backing out of the last shaft it was given, even if its result already released it.
                if (IsShaftState(o.StateCode))
                {
                    if (o.HoldQ != -999) AddBlocker(o, o.HoldQ, o.HoldR);
                    if (o.HasPrevHold) AddBlocker(o, o.PrevHoldQ, o.PrevHoldR);
                }
            }
        }

        // Two miners may work shafts together when the shaft distance fits both full hulls plus the margin on the width
        // axis or on the height axis (hull reach measured from each drill center). Closer (drill-cut pitch) only when the
        // in-shaft parts fit, and only in the stagger pass when the busy neighbour is deep enough (EntryStaggerOk).
        bool ConflictsWithBlockers(WorkerEntry w, int q, int r)
        {
            double cx, cy;
            _plan.CellOffset(q, r, out cx, out cy);
            for (var i = 0; i < _blkX.Cnt(); i++)
            {
                var dx = cx - _blkX[i];
                var dy = cy - _blkY[i];
                // Small tolerance so neighbours at exactly the lattice pitch may mine together.
                if (PairClear(w, _blkW[i], dx, dy, false) >= -TouchTol) continue;
                if (PairClear(w, _blkW[i], dx, dy, true) < MinerSeparationGap - 0.05) return true;
                if (!EntryStaggerOk(w, _blkW[i])) return true;
            }
            return false;
        }

        // Marks frontier cells that keep worker w clear of every other active miner's shaft.
        // Returns false when the frontier is not empty but every open shaft is blocked.
        bool BuildAllowedShafts(WorkerEntry w)
        {
            CollectBlockers(w);
            MotherBox();
            var n = _plan.FrontierCount;
            if (_shaftAllowed.Length < n) _shaftAllowed = new bool[n + 16];
            var any = false;
            var behind = false;
            // One pass: every shaft that is clear or depth-staggered is allowed, so the nearest open shaft to (0,0) wins,
            // including one right beside a busy neighbour. No preference for non-neighbouring shafts.
            for (var i = 0; i < n; i++)
            {
                int q, r;
                _plan.GetFrontierCell(i, out q, out r);
                var ok = _blkX.Cnt() == 0 || !ConflictsWithBlockers(w, q, r);
                if (ok && StandoffInMother(w, q, r)) { ok = false; behind = true; }
                _shaftAllowed[i] = ok;
                if (ok) any = true;
            }
            if (!any && behind && _lastAction != TxBehindMother) { _lastAction = TxBehindMother; _displayDirty = true; }
            return any || n == 0;
        }

        const string TxBehindMother = "Shaft standoff inside mother: move mother";
        Vector3D _mbC, _mbH;

        void MotherBox()
        {
            double rad;
            _blocks.ComputeMotherBounds(MeGrid, out _mbC, out _mbH, out rad);
        }

        // The point a worker waits at before entering (standoff in front of the shaft) lies inside the mother's hull box
        // grown by the worker's radius + 2 m: the worker could never reach it, so that shaft is not handed out.
        bool StandoffInMother(WorkerEntry w, int q, int r)
        {
            var p = _plan.CellWorld(q, r) - _plan.DigDir * Max(_plan.SafeStandoff, _plan.Standoff);
            return DistanceToObb(p, _mbC, MeGrid.Wm(), _mbH) < Max(5.0, w.ReportedRadius) + 2.0;
        }

        bool TryAssignSeparated(WorkerEntry w, out int q, out int r, out int idx)
        {
            BuildAllowedShafts(w);
            var ok = _plan.TryAssign(w.WorkerPbId, _shaftAllowed, out q, out r, out idx);
            return ok;
        }

        // Opens more rings around (0,0) until the ready workers can each get a shaft that keeps them
        // clear of the shafts already taken, so a second miner starts right away instead of waiting.
        void SeedSeparatedShafts()
        {
            if (!_plan.Active) return;
            var ring = 1;
            while (ring < 32 && !ReadyWorkersCanSeparate())
            {
                _plan.OpenRing(ring);
                ring++;
            }
        }

        bool ReadyWorkersCanSeparate()
        {
            _blkX.Clear();
            _blkY.Clear();
            _blkW.Clear();
            _blkOwner.Clear();
            // Shafts already owned by workers block their neighbours.
            for (var i = 0; i < _registry.Workers.Cnt(); i++)
            {
                var o = _registry.Workers[i];
                int oq, orr;
                if (OwnsShaftForWork(o, out oq, out orr))
                    AddBlocker(o, oq, orr);
            }
            var placed = 0;
            for (var i = 0; i < _registry.Workers.Cnt(); i++)
            {
                var w = _registry.Workers[i];
                if (!w.HasHead || w.HeadExcluded || !Seen(w)) continue;
                int oq, orr, idx;
                if (_plan.TryGetOwner(w.WorkerPbId, out oq, out orr, out idx)) continue;
                if (!ReadyForLaunch(w)) continue;
                MotherBox();
                var n = _plan.FrontierCount;
                if (_shaftAllowed.Length < n) _shaftAllowed = new bool[n + 16];
                for (var k = 0; k < n; k++)
                {
                    int q, r;
                    _plan.GetFrontierCell(k, out q, out r);
                    var taken = false;
                    double x, y;
                    _plan.CellOffset(q, r, out x, out y);
                    for (var b = 0; b < _blkX.Cnt() && !taken; b++)
                        if (Abs(_blkX[b] - x) < 0.01 && Abs(_blkY[b] - y) < 0.01) taken = true;
                    _shaftAllowed[k] = !taken && !ConflictsWithBlockers(w, q, r) && !StandoffInMother(w, q, r);
                }
                int best;
                if (!_plan.TryPickFrontier(_shaftAllowed, out best)) return false;
                int bq, br;
                _plan.GetFrontierCell(best, out bq, out br);
                AddBlocker(w, bq, br);
                placed++;
            }
            return true;
        }

        int LaunchReady()
        {
            var n = 0;
            for (var i = 0; i < _registry.Workers.Cnt(); i++)
            {
                var w = _registry.Workers[i];
                if (!ReadyForLaunch(w)) continue;
                int q, r, idx;
                var has = _plan.TryGetOwner(w.WorkerPbId, out q, out r, out idx);
                if (!has) has = TryAssignSeparated(w, out q, out r, out idx);
                SendJob(w, has, q, r, idx);
                if (has) RememberSent(w, q, r, idx);
                n++;
            }
            return n;
        }

        bool ReadyForLaunch(WorkerEntry w)
        {
            if (!w.HasHead || w.HeadExcluded || !Seen(w) || IsHelp(w.StateCode, w.RtbCode)) return false;
            if (w.HoverCommanded && !w.WantsDock)
            {
                var hs = w.StateCode;
                if (IsParkedState(hs) || hs == StUndocking || IsShadowPhase(hs, w.ShadowPhase)) return true;
            }
            // Any connector on the construct counts, including off/emergency docks and subgrid connectors.
            var docked = _blocks.FindConstructConnector(w.WorkerGridId) != null
                || _blocks.FindConnectorForGrid(w.WorkerGridId) != null;
            if (!docked) return w.StateCode == StIdle || w.StateCode == StStopped;
            return IsParkedState(w.StateCode);
        }

        void RememberSent(WorkerEntry w, int q, int r, int idx)
        {
            if (w.HoldQ != -999 && (w.HoldQ != q || w.HoldR != r) && IsShaftState(w.StateCode))
            {
                w.PrevHoldQ = w.HoldQ;
                w.PrevHoldR = w.HoldR;
                w.HasPrevHold = true;
            }
            w.HoldQ = q;
            w.HoldR = r;
            w.SentJob = _plan.JobId;
            w.SentQ = q;
            w.SentR = r;
            w.SentIdx = idx;
        }

        void TickJobCoordination()
        {
            TickQuotas();
            TickNeighborLimits();
            if (_cfg.Catalog) SendPendingVeins();
            if (_jobClosing)
            {
                if (!AnyInShaft()) _jobClosing = false;
                RefreshHoverSends();
                return;
            }
            if (!_plan.Active)
            {
                RefreshHoverSends();
                return;
            }
            MarkHeads();
            if (JobShouldStop())
            {
                _stopForQuota = true;
                FinishJob();
                return;
            }
            DeliverShafts();
            if (!_plan.HasOpenWork())
                FinishJob();
            else
                RefreshHoverSends();
        }

        bool AnyInShaft()
        {
            for (var i = 0; i < _registry.Workers.Cnt(); i++)
            {
                var s = _registry.Workers[i].StateCode;
                if (Seen(_registry.Workers[i]) && IsShaftState(s)) return true;
            }
            return false;
        }

        void DeliverShafts()
        {
            for (var i = 0; i < _registry.Workers.Cnt(); i++)
            {
                var w = _registry.Workers[i];
                if (!Seen(w) || !w.HasHead || w.HeadExcluded || w.HoverCommanded || IsHelp(w.StateCode, w.RtbCode)) continue;
                int q, r, idx;
                var has = _plan.TryGetOwner(w.WorkerPbId, out q, out r, out idx);
                if (!has)
                {
                    if (!CanTakeShaft(w)) continue;
                    if (!TryAssignSeparated(w, out q, out r, out idx)) continue;
                }
                if (w.SentJob == _plan.JobId && w.SentQ == q && w.SentR == r) continue;
                if (!ShouldDeliver(w)) continue;
                // JOB carries the dig frame. Airborne workers already have it and only accept SHF.
                var parked = IsParkedState(w.StateCode);
                if (w.SentJob != _plan.JobId && parked)
                    SendJob(w, true, q, r, idx);
                else
                    SendShaft(w, q, r, idx);
                RememberSent(w, q, r, idx);
            }
        }

        bool CanTakeShaft(WorkerEntry w)
        {
            var s = w.StateCode;
            return IsParkedState(s) || s == StTransit || IsShadowPhase(s, w.ShadowPhase);
        }

        bool ShouldDeliver(WorkerEntry w)
        {
            var s = w.StateCode;
            if (s >= StDigging && s <= StBackingOut) return false;
            if (s == StUndocking || s == StReturning || s == StFinalDock) return false;
            if (s == StDockApproach && !w.ShadowPhase) return false;
            return true;
        }

        // Job end defaults to recall: overflow docks on and every worker docks. Regular docks are granted first,
        // then overflow; a worker with no free connector waits at its own hover slot until one frees up.
        void FinishJob()
        {
            _emergency = true;
            var jobId = _plan.JobId;
            for (var i = 0; i < _registry.Workers.Cnt(); i++)
            {
                var w = _registry.Workers[i];
                if (!Seen(w) || w.HoverCommanded) continue;
                var seq = _tx.NextSeq();
                var payload = EncodeEnd(seq, jobId, 1);
                _tx.EnqueueUnicast("END_" + w.WorkerPbId, w.WorkerPbId, _cfg.ChannelTag, payload, _cfg.TxTicks);
                w.SentJob = 0;
                w.SentQ = -999;
                w.SentR = -999;
            }
            _plan.Deactivate();
            _jobClosing = true;
            _lastAction = (_stopForQuota ? "Quota reached" : "Job ended") + ". Recall: workers docking, overflow docks on";
            _stopForQuota = false;
            _displayDirty = true;
            Save();
        }

        void OnShaftResult(WorkerEntry w, int jobId, int q, int r, int expand, double oreStart, double oreEnd, double safe)
        {
            if (!_plan.Active && !_plan.Paused || jobId != _plan.JobId) return;
            _plan.AcceptResult(q, r, expand != 0, oreStart, oreEnd, safe);
            if (w != null && w.SentQ == q && w.SentR == r)
            {
                w.SentQ = -999;
                w.SentR = -999;
            }
            Save();
        }

        void SendJob(WorkerEntry w, bool hasShaft, int q, int r, int idx)
        {
            w.HoverCommanded = false;
            w.HoverLatched = false;
            ComputeWorkerSpot(w);
            var conn = _blocks.FindConstructConnector(w.WorkerGridId);
            if (conn == null) conn = _blocks.FindConnectorForGrid(w.WorkerGridId);
            if (conn == null) conn = _blocks.FindConnectorById(w.MotherConnId);
            if (conn != null)
            {
                w.MotherConnId = conn.EntityId;
                CaptureMotherDockFrame(w, conn);
            }
            w.ActiveJobId = _plan.JobId;
            w.WantsBeacon = false;

            Vector3D motherCenter, halfExt;
            double motherRadius;
            _blocks.ComputeMotherBounds(MeGrid, out motherCenter, out halfExt, out motherRadius);
            var clearDist = _cfg.MotherClearanceMargin;
            if (conn != null)
            {
                Vector3D dockPos, approachFwd, approachUp;
                ResolveMotherDockPose(w, conn, out dockPos, out approachFwd, out approachUp);
                clearDist = ComputeClearApproachDist(MeGrid, motherCenter, halfExt, dockPos, approachFwd, _cfg.MotherClearanceMargin);
            }

            var seq = _tx.NextSeq();
            var share = ShareConnectors() ? 1 : 0;
            var payload = EncodeJob(
                seq, _plan.JobId, Me.EntityId, _plan.Origin, _plan.DigDir, _plan.MaxDepth, _plan.Standoff,
                w.MotherConnId, motherCenter, motherRadius, clearDist, Me.Gid(),
                MeGrid.Wm(), halfExt, _plan.UpHint)
                + EncodeJobTail(
                    _plan.SpacingX, _plan.SpacingY, 0, hasShaft ? 1 : 0, hasShaft ? idx : 0,
                    q, r, _plan.MinOreStart, _plan.MaxOreEnd, _plan.SafeStandoff,
                    w.HovR, w.HovU, w.HovB, w.Lane.X, w.Lane.Y, w.Lane.Z, share,
                    _plan.RowShiftX, _plan.ColShiftY, 0);
            _tx.EnqueueUnicast("JOB_" + w.WorkerPbId, w.WorkerPbId, _cfg.ChannelTag, payload, _cfg.TxTicks);
            w.LastHoverTick = _tick;
            w.SentJob = _plan.JobId;
        }

        void SendShaft(WorkerEntry w, int q, int r, int idx)
        {
            var seq = _tx.NextSeq();
            var payload = EncodeShaft(seq, _plan.JobId, idx, q, r, _plan.MinOreStart, _plan.MaxOreEnd, _plan.SafeStandoff, _plan.MaxDepth, 0);
            _tx.EnqueueUnicast("SHF_" + w.WorkerPbId, w.WorkerPbId, _cfg.ChannelTag, payload, _cfg.TxTicks);
            SendHover(w, false);
        }

        void RefreshHoverSends()
        {
            for (var i = 0; i < _registry.Workers.Cnt(); i++)
            {
                var w = _registry.Workers[i];
                if (w.HoverSlot < 0 || !Seen(w)) continue;
                var s = w.StateCode;
                var reinforce = w.HoverCommanded && !w.WantsDock && (IsParkedState(s) || IsShadowPhase(s, w.ShadowPhase));
                // Waiting for a dock with none cleared: hold at the hover slot until a dock is granted.
                var dockWait = w.WantsDock && !w.DockCleared && IsDockingState(s);
                if (dockWait) reinforce = true;
                if (!reinforce)
                {
                    if (!IsAirborneState(s)) continue;
                    if (s >= StDigging && s <= StEjecting) continue;
                }
                if (_tick - w.LastHoverTick < _cfg.BeaconIntervalTicks) continue;
                SendHover(w, reinforce);
            }
        }

        void SendHover(WorkerEntry w, bool hold)
        {
            ComputeWorkerSpot(w);
            Vector3D center, half;
            double rad;
            _blocks.ComputeMotherBounds(MeGrid, out center, out half, out rad);
            var wm = MeGrid.Wm();
            var seq = _tx.NextSeq();
            var share = ShareConnectors() ? 1 : 0;
            var payload = EncodeHover(
                seq, w.HovR, w.HovU, w.HovB, w.Lane.X, w.Lane.Y, w.Lane.Z, share,
                hold ? 1 : 0, center, wm.Forward, wm.Up, half);
            _tx.EnqueueUnicast("HVR_" + w.WorkerPbId, w.WorkerPbId, _cfg.ChannelTag, payload, _cfg.TxTicks);
            w.LastHoverTick = _tick;
        }

        void ComputeWorkerSpot(WorkerEntry w)
        {
            EnsureSlot(w);
            var dig = _plan.HasFrame ? _plan.DigDir : (_lidar.HasTarget ? _lidar.DigDir : Zero);
            var upHint = _plan.UpHint;
            if (upHint.Lsq() < 0.01 && _lidar.HasTarget && _lidar.ScanUp.Lsq() > 0.01)
                upHint = _lidar.ScanUp;
            var fbF = Vector3D.Forward;
            var fbU = VUp;
            if (_blocks.Controller != null && !_blocks.Controller.Cls())
            {
                fbF = _blocks.Controller.Wm().Forward;
                fbU = _blocks.Controller.Wm().Up;
            }
            Vector3D fwd, up, right;
            BuildPlanFrame(dig, upHint, fbF, fbU, out fwd, out up, out right);

            var slot = w.HoverSlot < 0 ? 0 : w.HoverSlot;
            var side = (slot % 2 == 0) ? 1 : -1;
            var tier = (slot / 2) % 3;
            var ring = slot / 6;
            var dir = right * side + up * ((tier - 1) * 0.7) - fwd * (0.2 + ring * 0.45);
            NudgeOffConnectors(ref dir);
            if (dir.Lsq() < 1e-4) dir = right * side;
            dir.Normalize();

            Vector3D center, half;
            double rad;
            _blocks.ComputeMotherBounds(MeGrid, out center, out half, out rad);
            var wm = MeGrid.Wm();
            var support = Abs(Dot(wm.Right, dir)) * half.X
                + Abs(Dot(wm.Up, dir)) * half.Y
                + Abs(Dot(wm.Backward, dir)) * half.Z;
            var minerR = w.ReportedRadius > 0.5 ? w.ReportedRadius : 8.0;
            // HoverDistance (default 200 m) is measured from the mother's bounds centre.
            // Never closer than just outside the hull.
            var dist = _cfg.HoverDistance;
            var minDist = support + _cfg.MotherClearanceMargin + minerR;
            if (dist < minDist) dist = minDist;
            var spot = center + dir * dist;

            double lx, ly, lz;
            ToGridLocal(spot - center, wm.Forward, wm.Up, out lx, out ly, out lz);
            w.HovR = lx;
            w.HovU = ly;
            w.HovB = lz;

            var lateral = spot - center - fwd * Dot(spot - center, fwd);
            var latLen = lateral.Length();
            var keep = minerR + _cfg.MotherClearanceMargin;
            if (latLen * 0.45 > keep) keep = latLen * 0.45;
            if (latLen > 1.0) lateral *= keep / latLen;
            else lateral = right * side * keep;
            // Return lanes sit on the dock connector's approach side, so a returning worker does not
            // cross to the far side of the mother. Slot 0 is on that side; later slots fan out sideways
            // within about 60 degrees of it, and slots past that step further out on the same side.
            Vector3D dockLat;
            if (TryDockLaneDir(w, center, fwd, out dockLat))
            {
                var fanAxis = Crs(fwd, dockLat);
                var step = (slot + 1) / 2;
                var sgn = slot == 0 ? 0.0 : ((slot & 1) == 1 ? 1.0 : -1.0);
                var laneOut = keep;
                if (step > 2) laneOut += keep * 0.6 * (step - 2);
                lateral = dockLat * laneOut + fanAxis * (sgn * (step > 2 ? 2 : step) * keep * 0.85);
            }
            var hit = _plan.HasFrame ? _plan.Origin : (_lidar.HasTarget ? _lidar.HitPos : spot + fwd * 80.0);
            var stand = _plan.HasFrame && _plan.Standoff > 6.0 ? _plan.Standoff : _cfg.StandoffDist;
            w.Lane = hit - fwd * stand + lateral;
            w.HasSpot = true;
        }

        // Direction, on the shaft plane, toward the outward approach of this worker's dock connector
        // (its assigned mother connector, else the job docks averaged). False when that direction is
        // along the dig axis or unknown, so the lane keeps its hover-side offset.
        bool TryDockLaneDir(WorkerEntry w, Vector3D center, Vector3D fwd, out Vector3D dockLat)
        {
            dockLat = Zero;
            var sum = Zero;
            var own = _blocks.FindConnectorById(w.MotherConnId);
            if (own != null && !own.Cls() && (_blocks.IsRegularDock(own) || _blocks.IsEmergency(own)))
                sum = own.Pos() - center + ConnectorApproach(own, w) * 40.0;
            else
            {
                for (var i = 0; i < _blocks.Connectors.Cnt(); i++)
                {
                    var c = _blocks.Connectors[i];
                    if (c == null || c.Cls() || !c.IsWorking || c.ThrowOut) continue;
                    sum += c.Pos() - center + ConnectorApproach(c, null) * 40.0;
                }
            }
            sum -= fwd * Dot(sum, fwd);
            if (sum.Lsq() < 4.0) return false;
            dockLat = Nrm(sum);
            return true;
        }
        void NudgeOffConnectors(ref Vector3D dir)
        {
            for (var i = 0; i < _blocks.AllConnectors.Cnt(); i++)
            {
                var c = _blocks.AllConnectors[i];
                if (c == null || c.Cls() || !c.IsWorking || c.ThrowOut) continue;
                var app = GetCardinalAxis(c.Wm(), GuessDefaultConnectorAxis(c));
                if (dir.Lsq() < 1e-6) return;
                if (Dot(Nrm(dir), app) > 0.5)
                    dir = dir - app * Dot(dir, app);
            }
        }

        void TickDockGrants()
        {
            for (var i = 0; i < _registry.Workers.Cnt(); i++)
            {
                var w = _registry.Workers[i];
                var docking = w.WantsDock && IsDockingState(w.StateCode);
                if (!docking)
                {
                    w.DockCleared = false;
                    if (!w.WantsDock) w.DockQueueTick = -1;
                    continue;
                }
                if (!w.DockCleared) continue;
                var c = _blocks.FindConnectorById(w.MotherConnId);
                var stolen = c == null || !c.IsWorking || c.ThrowOut
                    || (c != null && !_blocks.IsRegularDock(c) && !_blocks.IsEmergency(c))
                    || (c.IsConn()
                        && (c.OtherConnector == null || c.OtherConnector.Gid() != w.WorkerGridId));
                // Another worker moved into the approach path after clearance: hold the incoming worker back again.
                if (stolen || ApproachPathBlocked(c, w)) w.DockCleared = false;
            }

            var passes = _blocks.Connectors.Cnt();
            if (_emergency) passes += _blocks.Emergency.Cnt();
            if (passes < 1) passes = 1;
            for (var pass = 0; pass < passes; pass++)
            {
                WorkerEntry best = null;
                for (var i = 0; i < _registry.Workers.Cnt(); i++)
                {
                    var w = _registry.Workers[i];
                    if (!w.WantsDock || w.DockCleared || w.DockQueueTick < 0) continue;
                    if (!IsDockingState(w.StateCode)) continue;
                    if (best == null || w.DockQueueTick < best.DockQueueTick) best = w;
                }
                if (best == null) return;
                var conn = PickFreeConnector(best);
                if (conn == null) return;
                if (best.MotherConnId != conn.EntityId) best.HasDockFrame = false;
                best.MotherConnId = conn.EntityId;
                best.DockCleared = true;
            }
        }

        // Regular docks first. An emergency connector is used only after the emergency command, and only when no regular dock is free.
        IMyShipConnector PickFreeConnector(WorkerEntry w)
        {
            var prefer = _blocks.FindConnectorById(w.MotherConnId);
            if (_blocks.IsRegularDock(prefer) && ConnectorReady(prefer, w))
                return prefer;
            for (var i = 0; i < _blocks.Connectors.Cnt(); i++)
            {
                var c = _blocks.Connectors[i];
                if (ConnectorReady(c, w)) return c;
            }
            if (!_emergency) return null;
            if (_blocks.IsEmergency(prefer) && ConnectorReady(prefer, w))
                return prefer;
            for (var i = 0; i < _blocks.Emergency.Cnt(); i++)
            {
                var c = _blocks.Emergency[i];
                if (ConnectorReady(c, w)) return c;
            }
            return null;
        }

        bool ConnectorReady(IMyShipConnector c, WorkerEntry w)
        {
            return ConnectorFree(c) && !ApproachBusy(c) && !ApproachPathBlocked(c, w);
        }

        double WorkerRadius(WorkerEntry w)
        {
            var r = w.ReportedRadius > 0.5 ? w.ReportedRadius : w.MinerRadius;
            return r > 0.5 ? r : 5.0;
        }

        // True when another worker, from its latest STAT position/velocity, is inside this connector's approach
        // corridor: from just behind the connector face out to the undock/hover distance, within both hulls' radii.
        // Docked workers sit on their own connector and are skipped.
        // Telemetry older than 4 s is ignored so a silent worker cannot block a dock forever.
        bool ApproachPathBlocked(IMyShipConnector c, WorkerEntry incoming)
        {
            if (c == null || c.Cls()) return false;
            var dir = ConnectorApproach(c, null);
            if (dir.Lsq() < 0.5) return false;
            var connPos = c.Pos();
            var inR = WorkerRadius(incoming);
            Vector3D mc, mh;
            double mr;
            _blocks.ComputeMotherBounds(MeGrid, out mc, out mh, out mr);
            var clearDist = ComputeClearApproachDist(MeGrid, mc, mh, connPos, dir, _cfg.MotherClearanceMargin);
            var hc = incoming.HoverClearance >= 5.0 ? incoming.HoverClearance : 25.0;
            var length = clearDist + inR + hc + 5.0;
            for (var i = 0; i < _registry.Workers.Cnt(); i++)
            {
                var o = _registry.Workers[i];
                if (o == incoming || o.WorkerGridId == incoming.WorkerGridId) continue;
                if (!o.HasTelemetry || (_tick - o.TelemetryTick) > 240) continue;
                if (o.StateCode == StDocked) continue;
                var age = Min(Max((_tick - o.TelemetryTick) / 60.0, 0.0), 2.5);
                var rel = o.Pos + o.Vel * age - connPos;
                var oR = WorkerRadius(o);
                var along = Dot(rel, dir);
                if (along < -(oR + 2.0) || along > length + oR) continue;
                var lat = (rel - dir * along).Length();
                if (lat < inR + oR + 3.0) return true;
            }
            return false;
        }

        bool ConnectorFree(IMyShipConnector c)
        {
            if (c == null || c.Cls() || !c.IsWorking || c.ThrowOut) return false;
            if (c.IsConn()) return false;
            for (var i = 0; i < _registry.Workers.Cnt(); i++)
            {
                var w = _registry.Workers[i];
                if (w.DockCleared && w.MotherConnId == c.EntityId) return false;
            }
            return true;
        }

        bool ApproachBusy(IMyShipConnector c)
        {
            var dir = ConnectorApproach(c, null);
            for (var i = 0; i < _registry.Workers.Cnt(); i++)
            {
                var w = _registry.Workers[i];
                if (!w.DockCleared) continue;
                var o = _blocks.FindConnectorById(w.MotherConnId);
                if (o == null) continue;
                if (o.EntityId == c.EntityId) return true;
                if (Dot(dir, ConnectorApproach(o, w)) > 0.72) return true;
            }
            return false;
        }

        Vector3D ConnectorApproach(IMyShipConnector c, WorkerEntry w)
        {
            var axis = (w != null && w.HasDockFrame) ? w.LocalApproachAxis : GuessDefaultConnectorAxis(c);
            return GetCardinalAxis(c.Wm(), axis);
        }

        // Shaft work (2..6) and an approach already in progress (7..9, except a shadow-phase hover hold) are left alone.
        void CommandHover(string filter)
        {
            var sent = 0;
            var kept = 0;
            var shaft = 0;
            var docking = 0;
            var matched = 0;
            var anyName = false;
            var sentName = "";
            var keptName = "";
            for (var i = 0; i < _registry.Workers.Cnt(); i++)
            {
                var w = _registry.Workers[i];
                if (filter.Length > 0 && w.Name.IxI(filter) < 0)
                    continue;
                anyName = true;
                if (!Seen(w)) continue;
                matched++;
                var s = w.StateCode;
                if (IsShaftState(s)) { shaft++; continue; }
                if (IsDockingState(s) && (!IsShadowPhase(s, w.ShadowPhase) || w.WantsDock)) { docking++; continue; }

                var c = _blocks.FindConstructConnector(w.WorkerGridId);
                if (c != null && _blocks.IsRegularDock(c) && !ShareConnectors())
                {
                    kept++;
                    keptName = w.Name;
                    continue;
                }
                w.HoverCommanded = true;
                w.HoverLatched = false;
                SendHover(w, true);
                sent++;
                sentName = w.Name;
            }

            if (!anyName && filter.Length > 0)
                _lastAction = "Worker not found: " + filter;
            else if (matched == 0)
                _lastAction = filter.Length > 0 ? "Worker not seen: " + filter : "No worker to hover";
            else if (sent == 1 && kept == 0 && shaft == 0 && docking == 0)
                _lastAction = "Hover sent to " + sentName;
            else if (sent == 0 && kept == 1 && shaft == 0 && docking == 0)
                _lastAction = keptName + " kept on dock (connectors not shared)";
            else
            {
                _lastAction = "Hover " + sent + " sent";
                if (kept > 0) _lastAction = _lastAction + ", " + kept + " kept on dock";
                if (shaft > 0) _lastAction = _lastAction + ", " + shaft + " left in shaft";
                if (docking > 0) _lastAction = _lastAction + ", " + docking + " left docking";
            }
        }

        // 'recall': same return as 'dock', plus overflow docks. Mine's handling of an in-progress return is unchanged.
        void TryEmergency()
        {
            _emergency = true;
            PauseJob();
            var seq = _tx.NextSeq();
            var payload = EncodeCmd(MsgRecall, seq, 0);
            _tx.EnqueueBroadcast("RCL", _cfg.ChannelTag, payload, _cfg.TxTicks);
            Save();
            _lastAction = "Recall: workers returning, overflow docks on";
        }

        void ClearEmergency()
        {
            _emergency = false;
            _lastAction = "Emergency docks off";
        }
    }
}
