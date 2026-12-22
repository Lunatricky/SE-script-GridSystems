namespace IngameScript
{
    enum MinerState
    {
        Idle = 0,
        Docked = 1,
        Undocking = 2,
        TransitToStandoff = 3,
        AlignDigVector = 4,
        BoringToOre = 5,
        MiningOre = 6,
        EjectingStone = 7,
        BackingOut = 8,
        RequestingDock = 9,
        TransitToMother = 10,
        ApproachingConnector = 11,
        ShadowingMother = 12,
        FinalDocking = 13,
        Stopped = 14
    }

    enum RtbReason
    {
        None = 0,
        CargoFull = 1,
        VeinExhausted = 2,
        NoOreFound = 3,
        LowBattery = 4,
        LowH2 = 5,
        Damaged = 6,
        Recalled = 7,
        Stuck = 8,
        ManualDock = 9
    }

    static class MinerLabels
    {
        public static string StateLabel(MinerState s)
        {
            return AmsProtocol.StateCodeLabel((int)s);
        }

        public static string RtbLabel(RtbReason r)
        {
            return AmsProtocol.RtbCodeLabel((int)r);
        }
    }
}
