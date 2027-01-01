using IngameScript;
using Xunit;

namespace GridSystems.LogicTests
{
    [InvariantCulture]
    public class FleetMsgTests
    {
        [Fact]
        public void Head_round_trip_keeps_kind_version_seq_and_fields()
        {
            string text = FleetMsg.Head("DREQ", 7) + FleetMsg.Sep + "hull" + FleetMsg.Sep + "dock";
            string[] parts = text.Split(FleetMsg.Sep);

            Assert.True(FleetMsg.Is(parts, "DREQ", 5));
            Assert.Equal(7, FleetMsg.Seq(parts));
            Assert.StartsWith("DREQ|1|7", text);
        }

        [Fact]
        public void Is_rejects_wrong_version_tag()
        {
            string text = FleetMsg.Head("DREQ", 7) + FleetMsg.Sep + "hull" + FleetMsg.Sep + "dock";
            string[] parts = text.Split(FleetMsg.Sep);
            parts[1] = "2";

            Assert.False(FleetMsg.Is(parts, "DREQ", 5));
        }

        [Theory]
        [InlineData("DREQ")]
        [InlineData("DGNT")]
        [InlineData("DBCN")]
        [InlineData("DSTA")]
        [InlineData("DREL")]
        [InlineData("DPHB")]
        [InlineData("ECAL")]
        [InlineData("ESTA")]
        [InlineData("MSTA")]
        [InlineData("EENY")]
        public void Head_for_every_DockMsg_and_EscMsg_kind_starts_kind_version_seq(string kind)
        {
            string text = FleetMsg.Head(kind, 42);
            Assert.StartsWith(kind + "|1|42", text);
            string[] parts = text.Split(FleetMsg.Sep);
            Assert.Equal(kind, parts[0]);
            Assert.Equal("1", parts[1]);
            Assert.Equal("42", parts[2]);
        }

        [Fact]
        public void Is_rejects_fewer_than_3_parts()
        {
            string[] parts = "DREQ|1".Split(FleetMsg.Sep);
            Assert.Equal(2, parts.Length);
            Assert.False(FleetMsg.Is(parts, "DREQ", 2));
        }

        [Fact]
        public void Is_rejects_fewer_than_min()
        {
            string[] parts = FleetMsg.Head("DREQ", 7).Split(FleetMsg.Sep);
            Assert.Equal(3, parts.Length);
            Assert.False(FleetMsg.Is(parts, "DREQ", 4));
        }

        [Fact]
        public void Is_rejects_wrong_kind()
        {
            string[] parts = (FleetMsg.Head("DREQ", 7) + FleetMsg.Sep + "x").Split(FleetMsg.Sep);
            Assert.False(FleetMsg.Is(parts, "DGNT", 4));
        }

        [Theory]
        [InlineData("0")]
        [InlineData("2")]
        [InlineData("01")]
        [InlineData("")]
        public void Is_rejects_other_version_strings(string version)
        {
            string[] parts = (FleetMsg.Head("DREQ", 7) + FleetMsg.Sep + "x").Split(FleetMsg.Sep);
            parts[1] = version;
            Assert.False(FleetMsg.Is(parts, "DREQ", 4));
        }

        [Fact]
        public void Is_accepts_exactly_at_min()
        {
            string[] parts = (FleetMsg.Head("DREQ", 7) + FleetMsg.Sep + "a" + FleetMsg.Sep + "b").Split(FleetMsg.Sep);
            Assert.Equal(5, parts.Length);
            Assert.True(FleetMsg.Is(parts, "DREQ", 5));
        }

        [Fact]
        public void Seq_returns_the_value()
        {
            string[] parts = FleetMsg.Head("DSTA", 19).Split(FleetMsg.Sep);
            Assert.Equal(19, FleetMsg.Seq(parts));
        }

        [Fact]
        public void Seq_returns_0_when_seq_is_missing()
        {
            string[] parts = "DREQ|1".Split(FleetMsg.Sep);
            Assert.Equal(0, FleetMsg.Seq(parts));
        }

        [Fact]
        public void Seq_returns_0_for_non_integer()
        {
            string[] parts = "DREQ|1|abc".Split(FleetMsg.Sep);
            Assert.Equal(0, FleetMsg.Seq(parts));
        }

        [Fact]
        public void Seq_handles_a_negative_value_as_today()
        {
            string[] parts = "DREQ|1|-3".Split(FleetMsg.Sep);
            Assert.Equal(-3, FleetMsg.Seq(parts));
        }
    }
}
