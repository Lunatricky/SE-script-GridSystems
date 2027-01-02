namespace IngameScript
{
    // Game-free registry, expiry, booking and sharing rules. Dock Control calls these; LogicTests link this file.
    static class DockRules
    {
        public static bool SameGrid(long a, long b)
        {
            return a != 0 && a == b;
        }

        public static bool ExpireUnbound(int silentTicks)
        {
            return silentTicks > 600;
        }

        // Bound, not docked, silent longer than EntryExpireSec.
        public static bool ExpireBound(bool bound, bool docked, int silentTicks, int expireTicks)
        {
            return bound && !docked && silentTicks > expireTicks;
        }

        // Docked entry whose grid is no longer on any of our connectors, and not in a launch.
        public static bool RemoveUndocked(bool docked, bool connected, bool launching)
        {
            return docked && !connected && !launching;
        }

        public static string IdSuffix(long grid)
        {
            var n = grid < 0 ? -grid : grid;
            var d = (int)(n % 10000);
            var s = d.ToString();
            if (s.Length == 1) return "000" + s;
            if (s.Length == 2) return "00" + s;
            if (s.Length == 3) return "0" + s;
            return s;
        }

        public static string DisplayName(string name, long grid, bool duplicate)
        {
            if (name == null) name = "";
            if (!duplicate || name.Length == 0) return name;
            return name + " #" + IdSuffix(grid);
        }

        // Closer to the connector by at least step metres, or first sample.
        public static bool Closer(double dist, double best, double step)
        {
            return best < 0 || dist <= best - step;
        }

        public static bool StuckBooking(int ticksSinceCloser, int limitTicks)
        {
            return limitTicks > 0 && ticksSinceCloser > limitTicks;
        }

        public static bool NeedsFuel(double fuelPct, double thresh, bool known)
        {
            return known && fuelPct < thresh;
        }

        public static bool ShareAllowed(bool waitingNeedsFuel, int freeConnectors, bool shareOn)
        {
            return shareOn && waitingNeedsFuel && freeConnectors <= 0;
        }
    }
}
