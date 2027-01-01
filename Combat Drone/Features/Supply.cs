namespace IngameScript
{
    partial class Program
    {
        // Fuel = the lower of battery charge and hydrogen fill (1 when the ship has neither); ammo = volume in the weapons'
        // inventories vs their capacity (100 when no weapon has an inventory). Read once a second.
        double _fuel = 100, _ammo = 100;
        bool _hasAmmo;

        void ReadSupply()
        {
            double s = 0, m = 0;
            foreach (var b in _bats) if (!b.Closed) { s += b.CurrentStoredPower; m += b.MaxStoredPower; }
            var f = m > 0 ? s / m : 1;
            if (_tanks.Count > 0)
            {
                double t = 0;
                foreach (var k in _tanks) if (!k.Closed) t += k.FilledRatio;
                f = Min(f, t / _tanks.Count);
            }
            _fuel = f * 100;
            long c = 0, x = 0;
            foreach (var g in _guns)
            {
                if (g.Closed || !g.HasInventory) continue;
                var inv = g.GetInventory(0);
                c += inv.CurrentVolume.RawValue;
                x += inv.MaxVolume.RawValue;
            }
            _hasAmmo = x > 0;
            _ammo = x > 0 ? 100.0 * c / x : 100;
        }
    }
}
