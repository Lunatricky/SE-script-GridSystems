using System;
using System.Collections.Generic;
using System.Text;
using VRageMath;

namespace IngameScript
{
    partial class Program
    {
        // One shared shaft lattice for the single active job. Workers only dig cells this plan hands out.
        sealed class ShaftPlan
        {
            struct Cell
            {
                public int Q;
                public int R;
                public long Owner;
                public int Index;
            }

            static readonly int[] HexDq = { 1, 0, -1, -1, 0, 1 };
            static readonly int[] HexDr = { 0, 1, 1, 0, -1, -1 };
            static readonly int[] RectDq = { 1, 0, -1, 0 };
            static readonly int[] RectDr = { 0, 1, 0, -1 };

            readonly List<Cell> _frontier = new List<Cell>(64);
            readonly List<Cell> _assigned = new List<Cell>(8);
            readonly List<Cell> _visited = new List<Cell>(128);

            public bool Active;
            public int JobId;
            public Vector3D Origin;
            public Vector3D DigDir;
            public Vector3D UpHint;
            public double SpacingX = 3.2;
            public double SpacingY = 3.2;
            public bool Hex = true;
            // Every other row is shifted sideways by RowShiftX, every other column vertically by ColShiftY.
            public double RowShiftX, ColShiftY;
            // Mother gaps (GapHorizontal / GapVertical) included in SpacingX and the row pitch when the job was locked.
            public double GapX, GapY;
            public double Standoff = 16.0;
            public double SafeStandoff = 16.0;
            public double MaxDepth = 10.0;
            public double MinOreStart = -9999.0;
            public double MaxOreEnd = -9999.0;
            public int NextIndex = 1;

            public int VisitedCount { get { return _visited.Cnt(); } }
            public int OpenCount { get { return _frontier.Cnt() + _assigned.Cnt(); } }
            public bool HasFrame { get { return DigDir.Lsq() > 0.5; } }

            // Shaft mouth in world space. Same axes as the worker vein planner.
            public Vector3D CellWorld(int q, int r)
            {
                if (DigDir.Lsq() < 0.25)
                    return Origin;
                double x;
                double y;
                if (Hex)
                {
                    x = SpacingX * (q + 0.5 * r);
                    if ((r & 1) != 0) x += RowShiftX;
                    y = SpacingY * 0.8660254 * r;
                    if ((q & 1) != 0) y += ColShiftY;
                }
                else
                {
                    x = SpacingX * q;
                    if ((r & 1) != 0) x += RowShiftX;
                    y = SpacingY * r;
                    if ((q & 1) != 0) y += ColShiftY;
                }
                var dig = Nrm(DigDir);
                var up = UpHint;
                if (up.Lsq() > 1e-4)
                {
                    var proj = up - dig * Dot(up, dig);
                    if (proj.Lsq() > 1e-4)
                    {
                        var upAxis = Nrm(proj);
                        var rightAxis = Nrm(Crs(dig, upAxis));
                        return Origin + rightAxis * x + upAxis * y;
                    }
                }
                var upRef = Abs(Dot(dig, Vector3D.Up)) < 0.9 ? Vector3D.Up : Vector3D.Right;
                var right = Nrm(Crs(dig, upRef));
                var fallbackUp = Nrm(Crs(right, dig));
                return Origin + right * x + fallbackUp * y;
            }

            public bool HasOpenWork()
            {
                return _frontier.Cnt() > 0 || _assigned.Cnt() > 0;
            }

            public void Clear()
            {
                Active = false;
                JobId = 0;
                Origin = Vector3D.Zero;
                DigDir = Vector3D.Zero;
                UpHint = Vector3D.Zero;
                _frontier.Clear();
                _assigned.Clear();
                _visited.Clear();
                MinOreStart = -9999.0;
                MaxOreEnd = -9999.0;
                NextIndex = 1;
                SafeStandoff = 16.0;
            }

            // Drops the lattice but keeps the dig frame so hover lanes stay aligned after the job ends.
            public void Deactivate()
            {
                Active = false;
                _frontier.Clear();
                _assigned.Clear();
            }

