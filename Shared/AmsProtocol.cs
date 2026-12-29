using System;
using System.Collections.Generic;
using Sandbox.ModAPI.Ingame;
using VRage.Game.ModAPI.Ingame;
using VRageMath;

namespace IngameScript
{
    static class AmsProtocol
    {
        public const string DefaultTag = "AMS_V1";

        public const string MsgReg = "REG";
        public const string MsgJob = "JOB";
        public const string MsgAck = "ACK";
        public const string MsgStat = "STAT";
        public const string MsgDockReq = "DREQ";
        public const string MsgDockBcn = "DBCN";
        public const string MsgRecall = "RCL";
        public const string MsgStop = "STP";
        public const string MsgSkip = "SKP";
        public const string MsgShaft = "SHF";
        public const string MsgResult = "SRES";
        public const string MsgEnd = "END";
        public const string MsgHover = "HVR";
        public const string MsgBind = "BND";
        // Mother -> worker depth limits for neighbour stagger: LIM|seq|maxDepth|minDepth (+/-LimNone = no limit).
        public const string MsgLim = "LIM";
        public const double LimNone = 9999.0;

        public static string FmtD(double v)
        {
            return v.ToString("0.###");
        }

        public static bool TryParseDouble(string s, out double v)
        {
            v = 0;
            if (string.IsNullOrEmpty(s)) return false;
            return double.TryParse(s, out v);
        }

        public static bool TryParseLong(string s, out long v)
        {
            v = 0;
            if (string.IsNullOrEmpty(s)) return false;
            return long.TryParse(s, out v);
        }

        public static bool TryParseInt(string s, out int v)
        {
            v = 0;
            if (string.IsNullOrEmpty(s)) return false;
            return int.TryParse(s, out v);
        }

        // Bit order is shared. 0 Stone, 1 Iron, 2 Nickel, 3 Cobalt, 4 Magnesium, 5 Silicon, 6 Silver, 7 Gold, 8 Platinum, 9 Uranium.
        public const int OreCount = 10;

        public static string OreName(int index)
        {
            switch (index)
            {
                case 0: return "Stone";
                case 1: return "Iron";
                case 2: return "Nickel";
                case 3: return "Cobalt";
                case 4: return "Magnesium";
                case 5: return "Silicon";
                case 6: return "Silver";
                case 7: return "Gold";
                case 8: return "Platinum";
                case 9: return "Uranium";
                default: return "Ore";
            }
        }

        public static int OreIndex(string subtype)
        {
            if (subtype == "Stone") return 0;
            if (subtype == "Iron") return 1;
            if (subtype == "Nickel") return 2;
            if (subtype == "Cobalt") return 3;
            if (subtype == "Magnesium") return 4;
            if (subtype == "Silicon") return 5;
            if (subtype == "Silver") return 6;
            if (subtype == "Gold") return 7;
            if (subtype == "Platinum") return 8;
            if (subtype == "Uranium") return 9;
            return -1;
        }

        public static bool TryVec(string[] p, int i, out Vector3D v)
        {
            v = Vector3D.Zero;
            double x, y, z;
            if (p == null || p.Length < i + 3) return false;
            if (!TryParseDouble(p[i], out x)) return false;
            if (!TryParseDouble(p[i + 1], out y)) return false;
            if (!TryParseDouble(p[i + 2], out z)) return false;
            v = new Vector3D(x, y, z);
            return true;
        }

        // Shared so a grid-local hover offset round-trips through the OBB forward/up pair.
        public static void GridAxes(Vector3D gridF, Vector3D gridU, out Vector3D right, out Vector3D up, out Vector3D back)
        {
            Vector3D f = gridF.LengthSquared() > 0.25 ? Vector3D.Normalize(gridF) : Vector3D.Forward;
            Vector3D u0 = gridU.LengthSquared() > 0.25 ? Vector3D.Normalize(gridU) : Vector3D.Up;
            Vector3D r = Vector3D.Cross(f, u0);
            if (r.LengthSquared() < 1e-6) r = Vector3D.Cross(f, Vector3D.Up);
            r.Normalize();
            Vector3D u = Vector3D.Cross(r, f);
            if (Vector3D.Dot(u, u0) < 0) u = -u;
            if (u.LengthSquared() < 1e-6) u = u0;
            else u.Normalize();
            right = r;
            up = u;
            back = -f;
        }

