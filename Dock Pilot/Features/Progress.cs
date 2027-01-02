namespace IngameScript
{
    // Approach progress: distance to the current goal. Game-free so LogicTests can link this file.
    static class DockProgress
    {
        public const double StepM = 5.0;
        public const double ReachM = 6.0;

        // Progress: distance drops by at least 5 m, or the goal is reached.
        public static bool Progressed(double dist, double best)
        {
            if (dist <= ReachM) return true;
            return best < 0 || dist <= best - StepM;
        }

        public static bool TimedOut(int ticksWithoutProgress, int limitTicks)
        {
            return limitTicks > 0 && ticksWithoutProgress > limitTicks;
        }
    }
}