            public bool SameTarget(Vector3D hit, Vector3D digDir)
            {
                if (!HasFrame || digDir.Lsq() < 0.01) return false;
                var nd = Nrm(digDir);
                return Vector3D.DistanceSquared(Origin, hit) <= 4.0 && Dot(DigDir, nd) > 0.999;
            }

            public void Begin(int jobId, Vector3D hit, Vector3D digDir, Vector3D upHint, double spacingX, double spacingY, bool hex, double standoff, double maxDepth)
            {
                _frontier.Clear();
                _assigned.Clear();
                _visited.Clear();
                Active = true;
                JobId = jobId;
                Origin = hit;
                DigDir = Nrm(digDir);
                UpHint = upHint.Lsq() > 1e-4 ? Nrm(upHint) : Vector3D.Zero;
                SpacingX = spacingX > 1.5 ? spacingX : 3.2;
                SpacingY = spacingY > 1.5 ? spacingY : 3.2;
                Hex = hex;
                Standoff = standoff > 6.0 ? standoff : 16.0;
                SafeStandoff = Standoff;
                MaxDepth = maxDepth >= 5.0 ? maxDepth : 10.0;
                MinOreStart = -9999.0;
                MaxOreEnd = -9999.0;
                NextIndex = 1;
                AddFrontier(0, 0);
            }

            public bool TryGetOwner(long workerId, out int q, out int r, out int index)
            {
                q = 0;
                r = 0;
                index = 0;
                if (workerId == 0) return false;
                for (var i = 0; i < _assigned.Cnt(); i++)
                {
                    if (_assigned[i].Owner != workerId) continue;
                    q = _assigned[i].Q;
                    r = _assigned[i].R;
                    index = _assigned[i].Index;
                    return true;
                }
                return false;
            }

            // Cell offset on the shaft plane (Right, Up) in metres. Same lattice as CellWorld.
            public void CellOffset(int q, int r, out double x, out double y)
            {
                if (Hex)
                {
                    x = SpacingX * (q + 0.5 * r);
                    if ((r & 1) != 0) x += RowShiftX;
                    y = SpacingY * 0.8660254 * r;
                    if ((q & 1) != 0) y += ColShiftY;
                }
                else
                {
                    x = SpacingX * q;
                    if ((r & 1) != 0) x += RowShiftX;
                    y = SpacingY * r;
                    if ((q & 1) != 0) y += ColShiftY;
                }
            }

            public int FrontierCount { get { return _frontier.Cnt(); } }

            public void GetFrontierCell(int i, out int q, out int r)
            {
                q = _frontier[i].Q;
                r = _frontier[i].R;
            }

            public int AssignedCount { get { return _assigned.Cnt(); } }

            public void GetAssignedCell(int i, out int q, out int r, out long owner)
            {
                q = _assigned[i].Q;
                r = _assigned[i].R;
                owner = _assigned[i].Owner;
            }

            public void OpenRing(int ring)
            {
                if (!Active || ring < 1) return;
                SeedRing(ring);
            }

            // Nearest open shaft (ties keep the earlier queued one) that allowed[i] accepts.
            // Returns false and leaves the frontier untouched when every open shaft is rejected.
            public bool TryPickFrontier(bool[] allowed, out int best)
            {
                best = -1;
                var bestScore = int.MaxValue;
                for (var i = 0; i < _frontier.Cnt(); i++)
                {
                    if (allowed != null && (i >= allowed.Length || !allowed[i])) continue;
                    var c = _frontier[i];
                    var score = CellDist(c.Q, c.R);
                    if (score < bestScore)
                    {
                        bestScore = score;
                        best = i;
                    }
                }
                return best >= 0;
            }

            public bool TryAssign(long workerId, out int q, out int r, out int index)
            {
                return TryAssign(workerId, null, out q, out r, out index);
            }