        public static Vector3D FromGridLocal(Vector3D origin, Vector3D gridF, Vector3D gridU, double x, double y, double z)
        {
            Vector3D right, up, back;
            GridAxes(gridF, gridU, out right, out up, out back);
            return origin + right * x + up * y + back * z;
        }

        public static void ToGridLocal(Vector3D worldDelta, Vector3D gridF, Vector3D gridU, out double x, out double y, out double z)
        {
            Vector3D right, up, back;
            GridAxes(gridF, gridU, out right, out up, out back);
            x = Vector3D.Dot(worldDelta, right);
            y = Vector3D.Dot(worldDelta, up);
            z = Vector3D.Dot(worldDelta, back);
        }

        // Dig-aligned when digDir is set; otherwise the mother's controller axes.
        public static void BuildPlanFrame(Vector3D digDir, Vector3D upHint, Vector3D fallbackFwd, Vector3D fallbackUp, out Vector3D fwd, out Vector3D up, out Vector3D right)
        {
            Vector3D f = digDir;
            if (f.LengthSquared() < 0.25) f = fallbackFwd;
            if (f.LengthSquared() < 0.25) f = Vector3D.Forward;
            f.Normalize();
            Vector3D hint = upHint.LengthSquared() > 0.01 ? upHint : fallbackUp;
            if (hint.LengthSquared() < 0.01) hint = Vector3D.Up;
            Vector3D proj = hint - f * Vector3D.Dot(hint, f);
            if (proj.LengthSquared() < 1e-4)
            {
                Vector3D alt = Math.Abs(Vector3D.Dot(f, Vector3D.Up)) < 0.9 ? Vector3D.Up : Vector3D.Right;
                proj = alt - f * Vector3D.Dot(alt, f);
            }
            up = Vector3D.Normalize(proj);
            right = Vector3D.Normalize(Vector3D.Cross(f, up));
            fwd = f;
        }

        public static string SanitizeName(string s)
        {
            if (string.IsNullOrEmpty(s)) return "Miner";
            string r = s.Replace('|', ' ').Replace('\n', ' ').Replace('\r', ' ').Trim();
            return r.Length > 24 ? r.Substring(0, 24) : (r.Length == 0 ? "Miner" : r);
        }

        // Computes true world-space OBB center, local half-extents, and circumsphere radius for a grid.
        public static void ComputeGridBounds(IMyCubeGrid grid, out Vector3D worldCenter, out Vector3D halfExtents, out double radius)
        {
            Vector3I min = grid.Min;
            Vector3I max = grid.Max;
            double gs = grid.GridSize;
            Vector3D localMin = new Vector3D(min.X - 0.5, min.Y - 0.5, min.Z - 0.5) * gs;
            Vector3D localMax = new Vector3D(max.X + 0.5, max.Y + 0.5, max.Z + 0.5) * gs;
            Vector3D localCenter = (localMin + localMax) * 0.5;
            halfExtents = (localMax - localMin) * 0.5;
            worldCenter = Vector3D.Transform(localCenter, grid.WorldMatrix);
            radius = halfExtents.Length();
        }

        static readonly List<IMyCubeGrid> _constructGrids = new List<IMyCubeGrid>(8);
        // Optional trimmed cell box (grid-local metres) used for one grid instead of its Min/Max (worker hull without ladders).
        public static IMyCubeGrid TrimGrid { get; set; }
        public static Vector3D TrimMin { get; set; }
        public static Vector3D TrimMax { get; set; }
        static readonly List<IMyMechanicalConnectionBlock> _mechBuf = new List<IMyMechanicalConnectionBlock>(16);

