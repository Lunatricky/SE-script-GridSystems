namespace IngameScript
{
    partial class Program
    {
        sealed class DpSettings
        {
            public string Tag = "DOCK", Controller = "", Connector = "", Sensor = "", Drone = "Combat Drone";
            public int TxTicks = 12, SettleTicks = 120;
            public double DockTimeout = 60, DockAccelPct = 50, SpeedLimit = 100, MaxBeaconJump = 2.5, HoverClearance = 25, ApproachDist = 50,
                ShadowMin = 40, CruiseSpeed = 20, DeepSpaceSpeed = 100, ShadowMax = 150, UndockDist = 14, HullMargin = 5, InsideObbMaxSpeed = 3.5, SensorMargin = 4, NoProgressSec = 20;
        }

        // Custom Data: "[Dock Pilot: <PB id> ]" header, sections by topic (defaults from AMSW). Read on compile.
        void SyncSettings()
        {
            _ini.Begin(Me.CustomData);
            var t = _ini.Str("Comms", "ChannelTag", "DOCK", "IGC channel; the same tag as Dock Control on the carrier.").Trim();
            _cfg.Tag = t.Length > 0 ? t : "DOCK";
            _cfg.TxTicks = (int)_ini.Num("Comms", "TxTicks", 12, 4, 40, "Ticks each message repeats back to back.");
            _cfg.Controller = _ini.Str("Blocks", "Controller", "", "Remote control or cockpit name (part). Empty = a remote control first, else any controller.").Trim();
            _cfg.Connector = _ini.Str("Blocks", "Connector", "", "Docking connector name (part). Empty = a connector named Dock first, else the first one.").Trim();
            _cfg.Sensor = _ini.Str("Blocks", "Sensor", "", "Sensor that watches the docking path (part). Empty = the first sensor; none = path not watched.").Trim();
            _cfg.SensorMargin = _ini.Num("Blocks", "SensorMargin", 4, 1, 20, "Metres the path box reaches past the hull sideways.");
            _cfg.Drone = _ini.Str("Handoff", "DroneScript", "Combat Drone", "Custom Data header name of the drone script to turn off when docked and back on after launch.").Trim();
            _cfg.DockTimeout = _ini.Num("Handoff", "DockTimeoutSec", 60, 15, 600, "No grant or beacon for this long: give the ship back to the drone script.");
            _cfg.DockAccelPct = _ini.Num("Docking", "DockAccelPct", 50, 10, 100, "Retreat while the carrier accelerates above this % of our weakest braking; hold above half of it.");
            _cfg.SpeedLimit = _ini.Num("Docking", "SpeedLimit", 100, 50, 10000, "Game max speed; the carrier within 5 m/s of it means retreat.");
            _cfg.MaxBeaconJump = _ini.Num("Docking", "MaxBeaconJump", 2.5, 0.5, 20, "Beacon off its predicted spot by more than this (m): hold.");
            _cfg.SettleTicks = (int)_ini.Num("Docking", "DockSettleTicks", 120, 30, 360, "Ticks steady at the hover point before the final descent.");
            _cfg.HoverClearance = _ini.Num("Docking", "HoverClearance", 25, 5, 150, "Hover point: metres outside the carrier's box, plus our radius.");
            _cfg.ApproachDist = _ini.Num("Docking", "ApproachDist", 50, 15, 120, "Hover distance when the beacon has no box.");
            _cfg.ShadowMin = _ini.Num("Docking", "ShadowMinClearance", 40, 15, 150, "Retreat (shadow) distance, minimum.");
            _cfg.ShadowMax = _ini.Num("Docking", "ShadowMaxClearance", 150, _cfg.ShadowMin, 300, "Retreat (shadow) distance, maximum.");
            _cfg.InsideObbMaxSpeed = _ini.Num("Docking", "InsideObbMaxSpeed", 3.5, 1, 10, "Speed cap inside the carrier's box.");
            _cfg.HullMargin = _ini.Num("Docking", "HullMargin", 5, 2, 50, "Metres kept from the carrier's box when routing around her.");
            _cfg.CruiseSpeed = _ini.Num("Transit", "CruiseSpeed", 20, 3, 80, "Way in near the carrier or rocks: speed cap (the sensor's stopping distance can lower it).");
            _cfg.DeepSpaceSpeed = _ini.Num("Transit", "DeepSpaceSpeed", 100, 20, 10000, "Way in more than 2 km from the carrier with no rock seen for 20 s.");
            _cfg.NoProgressSec = _ini.Num("Docking", "NoProgressSec", 20, 5, 120, "No progress toward the current goal for this long: re-plan, then give the booking back.");
            _cfg.UndockDist = _ini.Num("Launch", "UndockDist", 14, 5, 40, "Least distance backed out along the connector axis before the hand-back.");
            var text = _ini.End(Me.EntityId, Me.CustomData);
            if (text != null) Me.CustomData = text;
        }
    }
}
