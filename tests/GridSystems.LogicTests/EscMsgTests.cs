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
        public void Field_count_constants_are_15_17_26_and_10()
        {
            // Documented layouts: ESTA [0..14], MSTA [0..16] minimum, MSTA with box [0..25], EENY [0..9] (Shared/EscortProtocol.cs).
            Assert.Equal(15, EscMsg.StatusFields);
            Assert.Equal(17, EscMsg.MotherFields);
            Assert.Equal(26, EscMsg.MotherBoxFields);
            Assert.Equal(10, EscMsg.EnemyFields);
        }
    }
}
