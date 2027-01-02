namespace IngameScript
{
    partial class Program
    {
        sealed class DcSettings
        {
            public string Tag = "DOCK", ConnTag = "";
            public int TxTicks = 12, BeaconTicks = 10;
            public double Margin = 5, Hover = 25, ShipTimeout = 30, LaunchLock = 60, ReadyPct = 95, EntryExpire = 120, ClearProgress = 60, FuelPct = 10;
            public bool Share = true;
        }

        // Custom Data: "[Dock Control: <PB id> ]" header, sections by topic. Read on compile; player values are kept.
        void SyncSettings()
        {
            _ini.Begin(Me.CustomData);
            var t = _ini.Str("Comms", "ChannelTag", "DOCK", "IGC channel. The Dock Pilots on the drones use the same tag.").Trim();
            _cfg.Tag = t.Length > 0 ? t : "DOCK";
            _cfg.TxTicks = (int)_ini.Num("Comms", "TxTicks", 12, 4, 40, "Ticks each message repeats back to back.");
            _cfg.BeaconTicks = (int)_ini.Num("Comms", "BeaconTicks", 10, 5, 60, "Ticks between dock beacons to each docking or launching ship.");
            _cfg.ConnTag = _ini.Str("Connectors", "Tag", "", "Only connectors with this in the name take ships. Empty = every connector on this ship except ejectors and names with [NoDock].").Trim();
            _cfg.Margin = _ini.Num("Connectors", "ClearanceMargin", 5, 1, 50, "Metres outside the hull for the clear approach distance.");
            _cfg.Hover = _ini.Num("Traffic", "HoverClearance", 25, 5, 150, "Waiting spots: metres above the hull, plus the ship's radius.");
            _cfg.ShipTimeout = _ini.Num("Traffic", "ShipTimeoutSec", 30, 10, 300, "Drop a flying ship's request (and its corridor lock) after this long without a message.");
            _cfg.LaunchLock = _ini.Num("Traffic", "LaunchLockSec", 60, 10, 300, "Longest a launch holds its corridor lock.");
            _cfg.EntryExpire = _ini.Num("Traffic", "EntryExpireSec", 120, 30, 600, "Remove a bound ship that is not docked after this long without a message.");
            _cfg.ClearProgress = _ini.Num("Traffic", "ClearanceProgressSec", 60, 10, 300, "Release a clearance if the ship has not got closer to its connector for this long.");
            _cfg.Share = _ini.Flag("Sharing", "Share", true, "Ships waiting and no connector free: launch a docked ship that is charged and fuelled.");
            _cfg.ReadyPct = _ini.Num("Sharing", "ReadyPct", 95, 50, 100, "Battery and hydrogen % a docked ship needs before it is launched to share its connector.");
            _cfg.FuelPct = _ini.Num("Sharing", "FuelPct", 10, 1, 60, "Share only when a waiting ship's escort fuel is below this %.");
            var text = _ini.End(Me.EntityId, Me.CustomData);
            if (text != null) Me.CustomData = text;
        }
    }
}