            // allowed: per frontier cell, false = temporarily blocked by an active miner's clearance.
            public bool TryAssign(long workerId, bool[] allowed, out int q, out int r, out int index)
            {
                q = 0;
                r = 0;
                index = 0;
                if (!Active || workerId == 0 || _frontier.Cnt() == 0) return false;
                if (TryGetOwner(workerId, out q, out r, out index)) return true;

                int best;
                if (!TryPickFrontier(allowed, out best)) return false;

                var next = _frontier[best];
                _frontier.RemoveAt(best);
                next.Owner = workerId;
                next.Index = NextIndex++;
                _assigned.Add(next);
                q = next.Q;
                r = next.R;
                index = next.Index;
                return true;
            }

            // Opens shafts around (0,0), ring by ring on the job lattice, until at least `count`
            // shafts are open or assigned, so every ready worker gets its own shaft at launch.
            // Cells already queued, assigned or dug are skipped, so mid-job joins and resumes never duplicate.
            public void SeedForWorkers(int count)
            {
                if (!Active || count <= 1) return;
                var ring = 1;
                while (OpenCount < count && ring < 64)
                {
                    SeedRing(ring);
                    ring++;
                }
            }

            void SeedRing(int ring)
            {
                if (Hex)
                {
                    // Each side starts at a ring corner and walks `ring` steps along the direction two turns on.
                    for (var d = 0; d < 6; d++)
                    {
                        var q = HexDq[d] * ring;
                        var r = HexDr[d] * ring;
                        var nd = (d + 2) % 6;
                        for (var step = 0; step < ring; step++)
                        {
                            SeedCell(q, r);
                            q += HexDq[nd];
                            r += HexDr[nd];
                        }
                    }
                    return;
                }
                for (var q = -ring; q <= ring; q++)
                {
                    for (var r = -ring; r <= ring; r++)
                    {
                        if (Max(Abs(q), Abs(r)) != ring) continue;
                        SeedCell(q, r);
                    }
                }
            }

            void SeedCell(int q, int r)
            {
                if (IsVisited(q, r) || IsAssigned(q, r) || IsFrontier(q, r)) return;
                AddFrontier(q, r);
            }

            // expand is true only when the shaft still had ore and was not mostly stone.
            // A stone cell does not grow neighbors and does not drop the other frontier cells.
            public void AcceptResult(int q, int r, bool expand, double oreStart, double oreEnd, double safe)
            {
                if (IsVisited(q, r))
                {
                    NoteOre(oreStart);
                    NoteOre(oreEnd);
                    NoteSafe(safe);
                    return;
                }

                for (var i = _assigned.Cnt() - 1; i >= 0; i--)
                {
                    if (_assigned[i].Q == q && _assigned[i].R == r)
                    {
                        var done = _assigned[i];
                        _assigned.RemoveAt(i);
                        done.Owner = 0;
                        _visited.Add(done);
                        break;
                    }
                }

                if (!IsVisited(q, r))
                {
                    Cell done;
                    done.Q = q;
                    done.R = r;
                    done.Owner = 0;
                    done.Index = 0;
                    _visited.Add(done);
                }

                NoteOre(oreStart);
                NoteOre(oreEnd);
                NoteSafe(safe);
                if (!expand) return;

                var dq = Hex ? HexDq : RectDq;
                var dr = Hex ? HexDr : RectDr;
                for (var i = 0; i < dq.Length; i++)
                {
                    var nq = q + dq[i];
                    var nr = r + dr[i];
                    if (IsVisited(nq, nr) || IsAssigned(nq, nr) || IsFrontier(nq, nr)) continue;
                    AddFrontier(nq, nr);
                }
            }

            void NoteOre(double depth)
            {
                if (depth <= -9000.0) return;
                if (MinOreStart <= -9000.0 || depth < MinOreStart) MinOreStart = depth;
                if (MaxOreEnd <= -9000.0 || depth > MaxOreEnd) MaxOreEnd = depth;
            }

            void NoteSafe(double safe)
            {
                if (safe > SafeStandoff && safe <= 150.0) SafeStandoff = safe;
            }

            void AddFrontier(int q, int r)
            {
                Cell c;
                c.Q = q;
                c.R = r;
                c.Owner = 0;
                c.Index = 0;
                _frontier.Add(c);
            }