        static bool ContainsGrid(List<IMyCubeGrid> grids, IMyCubeGrid g)
        {
            for (int i = 0; i < grids.Count; i++)
                if (grids[i] == g) return true;
            return false;
        }

        // Grids joined to root by rotors, hinges, pistons or wheels (followed through nested subgrids).
        // Grids docked by connectors or landing gear are never followed, so a docked ship is not part of the construct.
        public static void CollectConstructGrids(IMyGridTerminalSystem gts, IMyCubeGrid root, List<IMyCubeGrid> grids)
        {
            grids.Clear();
            if (root == null) return;
            grids.Add(root);
            if (gts == null) return;
            _mechBuf.Clear();
            gts.GetBlocksOfType<IMyMechanicalConnectionBlock>(_mechBuf);
            bool grew = true;
            int guard = 0;
            while (grew && guard < 32)
            {
                grew = false;
                guard++;
                for (int i = 0; i < _mechBuf.Count; i++)
                {
                    IMyMechanicalConnectionBlock m = _mechBuf[i];
                    if (m == null || m.Closed) continue;
                    IMyCubeGrid a = m.CubeGrid;
                    IMyCubeGrid b = m.TopGrid;
                    if (a == null || b == null || a == b) continue;
                    bool aIn = ContainsGrid(grids, a);
                    bool bIn = ContainsGrid(grids, b);
                    if (aIn && !bIn) { grids.Add(b); grew = true; }
                    else if (bIn && !aIn) { grids.Add(a); grew = true; }
                }
            }
            _mechBuf.Clear();
        }

        // Union of the whole-grid cell bounds (armor and nonfunctional blocks included) of root and its mechanical
        // subgrids, as an OBB in refGrid's axes: world centre, half-extents (X = Right, Y = Up, Z = Backward) and
        // circumsphere radius. With no subgrids this equals ComputeGridBounds(refGrid) when root == refGrid.
        public static void ComputeConstructBounds(IMyGridTerminalSystem gts, IMyCubeGrid root, IMyCubeGrid refGrid,
            out Vector3D worldCenter, out Vector3D halfExtents, out double radius)
        {
            Vector3D lmin, lmax;
            ComputeConstructBox(gts, root, refGrid, out worldCenter, out halfExtents, out radius, out lmin, out lmax);
        }

        // Same union box, also returning its min/max corners in refGrid-local coordinates (relative to refGrid origin).
        public static void ComputeConstructBox(IMyGridTerminalSystem gts, IMyCubeGrid root, IMyCubeGrid refGrid,
            out Vector3D worldCenter, out Vector3D halfExtents, out double radius, out Vector3D localMin, out Vector3D localMax)
        {
            if (refGrid == null) refGrid = root;
            CollectConstructGrids(gts, root, _constructGrids);
            MatrixD rm = refGrid.WorldMatrix;
            MatrixD inv = MatrixD.Invert(rm);
            Vector3D mn = new Vector3D(double.MaxValue);
            Vector3D mx = new Vector3D(double.MinValue);
            for (int g = 0; g < _constructGrids.Count; g++)
            {
                IMyCubeGrid grid = _constructGrids[g];
                if (grid == null || grid.Closed) continue;
                double gs = grid.GridSize;
                Vector3D gmin = new Vector3D(grid.Min.X - 0.5, grid.Min.Y - 0.5, grid.Min.Z - 0.5) * gs;
                Vector3D gmax = new Vector3D(grid.Max.X + 0.5, grid.Max.Y + 0.5, grid.Max.Z + 0.5) * gs;
                if (grid == TrimGrid) { gmin = TrimMin; gmax = TrimMax; }
                MatrixD toRef = grid.WorldMatrix * inv;
                for (int c = 0; c < 8; c++)
                {
                    Vector3D corner = new Vector3D((c & 1) == 0 ? gmin.X : gmax.X, (c & 2) == 0 ? gmin.Y : gmax.Y, (c & 4) == 0 ? gmin.Z : gmax.Z);
                    Vector3D p = Vector3D.Transform(corner, toRef);
                    mn = Vector3D.Min(mn, p);
                    mx = Vector3D.Max(mx, p);
                }
            }
            _constructGrids.Clear();
            if (mn.X > mx.X)
            {
                ComputeGridBounds(refGrid, out worldCenter, out halfExtents, out radius);
                Vector3D lc = Vector3D.Transform(worldCenter, inv);
                localMin = lc - halfExtents;
                localMax = lc + halfExtents;
                return;
            }
            localMin = mn;
            localMax = mx;
            Vector3D centerLocal = (mn + mx) * 0.5;
            halfExtents = (mx - mn) * 0.5;
            worldCenter = Vector3D.Transform(centerLocal, rm);
            radius = halfExtents.Length();
        }

