using IngameScript;
using Xunit;

namespace GridSystems.LogicTests
{
    [InvariantCulture]
    public class SystemBoolsTests
    {
        [Theory]
        [InlineData((int)MainState.Cruise)]
        [InlineData((int)MainState.Orbit)]
        [InlineData((int)MainState.CNav)]
        [InlineData((int)MainState.Land)]
        [InlineData((int)MainState.Gps)]
        public void SetModeOn_sets_exactly_that_mode(int modeValue)
        {
            MainState mode = (MainState)modeValue;
            SystemBools flags = FlagsOn();
            flags.SetModeOn(mode);
            AssertOnlyMode(flags, mode);
        }

        [Theory]
        [InlineData((int)MainState.Abort)]
        [InlineData((int)MainState.Reload)]
        [InlineData((int)MainState.Idle)]
        public void SetModeOn_non_mode_leaves_all_five_false(int modeValue)
        {
            SystemBools flags = FlagsOn();
            flags.SetModeOn((MainState)modeValue);
            AssertAllModesOff(flags);
        }

        [Fact]
        public void SetActiveMode_twice_on_the_same_mode_turns_it_off()
        {
            SystemBools flags = new SystemBools();
            flags.SetActiveMode(MainState.Cruise);
            Assert.True(flags.CruiseToggle);
            flags.SetActiveMode(MainState.Cruise);
            AssertAllModesOff(flags);
        }

        [Fact]
        public void SetActiveMode_to_mode_B_while_A_is_on_switches_to_B_only()
        {
            SystemBools flags = new SystemBools();
            flags.SetModeOn(MainState.Orbit);
            flags.SetActiveMode(MainState.Land);
            AssertOnlyMode(flags, MainState.Land);
        }

        [Fact]
        public void GetModeState_mirrors_the_flags_and_is_false_for_non_mode_states()
        {
            SystemBools flags = new SystemBools();
            flags.SetModeOn(MainState.Gps);
            Assert.True(flags.GetModeState(MainState.Gps));
            Assert.False(flags.GetModeState(MainState.Cruise));
            Assert.False(flags.GetModeState(MainState.Orbit));
            Assert.False(flags.GetModeState(MainState.CNav));
            Assert.False(flags.GetModeState(MainState.Land));
            Assert.False(flags.GetModeState(MainState.Abort));
            Assert.False(flags.GetModeState(MainState.Reload));
            Assert.False(flags.GetModeState(MainState.Idle));
        }

        [Fact]
        public void Mode_methods_leave_the_two_gravity_flags_untouched()
        {
            SystemBools flags = new SystemBools();
            flags.LastCheckIsOnNatGrav = true;
            flags.StopCruiseWhenOutOfGrav = true;
            flags.SetModeOn(MainState.Cruise);
            Assert.True(flags.LastCheckIsOnNatGrav);
            Assert.True(flags.StopCruiseWhenOutOfGrav);
            flags.SetActiveMode(MainState.Orbit);
            Assert.True(flags.LastCheckIsOnNatGrav);
            Assert.True(flags.StopCruiseWhenOutOfGrav);
            flags.GetModeState(MainState.Orbit);
            Assert.True(flags.LastCheckIsOnNatGrav);
            Assert.True(flags.StopCruiseWhenOutOfGrav);
        }

        static SystemBools FlagsOn()
        {
            SystemBools flags = new SystemBools();
            flags.CruiseToggle = true;
            flags.OrbitToggle = true;
            flags.CNavToggle = true;
            flags.LandToggle = true;
            flags.GpsToggle = true;
            return flags;
        }

        static void AssertOnlyMode(SystemBools flags, MainState mode)
        {
            Assert.Equal(mode == MainState.Cruise, flags.CruiseToggle);
            Assert.Equal(mode == MainState.Orbit, flags.OrbitToggle);
            Assert.Equal(mode == MainState.CNav, flags.CNavToggle);
            Assert.Equal(mode == MainState.Land, flags.LandToggle);
            Assert.Equal(mode == MainState.Gps, flags.GpsToggle);
        }

        static void AssertAllModesOff(SystemBools flags)
        {
            Assert.False(flags.CruiseToggle);
            Assert.False(flags.OrbitToggle);
            Assert.False(flags.CNavToggle);
            Assert.False(flags.LandToggle);
            Assert.False(flags.GpsToggle);
        }
    }
}
