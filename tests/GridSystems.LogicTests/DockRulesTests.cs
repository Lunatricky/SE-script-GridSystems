using IngameScript;
using Xunit;

namespace GridSystems.LogicTests
{
    [InvariantCulture]
    public class DockRulesTests
    {
        [Fact]
        public void Same_grid_is_one_entry()
        {
            Assert.True(DockRules.SameGrid(1001, 1001));
            Assert.False(DockRules.SameGrid(1001, 1002));
            Assert.False(DockRules.SameGrid(0, 0));
        }

        [Fact]
        public void Bound_not_docked_expires_after_entry_timeout()
        {
            Assert.False(DockRules.ExpireBound(true, false, 120 * 60, 120 * 60));
            Assert.True(DockRules.ExpireBound(true, false, 120 * 60 + 1, 120 * 60));
            Assert.False(DockRules.ExpireBound(true, true, 99999, 120 * 60));
            Assert.False(DockRules.ExpireBound(false, false, 99999, 120 * 60));
            Assert.True(DockRules.ExpireUnbound(601));
            Assert.False(DockRules.ExpireUnbound(600));
        }

        [Fact]
        public void Docked_entry_removed_when_grid_is_not_connected()
        {
            Assert.True(DockRules.RemoveUndocked(true, false, false));
            Assert.False(DockRules.RemoveUndocked(true, true, false));
            Assert.False(DockRules.RemoveUndocked(true, false, true));
            Assert.False(DockRules.RemoveUndocked(false, false, false));
        }

        [Fact]
        public void Duplicate_names_get_last_four_grid_digits()
        {
            Assert.Equal("Assault Craft Fighter #4821", DockRules.DisplayName("Assault Craft Fighter", 123454821, true));
            Assert.Equal("Assault Craft Fighter", DockRules.DisplayName("Assault Craft Fighter", 123454821, false));
            Assert.Equal("0007", DockRules.IdSuffix(7));
        }

        [Fact]
        public void Loaded_bound_entry_survives_until_entry_expire()
        {
            int tick = 5000;
            int seen = DockRules.LoadedSeen(tick);
            Assert.Equal(tick, seen);
            Assert.False(DockRules.ExpireBound(true, false, tick - seen, 120 * 60));
            Assert.False(DockRules.ExpireBound(true, false, tick + 120 * 60 - seen, 120 * 60));
            Assert.True(DockRules.ExpireBound(true, false, tick + 120 * 60 + 1 - seen, 120 * 60));
            Assert.True(DockRules.ExpireBound(true, false, tick - (-99999), 120 * 60));
        }

        [Fact]
        public void Registry_merge_prefers_grid_over_pb()
        {
            Assert.Equal(0, DockRules.PickMerge(0, 1));
            Assert.Equal(1, DockRules.PickMerge(-1, 1));
            Assert.Equal(-1, DockRules.PickMerge(-1, -1));
        }

        [Fact]
        public void Sharing_blocks_while_a_launch_is_pending()
        {
            Assert.True(DockRules.ShareBlockedByLaunch(true, false));
            Assert.True(DockRules.ShareBlockedByLaunch(false, true));
            Assert.False(DockRules.ShareBlockedByLaunch(false, false));
        }

        [Fact]
        public void Suffix_grows_until_unique_and_hash_names_use_slash()
        {
            Assert.True(DockRules.SuffixClash(123454821, 99994821, 4));
            Assert.False(DockRules.SuffixClash(123454821, 99994821, 5));
            Assert.Equal("4821", DockRules.SuffixDigits(123454821, 4));
            Assert.Equal("54821", DockRules.SuffixDigits(123454821, 5));
            Assert.Equal(" #", DockRules.SuffixSep("Assault Craft Fighter"));
            Assert.Equal(" /", DockRules.SuffixSep("Fighter #1"));
            Assert.Equal("Fighter #1 /4821", DockRules.DisplayName("Fighter #1", 123454821, true, "4821"));
        }

        [Fact]
        public void Watchdog_replans_before_release()
        {
            Assert.Equal(DockWatch.ActNone, DockWatch.Next(0, false));
            Assert.Equal(DockWatch.ActReplan, DockWatch.Next(0, true));
            Assert.Equal(DockWatch.ActRelease, DockWatch.Next(1, true));
        }

        [Fact]
        public void Hand_flag_round_trips_in_storage()
        {
            Assert.Equal("H|1\n", HandStore.SaveHand(true));
            Assert.Equal("", HandStore.SaveHand(false));
            Assert.True(HandStore.LoadHand("I|1\nB|2|3|0|0|0\nH|1\n"));
            Assert.False(HandStore.LoadHand("I|1\nB|2|3|0|0|0\n"));
            Assert.True(HandStore.LoadHand(HandStore.SaveHand(true)));
            Assert.False(HandStore.LoadHand(HandStore.SaveHand(false)));
        }

        [Fact]
        public void Stuck_booking_releases_when_not_closer()
        {
            Assert.True(DockRules.Closer(100, -1, 5));
            Assert.True(DockRules.Closer(90, 100, 5));
            Assert.False(DockRules.Closer(96, 100, 5));
            Assert.False(DockRules.StuckBooking(60 * 60, 60 * 60));
            Assert.True(DockRules.StuckBooking(60 * 60 + 1, 60 * 60));
        }

        [Fact]
        public void Sharing_only_when_waiting_drone_needs_fuel()
        {
            Assert.True(DockRules.NeedsFuel(9, 10, true));
            Assert.False(DockRules.NeedsFuel(10, 10, true));
            Assert.False(DockRules.NeedsFuel(5, 10, false));
            Assert.True(DockRules.ShareAllowed(true, 0, true));
            Assert.False(DockRules.ShareAllowed(false, 0, true));
            Assert.False(DockRules.ShareAllowed(true, 1, true));
            Assert.False(DockRules.ShareAllowed(true, 0, false));
        }

        [Fact]
        public void Progress_needs_five_metres_or_goal_reached()
        {
            Assert.True(DockProgress.Progressed(100, -1));
            Assert.True(DockProgress.Progressed(94, 100));
            Assert.False(DockProgress.Progressed(96, 100));
            Assert.True(DockProgress.Progressed(6, 100));
            Assert.True(DockProgress.Progressed(6, 8));
            Assert.False(DockProgress.Progressed(7, 8));
            Assert.False(DockProgress.TimedOut(20 * 60, 20 * 60));
            Assert.True(DockProgress.TimedOut(20 * 60 + 1, 20 * 60));
        }
    }
}