            bool IsVisited(int q, int r)
            {
                for (var i = 0; i < _visited.Cnt(); i++)
                    if (_visited[i].Q == q && _visited[i].R == r) return true;
                return false;
            }

            bool IsAssigned(int q, int r)
            {
                for (var i = 0; i < _assigned.Cnt(); i++)
                    if (_assigned[i].Q == q && _assigned[i].R == r) return true;
                return false;
            }

            bool IsFrontier(int q, int r)
            {
                for (var i = 0; i < _frontier.Cnt(); i++)
                    if (_frontier[i].Q == q && _frontier[i].R == r) return true;
                return false;
            }

            int CellDist(int q, int r)
            {
                if (Hex)
                {
                    var s = -q - r;
                    return Max(Abs(q), Max(Abs(r), Abs(s)));
                }
                return Max(Abs(q), Abs(r));
            }

            public void Serialize(StringBuilder sb)
            {
                if (!HasFrame && !Active) return;
                sb.Ap("P|").Ap(Active ? 1 : 0).Ap('|').Ap(JobId).Ap('|')
                  .Ap(FmtD(Origin.X)).Ap('|').Ap(FmtD(Origin.Y)).Ap('|').Ap(FmtD(Origin.Z)).Ap('|')
                  .Ap(DigDir.X.ToString("0.#####")).Ap('|').Ap(DigDir.Y.ToString("0.#####")).Ap('|').Ap(DigDir.Z.ToString("0.#####")).Ap('|')
                  .Ap(FmtD(SpacingX)).Ap('|').Ap(FmtD(SpacingY)).Ap('|').Ap(Hex ? 1 : 0).Ap('|')
                  .Ap(FmtD(Standoff)).Ap('|').Ap(FmtD(MaxDepth)).Ap('|')
                  .Ap(FmtD(SafeStandoff)).Ap('|')
                  .Ap(FmtD(MinOreStart)).Ap('|').Ap(FmtD(MaxOreEnd)).Ap('|')
                  .Ap(NextIndex).Ap('|')
                  .Ap(FmtD(UpHint.X)).Ap('|').Ap(FmtD(UpHint.Y)).Ap('|').Ap(FmtD(UpHint.Z))
                  .Ap('|').Ap(FmtD(RowShiftX)).Ap('|').Ap(FmtD(ColShiftY))
                  .Ap('|').Ap(FmtD(GapX)).Ap('|').Ap(FmtD(GapY))
                  .Ap('\n');
                sb.Ap("F|");
                AppendQr(sb, _frontier);
                sb.Ap('\n');
                sb.Ap("A|");
                for (var i = 0; i < _assigned.Cnt(); i++)
                {
                    if (i > 0) sb.Ap(';');
                    sb.Ap(_assigned[i].Q).Ap(',').Ap(_assigned[i].R).Ap(',').Ap(_assigned[i].Owner).Ap(',').Ap(_assigned[i].Index);
                }
                sb.Ap('\n');
                sb.Ap("U|");
                AppendQr(sb, _visited);
                sb.Ap('\n');
            }

            static void AppendQr(StringBuilder sb, List<Cell> list)
            {
                for (var i = 0; i < list.Cnt(); i++)
                {
                    if (i > 0) sb.Ap(';');
                    sb.Ap(list[i].Q).Ap(',').Ap(list[i].R);
                }
            }

            public void DeserializeLine(string line)
            {
                if (IsE(line)) return;
                if (line.StartsWith("P|"))
                {
                    ReadHeader(line);
                    return;
                }
                if (line.StartsWith("F|"))
                {
                    _frontier.Clear();
                    ParseQr(line.Substring(2), _frontier);
                    return;
                }
                if (line.StartsWith("U|"))
                {
                    _visited.Clear();
                    ParseQr(line.Substring(2), _visited);
                    return;
                }
                if (line.StartsWith("A|"))
                {
                    _assigned.Clear();
                    ParseAssigned(line.Substring(2));
                }
            }

