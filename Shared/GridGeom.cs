using System;
using System.Collections.Generic;
using Sandbox.ModAPI.Ingame;
using VRage.Game.ModAPI.Ingame;
using VRageMath;

namespace IngameScript
{
    // Grid geometry for the new Grid Systems scripts (adapted from the AMS helpers in AmsProtocol.cs, which AMS keeps).
    static class GridGeom
    {
        static readonly List<IMyCubeGrid> _grids = new List<IMyCubeGrid>(8);
        static readonly List<IMyMechanicalConnectionBlock> _mech = new List<IMyMechanicalConnectionBlock>(16);

        // World OBB of one grid's cell bounds: centre, half-extents in the grid's axes (X Right, Y Up, Z Backward), radius.
        public static void GridBox(IMyCubeGrid g, out Vector3D center, out Vector3D half, out double radius)
        {
            double gs = g.GridSize;
            var mn = new Vector3D(g.Min.X - 0.5, g.Min.Y - 0.5, g.Min.Z - 0.5) * gs;
            var mx = new Vector3D(g.Max.X + 0.5, g.Max.Y + 0.5, g.Max.Z + 0.5) * gs;
            half = (mx - mn) * 0.5;
            center = Vector3D.Transform((mn + mx) * 0.5, g.WorldMatrix);
            radius = half.Length();
        }

        // Grids joined to root by rotors, hinges, pistons or wheels (nested too). Connector or landing-gear docks are not followed.
        public static void Construct(IMyGridTerminalSystem gts, IMyCubeGrid root, List<IMyCubeGrid> grids)
        {
            grids.Clear();
            if (root == null) return;
            grids.Add(root);
            if (gts == null) return;
            gts.GetBlocksOfType(_mech);
            var grew = true;
            for (var guard = 0; grew && guard < 32; guard++)
            {
                grew = false;
                foreach (var m in _mech)
                {
                    if (m == null || m.Closed) continue;
                    var a = m.CubeGrid;
                    var b = m.TopGrid;
                    if (a == null || b == null || a == b) continue;
                    var ai = grids.Contains(a);
                    var bi = grids.Contains(b);
                    if (ai && !bi) { grids.Add(b); grew = true; }
                    else if (bi && !ai) { grids.Add(a); grew = true; }
                }
            }
            _mech.Clear();
        }

        // Union of root and its mechanical subgrids as an OBB in refGrid's axes: world centre, half-extents, radius.
        public static void ConstructBox(IMyGridTerminalSystem gts, IMyCubeGrid root, IMyCubeGrid refGrid, out Vector3D center, out Vector3D half, out double radius)
        {
            if (refGrid == null) refGrid = root;
            Construct(gts, root, _grids);
            var rm = refGrid.WorldMatrix;
            var inv = MatrixD.Invert(rm);
            var mn = new Vector3D(double.MaxValue);
            var mx = new Vector3D(double.MinValue);
            foreach (var g in _grids)
            {
                if (g == null || g.Closed) continue;
                double gs = g.GridSize;
                var gmin = new Vector3D(g.Min.X - 0.5, g.Min.Y - 0.5, g.Min.Z - 0.5) * gs;
                var gmax = new Vector3D(g.Max.X + 0.5, g.Max.Y + 0.5, g.Max.Z + 0.5) * gs;
                var toRef = g.WorldMatrix * inv;
                for (var c = 0; c < 8; c++)
                {
                    var p = Vector3D.Transform(new Vector3D((c & 1) == 0 ? gmin.X : gmax.X, (c & 2) == 0 ? gmin.Y : gmax.Y, (c & 4) == 0 ? gmin.Z : gmax.Z), toRef);
                    mn = Vector3D.Min(mn, p);
                    mx = Vector3D.Max(mx, p);
                }
            }
            _grids.Clear();
            if (mn.X > mx.X) { GridBox(refGrid, out center, out half, out radius); return; }
            half = (mx - mn) * 0.5;
            center = Vector3D.Transform((mn + mx) * 0.5, rm);
            radius = half.Length();
        }

