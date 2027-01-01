using System;
using System.Collections.Generic;
using System.Text;
using VRageMath;
using Xunit;

namespace IngameScript
{
    partial class Program
    {
        [InvariantCulture]
        public class ShaftPlanLayoutTests
        {
            const double Tol = 1e-9;

            // Shared lattice table. The same literals live in VeinPlannerLayoutTests.
            // Columns: spacingX, spacingY, rowShiftX, colShiftY, q, r, expectedX, expectedY.
            // Square (shifts 0), brick (RowShiftX = SpacingX/2), negative q/r including odd
            // negative rows, SpacingX != SpacingY, and a nonzero ColShiftY.
            static readonly double[][] LatticeTable = new double[][]
            {
                new double[] { 4, 4, 0, 0, 0, 0, 0, 0 },
                new double[] { 4, 4, 0, 0, 1, 0, 4, 0 },
                new double[] { 4, 4, 0, 0, -1, 0, -4, 0 },
                new double[] { 4, 4, 0, 0, 0, 1, 0, 4 },
                new double[] { 4, 4, 0, 0, 0, -1, 0, -4 },
                new double[] { 4, 4, 0, 0, 1, 1, 4, 4 },
                new double[] { 4, 4, 0, 0, -1, -1, -4, -4 },
                new double[] { 4, 4, 0, 0, 2, -3, 8, -12 },
                new double[] { 4, 4, 2, 0, 0, 0, 0, 0 },
                new double[] { 4, 4, 2, 0, 1, 0, 4, 0 },
                new double[] { 4, 4, 2, 0, -1, 0, -4, 0 },
                new double[] { 4, 4, 2, 0, 0, 1, 2, 4 },
                new double[] { 4, 4, 2, 0, -1, 1, -2, 4 },
                new double[] { 4, 4, 2, 0, 1, 1, 6, 4 },
                new double[] { 4, 4, 2, 0, 0, -1, 2, -4 },
                new double[] { 4, 4, 2, 0, -1, -1, -2, -4 },
                new double[] { 4, 4, 2, 0, 1, -1, 6, -4 },
                new double[] { 4, 4, 2, 0, -2, -3, -6, -12 },
                new double[] { 4, 4, 2, 0, 2, 3, 10, 12 },
                new double[] { 5, 3, 0, 0, 2, 3, 10, 9 },
                new double[] { 5, 3, 0, 0, -2, -3, -10, -9 },
                new double[] { 5, 3, 2.5, 0, 0, 1, 2.5, 3 },
                new double[] { 5, 3, 2.5, 0, 1, -1, 7.5, -3 },
                new double[] { 5, 3, 2.5, 0, -1, 3, -2.5, 9 },
                new double[] { 4, 4, 0, 1.5, 1, 0, 4, 1.5 },
                new double[] { 4, 4, 0, 1.5, 0, 1, 0, 4 },
                new double[] { 4, 4, 0, 1.5, 1, 1, 4, 5.5 },
                new double[] { 4, 4, 0, 1.5, -1, 0, -4, 1.5 },
                new double[] { 4, 4, 0, 1.5, -1, -1, -4, -2.5 },
                new double[] { 4, 5, 2, 1, 1, 1, 6, 6 },
                new double[] { 4, 5, 2, 1, -1, -1, -2, -4 },
                new double[] { 4, 5, 2, 1, 2, -3, 10, -15 }
            };

            [Fact]
            public void Lattice_offsets_match_shared_table()
            {
                int i;
                for (i = 0; i < LatticeTable.Length; i++)
                {
                    double[] row = LatticeTable[i];
                    ShaftPlan plan = new ShaftPlan();
                    plan.SpacingX = row[0];
                    plan.SpacingY = row[1];
                    plan.RowShiftX = row[2];
                    plan.ColShiftY = row[3];
                    double x, y;
                    plan.CellOffset((int)row[4], (int)row[5], out x, out y);
                    Assert.Equal(row[6], x, 9);
                    Assert.Equal(row[7], y, 9);
                }
            }

