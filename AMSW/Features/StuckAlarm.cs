using System;
using System.Collections.Generic;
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
        // Pre-alarm record (Storage X|): "state: note|rtb|live depth|saved depth|shaft|probe tries|last probe|speed|turn".
        string _stkRec = "";
        int _unK;
        string StkWhy() { return _stkRec.Split('|')[0]; }

        void TickStuck()
        {
            if (_stuckAlarm)
            {
                if (_tick - _stkTick >= 60) { _stkTick = _tick; PulseAntenna(); }
                return;
            }
            var c = _blocks.Controller;
            if (_unPh > 0)
            {
                if (c != null && !c.Cls()) { TickUnstuck(c); return; }
                UnEnd();
            }
            if (c == null || c.Cls() || _state < MinerState.Undocking || _state > MinerState.FinalDocking || StuckExempt())
            {
                _stkHas = No;
                return;
            }
            var pos = c.Pos();
            // Turning in place (alignment gate, nose turns) is progress; net movement resets the window.
            if (!_stkHas || Dist(pos, _stkRef) >= StuckMoveM || c.Av().Lsq() > 0.01)
            {
                if (Dist(pos, _unPos) > 3.0) _unTry = 0;
                if (_stkHas && Dist(pos, _stkRef) >= StuckMoveM) _unDir = Nrm(pos - _stkRef);
                _stkHas = Yes;
                _stkRef = pos;
                _stkTick = _tick;
                return;
            }
            if (_tick - _stkTick < StuckAlarmTicks) return;
            if (_unTry < 3 && _blocks.SensorOk()) UnBegin(c, pos);
            else RaiseStuckAlarm(pos);
        }

        // Intentional holds are waiting, not stuck.
        bool StuckExempt()
        {
            if (NbHolding()) return Yes;
            if (_state == MinerState.EjectingStone || InShadowPhase()) return Yes;
            if (_state == MinerState.Returning && !_returnTransit) return Yes;
            if (_state >= MinerState.Digging && _state <= MinerState.BackingOut)
                return _shaftNote == TxBlockedBehind || _shaftNote.Sw("Mother behind");
            if (_dockNote.Sw("Dock hold")) return Yes;
            return _dockNote.Sw(TxPathBlocked) && (_dockNote != "Path blocked (voxel)" || _state == MinerState.FinalDocking);
        }

        void RaiseStuckAlarm(Vector3D pos)
        {
            var c = _blocks.Controller;
            _stkRec = MinerLabels.StateLabel(_state) + ": " + Note() + "|" + MinerLabels.RtbLabel(_rtb) + "|" + DrillDepthNow().F1()
                + "|" + _currentDepth.F1() + "|" + _vein.ShaftIndex + "|" + _unTry + "|" + (_unK > 1 ? "ship" : _unK > 0 ? "rock" : "none")
                + "|" + c.Lv().Len().F1() + "|" + c.Av().Len().ToString("0.00");
            _stuckAlarm = Yes;
            _stkTick = _tick;
            _stuckGps = "GPS:" + MeGrid.CustomName.Replace(':', ' ') + " STUCK:" + FmtD(Math.Round(pos.X, 1)) + ":"
                + FmtD(Math.Round(pos.Y, 1)) + ":" + FmtD(Math.Round(pos.Z, 1)) + ":";
            _rtb = RtbReason.Help;
            _flight.StopAllMotion(_blocks);
            SetState(MinerState.Stopped);
            _dockNote = StuckNote;
            var a = _blocks.Antenna;
            if (a != null && !_antSaved)
            {
                _antHud = a.HudText ?? "";
                _antEn = a.Enabled;
                _antBc = a.EnableBroadcasting;
                _antSaved = Yes;
            }
            PulseAntenna();
            _displayDirty = Yes;
            Save();
            SendStatus();
        }

        // Stuck recovery (before HELP, up to 3 tries per stuck event): hold position and probe with the sensor, one face
        // at a time (sides first) from 0.5 m inside the hull out to 1.5 m past it in 0.25 m steps, 12 ticks per step,
        // voxel and other grids. The first face that sees voxel is the snag side: nudge away from it (<= 0.75 m, <= half the
        // shaft gap on that axis; front/back = back off/advance), keep a side offset on the shaft line while in the shaft,
        // then resume the same state. A face that sees another grid (never this worker's own construct or anything docked
        // to it: every grid in this PB's terminal system is ignored) means a ship: back off up to min(hull width, 2.5 m)
        // against the last movement (in the shaft: along the shaft axis), hold 2.5 s, then resume. Phases: 1 probe,
        // 2 nudge, 3 ship back-off, 4 ship wait. Nothing seen: HELP at once. The sensor's previous extents are restored.
        int _unPh, _unTry, _unN, _unT, _unF;
        Vector3D _unPos, _unTo, _unOff, _unDir;
        MatrixD _unM;
        readonly float[] _unExt = new float[6];
        readonly HashSet<long> _unOwn = new HashSet<long>();

        void UnBegin(IMyShipController c, Vector3D pos)
        {
            var s = _blocks.AvoidSensor;
            _unTry++;
            _unPh = 1;
            _unN = 0;
            _unPos = pos;
            _unM = c.Wm();
            _unExt[0] = s.FrontExtend; _unExt[1] = s.BackExtend; _unExt[2] = s.LeftExtend;
            _unExt[3] = s.RightExtend; _unExt[4] = s.TopExtend; _unExt[5] = s.BottomExtend;
            if (!s.Enabled) s.Enabled = Yes;
            _unOwn.Clear();
            GridTerminalSystem.GetBlocksOfType<IMyTerminalBlock>(null, x => { _unOwn.Add(x.Gid()); return No; });
            UnProbe();
        }

        // Probe step n: g = -0.5 + 0.25 * (n / 6), face order L R U D F B (front skipped while digging: that is the cut face).
        void UnProbe()
        {
            _unF = (_unN % 6 + 2) % 6;
            if (_unF == 0 && _state == MinerState.Digging) _unF = -1;
            else _blocks.SetSensorProbe(_unF, _unN / 6 * 0.25 - 0.5);
            _unT = _tick;
            _displayDirty = Yes;
        }

        void TickUnstuck(IMyShipController c)
        {
            var pos = c.Pos();
            _flight.FlyPointTo(_blocks, pos, _unPh < 2 ? _unPos : _unTo, V3(0), 0.5, c.Wm(), _unM.Forward, _unM.Up, Yes, 1.0, 2.0);
            if (_unPh > 1)
            {
                if (_unPh > 3 ? _tick - _unT > 150 : Dist(pos, _unTo) < 0.1 || _tick - _unT > (_unPh < 3 ? 300 : 420))
                {
                    if (_unPh != 3) UnEnd();
                    else { _unPh = 4; _unT = _tick; }
                }
                return;
            }
            if (_tick - _unT < 12 && _unF >= 0) return;
            var k = _unK = _unF < 0 ? 0 : UnSee();
            if (k > 0)
            {
                var d = -_unM.GetDirectionVector((Base6Directions.Direction)_unF);
                var m = 0.75;
                var sh = _state >= MinerState.Digging && _state <= MinerState.BackingOut;
                _unPh = k + 1;
                if (k > 1)
                {
                    d = _unDir.Lsq() > 0.5 ? -_unDir : _unM.Backward;
                    if (sh) d = Dot(_unDir, _vein.DigDir) < -0.5 ? _vein.DigDir : -_vein.DigDir;
                    m = Min(_blocks.HullW, 2.5);
                }
                else if (_unF > 1 && _vein.HasPlan) m = Clamp((_unF < 4 ? _vein.SpacingX - _blocks.HullW : _vein.SpacingY - _blocks.HullH) * 0.5, 0.25, 0.75);
                _unTo = pos + d * m;
                if (k < 2 && _unF > 1 && sh)
                {
                    _unOff += d * m;
                    if (_unOff.Len() > 0.75) _unOff = Nrm(_unOff) * 0.75;
                }
                _unT = _tick;
                _displayDirty = Yes;
                return;
            }
            if (++_unN < 54) { UnProbe(); return; }
            UnEnd();
            RaiseStuckAlarm(pos);
        }

        // Current probe face: 2 = another grid (not this worker's construct / docked), 1 = voxel, 0 = nothing.
        int UnSee()
        {
            var sn = _blocks.AvoidSensor;
            var k = 0;
            _rockBuf.Clear();
            if (sn != null && !sn.Cls() && sn.IsActive) sn.DetectedEntities(_rockBuf);
            for (var i = 0; i < _rockBuf.Cnt(); i++)
            {
                var e = _rockBuf[i];
                if (IsGridType(e.Type) && !_unOwn.Contains(e.EntityId)) return 2;
                if (IsVox(e.Type)) k = 1;
            }
            return k;
        }

        void UnEnd()
        {
            var s = _blocks.AvoidSensor;
            if (s != null && !s.Cls())
            {
                s.FrontExtend = _unExt[0]; s.BackExtend = _unExt[1]; s.LeftExtend = _unExt[2];
                s.RightExtend = _unExt[3]; s.TopExtend = _unExt[4]; s.BottomExtend = _unExt[5];
            }
            _unPh = 0;
            _stkHas = No;
            _sensorSettleUntil = _tick + 12;
            _rockSeenTick = -9999;
            _displayDirty = Yes;
        }

        void PulseAntenna()
        {
            var a = _blocks.Antenna;
            if (a == null || a.Cls() || !_antSaved) return;
            if (!a.Enabled) a.Enabled = Yes;
            if (!a.EnableBroadcasting) a.EnableBroadcasting = Yes;
            _blinkOn = !_blinkOn;
            a.HudText = _blinkOn ? "!! " + MeGrid.CustomName + " " + StuckNote + " (" + StkWhy() + ") !!" : _antHud;
        }

        // Any player command ends the alarm; restores the antenna and drops the HELP flag.
        void ClearStuckAlarm()
        {
            _stkHas = No;
            if (_unPh > 0) UnEnd();
            _unTry = 0;
            if (!_stuckAlarm) return;
            _stuckAlarm = No;
            if (_rtb == RtbReason.Help) _rtb = RtbReason.None;
            if (_dockNote == StuckNote) _dockNote = "";
            RestoreAntenna();
            _displayDirty = Yes;
            Save();
            SendStatus();
        }

        void RestoreAntenna()
        {
            var a = _blocks.Antenna;
            if (_antSaved && a != null && !a.Cls())
            {
                a.HudText = _antHud;
                a.Enabled = _antEn;
                a.EnableBroadcasting = _antBc;
            }
            _antSaved = No;
        }

        // While alarmed: mother dock / recall / stop / skip aimed at this worker clear it; automatic orders are ignored.
        bool StuckTakesOrder(string kind, string[] p)
        {
            if (!_stuckAlarm) return Yes;
            if (kind == MsgRecall || kind == MsgStop || kind == MsgSkip)
            {
                long target;
                TryParseLong(p[2], out target);
                if (target == 0 || target == Me.EntityId) ClearStuckAlarm();
                return Yes;
            }
            return kind != MsgJob && kind != MsgShaft && kind != MsgEnd && kind != MsgHover;
        }

        void AppendStuck(System.Text.StringBuilder sb)
        {
            if (_unPh > 0) sb.Ap(_unPh < 2 ? "Unstuck: probing\n" : "Unstuck: " + (_unPh > 2 ? "ship " : "nudge ") + "FBLRUD"[_unF] + "\n");
            if (!_stuckAlarm) { if (_stkRec.Length > 0) sb.Ap("Last HELP: ").Ap(StkWhy()).Ap(TxNl); return; }
            sb.Ap("!! ").Ap(StuckNote).Ap(" (").Ap(StkWhy()).Ap(") !!\n").Ap(_stuckGps).Ap("\nAny cmd clears\n");
        }

        // Storage: antenna settings saved during an alarm, restored after a recompile.
        void SaveStuck(System.Text.StringBuilder sb)
        {
            if (_stkRec.Length > 0) sb.Ap("X|").Ap(_stkRec).Ap('\n');
            if (_antSaved) sb.Ap("H|").Ap(_antEn ? 1 : 0).Ap('|').Ap(_antBc ? 1 : 0).Ap('|').Ap(_antHud.Replace('\n', ' ')).Ap('\n');
        }

        void LoadStuck(string line)
        {
            var hp = line.Split(new[] { '|' }, 4);
            if (hp.Length < 4) return;
            _antEn = hp[1] == "1";
            _antBc = hp[2] == "1";
            _antHud = hp[3];
            _antSaved = Yes;
        }
    }
}
