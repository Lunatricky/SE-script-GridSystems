using System;
using System.Collections.Generic;
using System.Text;
using VRageMath;

namespace IngameScript
{
    sealed class VeinPlanner
    {
        struct ShaftCell
        {
            public int Q;
            public int R;
        }

        static readonly int[] HexDq = { 1, 0, -1, -1, 0, 1 };
        static readonly int[] HexDr = { 0, 1, 1, 0, -1, -1 };

        static readonly int[] RectDq = { 1, 0, -1, 0 };
        static readonly int[] RectDr = { 0, 1, 0, -1 };

        readonly List<ShaftCell> _visited = new List<ShaftCell>(64);
        readonly List<ShaftCell> _frontier = new List<ShaftCell>(64);

        public Vector3D OriginHit;
        public Vector3D DigDir;
        public Vector3D RightAxis;
        public Vector3D UpAxis;
        public Vector3D MotherUp;
        public double SpacingX = 3.2;
        public double SpacingY = 3.2;
        public bool HexPacking = true;
        public double StandoffDist = 16.0;
        public double SafeStandoff = 16.0;
        public double MaxDepth = 10.0;
        public int MaxShafts = 19;

        public int CurrentQ;
        public int CurrentR;
        public int ShaftIndex;
        public bool AnyOreFoundInVein;
        public double MinOreStartDepth = -9999.0;
        public double MaxOreEndDepth = -9999.0;

        public bool HasOreStartDepth
        {
            get { return MinOreStartDepth > -9000.0; }
        }

        public bool HasOreEndDepth
        {
            get { return MaxOreEndDepth > -9000.0; }
        }

        public double EffectiveSearchDepth
        {
            get { return HasOreEndDepth && MaxOreEndDepth > MaxDepth ? MaxOreEndDepth : MaxDepth; }
        }

        public void NoteOreDepth(double depth)
        {
            if (!HasOreStartDepth || depth < MinOreStartDepth)
                MinOreStartDepth = depth;
            if (!HasOreEndDepth || depth > MaxOreEndDepth)
                MaxOreEndDepth = depth;
        }

        public bool HasPlan
        {
            get { return ShaftIndex > 0 && _visited.Count > 0 && DigDir.LengthSquared() > 0.5; }
        }

        public void Clear()
        {
            _visited.Clear();
            _frontier.Clear();
            OriginHit = Vector3D.Zero;
            DigDir = Vector3D.Zero;
            RightAxis = Vector3D.Zero;
            UpAxis = Vector3D.Zero;
            MotherUp = Vector3D.Zero;
            CurrentQ = 0;
            CurrentR = 0;
            ShaftIndex = 0;
            AnyOreFoundInVein = false;
            MinOreStartDepth = -9999.0;
            MaxOreEndDepth = -9999.0;
            SafeStandoff = 16.0;
        }

        public bool MatchesTarget(Vector3D hit, Vector3D digDir)
        {
            if (!HasPlan || digDir.LengthSquared() < 0.01) return false;
            Vector3D nd = Vector3D.Normalize(digDir);
            return Vector3D.DistanceSquared(OriginHit, hit) <= 1.0 && Vector3D.Dot(DigDir, nd) > 0.999;
        }

        public void SetMotherUp(Vector3D motherUp)
        {
            MotherUp = motherUp.LengthSquared() > 1e-4 ? Vector3D.Normalize(motherUp) : Vector3D.Zero;
            if (DigDir.LengthSquared() > 0.5) ComputeAxes();
        }

        void ComputeAxes()
        {
            // Locked orthonormal frame from camera->lidar DigDir, roll-aligned to mother controller Up when available
            if (MotherUp.LengthSquared() > 1e-4)
            {
                Vector3D projUp = MotherUp - DigDir * Vector3D.Dot(MotherUp, DigDir);
                if (projUp.LengthSquared() > 1e-4)
                {
                    UpAxis = Vector3D.Normalize(projUp);
                    RightAxis = Vector3D.Normalize(Vector3D.Cross(DigDir, UpAxis));
                    return;
                }
            }
            Vector3D upRef = Math.Abs(Vector3D.Dot(DigDir, Vector3D.Up)) < 0.9 ? Vector3D.Up : Vector3D.Right;
            RightAxis = Vector3D.Normalize(Vector3D.Cross(DigDir, upRef));
            UpAxis = Vector3D.Normalize(Vector3D.Cross(RightAxis, DigDir));
        }

        public void Reset(Vector3D hit, Vector3D digDir, double spacingX, double spacingY, bool hexPacking, double standoff, double maxDepth, int maxShafts, Vector3D motherUp = default(Vector3D))
        {
            _visited.Clear();
            _frontier.Clear();

            OriginHit = hit;
            DigDir = Vector3D.Normalize(digDir);
            SpacingX = spacingX > 1.5 ? spacingX : 3.2;
            SpacingY = spacingY > 1.5 ? spacingY : 3.2;
            HexPacking = hexPacking;
            StandoffDist = standoff > 6.0 ? standoff : 16.0;
            MaxDepth = maxDepth >= 5.0 ? maxDepth : 10.0;
            MaxShafts = maxShafts > 0 ? maxShafts : 19;
            MotherUp = motherUp.LengthSquared() > 1e-4 ? Vector3D.Normalize(motherUp) : Vector3D.Zero;

            ComputeAxes();

            CurrentQ = 0;
            CurrentR = 0;
            ShaftIndex = 1;
            AnyOreFoundInVein = false;
            MinOreStartDepth = -9999.0;
            MaxOreEndDepth = -9999.0;
            SafeStandoff = StandoffDist;
            MarkVisited(0, 0);
        }

