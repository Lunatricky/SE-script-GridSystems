using IngameScript;
using Xunit;

namespace GridSystems.LogicTests
{
    [InvariantCulture]
    public class SpeedTimeTrackerTests
    {
        [Fact]
        public void Average_of_a_few_values_is_the_mean_of_their_speeds()
        {
            SpeedTimeTracker tracker = new SpeedTimeTracker();
            tracker.AddValue(10.0, 0.1);
            tracker.AddValue(20.0, 0.2);
            tracker.AddValue(30.0, 0.3);
            Assert.Equal(20.0, tracker.GetAverageSpeed());
        }

        [Fact]
        public void After_101_values_the_oldest_is_dropped_from_the_average()
        {
            SpeedTimeTracker tracker = new SpeedTimeTracker();
            int i;
            for (i = 1; i <= 101; i++)
                tracker.AddValue(i, i);
            // Values 2..101 remain. Mean is 51.5. If 1 were kept and 101 dropped, the mean would be 51.
            Assert.Equal(51.5, tracker.GetAverageSpeed());
        }

        [Fact]
        public void Empty_tracker_average_is_NaN()
        {
            // Today's behavior: 0/0. Unreachable in the script, which always calls AddValue first
            // (Flight Systems/Domain/PhysicsContext.cs line 239).
            SpeedTimeTracker tracker = new SpeedTimeTracker();
            Assert.True(double.IsNaN(tracker.GetAverageSpeed()));
        }
    }
}
