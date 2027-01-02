using System;
using VRageMath;

namespace IngameScript
{
    // Launch-to-slot route around the mother OBB, padded by the drone hull. VRageMath only, so GameTests can link this file.
    // Box axes match FlightMath: X = right (cross(forward, up)), Y = up, Z = forward. Half-extents are symmetric, so
    // GridGeom's Z = Backward is the same box.
    static class SlotRoute
    {
        public const double ClearPad = 3.0;

        public static double DroneRadius(Vector3D hullHalf)
        {
            return hullHalf.Length();
        }

        public static Vector3D PadHalf(Vector3D motherH, double droneRadius, double hullMargin)
        {
            var p = droneRadius + hullMargin;
            return new Vector3D(motherH.X + p, motherH.Y + p, motherH.Z + p);
        }

        public static Vector3D ToBox(Vector3D p, Vector3D c, Vector3D f, Vector3D u)
        {
            var d = p - c;
            return new Vector3D(Vector3D.Dot(d, Vector3D.Cross(f, u)), Vector3D.Dot(d, u), Vector3D.Dot(d, f));
        }

        public static Vector3D FromBox(Vector3D l, Vector3D c, Vector3D f, Vector3D u)
        {
            return c + Vector3D.Cross(f, u) * l.X + u * l.Y + f * l.Z;
        }

        public static bool IsInsideBox(Vector3D pos, Vector3D c, Vector3D f, Vector3D u, Vector3D h)
        {
            var lp = ToBox(pos, c, f, u);
            return Math.Abs(lp.X) <= h.X && Math.Abs(lp.Y) <= h.Y && Math.Abs(lp.Z) <= h.Z;
        }

        public static bool SegmentHitsBox(Vector3D a, Vector3D b, Vector3D c, Vector3D f, Vector3D u, Vector3D h)
        {
            return SegHitsLocalBox(ToBox(a, c, f, u), ToBox(b, c, f, u), h);
        }

        public static double DistanceToBox(Vector3D pos, Vector3D c, Vector3D f, Vector3D u, Vector3D h)
        {
            var lp = ToBox(pos, c, f, u);
            var dx = Math.Max(0.0, Math.Abs(lp.X) - h.X);
            var dy = Math.Max(0.0, Math.Abs(lp.Y) - h.Y);
            var dz = Math.Max(0.0, Math.Abs(lp.Z) - h.Z);
            return Math.Sqrt(dx * dx + dy * dy + dz * dz);
        }

        public static bool InSafetyZone(Vector3D pos, Vector3D c, Vector3D f, Vector3D u, Vector3D padH, double margin)
        {
            return IsInsideBox(pos, c, f, u, new Vector3D(padH.X + margin, padH.Y + margin, padH.Z + margin));
        }

        // Cap while inside the safety zone, or while the straight leg to the slot still hits the padded box.
        public static double CapSpeed(double cap, bool inZone, bool straightClear, double safeSpeed)
        {
            if (inZone || !straightClear) return Math.Min(cap, safeSpeed);
            return cap;
        }

        // No box: hold when closer than mother radius + drone radius + margin. Unknown radius uses 0.
        public static bool ShouldHold(bool hasBox, double dist, double mRad, double droneR, double margin)
        {
            if (hasBox) return false;
            var rad = mRad > 0 ? mRad : 0;
            return dist < rad + droneR + margin;
        }

        // Camera hit: empty or own grid is clear. Mother is clear only on a planned route around the padded box.
        public static bool LookHitClear(long hitId, long ownId, long motherId, bool plannedRoute)
        {
            if (hitId == 0 || hitId == ownId) return true;
            if (motherId != 0 && hitId == motherId) return plannedRoute;
            return false;
        }

        // Old FlyTo: the next point is the slot itself.
        public static Vector3D StraightGoal(Vector3D goal)
        {
            return goal;
        }