        // Snaps a world direction to the nearest cardinal local axis of wm:
        // 0=Forward, 1=Backward, 2=Up, 3=Down, 4=Right, 5=Left
        public static int SnapToCardinalAxis(MatrixD wm, Vector3D worldDir)
        {
            if (worldDir.LengthSquared() < 1e-6) return 0;
            Vector3D d = Vector3D.Normalize(worldDir);
            double best = -2.0;
            int bestAxis = 0;
            for (int i = 0; i < 6; i++)
            {
                double dot = Vector3D.Dot(GetCardinalAxis(wm, i), d);
                if (dot > best) { best = dot; bestAxis = i; }
            }
            return bestAxis;
        }

        public static Vector3D GetCardinalAxis(MatrixD wm, int axis)
        {
            switch (axis)
            {
                case 1: return wm.Backward;
                case 2: return wm.Up;
                case 3: return wm.Down;
                case 4: return wm.Right;
                case 5: return wm.Left;
                default: return wm.Forward;
            }
        }

        public static int OppositeCardinalAxis(int axis)
        {
            switch (axis)
            {
                case 0: return 1;
                case 1: return 0;
                case 2: return 3;
                case 3: return 2;
                case 4: return 5;
                case 5: return 4;
                default: return 1;
            }
        }

        public static int GetPerpCardinalAxisIndex(int axis)
        {
            return (axis == 2 || axis == 3) ? 0 : 2;
        }

        public static int SnapToPerpCardinalAxis(MatrixD wm, Vector3D worldDir, int excludeAxis)
        {
            int opp = OppositeCardinalAxis(excludeAxis);
            if (worldDir.LengthSquared() < 1e-6) return GetPerpCardinalAxisIndex(excludeAxis);
            Vector3D d = Vector3D.Normalize(worldDir);
            double best = -2.0;
            int bestAxis = GetPerpCardinalAxisIndex(excludeAxis);
            for (int i = 0; i < 6; i++)
            {
                if (i == excludeAxis || i == opp) continue;
                double dot = Vector3D.Dot(GetCardinalAxis(wm, i), d);
                if (dot > best) { best = dot; bestAxis = i; }
            }
            return bestAxis;
        }

        public static MatrixD BuildAlignedMatrix(MatrixD wm, int fwdAxis, int upAxis)
        {
            if (upAxis == fwdAxis || upAxis == OppositeCardinalAxis(fwdAxis))
                upAxis = GetPerpCardinalAxisIndex(fwdAxis);
            Vector3D fwd = GetCardinalAxis(wm, fwdAxis);
            Vector3D up = GetCardinalAxis(wm, upAxis);
            return MatrixD.CreateWorld(wm.Translation, fwd, up);
        }

        // Heuristic fallback when a connector has never had a docked grid captured yet.
        public static int GuessDefaultConnectorAxis(IMyCubeBlock conn)
        {
            if (conn != null)
            {
                string sub = conn.BlockDefinition.SubtypeName;
                if (!string.IsNullOrEmpty(sub))
                {
                    string lo = sub.ToLowerInvariant();
                    if (lo.Contains("platform") || lo.Contains("pad") || lo.Contains("deck") || lo.Contains("flat"))
                        return 2; // Up
                }
            }
            return 0; // Forward
        }

