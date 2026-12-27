namespace IngameScript
{
    static class EnumLabels
    {
        public static string State(MainState t)
        {
            switch (t)
            {
                case MainState.Abort: return "Abort";
                case MainState.Reload: return "Reload";
                case MainState.Idle: return "Idle";
                case MainState.Cruise: return "Cruise";
                case MainState.Orbit: return "Orbit";
                case MainState.CNav: return "CNav";
                case MainState.Land: return "Land";
                case MainState.Gps: return "Gps";
                default: return "Idle";
            }
        }

        public static string Land(AutoLandState t)
        {
            switch (t)
            {
                case AutoLandState.Abort: return "Abort";
                case AutoLandState.Align: return "Align";
                case AutoLandState.Drop: return "Drop";
                case AutoLandState.Cushion: return "Cushion";
                case AutoLandState.LockGear: return "LockGear";
                default: return "Idle";
            }
        }

        public static string StepName(Step t)
        {
            switch (t)
            {
                case Step.On: return "On";
                case Step.Off: return "Off";
                case Step.AimToGPS: return "AimToGPS";
                case Step.Cruise: return "Cruise";
                case Step.Preclimb: return "Preclimb";
                case Step.Lift: return "Lift";
                case Step.Climb: return "Climb";
                case Step.Orbit: return "Orbit";
                default: return "Toggle";
            }
        }

        public static string TaskName(Task t)
        {
            switch (t)
            {
                case Task.CloseMenu: return "CloseMenu";
                case Task.IsDocked: return "IsDocked";
                case Task.CheckIni: return "CheckIni";
                case Task.PhysicsUpdate: return "PhysicsUpdate";
                case Task.FlightSystems: return "FlightSystems";
                default: return "LCDs";
            }
        }

        // Every value has its own label, so a scan over the enum range finds the same value as a check per label.
        public static bool TryState(string text, out MainState state)
        {
            for (state = MainState.Abort; state <= MainState.Gps; state++)
                if (text == State(state)) return true;
            state = MainState.Idle;
            return false;
        }

        public static bool TryLand(string text, out AutoLandState state)
        {
            for (state = AutoLandState.Idle; state <= AutoLandState.LockGear; state++)
                if (text == Land(state)) return true;
            state = AutoLandState.Idle;
            return false;
        }

        public static bool TryStep(string text, out Step step)
        {
            for (step = Step.Toggle; step <= Step.Orbit; step++)
                if (text == StepName(step)) return true;
            step = Step.Toggle;
            return false;
        }
    }
}
