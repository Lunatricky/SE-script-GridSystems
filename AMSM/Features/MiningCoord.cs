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
            int alive = 0;
            for (int i = 0; i < _registry.Workers.Cnt(); i++)
                if (Seen(_registry.Workers[i])) alive++;
            int conns = 0;
            for (int i = 0; i < _blocks.Connectors.Cnt(); i++)
            {
                IMyShipConnector c = _blocks.Connectors[i];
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
            _plan.Clear();
            _jobClosing = false;
            _stopForQuota = false;
            ClearJobOres();
            for (int i = 0; i < _registry.Workers.Cnt(); i++)
            {
                WorkerEntry w = _registry.Workers[i];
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
            int s = w.StateCode;
            if (s == AmsProtocol.StUndocking || AmsProtocol.IsShadowPhase(s, w.ShadowPhase))
            {
                w.HoverLatched = true;
                return;
            }
            bool left = w.HoverLatched || (s != prevState && (AmsProtocol.IsParkedState(s) || AmsProtocol.IsDockingState(s)));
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
                bool dup = false;
                for (int i = 0; i < _registry.Workers.Cnt(); i++)
                {
                    WorkerEntry o = _registry.Workers[i];
                    if (o != w && o.HoverSlot == w.HoverSlot) { dup = true; break; }
                }
                if (!dup) return;
                w.HoverSlot = -1;
            }
            int n = _registry.Workers.Cnt() + 1;
            for (int s = 0; s < n; s++)
            {
                bool used = false;
                for (int i = 0; i < _registry.Workers.Cnt(); i++)
                {
                    WorkerEntry o = _registry.Workers[i];
                    if (o != w && o.HoverSlot == s) { used = true; break; }
                }
                if (!used) { w.HoverSlot = s; return; }
            }
        }

        bool TryReadSpacing(out double sx, out double sy, out bool hex, out string why)
        {
            sx = 0;
            sy = 0;
            hex = true;
            why = "";
            bool any = false;
            // Widest reach on each side over all workers (asymmetric or mixed hulls): sideways pitch >= maxL + maxR,
            // row pitch >= maxD + maxU. Skipped for a worker whose own pitch is below its hull (ShaftSpacing override).
            double hl = 0.0, hr = 0.0, hd = 0.0, hu = 0.0;
            for (int i = 0; i < _registry.Workers.Cnt(); i++)
            {
                WorkerEntry w = _registry.Workers[i];
                if (!w.HasHead || !Seen(w)) continue;
                if (w.SpacingX > sx) sx = w.SpacingX;
                if (w.SpacingY > sy) sy = w.SpacingY;
                if (!w.HexHead) hex = false;
                any = true;
                double wl = HullExt(w, 0), wr = HullExt(w, 1), wd = HullExt(w, 2), wu = HullExt(w, 3);
                if (w.SpacingX >= wl + wr - 0.05) { hl = Mx.Max(hl, wl); hr = Mx.Max(hr, wr); }
                if (w.SpacingY * (w.HexHead ? 0.8660254 : 1.0) >= wd + wu - 0.05) { hd = Mx.Max(hd, wd); hu = Mx.Max(hu, wu); }
            }
            if (!any)
            {
                why = "No drill head reported yet";
                return false;
            }
            // Hex lattices space rows SpacingY * 0.866 apart, so row-pitch terms are divided by that factor.
            double rowF = hex ? 0.8660254 : 1.0;
            sx = Mx.Max(sx, hl + hr);
            sy = Mx.Max(sy, (hd + hu) / rowF);
            sx = Mx.Max(1.6, sx + _cfg.GapHorizontal);
            sy = Mx.Max(1.6 / rowF, sy + _cfg.GapVertical / rowF);
            return true;
        }

        // Row-to-row distance of the plan (hex lattices step rows SpacingY * 0.866 apart).
        double PlanRowPitch()
        {
            return _plan.SpacingY * (_plan.Hex ? 0.8660254 : 1.0);
        }

        // Largest head sets spacing. Hex packing only when every head at lock time is hex.
        // A later larger head, or a rectangular head on a hex job, is held off the lattice.
        void MarkHeads()
        {
            if (!_plan.Active) return;
            for (int i = 0; i < _registry.Workers.Cnt(); i++)
            {
                WorkerEntry w = _registry.Workers[i];
                if (!w.HasHead)
                {
                    w.HeadExcluded = false;
                    continue;
                }
                // Compared against the pitch before the mother's gaps, so a negative gap never holds a worker back.
                bool bad = w.SpacingX > _plan.SpacingX - _plan.GapX + 0.05
                    || w.SpacingY > _plan.SpacingY - _plan.GapY / (_plan.Hex ? 0.8660254 : 1.0) + 0.05
                    || (_plan.Hex && !w.HexHead);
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
            if (_plan.Active && !_plan.SameTarget(_lidar.HitPos, _lidar.DigDir))
            {
                _lastAction = "Job running. dock or stop first.";
                return;
            }
            if (setDepth)
            {
                _cfg.MaxDepth = depth;
                if (_plan.Active) _plan.MaxDepth = depth;
            }

            if (!_plan.Active)
            {
                double sx, sy;
                bool hex;
                string why;
                if (!TryReadSpacing(out sx, out sy, out hex, out why))
                {
                    _lastAction = why;
                    return;
                }
                _jobCounter++;
                Vector3D up = _lidar.ScanUp.Lsq() > 0.01 ? _lidar.ScanUp : ControllerUp();
                ClearJobOres();
                _plan.Begin(_jobCounter, _lidar.HitPos, _lidar.DigDir, up, sx, sy, hex, _cfg.StandoffDist, _cfg.MaxDepth);
                _plan.RowShiftX = 0.0; _plan.ColShiftY = 0.0;
                _plan.GapX = _cfg.GapHorizontal; _plan.GapY = _cfg.GapVertical;
                for (int i = 0; i < _registry.Workers.Cnt(); i++)
                {
                    WorkerEntry sw = _registry.Workers[i];
                    if (!sw.HasHead || !Seen(sw)) continue;
                    if (sw.RowShiftX > _plan.RowShiftX) _plan.RowShiftX = sw.RowShiftX;
                    if (sw.ColShiftY > _plan.ColShiftY) _plan.ColShiftY = sw.ColShiftY;
                }
                // Brick rows shift by half the locked pitch (hull maximum and gap included), not a worker's own pitch.
                if (_plan.RowShiftX > 0.01) _plan.RowShiftX = _plan.SpacingX * 0.5;
            }

            MarkHeads();
            SeedShaftsForReady();
            int sent = LaunchReady();
            if (sent <= 0)
                _lastAction = "No ready worker for this job";
            else
                _lastAction = "Launched " + sent + " workers (depth " + _cfg.MaxDepth.ToString("0") + "m)";
            Save();
        }

        Vector3D ControllerUp()
        {
            if (_blocks.Controller != null && !_blocks.Controller.Cls())
                return _blocks.Controller.Wm().Up;
            return Vector3D.Up;
        }

        // Opens neighbour shafts so each ready worker can start on its own shaft right away.
        void SeedShaftsForReady()
        {
            if (!_plan.Active) return;
            int ready = 0;
            for (int i = 0; i < _registry.Workers.Cnt(); i++)
            {
                WorkerEntry w = _registry.Workers[i];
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
            double rad = w.ReportedRadius > 0.5 ? w.ReportedRadius : w.MinerRadius;
            return rad > 0.5 ? 2.0 * rad : 3.2;
        }

        double WorkerHullH(WorkerEntry w)
        {
            if (w == null) return 3.2;
            if (w.HullH > 0.5) return w.HullH;
            if (w.SpacingY > 1.5) return w.SpacingY;
            double rad = w.ReportedRadius > 0.5 ? w.ReportedRadius : w.MinerRadius;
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
            int s = o.StateCode;
            if (s == AmsProtocol.StReturning || s == AmsProtocol.StFinalDock) return false;
            if (s == AmsProtocol.StDockApproach && !o.ShadowPhase) return false;
            return true;
        }

        // Hull reach from the drill center: side 0 left, 1 right, 2 down, 3 up. Falls back to half the hull size.
        double HullExt(WorkerEntry w, int side)
        {
            double e = w == null ? 0.0 : side == 0 ? w.HullLeft : side == 1 ? w.HullRight : side == 2 ? w.HullDown : w.HullUp;
            if (e > 0.05) return e;
            return 0.5 * (side < 2 ? WorkerHullW(w) : WorkerHullH(w));
        }

        void AddBlocker(WorkerEntry o, int q, int r)
        {
            double x, y;
            _plan.CellOffset(q, r, out x, out y);
            for (int i = 0; i < _blkOwner.Cnt(); i++)
            {
                if (_blkOwner[i] == o.WorkerPbId && Mx.Abs(_blkX[i] - x) < 0.01 && Mx.Abs(_blkY[i] - y) < 0.01) return;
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
            for (int i = 0; i < _registry.Workers.Cnt(); i++)
            {
                WorkerEntry o = _registry.Workers[i];
                if (o == self) continue;
                if (!AmsProtocol.IsShaftState(o.StateCode)) o.HasPrevHold = false;
                int oq, orr;
                if (OwnsShaftForWork(o, out oq, out orr))
                    AddBlocker(o, oq, orr);
                // Still inside or backing out of the last shaft it was given, even if its result already released it.
                if (AmsProtocol.IsShaftState(o.StateCode))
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
            for (int i = 0; i < _blkX.Cnt(); i++)
            {
                double dx = cx - _blkX[i];
                double dy = cy - _blkY[i];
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
            int n = _plan.FrontierCount;
            if (_shaftAllowed.Length < n) _shaftAllowed = new bool[n + 16];
            bool any = false;
            // One pass: every shaft that is clear or depth-staggered is allowed, so the nearest open shaft to (0,0) wins,
            // including one right beside a busy neighbour. No preference for non-neighbouring shafts.
            for (int i = 0; i < n; i++)
            {
                int q, r;
                _plan.GetFrontierCell(i, out q, out r);
                bool ok = _blkX.Cnt() == 0 || !ConflictsWithBlockers(w, q, r);
                _shaftAllowed[i] = ok;
                if (ok) any = true;
            }
            return any || n == 0;
        }

        bool TryAssignSeparated(WorkerEntry w, out int q, out int r, out int idx)
        {
            BuildAllowedShafts(w);
            bool ok = _plan.TryAssign(w.WorkerPbId, _shaftAllowed, out q, out r, out idx);
            return ok;
        }

        // Opens more rings around (0,0) until the ready workers can each get a shaft that keeps them
        // clear of the shafts already taken, so a second miner starts right away instead of waiting.
        void SeedSeparatedShafts()
        {
            if (!_plan.Active) return;
            int ring = 1;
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
            for (int i = 0; i < _registry.Workers.Cnt(); i++)
            {
                WorkerEntry o = _registry.Workers[i];
                int oq, orr;
                if (OwnsShaftForWork(o, out oq, out orr))
                    AddBlocker(o, oq, orr);
            }
            int placed = 0;
            for (int i = 0; i < _registry.Workers.Cnt(); i++)
            {
                WorkerEntry w = _registry.Workers[i];
                if (!w.HasHead || w.HeadExcluded || !Seen(w)) continue;
                int oq, orr, idx;
                if (_plan.TryGetOwner(w.WorkerPbId, out oq, out orr, out idx)) continue;
                if (!ReadyForLaunch(w)) continue;
                int n = _plan.FrontierCount;
                if (_shaftAllowed.Length < n) _shaftAllowed = new bool[n + 16];
                for (int k = 0; k < n; k++)
                {
                    int q, r;
                    _plan.GetFrontierCell(k, out q, out r);
                    bool taken = false;
                    double x, y;
                    _plan.CellOffset(q, r, out x, out y);
                    for (int b = 0; b < _blkX.Cnt() && !taken; b++)
                        if (Mx.Abs(_blkX[b] - x) < 0.01 && Mx.Abs(_blkY[b] - y) < 0.01) taken = true;
                    _shaftAllowed[k] = !taken && !ConflictsWithBlockers(w, q, r);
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
            int n = 0;
            for (int i = 0; i < _registry.Workers.Cnt(); i++)
            {
                WorkerEntry w = _registry.Workers[i];
                if (!ReadyForLaunch(w)) continue;
                int q, r, idx;
                bool has = _plan.TryGetOwner(w.WorkerPbId, out q, out r, out idx);
                if (!has) has = TryAssignSeparated(w, out q, out r, out idx);
                SendJob(w, has, q, r, idx);
                if (has) RememberSent(w, q, r, idx);
                n++;
            }
            return n;
        }

        bool ReadyForLaunch(WorkerEntry w)
        {
            if (!w.HasHead || w.HeadExcluded || !Seen(w) || AmsProtocol.IsHelp(w.StateCode, w.RtbCode)) return false;
            if (w.HoverCommanded && !w.WantsDock)
            {
                int hs = w.StateCode;
                if (AmsProtocol.IsParkedState(hs) || hs == AmsProtocol.StUndocking || AmsProtocol.IsShadowPhase(hs, w.ShadowPhase)) return true;
            }
            // Any connector on the construct counts, including off/emergency docks and subgrid connectors.
            bool docked = _blocks.FindConstructConnector(w.WorkerGridId) != null
                || _blocks.FindConnectorForGrid(w.WorkerGridId) != null;
            if (!docked) return w.StateCode == AmsProtocol.StIdle || w.StateCode == AmsProtocol.StStopped;
            return AmsProtocol.IsParkedState(w.StateCode);
        }

        void RememberSent(WorkerEntry w, int q, int r, int idx)
        {
            if (w.HoldQ != -999 && (w.HoldQ != q || w.HoldR != r) && AmsProtocol.IsShaftState(w.StateCode))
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
            for (int i = 0; i < _registry.Workers.Cnt(); i++)
            {
                int s = _registry.Workers[i].StateCode;
                if (Seen(_registry.Workers[i]) && AmsProtocol.IsShaftState(s)) return true;
            }
            return false;
        }

        void DeliverShafts()
        {
            for (int i = 0; i < _registry.Workers.Cnt(); i++)
            {
                WorkerEntry w = _registry.Workers[i];
                if (!Seen(w) || !w.HasHead || w.HeadExcluded || w.HoverCommanded || AmsProtocol.IsHelp(w.StateCode, w.RtbCode)) continue;
                int q, r, idx;
                bool has = _plan.TryGetOwner(w.WorkerPbId, out q, out r, out idx);
                if (!has)
                {
                    if (!CanTakeShaft(w)) continue;
                    if (!TryAssignSeparated(w, out q, out r, out idx)) continue;
                }
                if (w.SentJob == _plan.JobId && w.SentQ == q && w.SentR == r) continue;
                if (!ShouldDeliver(w)) continue;
                // JOB carries the dig frame. Airborne workers already have it and only accept SHF.
                bool parked = AmsProtocol.IsParkedState(w.StateCode);
                if (w.SentJob != _plan.JobId && parked)
                    SendJob(w, true, q, r, idx);
                else
                    SendShaft(w, q, r, idx);
                RememberSent(w, q, r, idx);
            }
        }

        static bool CanTakeShaft(WorkerEntry w)
        {
            int s = w.StateCode;
            return AmsProtocol.IsParkedState(s) || s == AmsProtocol.StTransit || AmsProtocol.IsShadowPhase(s, w.ShadowPhase);
        }

        static bool ShouldDeliver(WorkerEntry w)
        {
            int s = w.StateCode;
            if (s >= AmsProtocol.StDigging && s <= AmsProtocol.StBackingOut) return false;
            if (s == AmsProtocol.StUndocking || s == AmsProtocol.StReturning || s == AmsProtocol.StFinalDock) return false;
            if (s == AmsProtocol.StDockApproach && !w.ShadowPhase) return false;
            return true;
        }

        // Job end defaults to recall: overflow docks on and every worker docks. Regular docks are granted first,
        // then overflow; a worker with no free connector waits at its own hover slot until one frees up.
        void FinishJob()
        {
            _emergency = true;
            int jobId = _plan.JobId;
            for (int i = 0; i < _registry.Workers.Cnt(); i++)
            {
                WorkerEntry w = _registry.Workers[i];
                if (!Seen(w) || w.HoverCommanded) continue;
                int seq = _tx.NextSeq();
                string payload = AmsProtocol.EncodeEnd(seq, jobId, 1);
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
            if (!_plan.Active || jobId != _plan.JobId) return;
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
            IMyShipConnector conn = _blocks.FindConstructConnector(w.WorkerGridId);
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
            _blocks.ComputeMotherBounds(Me.CubeGrid, out motherCenter, out halfExt, out motherRadius);
            double clearDist = _cfg.MotherClearanceMargin;
            if (conn != null)
            {
                Vector3D dockPos, approachFwd, approachUp;
                ResolveMotherDockPose(w, conn, out dockPos, out approachFwd, out approachUp);
                clearDist = AmsProtocol.ComputeClearApproachDist(Me.CubeGrid, motherCenter, halfExt, dockPos, approachFwd, _cfg.MotherClearanceMargin);
            }

            int seq = _tx.NextSeq();
            int share = ShareConnectors() ? 1 : 0;
            string payload = AmsProtocol.EncodeJob(
                seq, _plan.JobId, Me.EntityId, _plan.Origin, _plan.DigDir, _plan.MaxDepth, _plan.Standoff,
                w.MotherConnId, motherCenter, motherRadius, clearDist, Me.CubeGrid.EntityId,
                Me.CubeGrid.Wm(), halfExt, _plan.UpHint)
                + AmsProtocol.EncodeJobTail(
                    _plan.SpacingX, _plan.SpacingY, _plan.Hex ? 1 : 0, hasShaft ? 1 : 0, hasShaft ? idx : 0,
                    q, r, _plan.MinOreStart, _plan.MaxOreEnd, _plan.SafeStandoff,
                    w.HovR, w.HovU, w.HovB, w.Lane.X, w.Lane.Y, w.Lane.Z, share,
                    _plan.RowShiftX, _plan.ColShiftY, 0);
            _tx.EnqueueUnicast("JOB_" + w.WorkerPbId, w.WorkerPbId, _cfg.ChannelTag, payload, _cfg.TxTicks);
            w.LastHoverTick = _tick;
            w.SentJob = _plan.JobId;
        }

        void SendShaft(WorkerEntry w, int q, int r, int idx)
        {
            int seq = _tx.NextSeq();
            string payload = AmsProtocol.EncodeShaft(seq, _plan.JobId, idx, q, r, _plan.MinOreStart, _plan.MaxOreEnd, _plan.SafeStandoff, _plan.MaxDepth, 0);
            _tx.EnqueueUnicast("SHF_" + w.WorkerPbId, w.WorkerPbId, _cfg.ChannelTag, payload, _cfg.TxTicks);
            SendHover(w, false);
        }

        void RefreshHoverSends()
        {
            for (int i = 0; i < _registry.Workers.Cnt(); i++)
            {
                WorkerEntry w = _registry.Workers[i];
                if (w.HoverSlot < 0 || !Seen(w)) continue;
                int s = w.StateCode;
                bool reinforce = w.HoverCommanded && !w.WantsDock && (AmsProtocol.IsParkedState(s) || AmsProtocol.IsShadowPhase(s, w.ShadowPhase));
                // Waiting for a dock with none cleared: hold at the hover slot until a dock is granted.
                bool dockWait = w.WantsDock && !w.DockCleared && AmsProtocol.IsDockingState(s);
                if (dockWait) reinforce = true;
                if (!reinforce)
                {
                    if (!AmsProtocol.IsAirborneState(s)) continue;
                    if (s >= AmsProtocol.StDigging && s <= AmsProtocol.StEjecting) continue;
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
            _blocks.ComputeMotherBounds(Me.CubeGrid, out center, out half, out rad);
            MatrixD wm = Me.CubeGrid.Wm();
            int seq = _tx.NextSeq();
            int share = ShareConnectors() ? 1 : 0;
            string payload = AmsProtocol.EncodeHover(
                seq, w.HovR, w.HovU, w.HovB, w.Lane.X, w.Lane.Y, w.Lane.Z, share,
                hold ? 1 : 0, center, wm.Forward, wm.Up, half);
            _tx.EnqueueUnicast("HVR_" + w.WorkerPbId, w.WorkerPbId, _cfg.ChannelTag, payload, _cfg.TxTicks);
            w.LastHoverTick = _tick;
        }

        void ComputeWorkerSpot(WorkerEntry w)
        {
            EnsureSlot(w);
            Vector3D dig = _plan.HasFrame ? _plan.DigDir : (_lidar.HasTarget ? _lidar.DigDir : Vector3D.Zero);
            Vector3D upHint = _plan.UpHint;
            if (upHint.Lsq() < 0.01 && _lidar.HasTarget && _lidar.ScanUp.Lsq() > 0.01)
                upHint = _lidar.ScanUp;
            Vector3D fbF = Vector3D.Forward;
            Vector3D fbU = Vector3D.Up;
            if (_blocks.Controller != null && !_blocks.Controller.Cls())
            {
                fbF = _blocks.Controller.Wm().Forward;
                fbU = _blocks.Controller.Wm().Up;
            }
            Vector3D fwd, up, right;
            AmsProtocol.BuildPlanFrame(dig, upHint, fbF, fbU, out fwd, out up, out right);

            int slot = w.HoverSlot < 0 ? 0 : w.HoverSlot;
            int side = (slot % 2 == 0) ? 1 : -1;
            int tier = (slot / 2) % 3;
            int ring = slot / 6;
            Vector3D dir = right * side + up * ((tier - 1) * 0.7) - fwd * (0.2 + ring * 0.45);
            NudgeOffConnectors(ref dir);
            if (dir.Lsq() < 1e-4) dir = right * side;
            dir.Normalize();

            Vector3D center, half;
            double rad;
            _blocks.ComputeMotherBounds(Me.CubeGrid, out center, out half, out rad);
            MatrixD wm = Me.CubeGrid.Wm();
            double support = Mx.Abs(Mx.Dot(wm.Right, dir)) * half.X
                + Mx.Abs(Mx.Dot(wm.Up, dir)) * half.Y
                + Mx.Abs(Mx.Dot(wm.Backward, dir)) * half.Z;
            double minerR = w.ReportedRadius > 0.5 ? w.ReportedRadius : 8.0;
            // HoverDistance (default 200 m) is measured from the mother's bounds centre.
            // Never closer than just outside the hull.
            double dist = _cfg.HoverDistance;
            double minDist = support + _cfg.MotherClearanceMargin + minerR;
            if (dist < minDist) dist = minDist;
            Vector3D spot = center + dir * dist;

            double lx, ly, lz;
            AmsProtocol.ToGridLocal(spot - center, wm.Forward, wm.Up, out lx, out ly, out lz);
            w.HovR = lx;
            w.HovU = ly;
            w.HovB = lz;

            Vector3D lateral = spot - center - fwd * Mx.Dot(spot - center, fwd);
            double latLen = lateral.Length();
            double keep = minerR + _cfg.MotherClearanceMargin;
            if (latLen * 0.45 > keep) keep = latLen * 0.45;
            if (latLen > 1.0) lateral *= keep / latLen;
            else lateral = right * side * keep;
            // Return lanes sit on the dock connector's approach side, so a returning worker does not
            // cross to the far side of the mother. Slot 0 is on that side; later slots fan out sideways
            // within about 60 degrees of it, and slots past that step further out on the same side.
            Vector3D dockLat;
            if (TryDockLaneDir(w, center, fwd, out dockLat))
            {
                Vector3D fanAxis = Mx.Crs(fwd, dockLat);
                int step = (slot + 1) / 2;
                double sgn = slot == 0 ? 0.0 : ((slot & 1) == 1 ? 1.0 : -1.0);
                double laneOut = keep;
                if (step > 2) laneOut += keep * 0.6 * (step - 2);
                lateral = dockLat * laneOut + fanAxis * (sgn * (step > 2 ? 2 : step) * keep * 0.85);
            }
            Vector3D hit = _plan.HasFrame ? _plan.Origin : (_lidar.HasTarget ? _lidar.HitPos : spot + fwd * 80.0);
            double stand = _plan.HasFrame && _plan.Standoff > 6.0 ? _plan.Standoff : _cfg.StandoffDist;
            w.Lane = hit - fwd * stand + lateral;
            w.HasSpot = true;
        }

        // Direction, on the shaft plane, toward the outward approach of this worker's dock connector
        // (its assigned mother connector, else the job docks averaged). False when that direction is
        // along the dig axis or unknown, so the lane keeps its hover-side offset.
        bool TryDockLaneDir(WorkerEntry w, Vector3D center, Vector3D fwd, out Vector3D dockLat)
        {
            dockLat = Vector3D.Zero;
            Vector3D sum = Vector3D.Zero;
            IMyShipConnector own = _blocks.FindConnectorById(w.MotherConnId);
            if (own != null && !own.Cls() && (_blocks.IsRegularDock(own) || _blocks.IsEmergency(own)))
                sum = own.Pos() - center + ConnectorApproach(own, w) * 40.0;
            else
            {
                for (int i = 0; i < _blocks.Connectors.Cnt(); i++)
                {
                    IMyShipConnector c = _blocks.Connectors[i];
                    if (c == null || c.Cls() || !c.IsWorking || c.ThrowOut) continue;
                    sum += c.Pos() - center + ConnectorApproach(c, null) * 40.0;
                }
            }
            sum -= fwd * Mx.Dot(sum, fwd);
            if (sum.Lsq() < 4.0) return false;
            dockLat = Mx.Nrm(sum);
            return true;
        }
        void NudgeOffConnectors(ref Vector3D dir)
        {
            for (int i = 0; i < _blocks.AllConnectors.Cnt(); i++)
            {
                IMyShipConnector c = _blocks.AllConnectors[i];
                if (c == null || c.Cls() || !c.IsWorking || c.ThrowOut) continue;
                Vector3D app = AmsProtocol.GetCardinalAxis(c.Wm(), AmsProtocol.GuessDefaultConnectorAxis(c));
                if (dir.Lsq() < 1e-6) return;
                if (Mx.Dot(Mx.Nrm(dir), app) > 0.5)
                    dir = dir - app * Mx.Dot(dir, app);
            }
        }

        void TickDockGrants()
        {
            for (int i = 0; i < _registry.Workers.Cnt(); i++)
            {
                WorkerEntry w = _registry.Workers[i];
                bool docking = w.WantsDock && AmsProtocol.IsDockingState(w.StateCode);
                if (!docking)
                {
                    w.DockCleared = false;
                    if (!w.WantsDock) w.DockQueueTick = -1;
                    continue;
                }
                if (!w.DockCleared) continue;
                IMyShipConnector c = _blocks.FindConnectorById(w.MotherConnId);
                bool stolen = c == null || !c.IsWorking || c.ThrowOut
                    || (c != null && !_blocks.IsRegularDock(c) && !_blocks.IsEmergency(c))
                    || (c.IsConn()
                        && (c.OtherConnector == null || c.OtherConnector.CubeGrid.EntityId != w.WorkerGridId));
                // Another worker moved into the approach path after clearance: hold the incoming worker back again.
                if (stolen || ApproachPathBlocked(c, w)) w.DockCleared = false;
            }

            int passes = _blocks.Connectors.Cnt();
            if (_emergency) passes += _blocks.Emergency.Cnt();
            if (passes < 1) passes = 1;
            for (int pass = 0; pass < passes; pass++)
            {
                WorkerEntry best = null;
                for (int i = 0; i < _registry.Workers.Cnt(); i++)
                {
                    WorkerEntry w = _registry.Workers[i];
                    if (!w.WantsDock || w.DockCleared || w.DockQueueTick < 0) continue;
                    if (!AmsProtocol.IsDockingState(w.StateCode)) continue;
                    if (best == null || w.DockQueueTick < best.DockQueueTick) best = w;
                }
                if (best == null) return;
                IMyShipConnector conn = PickFreeConnector(best);
                if (conn == null) return;
                if (best.MotherConnId != conn.EntityId) best.HasDockFrame = false;
                best.MotherConnId = conn.EntityId;
                best.DockCleared = true;
            }
        }

        // Regular docks first. An emergency connector is used only after the emergency command, and only when no regular dock is free.
        IMyShipConnector PickFreeConnector(WorkerEntry w)
        {
            IMyShipConnector prefer = _blocks.FindConnectorById(w.MotherConnId);
            if (_blocks.IsRegularDock(prefer) && ConnectorReady(prefer, w))
                return prefer;
            for (int i = 0; i < _blocks.Connectors.Cnt(); i++)
            {
                IMyShipConnector c = _blocks.Connectors[i];
                if (ConnectorReady(c, w)) return c;
            }
            if (!_emergency) return null;
            if (_blocks.IsEmergency(prefer) && ConnectorReady(prefer, w))
                return prefer;
            for (int i = 0; i < _blocks.Emergency.Cnt(); i++)
            {
                IMyShipConnector c = _blocks.Emergency[i];
                if (ConnectorReady(c, w)) return c;
            }
            return null;
        }

        bool ConnectorReady(IMyShipConnector c, WorkerEntry w)
        {
            return ConnectorFree(c) && !ApproachBusy(c) && !ApproachPathBlocked(c, w);
        }

        static double WorkerRadius(WorkerEntry w)
        {
            double r = w.ReportedRadius > 0.5 ? w.ReportedRadius : w.MinerRadius;
            return r > 0.5 ? r : 5.0;
        }

        // True when another worker, from its latest STAT position/velocity, is inside this connector's approach
        // corridor: from just behind the connector face out to the undock/hover distance, within both hulls' radii.
        // Docked workers sit on their own connector and are skipped.
        // Telemetry older than 4 s is ignored so a silent worker cannot block a dock forever.
        bool ApproachPathBlocked(IMyShipConnector c, WorkerEntry incoming)
        {
            if (c == null || c.Cls()) return false;
            Vector3D dir = ConnectorApproach(c, null);
            if (dir.Lsq() < 0.5) return false;
            Vector3D connPos = c.Pos();
            double inR = WorkerRadius(incoming);
            Vector3D mc, mh;
            double mr;
            _blocks.ComputeMotherBounds(Me.CubeGrid, out mc, out mh, out mr);
            double clearDist = AmsProtocol.ComputeClearApproachDist(Me.CubeGrid, mc, mh, connPos, dir, _cfg.MotherClearanceMargin);
            double hc = incoming.HoverClearance >= 5.0 ? incoming.HoverClearance : 25.0;
            double length = clearDist + inR + hc + 5.0;
            for (int i = 0; i < _registry.Workers.Cnt(); i++)
            {
                WorkerEntry o = _registry.Workers[i];
                if (o == incoming || o.WorkerGridId == incoming.WorkerGridId) continue;
                if (!o.HasTelemetry || (_tick - o.TelemetryTick) > 240) continue;
                if (o.StateCode == AmsProtocol.StDocked) continue;
                double age = Mx.Min(Mx.Max((_tick - o.TelemetryTick) / 60.0, 0.0), 2.5);
                Vector3D rel = o.Pos + o.Vel * age - connPos;
                double oR = WorkerRadius(o);
                double along = Mx.Dot(rel, dir);
                if (along < -(oR + 2.0) || along > length + oR) continue;
                double lat = (rel - dir * along).Length();
                if (lat < inR + oR + 3.0) return true;
            }
            return false;
        }

        bool ConnectorFree(IMyShipConnector c)
        {
            if (c == null || c.Cls() || !c.IsWorking || c.ThrowOut) return false;
            if (c.IsConn()) return false;
            for (int i = 0; i < _registry.Workers.Cnt(); i++)
            {
                WorkerEntry w = _registry.Workers[i];
                if (w.DockCleared && w.MotherConnId == c.EntityId) return false;
            }
            return true;
        }

        bool ApproachBusy(IMyShipConnector c)
        {
            Vector3D dir = ConnectorApproach(c, null);
            for (int i = 0; i < _registry.Workers.Cnt(); i++)
            {
                WorkerEntry w = _registry.Workers[i];
                if (!w.DockCleared) continue;
                IMyShipConnector o = _blocks.FindConnectorById(w.MotherConnId);
                if (o == null) continue;
                if (o.EntityId == c.EntityId) return true;
                if (Mx.Dot(dir, ConnectorApproach(o, w)) > 0.72) return true;
            }
            return false;
        }

        static Vector3D ConnectorApproach(IMyShipConnector c, WorkerEntry w)
        {
            int axis = (w != null && w.HasDockFrame) ? w.LocalApproachAxis : AmsProtocol.GuessDefaultConnectorAxis(c);
            return AmsProtocol.GetCardinalAxis(c.Wm(), axis);
        }

        // Shaft work (2..6) and an approach already in progress (7..9, except a shadow-phase hover hold) are left alone.
        void CommandHover(string filter)
        {
            int sent = 0;
            int kept = 0;
            int shaft = 0;
            int docking = 0;
            int matched = 0;
            bool anyName = false;
            string sentName = "";
            string keptName = "";
            for (int i = 0; i < _registry.Workers.Cnt(); i++)
            {
                WorkerEntry w = _registry.Workers[i];
                if (filter.Length > 0 && w.Name.IxI(filter) < 0)
                    continue;
                anyName = true;
                if (!Seen(w)) continue;
                matched++;
                int s = w.StateCode;
                if (AmsProtocol.IsShaftState(s)) { shaft++; continue; }
                if (AmsProtocol.IsDockingState(s) && (!AmsProtocol.IsShadowPhase(s, w.ShadowPhase) || w.WantsDock)) { docking++; continue; }

                IMyShipConnector c = _blocks.FindConstructConnector(w.WorkerGridId);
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
            CancelJob();
            int seq = _tx.NextSeq();
            string payload = AmsProtocol.EncodeCmd(AmsProtocol.MsgRecall, seq, 0);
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