            [Fact]
            public void World_axes_hand_example_missing_parallel_and_near_VUp()
            {
                // dig (0,0,-1), hint (0,1,0): right (1,0,0), up (0,1,0).
                // Cell (1,0) is Origin + (SpacingX, 0, 0).
                ShaftPlan hinted = Frame(new Vector3D(0, 0, -1), new Vector3D(0, 1, 0), 4, 4);
                AssertVec(hinted.CellWorld(1, 0), new Vector3D(4, 0, 0));
                AssertVec(hinted.CellWorld(0, 1), new Vector3D(0, 4, 0));

                ShaftPlan missing = Frame(new Vector3D(0, 0, -1), Vector3D.Zero, 4, 4);
                AssertVec(missing.CellWorld(1, 0), new Vector3D(4, 0, 0));
                AssertVec(missing.CellWorld(0, 1), new Vector3D(0, 4, 0));

                ShaftPlan parallel = Frame(new Vector3D(0, 0, -1), new Vector3D(0, 0, -1), 4, 4);
                AssertVec(parallel.CellWorld(1, 0), new Vector3D(4, 0, 0));
                AssertVec(parallel.CellWorld(0, 1), new Vector3D(0, 4, 0));

                // |Dot(dig, VUp)| = 1 >= 0.9, so the fallback reference is Vector3D.Right.
                // right = Crs((0,1,0), (1,0,0)) = (0,0,-1); up = Crs(right, dig) = (1,0,0).
                ShaftPlan nearUp = Frame(new Vector3D(0, 1, 0), Vector3D.Zero, 4, 4);
                AssertVec(nearUp.CellWorld(1, 0), new Vector3D(0, 0, -4));
                AssertVec(nearUp.CellWorld(0, 1), new Vector3D(4, 0, 0));
            }

            [Fact]
            public void CellWorld_short_dig_returns_Origin_on_both_sides_of_0_25()
            {
                ShaftPlan plan = new ShaftPlan();
                plan.Origin = new Vector3D(9, 8, 7);
                plan.SpacingX = 4;
                plan.SpacingY = 4;
                // Lsq = 0.25 exactly is not < 0.25, so the cell is placed.
                plan.DigDir = new Vector3D(0.5, 0, 0);
                Vector3D at = plan.CellWorld(1, 0);
                Assert.False(Near(at, plan.Origin));
                // Just below 0.25 returns Origin.
                plan.DigDir = new Vector3D(0.499, 0, 0);
                AssertVec(plan.CellWorld(1, 0), plan.Origin);
                plan.DigDir = Vector3D.Zero;
                AssertVec(plan.CellWorld(1, 0), plan.Origin);
            }

            [Fact]
            public void Begin_clamps_spacing_standoff_and_max_depth_on_both_sides()
            {
                AssertBeginSpacing(0, 3.2);
                AssertBeginSpacing(-1, 3.2);
                AssertBeginSpacing(1.5, 3.2);
                AssertBeginSpacing(1.51, 1.51);
                AssertBeginSpacing(double.NaN, 3.2);

                ShaftPlan standoffLow = Begin(4, 4, 6, 10);
                Assert.Equal(16.0, standoffLow.Standoff);
                Assert.Equal(16.0, standoffLow.SafeStandoff);
                ShaftPlan standoffHigh = Begin(4, 4, 6.01, 10);
                Assert.Equal(6.01, standoffHigh.Standoff);
                Assert.Equal(6.01, standoffHigh.SafeStandoff);

                ShaftPlan depthLow = Begin(4, 4, 16, 4.99);
                Assert.Equal(10.0, depthLow.MaxDepth);
                ShaftPlan depthHigh = Begin(4, 4, 16, 5);
                Assert.Equal(5.0, depthHigh.MaxDepth);

                ShaftPlan shifts = Begin(4, 4, 16, 10);
                shifts.RowShiftX = 1.25;
                shifts.ColShiftY = 0.5;
                shifts.Begin(2, Vector3D.Zero, new Vector3D(0, 0, -1), new Vector3D(0, 1, 0), 4, 4, 16, 10);
                Assert.Equal(1.25, shifts.RowShiftX);
                Assert.Equal(0.5, shifts.ColShiftY);
            }

            [Fact]
            public void Deserialize_clamps_spacing_standoff_and_max_depth_on_both_sides()
            {
                AssertHeaderSpacing("0", 3.2);
                AssertHeaderSpacing("-1", 3.2);
                AssertHeaderSpacing("1.5", 3.2);
                AssertHeaderSpacing("1.51", 1.51);
                AssertHeaderSpacing("NaN", 3.2);

                ShaftPlan standoffLow = LoadHeader(Header("4", "4", "6", "10"));
                Assert.Equal(16.0, standoffLow.Standoff);
                ShaftPlan standoffHigh = LoadHeader(Header("4", "4", "6.01", "10"));
                Assert.Equal(6.01, standoffHigh.Standoff);

                ShaftPlan depthLow = LoadHeader(Header("4", "4", "16", "4.99"));
                Assert.Equal(10.0, depthLow.MaxDepth);
                ShaftPlan depthHigh = LoadHeader(Header("4", "4", "16", "5"));
                Assert.Equal(5.0, depthHigh.MaxDepth);
            }

