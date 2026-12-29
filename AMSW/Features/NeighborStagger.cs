using System;
using VRageMath;

namespace IngameScript
{
    partial class Program
    {
        // Neighbour depth stagger. Shafts are spaced by the drill cut, so a neighbour's hull can reach into this worker's
        // wide (rear) section. The mother sends LIM limits on the drill-center depth along DigDir (measured from the job
        // plane): maxDepth (do not advance past it, reverse back to it when it moves out) and minDepth (do not back out past it).
        double _limMax = Mx.DMax, _limMin = Mx.DMin;
        int _limTick = -9999, _nbHoldTick = -9999;

        void NbReset()
        {
            _limMax = Mx.DMax;
            _limMin = Mx.DMin;
        }

        void TakeLimits(string[] p)
        {
            double mx, mn;
            if (p.Length < 4 || !AmsProtocol.TryParseDouble(p[2], out mx) || !AmsProtocol.TryParseDouble(p[3], out mn)) return;
            if (_state < MinerState.TransitToStandoff || _state > MinerState.BackingOut) return;
            _limMax = mx >= AmsProtocol.LimNone ? Mx.DMax : mx;
            _limMin = mn <= -AmsProtocol.LimNone ? Mx.DMin : mn;
            _limTick = _tick;
        }

        // Holding for a neighbour is waiting, not stuck, while the mother keeps updating the limits (10 s).
        bool NbHolding()
        {
            return _tick - _nbHoldTick <= 2 && _tick - _limTick < 600;
        }

        double StandoffDepth()
        {
            return -Mx.Max(_vein.SafeStandoff, _vein.StandoffDist);
        }

        // True while a neighbour keeps this worker short of its standoff point.
        bool EntryHeld()
        {
            if (_limMax >= StandoffDepth() + 0.05) { NbNoteClear(); return false; }
            NbHold("Neighbor: wait");
            return true;
        }

        // Standoff point, pulled back along the shaft axis while a neighbour holds the entry.
        Vector3D HeldStandoffPos()
        {
            return _limMax < StandoffDepth() ? _vein.CurrentEntryPos() + _vein.DigDir * _limMax : _vein.CurrentStandoffPos();
        }

        // Clamps the axial command of TickShaftMotion (sign > 0 digs forward, < 0 reverses) so the worker brakes to a stop
        // at its limit; more than 0.3 m past maxDepth it reverses back (yields to a neighbour that is backing out).
        void NbClamp(double depth, ref double v, ref int sign)
        {
            NbClampCore(depth, ref v, ref sign);
            NbNoteClear();
        }

        void NbClampCore(double depth, ref double v, ref int sign)
        {
            if (sign > 0)
            {
                if (_limMax >= Mx.DMax) return;
                double a = Mx.Max(0.4, _flight.ShaftBrakeAccel(_blocks, _cfg) * 0.85);
                double room = _limMax - depth;
                if (room < -0.3)
                {
                    sign = -1;
                    v = Mx.Min(_cfg.BackoutSpeed, Math.Sqrt(2.0 * a * -room));
                    NbHold("Neighbor: yielding");
                    return;
                }
                double cap = Math.Sqrt(2.0 * a * Mx.Max(0.0, room - 0.1));
                if (cap < v) { v = cap < 0.05 ? 0.0 : cap; if (v == 0.0) NbHold("Neighbor: hold"); }
            }
            else
            {
                if (_limMin <= Mx.DMin) return;
                double a = Mx.Max(0.4, _flight.ShaftBrakeAccel(_blocks, _cfg, 5) * 0.85);
                double cap = Math.Sqrt(2.0 * a * Mx.Max(0.0, depth - _limMin - 0.1));
                if (cap < v) { v = cap < 0.05 ? 0.0 : cap; if (v == 0.0) NbHold("Neighbor: hold backout"); }
            }
        }

        void NbNoteClear()
        {
            if (_nbHoldTick != _tick && _shaftNote.StartsWith("Neighbor", StringComparison.Ordinal)) SetShaftNote("");
        }

        void NbHold(string note)
        {
            _nbHoldTick = _tick;
            SetShaftNote(note);
        }
    }
}
