using System;
using System.Text;
using VRageMath;
using Xunit;

namespace IngameScript
{
    partial class Program
    {
        [InvariantCulture]
        public class VeinPlannerLayoutTests
        {
            const double Tol = 1e-9;

            // Shared lattice table. The same literals live in ShaftPlanLayoutTests.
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
                    VeinPlanner vein = Aligned(row[0], row[1], true);
                    vein.RowShiftX = row[2];
                    vein.ColShiftY = row[3];
                    vein.Assign((int)row[4], (int)row[5], 1);
                    Vector3D pos = vein.CurrentEntryPos();
                    double x = Vector3D.Dot(pos - vein.OriginHit, vein.RightAxis);
                    double y = Vector3D.Dot(pos - vein.OriginHit, vein.UpAxis);
                    Assert.Equal(row[6], x, 9);
                    Assert.Equal(row[7], y, 9);
                    Assert.Equal(row[6], pos.X, 9);
                    Assert.Equal(row[7], pos.Y, 9);
                    Assert.Equal(0.0, pos.Z, 9);
                }
            }

            [Fact]
            public void World_axes_hand_example_missing_parallel_and_near_VUp()
            {
                // dig (0,0,-1), hint (0,1,0): right (1,0,0), up (0,1,0).
                // Cell (1,0) is Origin + (SpacingX, 0, 0).
                VeinPlanner hinted = ResetAxes(new Vector3D(0, 0, -1), new Vector3D(0, 1, 0));
                hinted.Assign(1, 0, 1);
                AssertVec(hinted.RightAxis, new Vector3D(1, 0, 0));
                AssertVec(hinted.UpAxis, new Vector3D(0, 1, 0));
                AssertVec(hinted.CurrentEntryPos(), new Vector3D(4, 0, 0));

                VeinPlanner missing = ResetAxes(new Vector3D(0, 0, -1), Vector3D.Zero);
                missing.Assign(1, 0, 1);
                AssertVec(missing.CurrentEntryPos(), new Vector3D(4, 0, 0));
                missing.Assign(0, 1, 1);
                AssertVec(missing.CurrentEntryPos(), new Vector3D(0, 4, 0));

                VeinPlanner parallel = ResetAxes(new Vector3D(0, 0, -1), new Vector3D(0, 0, -1));
                parallel.Assign(1, 0, 1);
                AssertVec(parallel.CurrentEntryPos(), new Vector3D(4, 0, 0));

                // |Dot(dig, VUp)| = 1 >= 0.9, so the fallback reference is Vector3D.Right.
                // right = Crs((0,1,0), (1,0,0)) = (0,0,-1); up = Crs(right, dig) = (1,0,0).
                VeinPlanner nearUp = ResetAxes(new Vector3D(0, 1, 0), Vector3D.Zero);
                nearUp.Assign(1, 0, 1);
                AssertVec(nearUp.RightAxis, new Vector3D(0, 0, -1));
                AssertVec(nearUp.UpAxis, new Vector3D(1, 0, 0));
                AssertVec(nearUp.CurrentEntryPos(), new Vector3D(0, 0, -4));
            }

            [Fact]
            public void Reset_clamps_spacing_standoff_and_max_depth_on_both_sides()
            {
                AssertResetSpacing(0, 3.2);
                AssertResetSpacing(-1, 3.2);
                AssertResetSpacing(1.5, 3.2);
                AssertResetSpacing(1.51, 1.51);
                AssertResetSpacing(double.NaN, 3.2);

                VeinPlanner standoffLow = Reset(4, 4, true, 6, 10);
                Assert.Equal(16.0, standoffLow.StandoffDist);
                Assert.Equal(16.0, standoffLow.SafeStandoff);
                VeinPlanner standoffHigh = Reset(4, 4, true, 6.01, 10);
                Assert.Equal(6.01, standoffHigh.StandoffDist);
                Assert.Equal(6.01, standoffHigh.SafeStandoff);

                VeinPlanner depthLow = Reset(4, 4, true, 16, 4.99);
                Assert.Equal(10.0, depthLow.MaxDepth);
                VeinPlanner depthHigh = Reset(4, 4, true, 16, 5);
                Assert.Equal(5.0, depthHigh.MaxDepth);
            }

            [Fact]
            public void Deserialize_clamps_spacing_standoff_and_max_depth_on_both_sides()
            {
                AssertLineSpacing("0", 3.2);
                AssertLineSpacing("-1", 3.2);
                AssertLineSpacing("1.5", 3.2);
                AssertLineSpacing("1.51", 1.51);
                AssertLineSpacing("NaN", 3.2);

                VeinPlanner standoffLow = Load(Line("4", "4", "1", "6", "10"));
                Assert.Equal(16.0, standoffLow.StandoffDist);
                VeinPlanner standoffHigh = Load(Line("4", "4", "1", "6.01", "10"));
                Assert.Equal(6.01, standoffHigh.StandoffDist);

                VeinPlanner depthLow = Load(Line("4", "4", "1", "16", "4.99"));
                Assert.Equal(10.0, depthLow.MaxDepth);
                VeinPlanner depthHigh = Load(Line("4", "4", "1", "16", "5"));
                Assert.Equal(5.0, depthHigh.MaxDepth);
            }