            [Fact]
            public void NoteSafe_and_NoteOre_bounds_on_both_sides()
            {
                ShaftPlan plan = Begin(4, 4, 16, 10);
                plan.AcceptResult(0, 0, false, -9000, -9000, 16);
                Assert.Equal(16.0, plan.SafeStandoff);
                Assert.Equal(-9999.0, plan.MinOreStart);
                Assert.Equal(-9999.0, plan.MaxOreEnd);

                plan.AcceptResult(0, 0, false, -8999.999, -8999.999, 16.001);
                Assert.Equal(16.001, plan.SafeStandoff);
                Assert.Equal(-8999.999, plan.MinOreStart);
                Assert.Equal(-8999.999, plan.MaxOreEnd);

                plan.AcceptResult(0, 0, false, 1, 2, 150);
                Assert.Equal(150.0, plan.SafeStandoff);
                plan.AcceptResult(0, 0, false, 1, 2, 150.001);
                Assert.Equal(150.0, plan.SafeStandoff);
                plan.AcceptResult(0, 0, false, 1, 2, 149);
                Assert.Equal(150.0, plan.SafeStandoff);
            }

            [Fact]
            public void Seed_rings_1_and_2_exact_sets_on_square_and_brick()
            {
                // Square SpacingX = SpacingY = 4, shifts 0. Dist^2 = 16 (q^2 + r^2).
                // Ring 1 radius 4.05, rad^2 = 16.4025: q^2+r^2 <= 1.025 → (0,0), (±1,0), (0,±1).
                // Ring 2 radius 8.05, rad^2 = 64.8025: q^2+r^2 <= 4.050 → those plus (±1,±1), (±2,0), (0,±2).
                AssertRingSet(Square(), 1, new int[] {
                    0, 0, 1, 0, -1, 0, 0, 1, 0, -1
                });
                AssertRingSet(Square(), 2, new int[] {
                    0, 0, 1, 0, -1, 0, 0, 1, 0, -1,
                    1, 1, 1, -1, -1, 1, -1, -1,
                    2, 0, -2, 0, 0, 2, 0, -2
                });

                // Brick SpacingX = SpacingY = 4, RowShiftX = 2.
                // Ring 1: (0,0) at 0; (±1,0) at 16; odd-row cells at least 20. So only those three.
                // Ring 2 radius 8.05: row 0 q=-2..2; row ±1 q=-2..1; row ±2 q=0.
                AssertRingSet(Brick(), 1, new int[] {
                    0, 0, 1, 0, -1, 0
                });
                AssertRingSet(Brick(), 2, new int[] {
                    0, 0, 1, 0, -1, 0, 2, 0, -2, 0,
                    0, 1, -1, 1, 1, 1, -2, 1,
                    0, -1, -1, -1, 1, -1, -2, -1,
                    0, 2, 0, -2
                });
            }

            [Fact]
            public void Seed_rings_1_to_5_have_no_duplicates_and_match_the_radius()
            {
                AssertRingProperties(Square());
                AssertRingProperties(Brick());
            }

            [Fact]
            public void SeedForWorkers_noop_stop_resume_and_63_ring_cap()
            {
                ShaftPlan idle = Square();
                idle.SeedForWorkers(1);
                Assert.Equal(1, idle.OpenCount);
                idle.SeedForWorkers(0);
                Assert.Equal(1, idle.OpenCount);
                idle.SeedForWorkers(-3);
                Assert.Equal(1, idle.OpenCount);

                ShaftPlan inactive = new ShaftPlan();
                inactive.SeedForWorkers(8);
                Assert.Equal(0, inactive.OpenCount);

                // Square ring 1 opens 5 cells. Count 2 stops after ring 1; ring-2 cell (2,0) is absent.
                ShaftPlan stop = Square();
                stop.SeedForWorkers(2);
                Assert.True(stop.OpenCount >= 2);
                Assert.False(HasFrontier(stop, 2, 0));
                Assert.True(HasFrontier(stop, 1, 0));

                ShaftPlan resume = Square();
                int q, r, index;
                Assert.True(resume.TryAssign(11, out q, out r, out index));
                resume.AcceptResult(0, 0, false, -9999, -9999, 16);
                resume.OpenRing(1);
                Assert.True(resume.TryAssign(12, out q, out r, out index));
                int assignedQ = q;
                int assignedR = r;
                int before = resume.OpenCount;
                resume.SeedForWorkers(before + 4);
                Assert.False(HasFrontier(resume, 0, 0));
                Assert.False(HasFrontier(resume, assignedQ, assignedR));
                Assert.Equal(1, CountAssigned(resume, assignedQ, assignedR));
                AssertNoDuplicateOpenOrDug(resume);

                ShaftPlan cap = Square();
                cap.SeedForWorkers(1000000);
                int capped = cap.OpenCount;
                Assert.True(capped > 5);
                cap.OpenRing(63);
                Assert.Equal(capped, cap.OpenCount);
                cap.OpenRing(64);
                Assert.True(cap.OpenCount > capped);
            }

            [Fact]
            public void OpenRing_ignores_rings_below_1_and_inactive_plans()
            {
                ShaftPlan plan = Square();
                plan.OpenRing(0);
                plan.OpenRing(-1);
                Assert.Equal(1, plan.OpenCount);
                plan.Active = false;
                plan.OpenRing(1);
                Assert.Equal(1, plan.OpenCount);
            }

