using System;
using System.Collections.Generic;
using VRageMath;

namespace IngameScript
{
    sealed class VeinPlanner
    {
        struct HexCell
        {
            public int Q;
            public int R;
        }

        static readonly int[] Dq = { 1, 0, -1, -1, 0, 1 };
        static readonly int[] Dr = { 0, 1, 1, 0, -1, -1 };

        readonly List<HexCell> _visited = new List<HexCell>(64);
        readonly List<HexCell> _frontier = new List<HexCell>(64);

        public Vector3D OriginHit;
        public Vector3D DigDir;
        public Vector3D RightAxis;
        public Vector3D UpAxis;
        public double Spacing = 3.2;
        public double StandoffDist = 16.0;
        public double MaxDepth = 60.0;
        public int MaxShafts = 19;

        public int CurrentQ;
        public int CurrentR;
        public int ShaftIndex;
        public bool AnyOreFoundInVein;

        public void Reset(Vector3D hit, Vector3D digDir, double spacing, double standoff, double maxDepth, int maxShafts)
        {
            _visited.Clear();
            _frontier.Clear();

            OriginHit = hit;
            DigDir = Vector3D.Normalize(digDir);
            Spacing = spacing > 1.5 ? spacing : 3.2;
            StandoffDist = standoff > 6.0 ? standoff : 16.0;
            MaxDepth = maxDepth > 5.0 ? maxDepth : 60.0;
            MaxShafts = maxShafts > 0 ? maxShafts : 19;

            // Build orthonormal basis perpendicular to DigDir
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
            double x = Spacing * (CurrentQ + 0.5 * CurrentR);
            double y = Spacing * (0.8660254 * CurrentR);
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
                for (int i = 0; i < 6; i++)
                {
                    int nq = CurrentQ + Dq[i];
                    int nr = CurrentR + Dr[i];
                    if (HexDist(nq, nr) > 3) continue;
                    if (!IsVisited(nq, nr) && !IsInFrontier(nq, nr))
                    {
                        HexCell c;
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
                HexCell c = _frontier[i];
                int score = HexDist(c.Q, c.R) * 10 + HexDist(c.Q - CurrentQ, c.R - CurrentR);
                if (score < bestScore)
                {
                    bestScore = score;
                    bestIdx = i;
                }
            }

            HexCell next = _frontier[bestIdx];
            _frontier.RemoveAt(bestIdx);
            CurrentQ = next.Q;
            CurrentR = next.R;
            MarkVisited(next.Q, next.R);
            ShaftIndex = _visited.Count;
            return true;
        }

        void MarkVisited(int q, int r)
        {
            HexCell c;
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

        static int HexDist(int q, int r)
        {
            int s = -q - r;
            int aq = Math.Abs(q);
            int ar = Math.Abs(r);
            int asv = Math.Abs(s);
            return Math.Max(aq, Math.Max(ar, asv));
        }
    }
}