        // Distance along connector's outward approachFwd from connPos to clear the grid's bounding box + safetyMargin.
        public static double ComputeClearApproachDist(IMyCubeGrid grid, Vector3D connPos, Vector3D approachFwd, double safetyMargin)
        {
            Vector3D center, half;
            double rad;
            ComputeGridBounds(grid, out center, out half, out rad);
            return ClearApproachFromBox(grid, center, half, connPos, approachFwd, safetyMargin);
        }

        // Clear approach distance using a precomputed construct box (main grid + mechanical subgrids) in grid's axes.
        public static double ComputeClearApproachDist(IMyCubeGrid grid, Vector3D center, Vector3D half, Vector3D connPos, Vector3D approachFwd, double safetyMargin)
        {
            return ClearApproachFromBox(grid, center, half, connPos, approachFwd, safetyMargin);
        }

        static double ClearApproachFromBox(IMyCubeGrid grid, Vector3D center, Vector3D half, Vector3D connPos, Vector3D approachFwd, double safetyMargin)
        {
            Vector3D fwd = approachFwd.LengthSquared() > 0.01 ? Vector3D.Normalize(approachFwd) : Vector3D.Up;
            MatrixD wm = grid.WorldMatrix;
            double projHalf = Math.Abs(Vector3D.Dot(wm.Right, fwd)) * half.X
                + Math.Abs(Vector3D.Dot(wm.Up, fwd)) * half.Y
                + Math.Abs(Vector3D.Dot(wm.Backward, fwd)) * half.Z;
            double centerAlong = Vector3D.Dot(center - connPos, fwd);
            double boxExtentPastConn = Math.Max(0.0, centerAlong + projHalf);
            return boxExtentPastConn + safetyMargin;
        }

        // boundPb and docked are trailing. Older receivers keep the earlier indexes and treat a missing tail as 0.
        // hullW/hullH (full hull size on the worker's Right/Up) are trailing after docked. Older receivers ignore them;
        // newer receivers treat a missing tail as unknown and fall back to the reported spacing or radius.
        public static string EncodeReg(int seq, long workerPbId, long workerGridId, long dockConnId, int stateCode, int battPct, int h2Pct, int drillPct, string name, double spacingX, double spacingY, int hex, double hoverClear, double radius, long boundPb, int docked, double hullW, double hullH, double hullLeft, double hullRight, double hullDown, double hullUp, double rowShift, double colShift)
        {
            return MsgReg + "|" + seq + "|" + workerPbId + "|" + workerGridId + "|" + dockConnId + "|" + stateCode + "|" + battPct + "|" + h2Pct + "|" + drillPct + "|" + SanitizeName(name)
                + "|" + FmtD(spacingX) + "|" + FmtD(spacingY) + "|" + hex + "|" + FmtD(hoverClear) + "|" + FmtD(radius)
                + "|" + boundPb + "|" + docked
                + "|" + FmtD(hullW) + "|" + FmtD(hullH)
                + "|" + FmtD(hullLeft) + "|" + FmtD(hullRight) + "|" + FmtD(hullDown) + "|" + FmtD(hullUp)
                + "|" + FmtD(rowShift) + "|" + FmtD(colShift);
        }

        // Appended to EncodeReg (indices 25-33): in-shaft reach from the drill center (left, right, down, up), hull front and
        // rear reach along the dig axis, wide section [wideF, wideB] behind the drill center (none when wideB <= wideF), clearance.
        public static string EncodeRegCut(double inL, double inR, double inD, double inU, double fwd, double back, double wideF, double wideB, double gap)
        {
            return "|" + FmtD(inL) + "|" + FmtD(inR) + "|" + FmtD(inD) + "|" + FmtD(inU) + "|" + FmtD(fwd) + "|" + FmtD(back)
                + "|" + FmtD(wideF) + "|" + FmtD(wideB) + "|" + FmtD(gap);
        }