            [Fact]
            public void Neighbours_match_hand_sets_spacing_expand_and_repeat()
            {
                // SpacingX = SpacingY = 4, RowShiftX = 2.
                // (0,0) neighbours: (1,0), (-1,0), (0,1), (-1,1), (0,-1), (-1,-1)
                // offsets from (0,0): (±4, 0) and (±2, ±4).
                ShaftPlan even = Brick();
                even.AcceptResult(0, 0, true, -9999, -9999, 16);
                AssertFrontierSet(even, new int[] {
                    1, 0, -1, 0, 0, 1, -1, 1, 0, -1, -1, -1
                });
                AssertNeighbourSpacing(even, 0, 0, new int[] {
                    1, 0, -1, 0, 0, 1, -1, 1, 0, -1, -1, -1
                });

                // (0,1) sits at (2, 4). Neighbours: (1,1), (-1,1), (0,2), (1,2), (0,0), (1,0)
                // offsets from (2, 4): (±4, 0) and (±2, ±4).
                ShaftPlan odd = Brick();
                odd.DeserializeLine("F|0,1");
                odd.AcceptResult(0, 1, true, -9999, -9999, 16);
                AssertFrontierSet(odd, new int[] {
                    1, 1, -1, 1, 0, 2, 1, 2, 0, 0, 1, 0
                });
                AssertNeighbourSpacing(odd, 0, 1, new int[] {
                    1, 1, -1, 1, 0, 2, 1, 2, 0, 0, 1, 0
                });

                ShaftPlan stone = Brick();
                stone.AcceptResult(0, 0, false, -9999, -9999, 16);
                Assert.Equal(0, stone.FrontierCount);
                Assert.Equal(1, stone.VisitedCount);

                ShaftPlan repeat = Brick();
                repeat.AcceptResult(0, 0, true, 3, 4, 20);
                int open = repeat.FrontierCount;
                repeat.AcceptResult(0, 0, true, 1, 9, 30);
                Assert.Equal(open, repeat.FrontierCount);
                Assert.Equal(1, repeat.VisitedCount);
                Assert.Equal(1.0, repeat.MinOreStart);
                Assert.Equal(9.0, repeat.MaxOreEnd);
                Assert.Equal(30.0, repeat.SafeStandoff);
            }

            [Fact]
            public void Spacing_property_holds_for_rings_1_to_5()
            {
                AssertMinSpacing(false);
                AssertMinSpacing(true);
            }

            [Fact]
            public void Pick_nearest_first_ties_keep_queue_order_and_allowed_skips()
            {
                ShaftPlan plan = Square();
                // Queue order: (2,0) dist 64, then (0,1) and (0,-1) both dist 16, then (3,0).
                plan.DeserializeLine("F|2,0;0,1;0,-1;3,0");
                int best;
                Assert.True(plan.TryPickFrontier(null, out best));
                Assert.Equal(1, best);
                int q, r;
                plan.GetFrontierCell(best, out q, out r);
                Assert.Equal(0, q);
                Assert.Equal(1, r);

                bool[] skipFirstTie = new bool[] { true, false, true, true };
                Assert.True(plan.TryPickFrontier(skipFirstTie, out best));
                Assert.Equal(2, best);

                bool[] shortAllowed = new bool[] { true };
                Assert.True(plan.TryPickFrontier(shortAllowed, out best));
                Assert.Equal(0, best);

                bool[] none = new bool[] { false, false, false, false };
                Assert.False(plan.TryPickFrontier(none, out best));
                Assert.Equal(-1, best);
                Assert.Equal(4, plan.FrontierCount);
            }

            [Fact]
            public void Assign_same_worker_index_refuse_and_pause()
            {
                ShaftPlan plan = Square();
                plan.OpenRing(1);
                int q, r, index;
                Assert.False(plan.TryAssign(0, out q, out r, out index));

                plan.Active = false;
                Assert.False(plan.TryAssign(11, out q, out r, out index));
                plan.Active = true;

                Assert.True(plan.TryAssign(11, out q, out r, out index));
                Assert.Equal(0, q);
                Assert.Equal(0, r);
                Assert.Equal(1, index);
                Assert.Equal(2, plan.NextIndex);

                int q2, r2, index2;
                Assert.True(plan.TryAssign(11, out q2, out r2, out index2));
                Assert.Equal(q, q2);
                Assert.Equal(r, r2);
                Assert.Equal(index, index2);
                Assert.Equal(2, plan.NextIndex);

                Assert.True(plan.TryAssign(12, out q2, out r2, out index2));
                Assert.Equal(2, index2);
                Assert.Equal(3, plan.NextIndex);

                plan.Pause();
                Assert.False(plan.Active);
                Assert.True(plan.Paused);
                Assert.Equal(0, plan.AssignedCount);
                Assert.True(HasFrontier(plan, 0, 0));
                Assert.True(HasFrontier(plan, q2, r2));

                ShaftPlan empty = Square();
                empty.DeserializeLine("F|");
                Assert.False(empty.TryAssign(11, out q, out r, out index));
            }