        public void Serialize(StringBuilder sb)
        {
            if (!HasPlan) return;
            sb.Append("V|")
              .Append(AmsProtocol.FmtD(OriginHit.X)).Append('|')
              .Append(AmsProtocol.FmtD(OriginHit.Y)).Append('|')
              .Append(AmsProtocol.FmtD(OriginHit.Z)).Append('|')
              .Append(DigDir.X.ToString("0.#####")).Append('|')
              .Append(DigDir.Y.ToString("0.#####")).Append('|')
              .Append(DigDir.Z.ToString("0.#####")).Append('|')
              .Append(AmsProtocol.FmtD(SpacingX)).Append('|')
              .Append(AmsProtocol.FmtD(SpacingY)).Append('|')
              .Append(HexPacking ? 1 : 0).Append('|')
              .Append(AmsProtocol.FmtD(StandoffDist)).Append('|')
              .Append(AmsProtocol.FmtD(MaxDepth)).Append('|')
              .Append(MaxShafts).Append('|')
              .Append(CurrentQ).Append('|')
              .Append(CurrentR).Append('|')
              .Append(ShaftIndex).Append('|')
              .Append(AnyOreFoundInVein ? 1 : 0).Append('|');
            AppendCellList(sb, _visited);
            sb.Append('|');
            AppendCellList(sb, _frontier);
            sb.Append('|').Append(AmsProtocol.FmtD(MinOreStartDepth));
            sb.Append('|').Append(AmsProtocol.FmtD(MaxOreEndDepth));
            sb.Append('|').Append(AmsProtocol.FmtD(SafeStandoff));
            sb.Append('\n');
        }

        public bool DeserializeLine(string line)
        {
            string[] p = line.Split('|');
            if (p.Length < 19 || p[0] != "V") return false;

            double ox, oy, oz, dx, dy, dz, sx, sy, standoff, maxDepth;
            int hex, maxShafts, curQ, curR, shaftIdx, anyOre;
            if (!AmsProtocol.TryParseDouble(p[1], out ox)) return false;
            if (!AmsProtocol.TryParseDouble(p[2], out oy)) return false;
            if (!AmsProtocol.TryParseDouble(p[3], out oz)) return false;
            if (!AmsProtocol.TryParseDouble(p[4], out dx)) return false;
            if (!AmsProtocol.TryParseDouble(p[5], out dy)) return false;
            if (!AmsProtocol.TryParseDouble(p[6], out dz)) return false;
            if (!AmsProtocol.TryParseDouble(p[7], out sx)) return false;
            if (!AmsProtocol.TryParseDouble(p[8], out sy)) return false;
            if (!AmsProtocol.TryParseInt(p[9], out hex)) return false;
            if (!AmsProtocol.TryParseDouble(p[10], out standoff)) return false;
            if (!AmsProtocol.TryParseDouble(p[11], out maxDepth)) return false;
            if (!AmsProtocol.TryParseInt(p[12], out maxShafts)) return false;
            if (!AmsProtocol.TryParseInt(p[13], out curQ)) return false;
            if (!AmsProtocol.TryParseInt(p[14], out curR)) return false;
            if (!AmsProtocol.TryParseInt(p[15], out shaftIdx)) return false;
            if (!AmsProtocol.TryParseInt(p[16], out anyOre)) return false;

            Vector3D dir = new Vector3D(dx, dy, dz);
            if (dir.LengthSquared() < 0.01) return false;

            _visited.Clear();
            _frontier.Clear();
            OriginHit = new Vector3D(ox, oy, oz);
            DigDir = Vector3D.Normalize(dir);
            SpacingX = sx > 1.5 ? sx : 3.2;
            SpacingY = sy > 1.5 ? sy : 3.2;
            HexPacking = (hex != 0);
            StandoffDist = standoff > 6.0 ? standoff : 16.0;
            MaxDepth = maxDepth >= 5.0 ? maxDepth : 10.0;
            MaxShafts = maxShafts > 0 ? maxShafts : 19;
            CurrentQ = curQ;
            CurrentR = curR;
            ShaftIndex = shaftIdx > 0 ? shaftIdx : 1;
            AnyOreFoundInVein = (anyOre != 0);
            ComputeAxes();

            ParseCellList(p[17], _visited);
            ParseCellList(p[18], _frontier);
            MinOreStartDepth = -9999.0;
            MaxOreEndDepth = -9999.0;
            double minOre, maxOre;
            if (p.Length >= 20 && AmsProtocol.TryParseDouble(p[19], out minOre) && minOre > -9000.0 && minOre != -1.0)
                MinOreStartDepth = minOre;
            if (p.Length >= 21 && AmsProtocol.TryParseDouble(p[20], out maxOre) && maxOre > -9000.0)
                MaxOreEndDepth = maxOre;
            SafeStandoff = StandoffDist;
            double safeSt;
            if (p.Length >= 22 && AmsProtocol.TryParseDouble(p[21], out safeSt) && safeSt > SafeStandoff && safeSt <= 150.0)
                SafeStandoff = safeSt;
            if (_visited.Count == 0) MarkVisited(CurrentQ, CurrentR);
            if (ShaftIndex < _visited.Count) ShaftIndex = _visited.Count;
            return true;
        }

