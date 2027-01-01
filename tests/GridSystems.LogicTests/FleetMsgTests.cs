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
    }
}
