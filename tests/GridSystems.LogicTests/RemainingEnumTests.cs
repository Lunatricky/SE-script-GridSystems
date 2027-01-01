using System;
using IngameScript;
using Xunit;

namespace GridSystems.LogicTests
{
    [InvariantCulture]
    public class RemainingEnumTests
    {
        [Fact]
        public void Railgun_LG_and_SG_charge_strings_are_pinned()
        {
            Assert.Equal("Stored Power: 4", RailgunChargeStateEnumLG.ALMOST);
            Assert.Equal("Stored Power: 500", RailgunChargeStateEnumLG.CHARGED);
            Assert.Equal("Stored Power: 1", RailgunChargeStateEnumSG.ALMOST);
            Assert.Equal("Stored Power: 16", RailgunChargeStateEnumSG.CHARGED);
        }

        [Fact]
        public void RailgunChargeStateEnum_starts_empty()
        {
            Assert.Equal("", RailgunChargeStateEnum.ALMOST);
            Assert.Equal("", RailgunChargeStateEnum.CHARGED);
        }

        [Fact]
        public void InGameValues_are_pinned()
        {
            Assert.Equal(2.00f, InGameValues.LG);
            Assert.Equal(0.50f, InGameValues.SG);
            Assert.Equal(5.5f, InGameValues.rotationAngleLG);
            Assert.Equal(6.5f, InGameValues.rotationAngleSG);
        }

        [Fact]
        public void GauActionEnum_values_are_unique_and_in_current_order()
        {
            AssertEnumOrder(typeof(GauActionEnum), new string[]
            {
                "ON", "OFF", "STANDBY", "READY", "FIRE", "FIRESTATE", "CANCEL", "RELOAD",
                "CHARGE", "CHARGING", "ALMOSTCHARGED", "EXHAUST", "EXHAUSTEFFECT", "EXHAUSTFIRE", "NULL"
            });
        }

        [Fact]
        public void FireStages_values_are_unique_and_in_current_order()
        {
            AssertEnumOrder(typeof(FireStages), new string[] { "NONE", "FIRST", "ALL" });
        }

        [Fact]
        public void ParamType_values_are_unique_and_in_current_order()
        {
            AssertEnumOrder(typeof(ParamType), new string[]
            {
                "AutoLandState", "AutoPilotState", "Number", "Step", "Vector3D"
            });
        }

        [Fact]
        public void ShipType_values_are_unique_and_in_current_order()
        {
            AssertEnumOrder(typeof(ShipType), new string[] { "Atmo", "Space", "Interplanetary" });
        }

        static void AssertEnumOrder(Type enumType, string[] expectedNames)
        {
            Array values = Enum.GetValues(enumType);
            Assert.Equal(expectedNames.Length, values.Length);
            int i;
            for (i = 0; i < expectedNames.Length; i++)
            {
                Assert.Equal(expectedNames[i], Enum.GetName(enumType, values.GetValue(i)));
                Assert.Equal(i, Convert.ToInt32(values.GetValue(i)));
                int j;
                for (j = 0; j < i; j++)
                    Assert.NotEqual(Convert.ToInt32(values.GetValue(j)), Convert.ToInt32(values.GetValue(i)));
            }
        }
    }
}
