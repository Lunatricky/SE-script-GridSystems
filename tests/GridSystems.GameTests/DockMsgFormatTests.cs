using System.Text;
using IngameScript;
using VRageMath;
using Xunit;

namespace GridSystems.GameTests
{
    [InvariantCulture]
    public class DockMsgFormatTests
    {
        // Receiver minimums, cited as format constants only (D-12):
        // DREQ 6 and DSTA 13 (Dock Control/Features/Comms.cs lines 43, 57)
        // DREL 4 (Dock Control/Features/Comms.cs line 72)
        // DGNT 8 and DBCN 33 (Dock Pilot/Features/Comms.cs lines 26-27)
        // DPHB 4 (Combat Drone/Features/Comms.cs line 60)
        const int MinDreq = 6;
        const int MinDsta = 13;
        const int MinDrel = 4;
        const int MinDgnt = 8;
        const int MinDbcn = 33;
        const int MinDphb = 4;

        [Fact]
        public void DREQ_round_trips_documented_layout()
        {
            // Documented DREQ layout: 12 fields (Shared/DockProtocol.cs lines 9-11).
            StringBuilder sb = DockMsg.Start(DockMsg.Req, 11);
            DockMsg.Add(sb, 101L);
            DockMsg.Add(sb, 2.5);
            DockMsg.Add(sb, "HullA");
            DockMsg.Add(sb, new Vector3D(1.25, 2.5, 3.75));
            DockMsg.Add(sb, new Vector3D(-4.5, 5.25, 6.125));
            AssertRoundTrip(sb.ToString(), DockMsg.Req, 12, MinDreq);
            string[] p = Split(sb.ToString());
            Assert.Equal(101L, DockMsg.L(p, 3));
            Assert.Equal(2.5, DockMsg.D(p, 4));
            Assert.Equal("HullA", p[5]);
            AssertVec(p, 6, 1.25, 2.5, 3.75);
            AssertVec(p, 9, -4.5, 5.25, 6.125);
        }

        [Fact]
        public void DGNT_round_trips_documented_layout()
        {
            // Documented DGNT layout: 8 fields (Shared/DockProtocol.cs line 12).
            StringBuilder sb = DockMsg.Start(DockMsg.Grant, 12);
            DockMsg.Add(sb, 202L);
            DockMsg.Add(sb, -1L);
            DockMsg.Add(sb, new Vector3D(7.5, -8.25, 9.125));
            AssertRoundTrip(sb.ToString(), DockMsg.Grant, 8, MinDgnt);
            string[] p = Split(sb.ToString());
            Assert.Equal(202L, DockMsg.L(p, 3));
            Assert.Equal(-1.0, DockMsg.D(p, 4));
            AssertVec(p, 5, 7.5, -8.25, 9.125);
        }

        [Fact]
        public void DBCN_round_trips_documented_layout()
        {
            // Documented DBCN layout: 33 fields (Shared/DockProtocol.cs lines 13-15).
            StringBuilder sb = DockMsg.Start(DockMsg.Beacon, 13);
            DockMsg.Add(sb, 303L);
            DockMsg.Add(sb, new Vector3D(1.1, 2.2, 3.3));
            DockMsg.Add(sb, new Vector3D(0.0, 0.0, -1.0));
            DockMsg.Add(sb, new Vector3D(0.0, 1.0, 0.0));
            DockMsg.Add(sb, new Vector3D(4.4, 5.5, 6.6));
            DockMsg.Add(sb, 0.75);
            DockMsg.Add(sb, 1L);
            DockMsg.Add(sb, new Vector3D(7.7, 8.8, 9.9));
            DockMsg.Add(sb, 10.5);
            DockMsg.Add(sb, 11.25);
            DockMsg.Add(sb, 404L);
            DockMsg.Add(sb, new Vector3D(0.0, 0.0, -1.0));
            DockMsg.Add(sb, new Vector3D(0.0, 1.0, 0.0));
            DockMsg.Add(sb, new Vector3D(12.5, 13.5, 14.5));
            AssertRoundTrip(sb.ToString(), DockMsg.Beacon, 33, MinDbcn);
            string[] p = Split(sb.ToString());
            Assert.Equal(303L, DockMsg.L(p, 3));
            AssertVec(p, 4, 1.1, 2.2, 3.3);
            AssertVec(p, 7, 0.0, 0.0, -1.0);
            AssertVec(p, 10, 0.0, 1.0, 0.0);
            AssertVec(p, 13, 4.4, 5.5, 6.6);
            Assert.Equal(0.75, DockMsg.D(p, 16));
            Assert.Equal(1L, DockMsg.L(p, 17));
            AssertVec(p, 18, 7.7, 8.8, 9.9);
            Assert.Equal(10.5, DockMsg.D(p, 21));
            Assert.Equal(11.25, DockMsg.D(p, 22));
            Assert.Equal(404L, DockMsg.L(p, 23));
            AssertVec(p, 24, 0.0, 0.0, -1.0);
            AssertVec(p, 27, 0.0, 1.0, 0.0);
            AssertVec(p, 30, 12.5, 13.5, 14.5);
        }

