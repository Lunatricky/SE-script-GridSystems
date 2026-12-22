using System;
using System.Collections.Generic;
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
        public double SpacingX = 3.2;
        public double SpacingY = 3.2;
        public bool HexPacking = true;
        public double StandoffDist = 16.0;
        public double MaxDepth = 10.0;
        public int MaxShafts = 19;

        public int CurrentQ;
        public int CurrentR;
        public int ShaftIndex;
        public bool AnyOreFoundInVein;

        public void Reset(Vector3D hit, Vector3D digDir, double spacingX, double spacingY, bool hexPacking, double standoff, double maxDepth, int maxShafts)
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

            // Deterministic locked orthonormal frame from camera->lidar DigDir; constant across all shafts and resumes
            Vector3D upRef = Math.Abs(Vector3D.Dot(DigDir, Vector3D.Up)) < 0.9 ? Vector3D.Up : Vector3D.Right;
            RightAxis = Vector3D.Normalize(Vector3D.Cross(DigDir, upRef));
            UpAxis = Vector3D.Normalize(Vector3D.Cross(RightAxis, DigDir));

            CurrentQ = 0;
            CurrentR = 0;
            ShaftIndex = 1;
            AnyOreFoundInVein = false;
            MarkVisited(0, 0);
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

        public Vector3D CurrentStandoffPos()
        {
            return CurrentEntryPos() - DigDir * StandoffDist;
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
