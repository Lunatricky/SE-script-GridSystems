using System;
using VRageMath;

namespace IngameScript
{
    partial class Program
    {
        // Drill-cut shaft pitch: the in-shaft parts of neighbouring workers never touch, but a wider rear section can reach
        // a neighbour. Neighbours whose full hulls overlap sideways are kept apart along the dig axis instead:
        //  - a new shaft next to a busy one is only handed out when no other shaft is free and the busy worker is already
        //    deep enough that the new one can wait at its standoff (EntryStaggerOk);
        //  - while both are on their shafts, the shallower worker may not pass maxDepth = deeper depth - Stagger (2 m less
        //    while the deeper one backs out, so it is pushed out ahead of it) and the deeper one may not back out past
        //    minDepth = shallower depth + Stagger (TickNeighborLimits, sent as LIM).
        bool _staggerPass;

        double Ext(WorkerEntry w, int side, bool inShaft)
        {
            if (inShaft && w != null)
            {
                double e = side == 0 ? w.InL : side == 1 ? w.InR : side == 2 ? w.InD : w.InU;
                if (e > 0.05) return e;
            }
            return HullExt(w, side);
        }

        // Hull-to-hull clearance of a and b with drill centers dx, dy apart (a minus b), full hulls or in-shaft parts only.
        double PairClear(WorkerEntry a, WorkerEntry b, double dx, double dy, bool inShaft)
        {
            double cx = Mx.Abs(dx) - (dx >= 0 ? Ext(a, 0, inShaft) + Ext(b, 1, inShaft) : Ext(a, 1, inShaft) + Ext(b, 0, inShaft));
            double cy = Mx.Abs(dy) - (dy >= 0 ? Ext(a, 2, inShaft) + Ext(b, 3, inShaft) : Ext(a, 3, inShaft) + Ext(b, 2, inShaft));
            return cx > cy ? cx : cy;
        }

        static bool HasWide(WorkerEntry w)
        {
            return w.WideB > w.WideF + 0.01;
        }

        // Depth lead the deeper worker d needs over s (drill-center depths) so neither wide section is beside any part of
        // the other hull: s's wide section behind d's rear and d's wide section ahead of s's front, plus clearance
        // (half a block + 0.5 m). Negative: no wide section, no limit.
        static double Stagger(WorkerEntry s, WorkerEntry d)
        {
            if (!HasWide(s) && !HasWide(d)) return -1.0;
            double g = double.MinValue;
            if (HasWide(s)) g = d.HullBack - s.WideF;
            if (HasWide(d) && s.HullFwd + d.WideB > g) g = s.HullFwd + d.WideB;
            return Mx.Max(0.0, g) + Mx.Max(Mx.Max(s.Gap, d.Gap), 0.25) + 0.5;
        }

        // Shaft beside o's whose full hulls overlap: allowed only while o digs deep enough that w can wait at its standoff.
        bool EntryStaggerOk(WorkerEntry w, WorkerEntry o)
        {
            if (o == null || o.PlaneTick < 0 || o.StateCode < AmsProtocol.StDigging || o.StateCode > AmsProtocol.StEjecting) return false;
            double g = Stagger(w, o);
            return g >= 0.0 && o.PlaneDepth - g >= -_plan.SafeStandoff;
        }

        // Shaft column the worker physically sits in: the one it backs out of, else the one it was given.
        bool NbActive(WorkerEntry w, out int q, out int r)
        {
            q = w.HoldQ;
            r = w.HoldR;
            if (w.StateCode == AmsProtocol.StBackingOut && w.HasPrevHold) { q = w.PrevHoldQ; r = w.PrevHoldR; }
            return q != -999 && w.PlaneTick >= 0 && Seen(w) && w.StateCode >= AmsProtocol.StTransit && w.StateCode <= AmsProtocol.StBackingOut;
        }

        void TickNeighborLimits()
        {
            int n = _registry.Workers.Cnt();
            for (int i = 0; i < n; i++)
            {
                WorkerEntry w = _registry.Workers[i];
                w.NbMax = AmsProtocol.LimNone;
                w.NbMin = -AmsProtocol.LimNone;
            }
            if (_plan.HasFrame)
            {
                for (int i = 0; i < n; i++)
                {
                    WorkerEntry a = _registry.Workers[i];
                    int aq, ar;
                    if (!NbActive(a, out aq, out ar)) continue;
                    for (int j = i + 1; j < n; j++)
                    {
                        WorkerEntry b = _registry.Workers[j];
                        int bq, br;
                        if (!NbActive(b, out bq, out br)) continue;
                        double ax, ay, bx, by;
                        _plan.CellOffset(aq, ar, out ax, out ay);
                        _plan.CellOffset(bq, br, out bx, out by);
                        if (PairClear(a, b, ax - bx, ay - by, false) >= MinerSeparationGap - 0.05) continue;
                        bool aDeep = a.PlaneDepth > b.PlaneDepth || (a.PlaneDepth == b.PlaneDepth && a.WorkerPbId > b.WorkerPbId);
                        WorkerEntry d = aDeep ? a : b, s = aDeep ? b : a;
                        double g = Stagger(s, d);
                        if (g < 0.0) continue;
                        double lim = d.PlaneDepth - g - (d.StateCode == AmsProtocol.StBackingOut ? 2.0 : 0.0);
                        if (lim < s.NbMax) s.NbMax = lim;
                        if (s.PlaneDepth + g > d.NbMin) d.NbMin = s.PlaneDepth + g;
                    }
                }
            }
            for (int i = 0; i < n; i++) SendLimits(_registry.Workers[i]);
        }

        // Sent on a change of 0.25 m and every second while a limit is set; the release keeps going out for 5 s.
        void SendLimits(WorkerEntry w)
        {
            bool act = w.NbMax < AmsProtocol.LimNone || w.NbMin > -AmsProtocol.LimNone;
            if (act) w.NbActiveTick = _tick;
            else if (_tick - w.NbActiveTick > 300) return;
            bool changed = Mx.Abs(w.NbMax - w.SentNbMax) > 0.25 || Mx.Abs(w.NbMin - w.SentNbMin) > 0.25;
            if (!changed && _tick - w.NbSentTick < 60) return;
            w.SentNbMax = w.NbMax;
            w.SentNbMin = w.NbMin;
            w.NbSentTick = _tick;
            string payload = AmsProtocol.EncodeLim(_tx.NextSeq(), w.NbMax, w.NbMin);
            _tx.EnqueueUnicast("LIM_" + w.WorkerPbId, w.WorkerPbId, _cfg.ChannelTag, payload, _cfg.TxTicks);
        }
    }
}
