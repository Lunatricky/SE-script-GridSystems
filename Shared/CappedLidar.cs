using Sandbox.ModAPI.Ingame;

namespace IngameScript
{
    // Capped camera charge (policy: never let a charge grow unbounded). SE keeps AvailableScanRange while EnableRaycast
    // is off, so raycast is switched on only to top up to the cap and off once it is reached.
    // Charge rate: about RaycastTimeMultiplier x 1000 m per second (measure it with the Raycast Test script).
    class CappedLidar
    {
        public double Cap = 5000;

        public void Tick(IMyCameraBlock c)
        {
            if (c == null || c.Closed) return;
            var want = c.IsWorking && c.AvailableScanRange < Cap;
            if (c.EnableRaycast != want) c.EnableRaycast = want;
        }

        public void Off(IMyCameraBlock c)
        {
            if (c != null && !c.Closed && c.EnableRaycast) c.EnableRaycast = false;
        }

        // Seconds until the camera can reach range (0 when it already can).
        public static double SecondsTo(IMyCameraBlock c, double range)
        {
            var need = range - c.AvailableScanRange;
            if (need <= 0) return 0;
            var rate = c.RaycastTimeMultiplier;
            return rate > 0 ? need / (rate * 1000.0) : -1;
        }
    }
}