        public static string EncodeLim(int seq, double maxDepth, double minDepth)
        {
            return MsgLim + "|" + seq + "|" + FmtD(maxDepth) + "|" + FmtD(minDepth);
        }

        // Appended to EncodeJob. Indices start at 31 (after scan-up).
        public static string EncodeJobTail(double spX, double spY, int hex, int hasShaft, int shaftIdx, int q, int r, double oreStart, double oreEnd, double safe, double hovR, double hovU, double hovB, double lx, double ly, double lz, int share, double rowShift, double colShift, int slow)
        {
            return "|" + FmtD(spX) + "|" + FmtD(spY) + "|" + hex + "|" + hasShaft + "|" + shaftIdx + "|" + q + "|" + r
                + "|" + FmtD(oreStart) + "|" + FmtD(oreEnd) + "|" + FmtD(safe)
                + "|" + FmtD(hovR) + "|" + FmtD(hovU) + "|" + FmtD(hovB)
                + "|" + FmtD(lx) + "|" + FmtD(ly) + "|" + FmtD(lz) + "|" + share
                + "|" + FmtD(rowShift) + "|" + FmtD(colShift) + "|" + slow;
        }

        public static string EncodeShaft(int seq, int jobId, int shaftIdx, int q, int r, double oreStart, double oreEnd, double safe, double maxDepth, int slow)
        {
            return MsgShaft + "|" + seq + "|" + jobId + "|" + shaftIdx + "|" + q + "|" + r + "|"
                + FmtD(oreStart) + "|" + FmtD(oreEnd) + "|" + FmtD(safe) + "|" + FmtD(maxDepth) + "|" + slow;
        }

        public static string EncodeResult(int seq, int jobId, int shaftIdx, int q, int r, int expand, double oreStart, double oreEnd, double safe, long boundPb)
        {
            return MsgResult + "|" + seq + "|" + jobId + "|" + shaftIdx + "|" + q + "|" + r + "|" + expand + "|"
                + FmtD(oreStart) + "|" + FmtD(oreEnd) + "|" + FmtD(safe) + "|" + boundPb;
        }

        public static string EncodeEnd(int seq, int jobId, int stayDock)
        {
            return MsgEnd + "|" + seq + "|" + jobId + "|" + stayDock;
        }

        // hold is 1 when the worker must fly the spot and stay there. The mother frame lets that work with no job.
        // Older receivers read the first nine fields and ignore the rest.
        public static string EncodeHover(int seq, double hovR, double hovU, double hovB, double lx, double ly, double lz, int share, int hold, Vector3D center, Vector3D fwd, Vector3D up, Vector3D half)
        {
            return MsgHover + "|" + seq + "|" + FmtD(hovR) + "|" + FmtD(hovU) + "|" + FmtD(hovB) + "|"
                + FmtD(lx) + "|" + FmtD(ly) + "|" + FmtD(lz) + "|" + share + "|" + hold + "|"
                + FmtD(center.X) + "|" + FmtD(center.Y) + "|" + FmtD(center.Z) + "|"
                + FmtD(fwd.X) + "|" + FmtD(fwd.Y) + "|" + FmtD(fwd.Z) + "|"
                + FmtD(up.X) + "|" + FmtD(up.Y) + "|" + FmtD(up.Z) + "|"
                + FmtD(half.X) + "|" + FmtD(half.Y) + "|" + FmtD(half.Z);
        }