            [Fact]
            public void Storage_round_trip_exact_P_old_headers_and_P_after_F()
            {
                ShaftPlan plan = Begin(4, 5, 16.5, 12);
                plan.JobId = 7;
                plan.Origin = new Vector3D(1.23456, 2, 3);
                plan.RowShiftX = 2;
                plan.ColShiftY = 0;
                plan.GapX = 0.5;
                plan.GapY = 0.25;
                plan.OpenRing(1);
                int q, r, index;
                Assert.True(plan.TryAssign(42, out q, out r, out index));
                plan.AcceptResult(q, r, false, 1.5, 2.5, 18);

                StringBuilder sb = new StringBuilder();
                plan.Serialize(sb);
                string text = sb.ToString();
                string[] lines = text.Split('\n');
                Assert.Equal(
                    "P|1|7|1.235|2|3|0|0|-1|4|5|0|16.5|12|18|1.5|2.5|2|0|1|0|2|0|0.5|0.25",
                    lines[0]);
                Assert.Equal(25, lines[0].Split('|').Length);

                ShaftPlan loaded = new ShaftPlan();
                int i;
                for (i = 0; i < lines.Length; i++)
                    loaded.DeserializeLine(lines[i]);
                Assert.True(loaded.Active);
                Assert.Equal(7, loaded.JobId);
                Assert.Equal(1.235, loaded.Origin.X, 9);
                Assert.Equal(4.0, loaded.SpacingX);
                Assert.Equal(5.0, loaded.SpacingY);
                Assert.Equal(2.0, loaded.RowShiftX);
                Assert.Equal(0.0, loaded.ColShiftY);
                Assert.Equal(0.5, loaded.GapX);
                Assert.Equal(0.25, loaded.GapY);
                Assert.Equal(2, loaded.NextIndex);
                Assert.Equal(plan.FrontierCount, loaded.FrontierCount);
                Assert.Equal(plan.VisitedCount, loaded.VisitedCount);
                // Exact F|/U| contents and order after Begin, OpenRing(1), assign (0,0), finish (0,0).
                // Ring 1 seed order on this brick lattice is (0,0), (-1,0), (1,0).
                Assert.Equal("F|-1,0;1,0", FindLine(lines, "F|"));
                Assert.Equal("A|", FindLine(lines, "A|"));
                Assert.Equal("U|0,0", FindLine(lines, "U|"));
                StringBuilder loadedSb = new StringBuilder();
                loaded.Serialize(loadedSb);
                string[] loadedLines = loadedSb.ToString().Split('\n');
                Assert.Equal("F|-1,0;1,0", FindLine(loadedLines, "F|"));
                Assert.Equal("A|", FindLine(loadedLines, "A|"));
                Assert.Equal("U|0,0", FindLine(loadedLines, "U|"));

                // 18 fields: indexes 0-17. UpHint, shifts and gaps load as 0.
                ShaftPlan old18 = LoadHeader("P|1|7|0|0|0|0|0|-1|4|4|1|16|10|16|-9999|-9999|3");
                Assert.Equal(0.0, old18.UpHint.X);
                Assert.Equal(0.0, old18.UpHint.Y);
                Assert.Equal(0.0, old18.UpHint.Z);
                Assert.Equal(0.0, old18.RowShiftX);
                Assert.Equal(0.0, old18.ColShiftY);
                Assert.Equal(0.0, old18.GapX);
                Assert.Equal(0.0, old18.GapY);
                Assert.Equal(3, old18.NextIndex);
                // Index 11 (hex) is parsed and unused: 0 and 1 give the same square offsets.
                ShaftPlan hex0 = LoadHeader("P|1|7|0|0|0|0|0|-1|4|4|0|16|10|16|-9999|-9999|3");
                double hx0, hy0, hx1, hy1;
                hex0.CellOffset(0, 1, out hx0, out hy0);
                old18.CellOffset(0, 1, out hx1, out hy1);
                Assert.Equal(hx0, hx1);
                Assert.Equal(hy0, hy1);

                // 21 fields add UpHint; shifts and gaps stay 0. Hex index 11 is parsed and unused.
                ShaftPlan old21 = LoadHeader("P|1|7|0|0|0|0|0|-1|4|4|1|16|10|16|-9999|-9999|3|0|1|0");
                Assert.Equal(0.0, old21.UpHint.X);
                Assert.Equal(1.0, old21.UpHint.Y);
                Assert.Equal(0.0, old21.UpHint.Z);
                Assert.Equal(0.0, old21.RowShiftX);
                Assert.Equal(0.0, old21.GapX);
                double x0, y0, x1, y1;
                old18.CellOffset(0, 1, out x0, out y0);
                old21.CellOffset(0, 1, out x1, out y1);
                Assert.Equal(x0, x1);
                Assert.Equal(y0, y1);

                // 23 fields add shifts; gaps stay 0.
                ShaftPlan old23 = LoadHeader("P|1|7|0|0|0|0|0|-1|4|4|0|16|10|16|-9999|-9999|3|0|1|0|2|0");
                Assert.Equal(2.0, old23.RowShiftX);
                Assert.Equal(0.0, old23.ColShiftY);
                Assert.Equal(0.0, old23.GapX);
                Assert.Equal(0.0, old23.GapY);

                ShaftPlan order = new ShaftPlan();
                order.DeserializeLine("F|1,0;0,1");
                Assert.Equal(2, order.FrontierCount);
                order.DeserializeLine("P|1|7|0|0|0|0|0|-1|4|4|0|16|10|16|-9999|-9999|1");
                Assert.Equal(0, order.FrontierCount);
            }

