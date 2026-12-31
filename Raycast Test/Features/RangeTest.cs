using System;
using System.Collections.Generic;
using Sandbox.ModAPI.Ingame;
using VRage.Game.ModAPI.Ingame;
using VRageMath;

namespace IngameScript
{
    partial class Program
    {
        // Range test: for each distance, charge the camera until it can reach it, fire one forward raycast,
        // record the hit, then (Recharge = true) wait until the charge is back to its pre-scan level.
        // The camera charges only while a test runs (EnableRaycast on), never past MaxRange, and is off afterwards.
        readonly List<double> _queue = new List<double>(); // metres; -1 = the final "max available" raycast
        readonly List<string> _rows = new List<string>();
        readonly List<IMyCameraBlock> _cams = new List<IMyCameraBlock>();
        IMyCameraBlock _cam;
        int _qi, _phase, _tick, _phaseTick; // phase 0 idle, 1 charging, 2 recharging
        double _target, _before, _phaseAvail;
        string _status = "Idle. Run: scan", _runHead = "";

        void Command(string arg)
        {
            var a = arg.Trim();
            var lo = a.ToLowerInvariant();
            if (lo == "scan" || lo.StartsWith("scan "))
            {
                double d = 0;
                if (lo.Length > 4 && (!double.TryParse(a.Substring(5).Trim(), out d) || d < 1))
                {
                    _status = "Bad distance: " + a.Substring(5).Trim();
                    BuildEcho();
                    return;
                }
                StartTest(d);
            }
            else if (lo == "stop") Finish("Stopped");
            else if (lo == "clear")
            {
                _rows.Clear();
                _runHead = "";
                _status = "Results cleared";
                SyncSettings();
                BuildEcho();
            }
            else if (lo.Length > 0)
            {
                _status = "Unknown argument '" + a + "' (scan, scan <m>, stop, clear)";
                BuildEcho();
            }
        }

        IMyCameraBlock PickCamera()
        {
            GridTerminalSystem.GetBlocksOfType(_cams, c => c.IsSameConstructAs(Me) && c.IsWorking);
            foreach (var c in _cams)
                if (_cfg.Camera.Length == 0 || c.CustomName.IndexOf(_cfg.Camera, StringComparison.OrdinalIgnoreCase) >= 0) return c;
            return null;
        }

        void StartTest(double single)
        {
            SyncSettings();
            if (_phase != 0) Finish("Restarted");
            _cam = PickCamera();
            if (_cam == null)
            {
                _status = _cfg.Camera.Length == 0 ? "No working camera on this ship" : "No working camera named '" + _cfg.Camera + "'";
                BuildEcho();
                return;
            }
            _queue.Clear();
            if (single > 0) _queue.Add(Math.Min(single, _cfg.MaxRange));
            else
            {
                foreach (var d in _cfg.Distances) _queue.Add(d);
                _queue.Add(-1);
            }
            _rows.Clear();
            _qi = 0;
            _tick = 0;
            var lim = _cam.RaycastDistanceLimit;
            _runHead = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + " | " + _cam.CustomName + " | limit " + (lim < 0 ? "none" : F0(lim))
                + " | rate x" + _cam.RaycastTimeMultiplier.ToString("0.###") + " | start charge " + F0(_cam.AvailableScanRange)
                + (single > _cfg.MaxRange ? " | " + F0(single) + " m clipped to MaxRange" : "");
            _cam.EnableRaycast = true;
            BeginCharge();
            Runtime.UpdateFrequency = UpdateFrequency.Update1;
        }

        void BeginCharge()
        {
            _phase = 1;
            _phaseTick = _tick;
            _phaseAvail = _cam.AvailableScanRange;
            _target = _queue[_qi] < 0 ? _cfg.MaxRange : _queue[_qi];
            var lim = _cam.RaycastDistanceLimit;
            if (lim >= 0 && _target > lim) _target = lim;
            _status = "Charging for " + F0(_target) + " m";
            BuildEcho();
        }

        void TickTest()
        {
            if (_phase == 0)
            {
                Runtime.UpdateFrequency = UpdateFrequency.None;
                return;
            }
            _tick++;
            if (_cam == null || _cam.Closed || !_cam.IsWorking)
            {
                Finish("Camera lost");
                return;
            }
            var avail = _cam.AvailableScanRange;
            var waited = (_tick - _phaseTick) / 60.0;
            if (_phase == 1)
            {
                if (avail >= _target) Fire(avail, waited);
                else if (waited > _cfg.TimeoutSec)
                {
                    _rows.Add(Label() + ": charge timeout after " + F1(waited) + " s (charge " + F0(avail) + ")");
                    Next();
                }
                else if (_tick % 30 == 0)
                {
                    _status = "Charging for " + F0(_target) + " m: " + F0(avail);
                    BuildEcho();
                }
            }
            else if (avail >= _before - 0.5 || waited > _cfg.TimeoutSec)
            {
                _rows[_rows.Count - 1] += avail >= _before - 0.5 ? ", recharge " + F1(waited) + " s" : ", recharge timeout " + F1(waited) + " s";
                Next();
            }
        }

        string Label()
        {
            return _queue[_qi] < 0 ? "max " + F0(_target) + " m" : F0(_target) + " m";
        }

        void Fire(double avail, double waited)
        {
            var d = _target;
            var pos = _cam.GetPosition();
            var h = _cam.Raycast(d);
            var after = _cam.AvailableScanRange;
            _before = avail;
            var row = Label() + ": ";
            if (h.IsEmpty()) row += "no hit";
            else
            {
                row += TypeLabel(h.Type) + " at " + (h.HitPosition.HasValue ? F1(Vector3D.Distance(pos, h.HitPosition.Value)) + " m" : "?") + ", id " + h.EntityId;
                if (h.Type == MyDetectedEntityType.LargeGrid || h.Type == MyDetectedEntityType.SmallGrid) row += " '" + (h.Name ?? "") + "'";
                var bb = h.BoundingBox;
                row += ", box min " + V(bb.Min) + " max " + V(bb.Max) + " size " + V(bb.Size);
            }
            var rate = waited > 0.05 ? (avail - _phaseAvail) / waited : 0;
            row += " | charge wait " + F1(waited) + " s" + (rate > 0 ? " (" + F0(rate) + " m/s)" : "") + ", used " + F0(avail - after);
            _rows.Add(row);
            if (_cfg.Recharge && _qi < _queue.Count - 1)
            {
                _phase = 2;
                _phaseTick = _tick;
                _status = "Recharging to " + F0(_before) + " m";
                BuildEcho();
            }
            else Next();
        }

        void Next()
        {
            _qi++;
            if (_qi >= _queue.Count) Finish("Done");
            else BeginCharge();
        }

        void Finish(string why)
        {
            if (_cam != null && !_cam.Closed) _cam.EnableRaycast = false;
            _phase = 0;
            Runtime.UpdateFrequency = UpdateFrequency.None;
            _status = why + " (" + _rows.Count + " results). Camera charging off.";
            SyncSettings();
            BuildEcho();
        }

        static string F0(double v) { return v.ToString("0"); }
        static string F1(double v) { return v.ToString("0.0"); }
        static string V(Vector3D v) { return F0(v.X) + ":" + F0(v.Y) + ":" + F0(v.Z); }
    }
}
