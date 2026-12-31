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

        // Half-size of a box (half-extents in grid axes X Right, Y Up, Z Backward of gm) along a world direction: the box
        // measured per axis (width, height, length), never one radius. (A real-block hull walk with ladder trim lived here
        // until 31 Dec 2026, Grid Systems e40a0b0; hangar landings may need real blocks again later.)
        public static double HalfAlong(MatrixD gm, Vector3D half, Vector3D d)
        {
            var l = d.Length();
            if (l < 1e-6) return 0;
            d /= l;
            return half.X * Math.Abs(Vector3D.Dot(d, gm.Right)) + half.Y * Math.Abs(Vector3D.Dot(d, gm.Up)) + half.Z * Math.Abs(Vector3D.Dot(d, gm.Backward));
        }
    }
}
