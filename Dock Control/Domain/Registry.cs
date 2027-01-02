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

        public static int LoadedSeen(int tick)
        {
            return tick;
        }

        // Grid match wins over a PB match, so a rebuilt PB on a known grid stays one entry.
        public static int PickMerge(int gridIndex, int pbIndex)
        {
            return gridIndex >= 0 ? gridIndex : pbIndex;
        }

        public static bool ShareBlockedByLaunch(bool launching, bool wantLaunch)
        {
            return launching || wantLaunch;
        }

        public static string IdSuffix(long grid)
        {
            return SuffixDigits(grid, 4);
        }

        public static string SuffixDigits(long grid, int digits)
        {
            if (digits < 1) digits = 1;
            var n = grid < 0 ? -grid : grid;
            long mod = 1;
            for (var i = 0; i < digits; i++) mod *= 10;
            var d = n % mod;
            var s = d.ToString();
            while (s.Length < digits) s = "0" + s;
            return s;
        }

        public static bool SuffixClash(long grid, long other, int digits)
        {
            if (grid == other) return false;
            return SuffixDigits(grid, digits) == SuffixDigits(other, digits);
        }

        // Names without '#': "Name #4821". Names that already contain '#': "Name /4821", so a second '#' is never added.
        public static string SuffixSep(string name)
        {
            if (name != null && name.IndexOf('#') >= 0) return " /";
            return " #";
        }

        public static string DisplayName(string name, long grid, bool duplicate)
        {
            return DisplayName(name, grid, duplicate, IdSuffix(grid));
        }

        public static string DisplayName(string name, long grid, bool duplicate, string suffix)
        {
            if (name == null) name = "";
            if (!duplicate || name.Length == 0) return name;
            if (suffix == null || suffix.Length == 0) suffix = IdSuffix(grid);
            return name + SuffixSep(name) + suffix;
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