            [Fact]
            public void Storage_round_trip_populated_A_keeps_owner_and_index()
            {
                ShaftPlan plan = Square();
                plan.OpenRing(1);
                int q1, r1, index1, q2, r2, index2;
                Assert.True(plan.TryAssign(42, out q1, out r1, out index1));
                Assert.True(plan.TryAssign(43, out q2, out r2, out index2));
                Assert.Equal(2, plan.AssignedCount);

                StringBuilder sb = new StringBuilder();
                plan.Serialize(sb);
                string[] lines = sb.ToString().Split('\n');
                string expectedA = "A|" + q1 + "," + r1 + ",42," + index1 + ";" + q2 + "," + r2 + ",43," + index2;
                Assert.Equal(0, q1);
                Assert.Equal(0, r1);
                Assert.Equal(1, index1);
                Assert.Equal(-1, q2);
                Assert.Equal(0, r2);
                Assert.Equal(2, index2);
                Assert.Equal("A|0,0,42,1;-1,0,43,2", expectedA);
                Assert.Equal(expectedA, FindLine(lines, "A|"));
                Assert.Equal("F|0,-1;0,1;1,0", FindLine(lines, "F|"));
                Assert.Equal("U|", FindLine(lines, "U|"));

                ShaftPlan loaded = new ShaftPlan();
                int i;
                for (i = 0; i < lines.Length; i++)
                    loaded.DeserializeLine(lines[i]);

                StringBuilder loadedSb = new StringBuilder();
                loaded.Serialize(loadedSb);
                string[] loadedLines = loadedSb.ToString().Split('\n');
                Assert.Equal(FindLine(lines, "F|"), FindLine(loadedLines, "F|"));
                Assert.Equal(expectedA, FindLine(loadedLines, "A|"));
                Assert.Equal("U|", FindLine(loadedLines, "U|"));

                int oq, orr, oindex;
                Assert.True(loaded.TryGetOwner(42, out oq, out orr, out oindex));
                Assert.Equal(q1, oq);
                Assert.Equal(r1, orr);
                Assert.Equal(index1, oindex);
                Assert.True(loaded.TryGetOwner(43, out oq, out orr, out oindex));
                Assert.Equal(q2, oq);
                Assert.Equal(r2, orr);
                Assert.Equal(index2, oindex);
            }

            static ShaftPlan Frame(Vector3D dig, Vector3D up, double sx, double sy)
            {
                ShaftPlan plan = new ShaftPlan();
                plan.Origin = Vector3D.Zero;
                plan.DigDir = dig;
                plan.UpHint = up;
                plan.SpacingX = sx;
                plan.SpacingY = sy;
                return plan;
            }

            static ShaftPlan Begin(double sx, double sy, double standoff, double maxDepth)
            {
                ShaftPlan plan = new ShaftPlan();
                plan.Begin(1, Vector3D.Zero, new Vector3D(0, 0, -1), new Vector3D(0, 1, 0), sx, sy, standoff, maxDepth);
                return plan;
            }

            static ShaftPlan Square()
            {
                return Begin(4, 4, 16, 10);
            }

            static ShaftPlan Brick()
            {
                ShaftPlan plan = Begin(4, 4, 16, 10);
                plan.RowShiftX = 2;
                plan.ColShiftY = 0;
                return plan;
            }

            static void AssertBeginSpacing(double spacing, double expected)
            {
                ShaftPlan plan = Begin(spacing, spacing, 16, 10);
                Assert.Equal(expected, plan.SpacingX);
                Assert.Equal(expected, plan.SpacingY);
            }

            static string Header(string sx, string sy, string standoff, string maxDepth)
            {
                return "P|1|7|0|0|0|0|0|-1|" + sx + "|" + sy + "|0|" + standoff + "|" + maxDepth + "|16|-9999|-9999|1";
            }

