using System.Collections.Generic;
using System.Text;
using VRageMath;

namespace IngameScript
{
    partial class Program
    {
        // One ship that talks to this Dock Control (key: its Dock Pilot PB id).
        sealed class Ship
        {
            public long Pb, Grid, Conn, SentConn = -1;
            public string Name = "";
            public double Radius = 5, OX, OY, OZ;
            public int State, Seen = -99999, Queue = -1, Slot = -1, SentSlot = -9, LastBcn = -99999, LastGrant = -99999, Axis, LaunchAt;
            public bool Bound, Cleared, Launching, Started, WantLaunch, Frame;
            public Vector3D Pos, Vel;
        }

        readonly List<Ship> _ships = new List<Ship>();

        Ship FindShip(long pb)
        {
            foreach (var s in _ships) if (s.Pb == pb) return s;
            return null;
        }

        Ship GetShip(long pb)
        {
            var s = FindShip(pb);
            if (s == null) { s = new Ship { Pb = pb }; _ships.Add(s); }
            return s;
        }

        // Storage: "I|<PB id>" stamp, then one "S|" line per known ship (bound ships only; flying states restart as Idle).
        string SaveShips()
        {
            var sb = new StringBuilder();
            sb.Append(StampLine()).Append('\n');
            foreach (var s in _ships)
            {
                if (!s.Bound) continue;
                sb.Append("S|").Append(s.Pb).Append('|').Append(s.Grid).Append('|').Append(s.Conn).Append('|')
                    .Append(s.Name.Replace('|', '/')).Append('|').Append(s.Radius.ToString("R")).Append('|')
                    .Append(s.Frame ? 1 : 0).Append('|').Append(s.Axis).Append('|').Append(s.OX.ToString("R")).Append('|')
                    .Append(s.OY.ToString("R")).Append('|').Append(s.OZ.ToString("R")).Append('|')
                    .Append(s.State == DockMsg.StDocked ? 1 : 0).Append('\n');
            }
            return sb.ToString();
        }

        void LoadShips()
        {
            if (CopiedStorage()) { Storage = ""; return; }
            foreach (var line in (Storage ?? "").Split('\n'))
            {
                var p = line.Trim().Split('|');
                if (p.Length < 12 || p[0] != "S") continue;
                long pb, grid, conn;
                if (!long.TryParse(p[1], out pb) || !long.TryParse(p[2], out grid) || !long.TryParse(p[3], out conn)) continue;
                var s = GetShip(pb);
                s.Grid = grid; s.Conn = conn; s.Name = p[4]; s.Bound = true;
                double d;
                if (double.TryParse(p[5], out d)) s.Radius = d;
                s.Frame = p[6] == "1";
                int a;
                if (int.TryParse(p[7], out a)) s.Axis = a;
                if (double.TryParse(p[8], out d)) s.OX = d;
                if (double.TryParse(p[9], out d)) s.OY = d;
                if (double.TryParse(p[10], out d)) s.OZ = d;
                s.State = p[11] == "1" ? DockMsg.StDocked : DockMsg.StIdle;
            }
        }
    }
}
