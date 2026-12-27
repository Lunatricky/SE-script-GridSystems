
namespace IngameScript
{
    public struct SystemBools
    {
        public bool CruiseToggle,
            OrbitToggle,
            CNavToggle,
            LandToggle,
            GpsToggle,
            LastCheckIsOnNatGrav,
            StopCruiseWhenOutOfGrav;

        public void SetModeOn(MainState modeName)
        {
            CruiseToggle = false;
            OrbitToggle = false;
            CNavToggle = false;
            LandToggle = false;
            GpsToggle = false;
            switch (modeName)
            {
                case MainState.Cruise: CruiseToggle = true; break;
                case MainState.Orbit: OrbitToggle = true; break;
                case MainState.CNav: CNavToggle = true; break;
                case MainState.Land: LandToggle = true; break;
                case MainState.Gps: GpsToggle = true; break;
            }
        }

        public void SetActiveMode(MainState modeName)
        {
            // Get current state of the target mode
            var currentState = GetModeState(modeName);

            // Clear all modes
            CruiseToggle = false;
            OrbitToggle = false;
            CNavToggle = false;
            LandToggle = false;
            GpsToggle = false;

            // Toggle the target mode (if it was true, now false; if false, now true)
            SetModeState(modeName, !currentState);
        }

        public bool GetModeState(MainState modeName)
        {
            switch (modeName)
            {
                case MainState.Cruise: return CruiseToggle;
                case MainState.Orbit: return OrbitToggle;
                case MainState.CNav: return CNavToggle;
                case MainState.Land: return LandToggle;
                case MainState.Gps: return GpsToggle;
                default: return false;
            }
        }

        private void SetModeState(MainState modeName, bool value)
        {
            switch (modeName)
            {
                case MainState.Cruise: CruiseToggle = value; break;
                case MainState.Orbit: OrbitToggle = value; break;
                case MainState.CNav: CNavToggle = value; break;
                case MainState.Land: LandToggle = value; break;
                case MainState.Gps: GpsToggle = value; break;
            }
        }
    }
}
