namespace IngameScript
{
    // Game-free rule: Combat Drone clears every override when Dock Pilot hands the ship back.
    static class ReturnClear
    {
        public static bool OnLaunched(string arg)
        {
            return arg != null && arg.StartsWith("launched");
        }

        public static bool OnDockfail(string arg)
        {
            return arg == "dockfail";
        }
    }
}