        // Distance along the outward axis from a point (e.g. a connector) until a box (axes of wm) is cleared, plus a margin.
        public static double ClearAlong(MatrixD wm, Vector3D center, Vector3D half, Vector3D from, Vector3D axis, double margin)
        {
            var f = axis.LengthSquared() > 0.01 ? Vector3D.Normalize(axis) : wm.Up;
            var proj = Math.Abs(Vector3D.Dot(wm.Right, f)) * half.X + Math.Abs(Vector3D.Dot(wm.Up, f)) * half.Y + Math.Abs(Vector3D.Dot(wm.Backward, f)) * half.Z;
            return Math.Max(0.0, Vector3D.Dot(center - from, f) + proj) + margin;
        }

        // True when p is inside the box (axes of wm) grown by pad.
        public static bool InBox(MatrixD wm, Vector3D center, Vector3D half, Vector3D p, double pad)
        {
            var d = p - center;
            return Math.Abs(Vector3D.Dot(d, wm.Right)) <= half.X + pad && Math.Abs(Vector3D.Dot(d, wm.Up)) <= half.Y + pad && Math.Abs(Vector3D.Dot(d, wm.Backward)) <= half.Z + pad;
        }
        // Hull from real blocks (adapted from AMSW TrimHull / AddOnLayer / ScanProfile): outer cell layers of the root grid
        // that look like add-ons are dropped (up to 6 per side): a layer is an add-on when at most 1/8 of its face is filled
        // and none of its cells holds a block origin (a small-grid ladder's cell box reaches ~2 m out from the hull).
        // Mechanical subgrids add their cell boxes. Box in root's axes (centre world, half-extents X Right, Y Up, Z Backward);
        // radius = farthest corner of each occupied cell range (layers along the longest axis) and of each subgrid box,
        // from the box centre. Returns false when the instruction budget ran low (caller keeps ConstructBox and retries).
        static readonly int[] _lo = new int[3], _hi = new int[3];
        static readonly List<Vector3D> _pts = new List<Vector3D>(64);

        static bool Busy(IMyGridProgramRuntimeInfo rt) { return rt != null && rt.CurrentInstructionCount > rt.MaxInstructionCount / 2; }

        static Vector3I Cell(int a, int k, int i, int j) { return a == 0 ? new Vector3I(k, i, j) : a == 1 ? new Vector3I(i, k, j) : new Vector3I(i, j, k); }

        // 1 add-on layer, 0 hull layer, -1 out of budget.
        static int AddOn(IMyCubeGrid g, int a, int c, IMyGridProgramRuntimeInfo rt)
        {
            int b = a == 0 ? 1 : 0, d = a == 2 ? 1 : 2;
            int filled = 0, cap = (_hi[b] - _lo[b] + 1) * (_hi[d] - _lo[d] + 1) / 8;
            for (var i = _lo[b]; i <= _hi[b]; i++)
            {
                if (Busy(rt)) return -1;
                for (var j = _lo[d]; j <= _hi[d]; j++)
                {
                    var p = Cell(a, c, i, j);
                    if (!g.CubeExists(p)) continue;
                    if (++filled > cap || g.GetCubeBlock(p) != null) return 0;
                }
            }
            return 1;
        }

