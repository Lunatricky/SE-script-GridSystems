using IngameScript;
using Xunit;

namespace GridSystems.LogicTests
{
    [InvariantCulture]
    public class EscMsgTests
    {
        [Fact]
        public void Kinds_are_the_four_documented_strings()
        {
            Assert.Equal("ECAL", EscMsg.Call);
            Assert.Equal("ESTA", EscMsg.Status);
            Assert.Equal("MSTA", EscMsg.Mother);
            Assert.Equal("EENY", EscMsg.Enemy);
        }

        [Fact]
        public void Field_count_constants_are_15_17_and_10()
        {
            // Documented layouts: ESTA [0..14], MSTA [0..16], EENY [0..9] (Shared/EscortProtocol.cs lines 5-11).
            Assert.Equal(15, EscMsg.StatusFields);
            Assert.Equal(17, EscMsg.MotherFields);
            Assert.Equal(10, EscMsg.EnemyFields);
        }
    }
}
