namespace IngameScript
{
    partial class Program
    {
        enum MinerState
        {
            Idle = 0,
            Docked = 1,
            Undocking = 2,
            TransitToStandoff = 3,
            Digging = 4,
            EjectingStone = 5,
            BackingOut = 6,
            Returning = 7,
            DockApproach = 8,
            FinalDocking = 9,
            Stopped = 10
        }

        enum RtbReason
        {
            None = 0,
            CargoFull = 1,
            NoOre = 2,
            LowFuel = 3,
            Damaged = 4,
            Recalled = 5,
            Stuck = 6,
            Help = 7
        }

        static class MinerLabels
        {
            public static string StateLabel(MinerState s)
            {
                return StateCodeLabel((int)s);
            }

            public static string RtbLabel(RtbReason r)
            {
                return RtbCodeLabel((int)r);
            }
        }
    }
}