        [Fact]
        public void DSTA_round_trips_documented_layout()
        {
            // Documented DSTA layout: 25 fields (Shared/DockProtocol.cs lines 16-17).
            StringBuilder sb = DockMsg.Start(DockMsg.Status, 14);
            DockMsg.Add(sb, 3L);
            DockMsg.Add(sb, new Vector3D(1.5, 2.5, 3.5));
            DockMsg.Add(sb, new Vector3D(-4.5, 5.5, 6.5));
            DockMsg.Add(sb, 7.25);
            DockMsg.Add(sb, 505L);
            DockMsg.Add(sb, "HullB");
            DockMsg.Add(sb, new Vector3D(8.5, 9.5, 10.5));
            DockMsg.Add(sb, new Vector3D(11.5, 12.5, 13.5));
            DockMsg.Add(sb, new Vector3D(0.0, 0.0, -1.0));
            DockMsg.Add(sb, new Vector3D(0.0, 1.0, 0.0));
            AssertRoundTrip(sb.ToString(), DockMsg.Status, 25, MinDsta);
            string[] p = Split(sb.ToString());
            Assert.Equal(3.0, DockMsg.D(p, 3));
            AssertVec(p, 4, 1.5, 2.5, 3.5);
            AssertVec(p, 7, -4.5, 5.5, 6.5);
            Assert.Equal(7.25, DockMsg.D(p, 10));
            Assert.Equal(505L, DockMsg.L(p, 11));
            Assert.Equal("HullB", p[12]);
            AssertVec(p, 13, 8.5, 9.5, 10.5);
            AssertVec(p, 16, 11.5, 12.5, 13.5);
            AssertVec(p, 19, 0.0, 0.0, -1.0);
            AssertVec(p, 22, 0.0, 1.0, 0.0);
        }

        [Fact]
        public void DREL_round_trips_documented_layout()
        {
            // Documented DREL layout: 4 fields (Shared/DockProtocol.cs line 18).
            StringBuilder sb = DockMsg.Start(DockMsg.Release, 15);
            DockMsg.Add(sb, "D");
            AssertRoundTrip(sb.ToString(), DockMsg.Release, 4, MinDrel);
            string[] p = Split(sb.ToString());
            Assert.Equal("D", p[3]);
        }

        [Fact]
        public void DPHB_round_trips_documented_layout()
        {
            // Documented DPHB layout: 4 fields (Shared/DockProtocol.cs line 19).
            StringBuilder sb = DockMsg.Start(DockMsg.Heart, 16);
            DockMsg.Add(sb, 5L);
            AssertRoundTrip(sb.ToString(), DockMsg.Heart, 4, MinDphb);
            string[] p = Split(sb.ToString());
            Assert.Equal(5.0, DockMsg.D(p, 3));
        }

        [Theory]
        [InlineData(-123.456)]
        [InlineData(1.7976931348623157E+308)]
        [InlineData(-1.7976931348623157E+308)]
        [InlineData(4.94065645841247E-324)]
        [InlineData(-4.94065645841247E-324)]
        public void Doubles_round_trip_exactly_with_R_format(double value)
        {
            StringBuilder sb = DockMsg.Start(DockMsg.Heart, 1);
            DockMsg.Add(sb, value);
            string[] p = Split(sb.ToString());
            Assert.Equal(value, DockMsg.D(p, 3));
            Assert.Equal(value.ToString("R"), p[3]);
        }