            static void AssertHeaderSpacing(string spacing, double expected)
            {
                ShaftPlan plan = LoadHeader(Header(spacing, spacing, "16", "10"));
                Assert.Equal(expected, plan.SpacingX);
                Assert.Equal(expected, plan.SpacingY);
            }

            static ShaftPlan LoadHeader(string line)
            {
                ShaftPlan plan = new ShaftPlan();
                plan.DeserializeLine(line);
                return plan;
            }

            static string FindLine(string[] lines, string prefix)
            {
                int i;
                for (i = 0; i < lines.Length; i++)
                {
                    if (lines[i].StartsWith(prefix)) return lines[i];
                }
                return null;
            }

            static void AssertRingSet(ShaftPlan plan, int ring, int[] qr)
            {
                plan.OpenRing(ring);
                AssertFrontierSet(plan, qr);
            }

            static void AssertFrontierSet(ShaftPlan plan, int[] qr)
            {
                Assert.Equal(qr.Length / 2, plan.FrontierCount);
                int i;
                for (i = 0; i < qr.Length; i += 2)
                    Assert.True(HasFrontier(plan, qr[i], qr[i + 1]), "missing " + qr[i] + "," + qr[i + 1]);
            }

            static bool HasFrontier(ShaftPlan plan, int q, int r)
            {
                int i;
                for (i = 0; i < plan.FrontierCount; i++)
                {
                    int cq, cr;
                    plan.GetFrontierCell(i, out cq, out cr);
                    if (cq == q && cr == r) return true;
                }
                return false;
            }

            static int CountAssigned(ShaftPlan plan, int q, int r)
            {
                int n = 0;
                int i;
                for (i = 0; i < plan.AssignedCount; i++)
                {
                    int cq, cr;
                    long owner;
                    plan.GetAssignedCell(i, out cq, out cr, out owner);
                    if (cq == q && cr == r) n++;
                }
                return n;
            }

            static void AssertRingProperties(ShaftPlan plan)
            {
                int ring;
                for (ring = 1; ring <= 5; ring++)
                {
                    plan.OpenRing(ring);
                    double rad = ring * Math.Min(plan.SpacingX, plan.SpacingY) + 0.05;
                    double rad2 = rad * rad;
                    HashSet<long> seen = new HashSet<long>();
                    int i;
                    for (i = 0; i < plan.FrontierCount; i++)
                    {
                        int q, r;
                        plan.GetFrontierCell(i, out q, out r);
                        Assert.True(seen.Add(Key(q, r)));
                        double x, y;
                        plan.CellOffset(q, r, out x, out y);
                        Assert.True(x * x + y * y <= rad2 + Tol);
                    }
                    int qScan, rScan;
                    for (qScan = -20; qScan <= 20; qScan++)
                    {
                        for (rScan = -20; rScan <= 20; rScan++)
                        {
                            double x, y;
                            plan.CellOffset(qScan, rScan, out x, out y);
                            if (x * x + y * y <= rad2 + Tol)
                                Assert.True(seen.Contains(Key(qScan, rScan)), "missing inside ring " + ring);
                        }
                    }
                }
            }

            static void AssertNoDuplicateOpenOrDug(ShaftPlan plan)
            {
                HashSet<long> seen = new HashSet<long>();
                int i;
                for (i = 0; i < plan.FrontierCount; i++)
                {
                    int q, r;
                    plan.GetFrontierCell(i, out q, out r);
                    Assert.True(seen.Add(Key(q, r)));
                }
                for (i = 0; i < plan.AssignedCount; i++)
                {
                    int q, r;
                    long owner;
                    plan.GetAssignedCell(i, out q, out r, out owner);
                    Assert.True(seen.Add(Key(q, r)));
                }
            }

            static void AssertNeighbourSpacing(ShaftPlan plan, int q, int r, int[] qr)
            {
                double x0, y0;
                plan.CellOffset(q, r, out x0, out y0);
                int i;
                HashSet<long> seen = new HashSet<long>();
                for (i = 0; i < qr.Length; i += 2)
                {
                    Assert.True(seen.Add(Key(qr[i], qr[i + 1])));
                    Assert.False(qr[i] == q && qr[i + 1] == r);
                    double x1, y1;
                    plan.CellOffset(qr[i], qr[i + 1], out x1, out y1);
                    double dx = x1 - x0;
                    double dy = y1 - y0;
                    double dist = Math.Sqrt(dx * dx + dy * dy);
                    Assert.True(dist > 0);
                    Assert.Equal(Math.Sqrt(dx * dx + dy * dy), dist);
                    Assert.True(Math.Abs(dist - 4.0) < Tol || Math.Abs(dist - Math.Sqrt(4.0 + 16.0)) < Tol);
                }
            }