            [Fact]
            public void NoteOreDepth_and_ExpandSafeStandoff_bounds_on_both_sides()
            {
                VeinPlanner vein = Reset(4, 4, true, 16, 10);
                vein.NoteOreDepth(-9000);
                Assert.False(vein.HasOreStartDepth);
                Assert.False(vein.HasOreEndDepth);
                vein.NoteOreDepth(-8999.999);
                Assert.True(vein.HasOreStartDepth);
                Assert.Equal(-8999.999, vein.MinOreStartDepth);

                Assert.False(vein.ExpandSafeStandoff(16.25));
                Assert.Equal(16.0, vein.SafeStandoff);
                Assert.True(vein.ExpandSafeStandoff(16.251));
                Assert.Equal(16.251, vein.SafeStandoff);

                Assert.True(vein.ExpandSafeStandoff(200));
                Assert.Equal(150.0, vein.SafeStandoff);
                Assert.False(vein.ExpandSafeStandoff(150));
                Assert.Equal(150.0, vein.SafeStandoff);

                VeinPlanner low = Reset(4, 4, true, 16, 10);
                Assert.False(low.ExpandSafeStandoff(10));
                Assert.Equal(16.0, low.SafeStandoff);
            }

            [Fact]
            public void Storage_S_round_trip_and_older_tails()
            {
                VeinPlanner vein = Reset(4, 5, true, 16.5, 12);
                vein.OriginHit = new Vector3D(1.23456, 2, 3);
                vein.RowShiftX = 2;
                vein.ColShiftY = 0.5;
                vein.Assign(2, -3, 4);
                vein.NoteOreDepth(1.5);
                vein.NoteOreDepth(2.5);
                vein.ExpandSafeStandoff(18);

                StringBuilder sb = new StringBuilder();
                vein.Serialize(sb);
                string line = sb.ToString().TrimEnd('\n');
                Assert.Equal(
                    "S|1.235|2|3|0|0|-1|4|5|1|16.5|12|2|-3|4|1|1.5|2.5|18|2|0.5",
                    line);
                Assert.Equal(21, line.Split('|').Length);

                VeinPlanner loaded = new VeinPlanner();
                Assert.True(loaded.DeserializeLine(line));
                Assert.Equal(4.0, loaded.SpacingX);
                Assert.Equal(5.0, loaded.SpacingY);
                Assert.True(loaded.HexPacking);
                Assert.Equal(2, loaded.CurrentQ);
                Assert.Equal(-3, loaded.CurrentR);
                Assert.Equal(4, loaded.ShaftIndex);
                Assert.True(loaded.HasShaft);
                Assert.Equal(2.0, loaded.RowShiftX);
                Assert.Equal(0.5, loaded.ColShiftY);
                Assert.Equal(18.0, loaded.SafeStandoff);

                // 18 fields: safe and shifts stay at defaults (SafeStandoff = standoff, shifts 0).
                VeinPlanner old18 = Load("S|0|0|0|0|0|-1|4|4|1|16|10|1|0|2|1|-9999|-9999");
                Assert.Equal(16.0, old18.SafeStandoff);
                Assert.Equal(0.0, old18.RowShiftX);
                Assert.Equal(0.0, old18.ColShiftY);

                // 19 fields: safe tail. 20 fields: RowShiftX. 21 fields: ColShiftY.
                VeinPlanner old19 = Load("S|0|0|0|0|0|-1|4|4|0|16|10|1|0|2|1|-9999|-9999|20");
                Assert.Equal(20.0, old19.SafeStandoff);
                Assert.False(old19.HexPacking);
                Assert.Equal(0.0, old19.RowShiftX);
                Assert.Equal(0.0, old19.ColShiftY);

                VeinPlanner old20 = Load("S|0|0|0|0|0|-1|4|4|1|16|10|1|0|2|1|-9999|-9999|20|2");
                Assert.Equal(2.0, old20.RowShiftX);
                Assert.Equal(0.0, old20.ColShiftY);

                VeinPlanner old21 = Load("S|0|0|0|0|0|-1|4|4|1|16|10|1|0|2|1|-9999|-9999|20|2|1.5");
                Assert.Equal(2.0, old21.RowShiftX);
                Assert.Equal(1.5, old21.ColShiftY);
            }

            [Fact]
            public void HexPacking_true_and_false_give_identical_CurrentEntryPos()
            {
                VeinPlanner hex = Aligned(4, 4, true);
                VeinPlanner square = Aligned(4, 4, false);
                hex.RowShiftX = 2;
                square.RowShiftX = 2;
                hex.Assign(1, 1, 1);
                square.Assign(1, 1, 1);
                Assert.True(hex.HexPacking);
                Assert.False(square.HexPacking);
                AssertVec(hex.CurrentEntryPos(), square.CurrentEntryPos());
                hex.Assign(-2, -3, 1);
                square.Assign(-2, -3, 1);
                AssertVec(hex.CurrentEntryPos(), square.CurrentEntryPos());
            }