        public static string EncodeJob(
            int seq, int jobId, long motherPbId, Vector3D hit, Vector3D dir, double maxDepth, double standoff, long motherConnId,
            Vector3D motherCenter, double motherRadius, double clearApproachDist, long motherGridId, MatrixD gridWm, Vector3D halfExt,
            Vector3D scanUp = default(Vector3D))
        {
            return MsgJob + "|" + seq + "|" + jobId + "|" + motherPbId + "|"
                + FmtD(hit.X) + "|" + FmtD(hit.Y) + "|" + FmtD(hit.Z) + "|"
                + FmtD(dir.X) + "|" + FmtD(dir.Y) + "|" + FmtD(dir.Z) + "|"
                + FmtD(maxDepth) + "|" + FmtD(standoff) + "|" + motherConnId + "|"
                + FmtD(motherCenter.X) + "|" + FmtD(motherCenter.Y) + "|" + FmtD(motherCenter.Z) + "|"
                + FmtD(motherRadius) + "|" + FmtD(clearApproachDist) + "|" + motherGridId + FmtObb(gridWm, halfExt)
                + "|" + FmtD(scanUp.X) + "|" + FmtD(scanUp.Y) + "|" + FmtD(scanUp.Z);
        }

        // shadow (trailing) is 1 while a DockApproach worker is in the shadowing phase.
        public static string EncodeAck(int seq, int jobId, long workerGridId, int stateCode, long boundPb, int shadow)
        {
            return MsgAck + "|" + seq + "|" + jobId + "|" + workerGridId + "|" + stateCode + "|" + boundPb + "|" + shadow;
        }

        public static string EncodeStat(
            int seq, long workerGridId, int stateCode, int rtbCode, int shaftIdx, double depthM, int drillPct, int battPct, int h2Pct,
            Vector3D pos, Vector3D vel, double minerRadius, int wantDock, int oreMask, long boundPb, int docked, int shadow, double planeDepth)
        {
            return MsgStat + "|" + seq + "|" + workerGridId + "|" + stateCode + "|" + rtbCode + "|" + shaftIdx + "|" + FmtD(depthM) + "|" + drillPct + "|" + battPct + "|" + h2Pct + "|"
                + FmtD(pos.X) + "|" + FmtD(pos.Y) + "|" + FmtD(pos.Z) + "|"
                + FmtD(vel.X) + "|" + FmtD(vel.Y) + "|" + FmtD(vel.Z) + "|"
                + FmtD(minerRadius) + "|" + wantDock + "|" + oreMask + "|" + boundPb + "|" + docked + "|" + shadow + "|" + FmtD(planeDepth);
        }

        public static string EncodeDockReq(int seq, long workerGridId, int rtbCode, long boundPb, int docked)
        {
            return MsgDockReq + "|" + seq + "|" + workerGridId + "|" + rtbCode + "|" + boundPb + "|" + docked;
        }

        public static string EncodeBind(int seq, long motherPbId, long motherGridId, long motherConnId)
        {
            return MsgBind + "|" + seq + "|" + motherPbId + "|" + motherGridId + "|" + motherConnId;
        }

        public static string EncodeDockBcn(
            int seq, Vector3D pos, Vector3D fwd, Vector3D up, Vector3D vel, double angSpeed, int readyFlag,
            Vector3D motherCenter, double motherRadius, double clearApproachDist, long motherGridId, MatrixD gridWm, Vector3D halfExt)
        {
            return MsgDockBcn + "|" + seq + "|"
                + FmtD(pos.X) + "|" + FmtD(pos.Y) + "|" + FmtD(pos.Z) + "|"
                + FmtD(fwd.X) + "|" + FmtD(fwd.Y) + "|" + FmtD(fwd.Z) + "|"
                + FmtD(up.X) + "|" + FmtD(up.Y) + "|" + FmtD(up.Z) + "|"
                + FmtD(vel.X) + "|" + FmtD(vel.Y) + "|" + FmtD(vel.Z) + "|"
                + FmtD(angSpeed) + "|" + readyFlag + "|"
                + FmtD(motherCenter.X) + "|" + FmtD(motherCenter.Y) + "|" + FmtD(motherCenter.Z) + "|"
                + FmtD(motherRadius) + "|" + FmtD(clearApproachDist) + "|" + motherGridId + FmtObb(gridWm, halfExt);
        }

