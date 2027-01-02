namespace IngameScript
{
    // Carrier (Dock Control) <-> escort (Combat Drone) messages, versioned through FleetMsg; fields are written with the
    // DockMsg builders. Every send repeats back to back (RepeatIgcSender). Tag = the dock channel tag (DOCK by default).
    //   ECAL  carrier -> any escort (broadcast)  [3] mother grid id. Unbound escorts bind to the first call they hear.
    //   ESTA  escort -> fleet (broadcast)        [3] mother PB id (0 = unbound)  [4] grid id  [5] name  [6] intent
    //                                            [7..9] pos  [10..12] velocity  [13] fuel %  [14] ammo %
    //         Fleet awareness: every ship may read it; the carrier keeps only escorts whose [3] is its own PB id.
    //   MSTA  carrier -> one escort (unicast)    [3] mother grid id  [4..6] box centre  [7..9] velocity  [10] radius
    //                                            [11..13] patrol pole (unit)  [14] slot  [15] slot count  [16] mode (P patrol, R recall)
    //                                            [17..19] box forward  [20..22] box up  [23..25] box half-extents (optional; old senders omit them)
    //   EENY  escort -> fleet (broadcast, open)  [3] target id  [4..6] pos  [7..9] velocity. The one open report: enemy info.
    static class EscMsg
    {
        public const string Call = "ECAL", Status = "ESTA", Mother = "MSTA", Enemy = "EENY";
        public const int StatusFields = 15, MotherFields = 17, MotherBoxFields = 26, EnemyFields = 10;
    }
}
