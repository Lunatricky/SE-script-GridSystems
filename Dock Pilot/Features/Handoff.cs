namespace IngameScript
{
    partial class Program
    {
        // On/off chain with the drone script (DroneScript setting, Combat Drone by default):
        //   drone script runs us with "dock" -> we fly; docked -> drone script off, then this PB off.
        //   Dock Control turns us on and runs "launch" -> clear of her -> drone script on + run "launched", then this PB off.
        //   Request timeout / "stop" -> drone script on + run "dockfail", then this PB off.
        void HandBack(string arg, string release)
        {
            if (OverrideOwn.ClearOnHandBack()) ClearConstructOverrides();
            _flight.StopAllMotion(_blocks);
            SendRelease(release);
            var d = _blocks.Drone;
            if (d != null && !d.Closed && !d.Enabled) d.Enabled = Yes;
            // "launched <Dock Control PB id>": the drone script binds to this carrier.
            _handArg = d != null ? (arg == "launched" && _dcId != 0 ? arg + " " + _dcId : arg) : null;
            _handTries = 0;
            _note = arg == "launched" ? "Launched: handed back" : "Handed back (" + arg + ")";
            SetState(DockMsg.StIdle);
            _offAt = _tick + _cfg.TxTicks + 2;
        }

        // Idle/Docked: finish the hand-back run, then turn the drone script (docked only) and this PB off after the repeats.
        void TickOffChain()
        {
            if (_handArg != null)
            {
                var d = _blocks.Drone;
                if (d == null || d.Closed || d.TryRun(_handArg) || ++_handTries > 60) _handArg = null;
                return;
            }
            if (_offAt < 0 || _tick < _offAt || _tx.HasActive) return;
            _offAt = -1;
            if (_st == DockMsg.StDocked && _blocks.Drone != null && !_blocks.Drone.Closed && _blocks.Drone.Enabled) _blocks.Drone.Enabled = No;
            Save();
            Me.Enabled = No;
        }
    }
}