        // Mothership OBB orientation (grid Forward, Up) + half-extents, 9 fields with leading separator.
        static string FmtObb(MatrixD wm, Vector3D h)
        {
            Vector3D f = wm.Forward, u = wm.Up;
            return "|" + FmtD(f.X) + "|" + FmtD(f.Y) + "|" + FmtD(f.Z) + "|"
                + FmtD(u.X) + "|" + FmtD(u.Y) + "|" + FmtD(u.Z) + "|"
                + FmtD(h.X) + "|" + FmtD(h.Y) + "|" + FmtD(h.Z);
        }

        public static bool TryParseObb(string[] p, int i, out Vector3D f, out Vector3D u, out Vector3D h)
        {
            f = Vector3D.Forward; u = Vector3D.Up; h = Vector3D.Zero;
            if (p.Length < i + 9) return false;
            double[] v = new double[9];
            for (int k = 0; k < 9; k++)
                if (!TryParseDouble(p[i + k], out v[k])) return false;
            f = new Vector3D(v[0], v[1], v[2]);
            u = new Vector3D(v[3], v[4], v[5]);
            h = new Vector3D(v[6], v[7], v[8]);
            if (f.LengthSquared() < 0.25 || u.LengthSquared() < 0.25 || h.X <= 0.1) return false;
            f.Normalize(); u.Normalize();
            return true;
        }

        public static string EncodeCmd(string kind, int seq, long targetWorkerPbId)
        {
            return kind + "|" + seq + "|" + targetWorkerPbId;
        }

        // Worker state codes (AMSW MinerState). Shared so AMSM reads the same numbers.
        public const int StIdle = 0;
        public const int StDocked = 1;
        public const int StUndocking = 2;
        public const int StTransit = 3;
        public const int StDigging = 4;
        public const int StEjecting = 5;
        public const int StBackingOut = 6;
        public const int StReturning = 7;
        public const int StDockApproach = 8;
        public const int StFinalDock = 9;
        public const int StStopped = 10;
        public const int RtbHelp = 7;

        // Worker stopped itself after 10 s stuck and is calling for player help.
        public static bool IsHelp(int s, int rtb)
        {
            return s == StStopped && rtb == RtbHelp;
        }

        // Airborne: undocking through final docking (not idle, docked or stopped).
        public static bool IsAirborneState(int s)
        {
            return s >= StUndocking && s <= StFinalDock;
        }

        // Shaft work: undocking through backing out.
        public static bool IsShaftState(int s)
        {
            return s >= StUndocking && s <= StBackingOut;
        }

        // Docking run: returning, dock approach or final docking.
        public static bool IsDockingState(int s)
        {
            return s >= StReturning && s <= StFinalDock;
        }

        public static bool IsParkedState(int s)
        {
            return s == StIdle || s == StDocked || s == StStopped;
        }

        // DockApproach covers the old ApproachingConnector and ShadowingMother. Only the shadowing
        // phase (shadow = true) takes new shafts, accepts hover and latches a commanded hover.
        public static bool IsShadowPhase(int s, bool shadow)
        {
            return s == StDockApproach && shadow;
        }

        public static string StateCodeLabel(int code)
        {
            switch (code)
            {
                case 0: return "Idle";
                case 1: return "Docked";
                case 2: return "Undocking";
                case 3: return "Transit";
                case 4: return "Digging";
                case 5: return "Ejecting";
                case 6: return "BackingOut";
                case 7: return "Returning";
                case 8: return "DockApproach";
                case 9: return "FinalDock";
                case 10: return "Stopped";
                default: return "Unknown";
            }
        }

        public static string RtbCodeLabel(int code)
        {
            switch (code)
            {
                case 0: return "None";
                case 1: return "Cargo Full";
                case 2: return "No Ore";
                case 3: return "Low Fuel";
                case 4: return "Block Damaged";
                case 5: return "Recalled";
                case 6: return "Stuck";
                case 7: return "HELP Stuck";
                default: return "RTB";
            }
        }
    }
}
