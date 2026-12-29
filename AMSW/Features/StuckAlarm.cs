using System;
using Sandbox.ModAPI.Ingame;
using VRageMath;

namespace IngameScript
{
    partial class Program
    {
        // Stuck alarm: a worker trying to move that stays within StuckMoveM for StuckAlarmTicks (10 s) stops in place,
        // reports HELP to its mother (Stopped + RtbReason.Help in STAT) and blinks its antenna HUD text until a player
        // sends it a command (any PB argument, or mother dock / recall / stop / skip).
        const int StuckAlarmTicks = 600;
        const double StuckMoveM = 0.5;
        const string StuckNote = "STUCK - HELP";
        bool _stuckAlarm, _stkHas, _blinkOn, _antSaved, _antEn, _antBc;
        int _stkTick;
        Vector3D _stkRef;
        string _stuckGps = "", _antHud = "";

        void TickStuck()
        {
            if (_stuckAlarm)
            {
                if (_tick - _stkTick >= 60) { _stkTick = _tick; PulseAntenna(); }
                return;
            }
            IMyShipController c = _blocks.Controller;
            if (c == null || c.Cls() || _state < MinerState.Undocking || _state > MinerState.FinalDocking || StuckExempt())
            {
                _stkHas = false;
                return;
            }
            Vector3D pos = c.Pos();
            // Turning in place (alignment gate, nose turns) is progress; net movement resets the window.
            if (!_stkHas || Mx.Dist(pos, _stkRef) >= StuckMoveM || c.GetShipVelocities().AngularVelocity.Lsq() > 0.01)
            {
                _stkHas = true;
                _stkRef = pos;
                _stkTick = _tick;
                return;
            }
            if (_tick - _stkTick >= StuckAlarmTicks) RaiseStuckAlarm(pos);
        }

        // Intentional holds are waiting, not stuck.
        bool StuckExempt()
        {
            if (NbHolding()) return true;
            if (_state == MinerState.EjectingStone || InShadowPhase()) return true;
            if (_state == MinerState.Returning && !_returnTransit) return true;
            if (_state >= MinerState.Digging && _state <= MinerState.BackingOut)
                return _shaftNote == "Blocked behind" || _shaftNote.StartsWith("Mother behind", StringComparison.Ordinal);
            return _dockNote.StartsWith("Path blocked (", StringComparison.Ordinal) && _dockNote != "Path blocked (voxel)";
        }

        void RaiseStuckAlarm(Vector3D pos)
        {
            _stuckAlarm = true;
            _stkTick = _tick;
            _stuckGps = "GPS:" + Me.CubeGrid.CustomName.Replace(':', ' ') + " STUCK:" + AmsProtocol.FmtD(Math.Round(pos.X, 1)) + ":"
                + AmsProtocol.FmtD(Math.Round(pos.Y, 1)) + ":" + AmsProtocol.FmtD(Math.Round(pos.Z, 1)) + ":";
            _rtb = RtbReason.Help;
            _flight.StopAllMotion(_blocks);
            SetState(MinerState.Stopped);
            _dockNote = StuckNote;
            IMyRadioAntenna a = _blocks.Antenna;
            if (a != null && !_antSaved)
            {
                _antHud = a.HudText ?? "";
                _antEn = a.Enabled;
                _antBc = a.EnableBroadcasting;
                _antSaved = true;
            }
            PulseAntenna();
            _displayDirty = true;
            Save();
            SendStatus();
        }

        void PulseAntenna()
        {
            IMyRadioAntenna a = _blocks.Antenna;
            if (a == null || a.Cls() || !_antSaved) return;
            if (!a.Enabled) a.Enabled = true;
            if (!a.EnableBroadcasting) a.EnableBroadcasting = true;
            _blinkOn = !_blinkOn;
            a.HudText = _blinkOn ? "!! " + Me.CubeGrid.CustomName + " " + StuckNote + " !!" : _antHud;
        }

        // Any player command ends the alarm; restores the antenna and drops the HELP flag.
        void ClearStuckAlarm()
        {
            _stkHas = false;
            if (!_stuckAlarm) return;
            _stuckAlarm = false;
            if (_rtb == RtbReason.Help) _rtb = RtbReason.None;
            if (_dockNote == StuckNote) _dockNote = "";
            RestoreAntenna();
            _displayDirty = true;
            Save();
            SendStatus();
        }

        void RestoreAntenna()
        {
            IMyRadioAntenna a = _blocks.Antenna;
            if (_antSaved && a != null && !a.Cls())
            {
                a.HudText = _antHud;
                a.Enabled = _antEn;
                a.EnableBroadcasting = _antBc;
            }
            _antSaved = false;
        }

        // While alarmed: mother dock / recall / stop / skip aimed at this worker clear it; automatic orders are ignored.
        bool StuckTakesOrder(string kind, string[] p)
        {
            if (!_stuckAlarm) return true;
            if (kind == AmsProtocol.MsgRecall || kind == AmsProtocol.MsgStop || kind == AmsProtocol.MsgSkip)
            {
                long target;
                AmsProtocol.TryParseLong(p[2], out target);
                if (target == 0 || target == Me.EntityId) ClearStuckAlarm();
                return true;
            }
            return kind != AmsProtocol.MsgJob && kind != AmsProtocol.MsgShaft && kind != AmsProtocol.MsgEnd && kind != AmsProtocol.MsgHover;
        }

        void AppendStuck(System.Text.StringBuilder sb)
        {
            if (!_stuckAlarm) return;
            sb.Ap("!! ").Ap(StuckNote).Ap(" !!\n").Ap(_stuckGps).Ap("\nAny PB arg or mother dock/recall/stop/skip clears\n");
        }

        // Storage: antenna settings saved during an alarm, restored after a recompile.
        void SaveStuck(System.Text.StringBuilder sb)
        {
            if (_antSaved) sb.Ap("H|").Ap(_antEn ? 1 : 0).Ap('|').Ap(_antBc ? 1 : 0).Ap('|').Ap(_antHud.Replace('\n', ' ')).Ap('\n');
        }

        void LoadStuck(string line)
        {
            string[] hp = line.Split(new[] { '|' }, 4);
            if (hp.Length < 4) return;
            _antEn = hp[1] == "1";
            _antBc = hp[2] == "1";
            _antHud = hp[3];
            _antSaved = true;
        }
    }
}