            static void AssertMinSpacing(bool brick)
            {
                ShaftPlan plan = brick ? Brick() : Square();
                int ring;
                for (ring = 1; ring <= 5; ring++)
                    plan.OpenRing(ring);
                double minNeed = brick
                    ? Math.Min(plan.SpacingX, Math.Sqrt(plan.RowShiftX * plan.RowShiftX + plan.SpacingY * plan.SpacingY))
                    : Math.Min(plan.SpacingX, plan.SpacingY);
                int i, j;
                for (i = 0; i < plan.FrontierCount; i++)
                {
                    int q1, r1;
                    plan.GetFrontierCell(i, out q1, out r1);
                    double x1, y1;
                    plan.CellOffset(q1, r1, out x1, out y1);
                    for (j = i + 1; j < plan.FrontierCount; j++)
                    {
                        int q2, r2;
                        plan.GetFrontierCell(j, out q2, out r2);
                        double x2, y2;
                        plan.CellOffset(q2, r2, out x2, out y2);
                        double dx = x1 - x2;
                        double dy = y1 - y2;
                        double dist = Math.Sqrt(dx * dx + dy * dy);
                        Assert.True(dist + Tol >= minNeed);
                    }
                }
            }

            static long Key(int q, int r)
            {
                return ((long)q << 32) ^ (uint)r;
            }

            static void AssertVec(Vector3D actual, Vector3D expected)
            {
                Assert.Equal(expected.X, actual.X, 9);
                Assert.Equal(expected.Y, actual.Y, 9);
                Assert.Equal(expected.Z, actual.Z, 9);
            }

            static bool Near(Vector3D a, Vector3D b)
            {
                return Math.Abs(a.X - b.X) < Tol && Math.Abs(a.Y - b.Y) < Tol && Math.Abs(a.Z - b.Z) < Tol;
            }
        }
    }

    [InvariantCulture]
    public class ShaftPlanLayoutDiscoveryTests
    {
        readonly Program.ShaftPlanLayoutTests _inner = new Program.ShaftPlanLayoutTests();

        [Fact] public void Lattice_offsets_match_shared_table() { _inner.Lattice_offsets_match_shared_table(); }
        [Fact] public void World_axes_hand_example_missing_parallel_and_near_VUp() { _inner.World_axes_hand_example_missing_parallel_and_near_VUp(); }
        [Fact] public void CellWorld_short_dig_returns_Origin_on_both_sides_of_0_25() { _inner.CellWorld_short_dig_returns_Origin_on_both_sides_of_0_25(); }
        [Fact] public void Begin_clamps_spacing_standoff_and_max_depth_on_both_sides() { _inner.Begin_clamps_spacing_standoff_and_max_depth_on_both_sides(); }
        [Fact] public void Deserialize_clamps_spacing_standoff_and_max_depth_on_both_sides() { _inner.Deserialize_clamps_spacing_standoff_and_max_depth_on_both_sides(); }
        [Fact] public void NoteSafe_and_NoteOre_bounds_on_both_sides() { _inner.NoteSafe_and_NoteOre_bounds_on_both_sides(); }
        [Fact] public void Seed_rings_1_and_2_exact_sets_on_square_and_brick() { _inner.Seed_rings_1_and_2_exact_sets_on_square_and_brick(); }
        [Fact] public void Seed_rings_1_to_5_have_no_duplicates_and_match_the_radius() { _inner.Seed_rings_1_to_5_have_no_duplicates_and_match_the_radius(); }
        [Fact] public void SeedForWorkers_noop_stop_resume_and_63_ring_cap() { _inner.SeedForWorkers_noop_stop_resume_and_63_ring_cap(); }
        [Fact] public void OpenRing_ignores_rings_below_1_and_inactive_plans() { _inner.OpenRing_ignores_rings_below_1_and_inactive_plans(); }
        [Fact] public void Neighbours_match_hand_sets_spacing_expand_and_repeat() { _inner.Neighbours_match_hand_sets_spacing_expand_and_repeat(); }
        [Fact] public void Spacing_property_holds_for_rings_1_to_5() { _inner.Spacing_property_holds_for_rings_1_to_5(); }
        [Fact] public void Pick_nearest_first_ties_keep_queue_order_and_allowed_skips() { _inner.Pick_nearest_first_ties_keep_queue_order_and_allowed_skips(); }
        [Fact] public void Assign_same_worker_index_refuse_and_pause() { _inner.Assign_same_worker_index_refuse_and_pause(); }
        [Fact] public void Storage_round_trip_exact_P_old_headers_and_P_after_F() { _inner.Storage_round_trip_exact_P_old_headers_and_P_after_F(); }
        [Fact] public void Storage_round_trip_populated_A_keeps_owner_and_index() { _inner.Storage_round_trip_populated_A_keeps_owner_and_index(); }
    }
}
