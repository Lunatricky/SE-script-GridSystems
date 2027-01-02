namespace IngameScript
{
    // Game-free override ownership and grid-id rules. Dock Pilot calls these; LogicTests link this file.
    static class OverrideOwn
    {
        public const int StIdle = 0, StRequest = 1, StWait = 2, StFinal = 4, StLaunch = 6;

        // Reload mid-dock asks again. Launch restarts idle.
        public static int RestoreState(int saved)
        {
            if (saved >= StWait && saved <= StFinal) return StRequest;
            if (saved == StLaunch) return StIdle;
            return saved;
        }

        public static bool ClearOnFreshDock() { return true; }

        public static bool ClearOnDockWhileActive() { return true; }

        public static bool ClearOnReloadRequest(int restored)
        {
            return restored == StRequest;
        }

        public static bool ClearOnLaunch() { return true; }

        public static bool ClearOnHandBack() { return true; }

        public static bool ClearOnDocked() { return true; }

        // Zero every listed override. A construct scan fills these arrays in the script; tests pass leftovers.
        public static void Apply(float[] thrustPct, bool[] gyroOn)
        {
            if (thrustPct != null)
            {
                for (var i = 0; i < thrustPct.Length; i++)
                    if (thrustPct[i] != 0f) thrustPct[i] = 0f;
            }
            if (gyroOn != null)
            {
                for (var i = 0; i < gyroOn.Length; i++)
                    gyroOn[i] = false;
            }
        }

        // Connector grid when present; otherwise the last grid this pilot reported; otherwise the PB grid.
        public static long ReportGrid(long connectorGrid, long pbGrid, long lastGrid)
        {
            if (connectorGrid != 0) return connectorGrid;
            if (lastGrid != 0) return lastGrid;
            return pbGrid;
        }
    }
}