        static void AppendCellList(StringBuilder sb, List<ShaftCell> list)
        {
            for (int i = 0; i < list.Count; i++)
            {
                if (i > 0) sb.Append(';');
                sb.Append(list[i].Q).Append(',').Append(list[i].R);
            }
        }

        static void ParseCellList(string s, List<ShaftCell> dst)
        {
            if (string.IsNullOrEmpty(s)) return;
            string[] items = s.Split(';');
            for (int i = 0; i < items.Length; i++)
            {
                string[] qr = items[i].Split(',');
                int q, r;
                if (qr.Length == 2 && AmsProtocol.TryParseInt(qr[0], out q) && AmsProtocol.TryParseInt(qr[1], out r))
                {
                    ShaftCell c;
                    c.Q = q;
                    c.R = r;
                    dst.Add(c);
                }
            }
        }

        public Vector3D CurrentEntryPos()
        {
            double x, y;
            if (HexPacking)
            {
                x = SpacingX * (CurrentQ + 0.5 * CurrentR);
                y = SpacingY * (0.8660254 * CurrentR);
            }
            else
            {
                x = SpacingX * CurrentQ;
                y = SpacingY * CurrentR;
            }
            return OriginHit + RightAxis * x + UpAxis * y;
        }

        public bool ExpandSafeStandoff(double requiredStandoff)
        {
            double clamped = FlightMath.Clamp(requiredStandoff, StandoffDist, 150.0);
            if (clamped > SafeStandoff + 0.25)
            {
                SafeStandoff = clamped;
                return true;
            }
            return false;
        }

        public Vector3D CurrentStandoffPos()
        {
            double s = SafeStandoff > StandoffDist ? SafeStandoff : StandoffDist;
            return CurrentEntryPos() - DigDir * s;
        }

        public void ReportCurrentShaftResult(bool foundOre)
        {
            if (foundOre)
            {
                AnyOreFoundInVein = true;
                int[] dq = HexPacking ? HexDq : RectDq;
                int[] dr = HexPacking ? HexDr : RectDr;
                for (int i = 0; i < dq.Length; i++)
                {
                    int nq = CurrentQ + dq[i];
                    int nr = CurrentR + dr[i];
                    if (CellDist(nq, nr) > 3) continue;
                    if (!IsVisited(nq, nr) && !IsInFrontier(nq, nr))
                    {
                        ShaftCell c;
                        c.Q = nq;
                        c.R = nr;
                        _frontier.Add(c);
                    }
                }
            }
        }

        public bool TrySelectNextShaft()
        {
            if (_visited.Count >= MaxShafts || _frontier.Count == 0)
                return false;

            // Pick frontier cell closest to origin (0,0), then closest to current cell
            int bestIdx = 0;
            int bestScore = int.MaxValue;
            for (int i = 0; i < _frontier.Count; i++)
            {
                ShaftCell c = _frontier[i];
                int score = CellDist(c.Q, c.R) * 10 + CellDist(c.Q - CurrentQ, c.R - CurrentR);
                if (score < bestScore)
                {
                    bestScore = score;
                    bestIdx = i;
                }
            }

            ShaftCell next = _frontier[bestIdx];
            _frontier.RemoveAt(bestIdx);
            CurrentQ = next.Q;
            CurrentR = next.R;
            MarkVisited(next.Q, next.R);
            ShaftIndex = _visited.Count;
            return true;
        }

        void MarkVisited(int q, int r)
        {
            ShaftCell c;
            c.Q = q;
            c.R = r;
            _visited.Add(c);
        }

        bool IsVisited(int q, int r)
        {
            for (int i = 0; i < _visited.Count; i++)
                if (_visited[i].Q == q && _visited[i].R == r) return true;
            return false;
        }

        bool IsInFrontier(int q, int r)
        {
            for (int i = 0; i < _frontier.Count; i++)
                if (_frontier[i].Q == q && _frontier[i].R == r) return true;
            return false;
        }

        int CellDist(int q, int r)
        {
            if (HexPacking)
            {
                int s = -q - r;
                return Math.Max(Math.Abs(q), Math.Max(Math.Abs(r), Math.Abs(s)));
            }
            return Math.Max(Math.Abs(q), Math.Abs(r));
        }
    }
}
