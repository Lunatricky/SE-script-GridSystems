using System.Collections.Generic;
using System.Text;
using VRageMath;

namespace IngameScript
{
    partial class Program
    {
        // One ship that talks to this Dock Control (key: its grid EntityId; Pb is the current Dock Pilot PB).
        sealed class Ship
        {
            public long Pb, Grid, Conn, SentConn = -1;
            public string Name = "";
            public double Radius = 5, OX, OY, OZ, BestDist = -1;
            public int State, Seen = -99999, Queue = -1, Slot = -1, SentSlot = -9, LastBcn = -99999, LastGrant = -99999, Axis, LaunchAt, CloseAt, DeferAt;
            public bool Bound, Cleared, Launching, Started, WantLaunch, Frame, DeferGrant;
            public Vector3D Pos, Vel, CH, KH, Fw, Up;
        }

        readonly List<Ship> _ships = new List<Ship>();

        // Hull half-sizes per axis from the Dock Pilot (connector frame: X width, Y height, Z length along its axis;
        // controller frame: X right, Y up, Z forward). Before the first report (or after a reload) the legacy size is used
        // on every axis.
        static Vector3D CH(Ship s) { return s.CH.LengthSquared() > 0 ? s.CH : new Vector3D(s.Radius); }
        static Vector3D KH(Ship s) { return s.KH.LengthSquared() > 0 ? s.KH : new Vector3D(s.Radius); }

        // Ship's half-size along a world direction, by its controller axes when reported; orientation unknown -> its largest half.
        static double ShipHalf(Ship s, Vector3D d)
        {
            var k = KH(s);
            if (s.Fw.LengthSquared() < 0.5 || d.LengthSquared() < 1e-6) return System.Math.Max(k.X, System.Math.Max(k.Y, k.Z));
            var n = Vector3D.Normalize(d);
            var r = Vector3D.Cross(s.Fw, s.Up);
            return k.X * System.Math.Abs(Vector3D.Dot(n, r)) + k.Y * System.Math.Abs(Vector3D.Dot(n, s.Up)) + k.Z * System.Math.Abs(Vector3D.Dot(n, s.Fw));
        }

        Ship FindShip(long pb)
        {
            foreach (var s in _ships) if (s.Pb == pb) return s;
            return null;
        }

        Ship FindGrid(long grid)
        {
            if (grid == 0) return null;
            foreach (var s in _ships) if (DockRules.SameGrid(s.Grid, grid)) return s;
            return null;
        }

        Ship GetShip(long pb)
        {
            var s = FindShip(pb);
            if (s == null) { s = new Ship { Pb = pb }; _ships.Add(s); }
            return s;
        }

        // Key by grid: a new PB on a known grid updates that entry and records the new PB id.
        Ship GetShipMsg(long pb, long grid)
        {
            var idxGrid = -1;
            var idxPb = -1;
            for (var i = 0; i < _ships.Count; i++)
            {
                if (idxGrid < 0 && DockRules.SameGrid(_ships[i].Grid, grid)) idxGrid = i;
                if (idxPb < 0 && _ships[i].Pb == pb) idxPb = i;
            }
            var idx = DockRules.PickMerge(idxGrid, idxPb);
            Ship s;
            if (idx < 0) { s = new Ship { Pb = pb, Grid = grid }; _ships.Add(s); }
            else { s = _ships[idx]; s.Pb = pb; if (grid != 0) s.Grid = grid; }
            DropDupGrid(s);
            return s;
        }

        void DropDupGrid(Ship keep)
        {
            if (keep.Grid == 0) return;
            for (var i = _ships.Count - 1; i >= 0; i--)
            {
                var o = _ships[i];
                if (o != keep && DockRules.SameGrid(o.Grid, keep.Grid)) _ships.RemoveAt(i);
            }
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
                var s = GetShipMsg(pb, grid);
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
                s.Seen = DockRules.LoadedSeen(_tick);
            }
        }
    }
}