            [Fact]
            public void MatchesTarget_and_Assign_index_edges()
            {
                VeinPlanner vein = Reset(4, 4, true, 16, 10);
                Assert.True(vein.MatchesTarget(new Vector3D(2, 0, 0), new Vector3D(0, 0, -1)));
                Assert.False(vein.MatchesTarget(new Vector3D(2.001, 0, 0), new Vector3D(0, 0, -1)));

                Vector3D justAbove = DirFromDot(0.9990001);
                Vector3D justBelow = DirFromDot(0.9989999);
                Assert.True(vein.MatchesTarget(Vector3D.Zero, justAbove));
                Assert.False(vein.MatchesTarget(Vector3D.Zero, justBelow));

                vein.Assign(3, 4, 0);
                Assert.Equal(1, vein.ShaftIndex);
                vein.Assign(3, 4, -2);
                Assert.Equal(1, vein.ShaftIndex);
                vein.Assign(3, 4, 1);
                Assert.Equal(1, vein.ShaftIndex);
                vein.Assign(3, 4, 2);
                Assert.Equal(2, vein.ShaftIndex);
            }

            static VeinPlanner Aligned(double sx, double sy, bool hex)
            {
                return Reset(sx, sy, hex, 16, 10);
            }

            static VeinPlanner Reset(double sx, double sy, bool hex, double standoff, double maxDepth)
            {
                VeinPlanner vein = new VeinPlanner();
                vein.Reset(Vector3D.Zero, new Vector3D(0, 0, -1), sx, sy, hex, standoff, maxDepth, new Vector3D(0, 1, 0));
                return vein;
            }

            static VeinPlanner ResetAxes(Vector3D dig, Vector3D up)
            {
                VeinPlanner vein = new VeinPlanner();
                vein.Reset(Vector3D.Zero, dig, 4, 4, true, 16, 10, up);
                return vein;
            }

            static void AssertResetSpacing(double spacing, double expected)
            {
                VeinPlanner vein = Reset(spacing, spacing, true, 16, 10);
                Assert.Equal(expected, vein.SpacingX);
                Assert.Equal(expected, vein.SpacingY);
            }

            static string Line(string sx, string sy, string hex, string standoff, string maxDepth)
            {
                return "S|0|0|0|0|0|-1|" + sx + "|" + sy + "|" + hex + "|" + standoff + "|" + maxDepth + "|0|0|1|1|-9999|-9999";
            }

            static void AssertLineSpacing(string spacing, double expected)
            {
                VeinPlanner vein = Load(Line(spacing, spacing, "1", "16", "10"));
                Assert.Equal(expected, vein.SpacingX);
                Assert.Equal(expected, vein.SpacingY);
            }

            static VeinPlanner Load(string line)
            {
                VeinPlanner vein = new VeinPlanner();
                Assert.True(vein.DeserializeLine(line));
                return vein;
            }

            static Vector3D DirFromDot(double dot)
            {
                double x = Math.Sqrt(1.0 - dot * dot);
                return new Vector3D(x, 0, -dot);
            }

            static void AssertVec(Vector3D actual, Vector3D expected)
            {
                Assert.Equal(expected.X, actual.X, 9);
                Assert.Equal(expected.Y, actual.Y, 9);
                Assert.Equal(expected.Z, actual.Z, 9);
            }
        }
    }

    [InvariantCulture]
    public class VeinPlannerLayoutDiscoveryTests
    {
        readonly Program.VeinPlannerLayoutTests _inner = new Program.VeinPlannerLayoutTests();

        [Fact] public void Lattice_offsets_match_shared_table() { _inner.Lattice_offsets_match_shared_table(); }
        [Fact] public void World_axes_hand_example_missing_parallel_and_near_VUp() { _inner.World_axes_hand_example_missing_parallel_and_near_VUp(); }
        [Fact] public void Reset_clamps_spacing_standoff_and_max_depth_on_both_sides() { _inner.Reset_clamps_spacing_standoff_and_max_depth_on_both_sides(); }
        [Fact] public void Deserialize_clamps_spacing_standoff_and_max_depth_on_both_sides() { _inner.Deserialize_clamps_spacing_standoff_and_max_depth_on_both_sides(); }
        [Fact] public void NoteOreDepth_and_ExpandSafeStandoff_bounds_on_both_sides() { _inner.NoteOreDepth_and_ExpandSafeStandoff_bounds_on_both_sides(); }
        [Fact] public void Storage_S_round_trip_and_older_tails() { _inner.Storage_S_round_trip_and_older_tails(); }
        [Fact] public void HexPacking_true_and_false_give_identical_CurrentEntryPos() { _inner.HexPacking_true_and_false_give_identical_CurrentEntryPos(); }
        [Fact] public void MatchesTarget_and_Assign_index_edges() { _inner.MatchesTarget_and_Assign_index_edges(); }
    }
}