            void ReadHeader(string line)
            {
                var p = line.Split('|');
                if (p.Length < 18) return;
                int active, jobId, hex, nextIdx;
                double ox, oy, oz, dx, dy, dz, sx, sy, standoff, maxDepth, safe, minOre, maxOre;
                if (!TryParseInt(p[1], out active)) return;
                if (!TryParseInt(p[2], out jobId)) return;
                if (!TryParseDouble(p[3], out ox)) return;
                if (!TryParseDouble(p[4], out oy)) return;
                if (!TryParseDouble(p[5], out oz)) return;
                if (!TryParseDouble(p[6], out dx)) return;
                if (!TryParseDouble(p[7], out dy)) return;
                if (!TryParseDouble(p[8], out dz)) return;
                if (!TryParseDouble(p[9], out sx)) return;
                if (!TryParseDouble(p[10], out sy)) return;
                if (!TryParseInt(p[11], out hex)) return;
                if (!TryParseDouble(p[12], out standoff)) return;
                if (!TryParseDouble(p[13], out maxDepth)) return;
                if (!TryParseDouble(p[14], out safe)) return;
                if (!TryParseDouble(p[15], out minOre)) return;
                if (!TryParseDouble(p[16], out maxOre)) return;
                if (!TryParseInt(p[17], out nextIdx)) return;
                var dir = new Vector3D(dx, dy, dz);
                if (dir.Lsq() < 0.01) return;
                Active = active != 0;
                JobId = jobId;
                Origin = new Vector3D(ox, oy, oz);
                DigDir = Nrm(dir);
                SpacingX = sx > 1.5 ? sx : 3.2;
                SpacingY = sy > 1.5 ? sy : 3.2;
                Hex = hex != 0;
                Standoff = standoff > 6.0 ? standoff : 16.0;
                MaxDepth = maxDepth >= 5.0 ? maxDepth : 10.0;
                SafeStandoff = safe > Standoff && safe <= 150.0 ? safe : Standoff;
                MinOreStart = minOre;
                MaxOreEnd = maxOre;
                NextIndex = nextIdx > 0 ? nextIdx : 1;
                UpHint = Vector3D.Zero;
                double ux, uy, uz;
                if (p.Length >= 21
                    && TryParseDouble(p[18], out ux)
                    && TryParseDouble(p[19], out uy)
                    && TryParseDouble(p[20], out uz))
                    UpHint = new Vector3D(ux, uy, uz);
                double rs, cs;
                RowShiftX = p.Length >= 23 && TryParseDouble(p[21], out rs) ? rs : 0.0;
                ColShiftY = p.Length >= 23 && TryParseDouble(p[22], out cs) ? cs : 0.0;
                GapX = p.Length >= 25 && TryParseDouble(p[23], out rs) ? rs : 0.0;
                GapY = p.Length >= 25 && TryParseDouble(p[24], out cs) ? cs : 0.0;
                _frontier.Clear();
                _assigned.Clear();
                _visited.Clear();
            }

            static void ParseQr(string s, List<Cell> dst)
            {
                if (IsE(s)) return;
                var items = s.Split(';');
                for (var i = 0; i < items.Length; i++)
                {
                    var qr = items[i].Split(',');
                    int q, r;
                    if (qr.Length < 2) continue;
                    if (!TryParseInt(qr[0], out q)) continue;
                    if (!TryParseInt(qr[1], out r)) continue;
                    Cell c;
                    c.Q = q;
                    c.R = r;
                    c.Owner = 0;
                    c.Index = 0;
                    dst.Add(c);
                }
            }

            void ParseAssigned(string s)
            {
                if (IsE(s)) return;
                var items = s.Split(';');
                for (var i = 0; i < items.Length; i++)
                {
                    var qr = items[i].Split(',');
                    int q, r, idx;
                    long owner;
                    if (qr.Length < 4) continue;
                    if (!TryParseInt(qr[0], out q)) continue;
                    if (!TryParseInt(qr[1], out r)) continue;
                    if (!TryParseLong(qr[2], out owner)) continue;
                    if (!TryParseInt(qr[3], out idx)) continue;
                    Cell c;
                    c.Q = q;
                    c.R = r;
                    c.Owner = owner;
                    c.Index = idx;
                    _assigned.Add(c);
                }
            }
        }
    }
}
