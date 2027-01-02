using Sandbox.ModAPI.Ingame;

namespace IngameScript
{
    partial class Program
    {
        // Arguments: dock, launch, stop. Runs at Update1 while docking or launching, otherwise None (and off once done).
        void Command(string arg)
        {
            var a = arg.Trim().ToLowerInvariant();
            if (a.Length == 0 || a == "igc") return;
            _blocks.Scan(GridTerminalSystem, Me, _cfg, Runtime);
            _scanAt = _tick + 600;
            _offAt = -1;
            _handArg = null;
            var wc = _blocks.DockConnector;
            if (a == "dock")
            {
                if (_blocks.Missing.Length > 0) { _note = "Missing: " + _blocks.Missing; return; }
                if (wc.IsConn()) { CompleteDocking(); return; }
                if (Active())
                {
                    if (OverrideOwn.ClearOnDockWhileActive()) ClearConstructOverrides();
                    return;
                }
                _reqStart = _tick;
                _lastGrant = -99999;
                _slot = -1;
                _hasBeacon = No;
                if (OverrideOwn.ClearOnFreshDock()) ClearConstructOverrides();
                _flight.StopAllMotion(_blocks);
                _note = "Asking for a connector";
                SetState(DockMsg.StRequest);
                SendRequest();
            }
            else if (a == "launch")
            {
                if (wc == null || (wc.NotConn() && _st != DockMsg.StDocked)) { _note = "Launch: not docked"; return; }
                if (_st != DockMsg.StLaunch) BeginUndock();
            }
            else if (a == "stop")
            {
                if (Active()) HandBack("dockfail", "A");
            }
            _echoAt = 0;
        }

        void TickRun()
        {
            if (_tick >= _scanAt) { _blocks.Scan(GridTerminalSystem, Me, _cfg, Runtime); _scanAt = _tick + 600; }
            var lost = _blocks.Controller == null || _blocks.Controller.Cls() || _blocks.DockConnector == null || _blocks.DockConnector.Cls();
            if (Active() && _st != DockMsg.StLaunch && lost) { _note = "Missing: " + _blocks.Missing; HandBack("dockfail", "A"); }
            switch (_st)
            {
                case DockMsg.StRequest: break;
                case DockMsg.StWait: TickWait(); break;
                case DockMsg.StApproach: TickApproach(); break;
                case DockMsg.StFinal: TickFinal(); break;
                case DockMsg.StLaunch: TickLaunch(); break;
                case DockMsg.StDocked:
                    if (_blocks.DockConnector != null && _blocks.DockConnector.NotConn() && _offAt < 0) { _note = "Undocked by hand"; SetState(DockMsg.StIdle); }
                    break;
            }
            if (_progEcho) { _note = "No progress: re-planning"; _progEcho = No; _echoAt = 0; }
            if (_st >= DockMsg.StRequest && _st <= DockMsg.StFinal)
            {
                var heard = Max(_reqStart, Max(_lastGrant, _bcnTick));
                if (_tick - heard > 240 && _tick - _lastReq >= 150) SendRequest();
                if (_tick - heard > _cfg.DockTimeout * 60) { _note = "No answer from a carrier"; HandBack("dockfail", "A"); }
            }
            if (Active() && _tick - _lastSta >= 60) SendStatus();
            if (!Active()) TickOffChain();
            _tx.Tick(IGC);
            if (_tick >= _echoAt) BuildEcho();
            Runtime.UpdateFrequency = Active() || _tx.HasActive || _offAt >= 0 || _handArg != null ? UpdateFrequency.Update1 : UpdateFrequency.None;
        }
    }
}
