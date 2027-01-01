using Sandbox.ModAPI.Ingame;
using VRageMath;

namespace IngameScript
{
    partial class Program
    {
        // Dock beacons (adapted from AMSM DockBeacon.cs): pose of the assigned connector, the mother's velocity and turn
        // rate, her box. Ships still waiting get a beacon without a connector so they can hold their spot relative to her.
        Vector3D _prevPos, _estVel;

        void TickBeacons()
        {
            foreach (var s in _ships)
            {
                if (!(Docking(s) || s.Launching) || _tick - s.LastBcn < _cfg.BeaconTicks) continue;
                SendBeacon(s);
            }
        }

        Vector3D MotherVel(out double ang)
        {
            ang = 0;
            if (_ctrl == null || _ctrl.Cls()) return _estVel;
            var v = _ctrl.GetShipVelocities();
            ang = v.AngularVelocity.Length();
            return v.LinearVelocity;
        }

        void SendBeacon(Ship s)
        {
            MotherBox();
            double ang;
            var vel = MotherVel(out ang);
            var c = s.Cleared || s.Launching ? FindConn(s.Conn) : null;
            var pos = _boxC;
            var fwd = _wm.Forward;
            var up = _wm.Up;
            var clear = 0.0;
            var ready = 0;
            long cid = 0;
            if (c != null)
            {
                ResolvePose(s, c, out pos, out fwd, out up);
                clear = GridGeom.ClearAlong(_wm, _boxC, _boxH, pos, fwd, _cfg.Margin);
                ready = s.Cleared && c.IsWorking && !c.ThrowOut && c.NotConn() ? 1 : 0;
                cid = c.EntityId;
            }
            var sb = DockMsg.Start(DockMsg.Beacon, _tx.NextSeq());
            DockMsg.Add(sb, cid);
            DockMsg.Add(sb, pos);
            DockMsg.Add(sb, fwd);
            DockMsg.Add(sb, up);
            DockMsg.Add(sb, vel);
            DockMsg.Add(sb, ang);
            DockMsg.Add(sb, (long)ready);
            DockMsg.Add(sb, _boxC);
            DockMsg.Add(sb, _boxR);
            DockMsg.Add(sb, clear);
            DockMsg.Add(sb, Me.CubeGrid.EntityId);
            DockMsg.Add(sb, _wm.Forward);
            DockMsg.Add(sb, _wm.Up);
            DockMsg.Add(sb, _boxH);
            _tx.EnqueueUnicast("B" + s.Pb, s.Pb, _cfg.Tag, sb.ToString(), _cfg.TxTicks);
            s.LastBcn = _tick;
        }
    }
}
