namespace IngameScript
{
    partial class Program
    {
        sealed class CdSettings
        {
            public string Tag = "DOCK", TargetTag = "MSL", Camera = "";
            public int TxTicks = 12;
            public double StatusSec = 2, PatrolDist = 1000, Leash = 3000, PatrolSpeed = 40, DeadBand = 40, LostSec = 10,
                FuelPct = 10, AmmoPct = 10, ScanRange = 3000, SpeedLimit = 100,
                HullMargin = 5, MotherSafeMargin = 20, MotherSafeSpeed = 10;
        }

        // Custom Data: "[Combat Drone: <PB id> ]" header, sections by topic. Read on compile; player values are kept.
        void SyncSettings()
        {
            _ini.Begin(Me.CustomData);
            var t = _ini.Str("Comms", "ChannelTag", "DOCK", "IGC channel; the same tag as Dock Control on the carrier and Dock Pilot on this ship.").Trim();
            _cfg.Tag = t.Length > 0 ? t : "DOCK";
            _cfg.TxTicks = (int)_ini.Num("Comms", "TxTicks", 12, 4, 40, "Ticks each message repeats back to back.");
            _cfg.StatusSec = _ini.Num("Comms", "StatusSec", 2, 1, 30, "Seconds between fleet status broadcasts (position, velocity, intent).");
            _cfg.PatrolDist = _ini.Num("Escort", "PatrolDist", 1000, 200, 5000, "Patrol slot distance from the carrier (m).");
            _cfg.Leash = _ini.Num("Escort", "Leash", 3000, 500, 10000, "Engage only within this distance of the carrier (m); farther -> back to the slot.");
            _cfg.PatrolSpeed = _ini.Num("Escort", "PatrolSpeed", 40, 5, 200, "Most speed relative to the carrier while moving to the slot (m/s).");
            _cfg.DeadBand = _ini.Num("Escort", "DeadBand", 40, 10, 300, "Coast (no thrust, dampeners off) within this distance of the slot (m).");
            _cfg.LostSec = _ini.Num("Escort", "LostSec", 10, 3, 120, "Carrier silent this long: fly to her last known position.");
            _cfg.HullMargin = _ini.Num("Escort", "HullMargin", 5, 0, 50, "Extra metres beyond the drone bounding radius when padding the carrier box.");
            _cfg.MotherSafeMargin = _ini.Num("Escort", "MotherSafeMargin", 20, 0, 200, "Safety zone beyond the padded carrier box (m).");
            _cfg.MotherSafeSpeed = _ini.Num("Escort", "MotherSafeSpeed", 10, 1, 100, "Max speed relative to the carrier inside the safety zone (m/s).");
            _cfg.FuelPct = _ini.Num("Supply", "FuelPct", 10, 1, 60, "Return to dock below this battery or hydrogen %.");
            _cfg.AmmoPct = _ini.Num("Supply", "AmmoPct", 10, 0, 60, "Return to dock below this % of ammo in the weapons (0 = never).");
            var tt = _ini.Str("Targets", "TargetTag", "MSL", "IGC tag of the carrier's MotherShip/TargetControl target broadcasts (SALVO TGT, GPS, homing). Empty = off.");
            _cfg.TargetTag = tt.Trim();
            _cfg.Camera = _ini.Str("LookAhead", "Camera", "", "Look-ahead cameras: name part. Empty = every forward camera.").Trim();
            _cfg.ScanRange = _ini.Num("LookAhead", "ScanRange", 3000, 500, 10000, "Long scan distance on straight paths (m); the camera charge is capped just above it.");
            _cfg.SpeedLimit = _ini.Num("LookAhead", "SpeedLimit", 100, 20, 10000, "Game max speed; cap for flight outside patrol.");
            var text = _ini.End(Me.EntityId, Me.CustomData);
            if (text != null) Me.CustomData = text;
        }
    }
}