        [Theory]
        [InlineData("DREQ", 6)]
        [InlineData("DSTA", 13)]
        [InlineData("DREL", 4)]
        [InlineData("DGNT", 8)]
        [InlineData("DBCN", 33)]
        [InlineData("DPHB", 4)]
        public void Message_cut_to_one_below_receiver_minimum_is_rejected(string kind, int min)
        {
            string[] full = BuildMin(kind, min);
            Assert.True(FleetMsg.Is(full, kind, min));
            string[] cut = Cut(full, min - 1);
            Assert.False(FleetMsg.Is(cut, kind, min));
        }

        [Theory]
        [InlineData("DREQ", 6)]
        [InlineData("DSTA", 13)]
        [InlineData("DREL", 4)]
        [InlineData("DGNT", 8)]
        [InlineData("DBCN", 33)]
        [InlineData("DPHB", 4)]
        public void Version_2_is_rejected(string kind, int min)
        {
            string[] p = BuildMin(kind, min);
            p[1] = "2";
            Assert.False(FleetMsg.Is(p, kind, min));
        }

        [Fact]
        public void Add_string_turns_pipe_into_slash_and_null_into_empty()
        {
            StringBuilder sb = DockMsg.Start(DockMsg.Release, 1);
            DockMsg.Add(sb, "A|B");
            string[] piped = Split(sb.ToString());
            Assert.Equal("A/B", piped[3]);

            sb = DockMsg.Start(DockMsg.Release, 2);
            DockMsg.Add(sb, (string)null);
            string[] empty = Split(sb.ToString());
            Assert.Equal(4, empty.Length);
            Assert.Equal("", empty[3]);
        }

        [Fact]
        public void D_and_L_return_0_past_the_end_and_for_text()
        {
            string[] p = Split(FleetMsg.Head(DockMsg.Req, 1) + FleetMsg.Sep + "nope");
            Assert.Equal(0.0, DockMsg.D(p, 3));
            Assert.Equal(0L, DockMsg.L(p, 3));
            Assert.Equal(0.0, DockMsg.D(p, 9));
            Assert.Equal(0L, DockMsg.L(p, 9));
        }

        [Fact]
        public void State_covers_0_to_6_and_out_of_range()
        {
            Assert.Equal("Idle", DockMsg.State(0));
            Assert.Equal("Requesting", DockMsg.State(1));
            Assert.Equal("Waiting", DockMsg.State(2));
            Assert.Equal("Approaching", DockMsg.State(3));
            Assert.Equal("Final descent", DockMsg.State(4));
            Assert.Equal("Docked", DockMsg.State(5));
            Assert.Equal("Launching", DockMsg.State(6));
            Assert.Equal("?", DockMsg.State(-1));
            Assert.Equal("?", DockMsg.State(7));
        }

        [Fact]
        public void Second_Start_discards_the_first_builder_content()
        {
            StringBuilder first = DockMsg.Start(DockMsg.Req, 1);
            DockMsg.Add(first, "keep");
            Assert.Contains("keep", first.ToString());
            StringBuilder second = DockMsg.Start(DockMsg.Grant, 2);
            Assert.Equal("DGNT|1|2", second.ToString());
            Assert.Equal(second.ToString(), first.ToString());
        }

        static void AssertRoundTrip(string text, string kind, int documented, int min)
        {
            string[] p = Split(text);
            Assert.Equal(documented, p.Length);
            Assert.True(FleetMsg.Is(p, kind, min));
            Assert.StartsWith(kind + "|1|", text);
        }

        static string[] Split(string text)
        {
            return text.Split(FleetMsg.Sep);
        }

        static void AssertVec(string[] p, int i, double x, double y, double z)
        {
            Vector3D v = DockMsg.V(p, i);
            Assert.Equal(x, v.X);
            Assert.Equal(y, v.Y);
            Assert.Equal(z, v.Z);
        }

        static string[] BuildMin(string kind, int min)
        {
            StringBuilder sb = DockMsg.Start(kind, 9);
            int i;
            for (i = 3; i < min; i++)
                DockMsg.Add(sb, (long)i);
            return Split(sb.ToString());
        }

        static string[] Cut(string[] p, int length)
        {
            string[] cut = new string[length];
            int i;
            for (i = 0; i < length; i++)
                cut[i] = p[i];
            return cut;
        }
    }
}