        public static bool Hull(IMyGridTerminalSystem gts, IMyCubeGrid g, IMyGridProgramRuntimeInfo rt, out Vector3D center, out Vector3D half, out double radius)
        {
            GridBox(g, out center, out half, out radius);
            _lo[0] = g.Min.X; _lo[1] = g.Min.Y; _lo[2] = g.Min.Z;
            _hi[0] = g.Max.X; _hi[1] = g.Max.Y; _hi[2] = g.Max.Z;
            for (var side = 0; side < 6; side++)
            {
                var a = side >> 1;
                var top = (side & 1) != 0;
                for (var k = 0; k < 6 && _lo[a] < _hi[a]; k++)
                {
                    var r = AddOn(g, a, top ? _hi[a] : _lo[a], rt);
                    if (r < 0) return false;
                    if (r == 0) break;
                    if (top) _hi[a]--; else _lo[a]++;
                }
            }
            double gs = g.GridSize;
            var mn = new Vector3D(_lo[0] - 0.5, _lo[1] - 0.5, _lo[2] - 0.5) * gs;
            var mx = new Vector3D(_hi[0] + 0.5, _hi[1] + 0.5, _hi[2] + 0.5) * gs;
            var rm = g.WorldMatrix;
            var inv = MatrixD.Invert(rm);
            _pts.Clear();
            Construct(gts, g, _grids);
            foreach (var s in _grids)
            {
                if (s == g || s == null || s.Closed) continue;
                double ss = s.GridSize;
                var smin = new Vector3D(s.Min.X - 0.5, s.Min.Y - 0.5, s.Min.Z - 0.5) * ss;
                var smax = new Vector3D(s.Max.X + 0.5, s.Max.Y + 0.5, s.Max.Z + 0.5) * ss;
                var toRef = s.WorldMatrix * inv;
                for (var c = 0; c < 8; c++)
                {
                    var p = Vector3D.Transform(new Vector3D((c & 1) == 0 ? smin.X : smax.X, (c & 2) == 0 ? smin.Y : smax.Y, (c & 4) == 0 ? smin.Z : smax.Z), toRef);
                    mn = Vector3D.Min(mn, p);
                    mx = Vector3D.Max(mx, p);
                    _pts.Add(p);
                }
            }
            _grids.Clear();
            var cl = (mn + mx) * 0.5;
            half = (mx - mn) * 0.5;
            center = Vector3D.Transform(cl, rm);
            // Layers along the longest trimmed axis: occupied range across it, corners measured from the box centre.
            int la = _hi[0] - _lo[0] >= _hi[1] - _lo[1] ? (_hi[0] - _lo[0] >= _hi[2] - _lo[2] ? 0 : 2) : (_hi[1] - _lo[1] >= _hi[2] - _lo[2] ? 1 : 2);
            int lb = la == 0 ? 1 : 0, ld = la == 2 ? 1 : 2;
            var r2 = 0.0;
            for (var k = _lo[la]; k <= _hi[la]; k++)
            {
                int mnB = int.MaxValue, mxB = int.MinValue, mnD = int.MaxValue, mxD = int.MinValue;
                for (var i = _lo[lb]; i <= _hi[lb]; i++)
                {
                    if (Busy(rt)) return false;
                    for (var j = _lo[ld]; j <= _hi[ld]; j++)
                    {
                        if (i >= mnB && i <= mxB && j >= mnD && j <= mxD) continue;
                        if (!g.CubeExists(Cell(la, k, i, j))) continue;
                        if (i < mnB) mnB = i;
                        if (i > mxB) mxB = i;
                        if (j < mnD) mnD = j;
                        if (j > mxD) mxD = j;
                    }
                }
                if (mnB > mxB) continue;
                for (var c = 0; c < 8; c++)
                {
                    var p = Cell(la, k, (c & 2) == 0 ? mnB : mxB, (c & 4) == 0 ? mnD : mxD);
                    var s = Cell(la, (c & 1) == 0 ? -1 : 1, (c & 2) == 0 ? -1 : 1, (c & 4) == 0 ? -1 : 1);
                    var corner = (new Vector3D(p.X, p.Y, p.Z) + new Vector3D(s.X, s.Y, s.Z) * 0.5) * gs;
                    r2 = Math.Max(r2, (corner - cl).LengthSquared());
                }
            }
            foreach (var p in _pts) r2 = Math.Max(r2, (p - cl).LengthSquared());
            _pts.Clear();
            radius = r2 > 0 ? Math.Sqrt(r2) : half.Length();
            return true;
        }
    }
}