        public static Vector3D NextWaypoint(Vector3D pos, Vector3D goal, Vector3D c, Vector3D f, Vector3D u, Vector3D h, bool hasPrefer, Vector3D preferLocal, out bool isDetour, out Vector3D newPrefer)
        {
            isDetour = false;
            newPrefer = preferLocal;
            var lp = ToBox(pos, c, f, u);
            var lg = ToBox(goal, c, f, u);
            if (!SegHitsLocalBox(lp, lg, h)) return goal;
            isDetour = true;

            if (Math.Abs(lp.X) < h.X && Math.Abs(lp.Y) < h.Y && Math.Abs(lp.Z) < h.Z)
            {
                var bk = 0;
                var bs = 1.0;
                var bd = double.MaxValue;
                for (var k = 0; k < 3; k++)
                {
                    var s = lp.GetDim(k) >= 0 ? 1.0 : -1.0;
                    var pen = h.GetDim(k) - Math.Abs(lp.GetDim(k));
                    if (pen >= bd) continue;
                    bd = pen;
                }
                var bestPref = double.MaxValue;
                var found = false;
                for (var k = 0; k < 3; k++)
                {
                    var s = lp.GetDim(k) >= 0 ? 1.0 : -1.0;
                    var pen = h.GetDim(k) - Math.Abs(lp.GetDim(k));
                    if (pen > bd + 0.75) continue;
                    var o = lp;
                    o.SetDim(k, s * (h.GetDim(k) + ClearPad));
                    var dp = hasPrefer ? (o - preferLocal).LengthSquared() : pen;
                    if (found && dp >= bestPref) continue;
                    if (!hasPrefer && pen > bd + 1e-6) continue;
                    found = true; bestPref = dp; bk = k; bs = s;
                }
                var ex = lp;
                ex.SetDim(bk, bs * (h.GetDim(bk) + ClearPad));
                newPrefer = ex;
                return FromBox(ex, c, f, u);
            }

            var best = lg;
            var bestScore = double.MaxValue;
            for (var src = 0; src < 2; src++)
                for (var k = 0; k < 3; k++)
                    for (var s = -1; s <= 1; s += 2)
                    {
                        var w = src == 0 ? lp : lg;
                        w.SetDim(k, s * (h.GetDim(k) + ClearPad));
                        if (SegHitsLocalBox(lp, w, h)) continue;
                        var sc = (w - lp).Length() + (lg - w).Length();
                        if (SegHitsLocalBox(w, lg, h)) sc += 1e5;
                        if (sc < bestScore) bestScore = sc;
                    }
            var bestTie = double.MaxValue;
            for (var src = 0; src < 2; src++)
                for (var k = 0; k < 3; k++)
                    for (var s = -1; s <= 1; s += 2)
                    {
                        var w = src == 0 ? lp : lg;
                        w.SetDim(k, s * (h.GetDim(k) + ClearPad));
                        if (SegHitsLocalBox(lp, w, h)) continue;
                        var sc = (w - lp).Length() + (lg - w).Length();
                        if (SegHitsLocalBox(w, lg, h)) sc += 1e5;
                        if (sc > bestScore + 1.5) continue;
                        var tie = hasPrefer ? (w - preferLocal).LengthSquared() : sc;
                        if (tie < bestTie) { bestTie = tie; best = w; }
                    }
            if (SegHitsLocalBox(best, lg, h))
            {
                var dom = -1;
                var domOut = 0.0;
                for (var k = 0; k < 3; k++)
                {
                    var o = Math.Abs(lp.GetDim(k)) - h.GetDim(k);
                    if (o > domOut) { domOut = o; dom = k; }
                }
                var onDom = dom >= 0 && Math.Abs(Math.Abs(best.GetDim(dom)) - (h.GetDim(dom) + ClearPad)) < 0.05;
                if (onDom)
                {
                    var altScore = double.MaxValue;
                    var altTie = double.MaxValue;
                    var foundAlt = false;
                    var alt = best;
                    for (var src = 0; src < 2; src++)
                        for (var k = 0; k < 3; k++)
                        {
                            if (k == dom) continue;
                            for (var s = -1; s <= 1; s += 2)
                            {
                                var w = src == 0 ? lp : lg;
                                w.SetDim(k, s * (h.GetDim(k) + ClearPad));
                                if (SegHitsLocalBox(lp, w, h)) continue;
                                var sc = (w - lp).Length() + (lg - w).Length();
                                if (SegHitsLocalBox(w, lg, h)) sc += 1e5;
                                var tie = hasPrefer ? (w - preferLocal).LengthSquared() : sc;
                                if (!foundAlt || sc < altScore - 1.5 || (sc <= altScore + 1.5 && tie < altTie))
                                {
                                    if (!foundAlt || sc < altScore) altScore = sc;
                                    altTie = tie; alt = w; foundAlt = true;
                                }
                            }
                        }
                    if (foundAlt) best = alt;
                }
            }
            newPrefer = best;
            return FromBox(best, c, f, u);
        }

        static bool SegHitsLocalBox(Vector3D a, Vector3D b, Vector3D h)
        {
            double t0 = 0.0, t1 = 1.0;
            for (var k = 0; k < 3; k++)
            {
                var pa = a.GetDim(k);
                var d = b.GetDim(k) - pa;
                var hk = h.GetDim(k);
                if (Math.Abs(d) < 1e-9)
                {
                    if (Math.Abs(pa) > hk) return false;
                    continue;
                }
                var ta = (-hk - pa) / d;
                var tb = (hk - pa) / d;
                if (ta > tb) { var t = ta; ta = tb; tb = t; }
                if (ta > t0) t0 = ta;
                if (tb < t1) t1 = tb;
                if (t0 > t1) return false;
            }
            return true;
        }
    }
}
