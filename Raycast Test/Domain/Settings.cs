using System.Collections.Generic;

namespace IngameScript
{
    partial class Program
    {
        sealed class RtSettings
        {
            public string Camera = "";
            public readonly List<double> Distances = new List<double>();
            public double MaxRange = 5000, TimeoutSec = 30;
            public bool Recharge = true;
        }

        void SyncSettings()
        {
            _ini.Begin(Me.CustomData);
            _cfg.Camera = _ini.Str("Scan", "Camera", "", "Camera name (or part of it). Empty = first working camera on this ship.").Trim();
            var list = _ini.Str("Scan", "Distances", "500,1000,2000,3000", "Raycast distances in metres for 'scan', comma separated.");
            _cfg.MaxRange = _ini.Num("Scan", "MaxRange", 5000, 100, 100000, "Charge cap and the distance of the final 'max available' raycast.");
            _cfg.Recharge = _ini.Flag("Scan", "Recharge", true, "Wait after each raycast until the charge is back and record how long it took.");
            _cfg.TimeoutSec = _ini.Num("Scan", "TimeoutSec", 30, 5, 600, "Give up waiting for charge after this many seconds.");
            _cfg.Distances.Clear();
            foreach (var p in list.Split(','))
            {
                double d;
                if (double.TryParse(p.Trim(), out d) && d >= 1 && d <= _cfg.MaxRange) _cfg.Distances.Add(d);
            }
            if (_cfg.Distances.Count == 0) _cfg.Distances.Add(500);
            WriteResultsIni();
            var text = _ini.End(Me.EntityId, Me.CustomData);
            if (text != null) Me.CustomData = text;
        }
    }
}
