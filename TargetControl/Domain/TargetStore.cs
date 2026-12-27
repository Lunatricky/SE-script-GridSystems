using System.Collections.Generic;
using System;
using Sandbox.ModAPI.Ingame;
using Sandbox.ModAPI.Interfaces;
using VRage.Game.ModAPI.Ingame;
using VRage.Game;
using VRageMath;

namespace IngameScript
{
    partial class Program
    {
        class Target
        {
            public long Id;
            public string Name;
            public MyDetectedEntityType Type;
            public MyRelationsBetweenPlayerAndBlock Rel;
            public Vector3D Pos;
            public Vector3 Vel;
            public Vector3D Size;     // bounding box extents, Zero if unknown
            public double LastSeen;
            public int Sources;       // bit 0 turret, 1 custom turret controller, 2 sensor, 3 scan, 4 Flight AI
            public double Dist;
            public bool Station;      // static-grid guess: stays stored until the player deletes it
            public bool HasVel;
            public Vector3D AiPos;    // last Flight AI waypoint, for velocity estimate
            public double AiT = -1;
        }
        readonly Dictionary<long, Target> store = new Dictionary<long, Target>();
        readonly List<Target> sorted = new List<Target>();
        readonly List<long> expired = new List<long>();

        const int SrcTurret = 1, SrcCtc = 2, SrcSensor = 4, SrcScan = 8, SrcFlightAi = 16;

        void ScanSources()
        {
            if (useTurrets)
                foreach (var tu in turrets)
                    if (tu.IsWorking && tu.HasTarget) Note(tu.GetTargetedEntity(), SrcTurret);
            if (useCtcs)
                foreach (var c in ctcs)
                    if (c.IsWorking && c.HasTarget) Note(c.GetTargetedEntity(), SrcCtc);
            if (useSensors)
                foreach (var s in sensors)
                {
                    if (!s.IsWorking) continue;
                    s.DetectedEntities(detected);
                    foreach (var d in detected) Note(d, SrcSensor);
                }
            if (useFlightAi) ScanFlightAi();
        }

        static bool Friendly(MyRelationsBetweenPlayerAndBlock r)
        {
            return r == MyRelationsBetweenPlayerAndBlock.Owner || r == MyRelationsBetweenPlayerAndBlock.FactionShare || r == MyRelationsBetweenPlayerAndBlock.Friends;
        }

        // Grids only: characters / players are not targets.
        static bool IsGrid(MyDetectedEntityType t) { return t == MyDetectedEntityType.SmallGrid || t == MyDetectedEntityType.LargeGrid; }

        Target Get(long id)
        {
            Target g;
            if (!store.TryGetValue(id, out g)) { g = new Target { Id = id, Type = MyDetectedEntityType.LargeGrid }; store[id] = g; }
            return g;
        }

        void Note(MyDetectedEntityInfo d, int source)
        {
            if (d.IsEmpty() || !IsGrid(d.Type)) return;
            if (d.EntityId == Me.CubeGrid.EntityId || Friendly(d.Relationship)) return;
            Target g = Get(d.EntityId);
            g.Name = d.Name ?? "";
            g.Type = d.Type;
            g.Rel = d.Relationship;
            g.Pos = d.HitPosition.HasValue ? d.HitPosition.Value : d.Position;
            g.Vel = d.Velocity;
            g.HasVel = true;
            Vector3D ext = d.BoundingBox.Extents;
            if (ext.LengthSquared() > 0) g.Size = ext;
            g.LastSeen = t;
            g.Sources |= source;
            UpdateStation(g, d.Velocity.Length());
        }

        // No PB API tells whether a remote grid is static. Guess: a grid slower than StationSpeed is a station.
        // A parked ship looks the same; once it moves faster than 2 m/s it is treated as a ship again.
        void UpdateStation(Target g, double speed)
        {
            if (speed < stationSpeed) g.Station = true;
            else if (speed > 2) g.Station = false;
        }

        // Flight AI source: with Fly + Offensive (Intercept) the combat block writes the enemy position as the
        // flight block's current waypoint (Basic: target position, TargetPrediction: intercept point).
        // Read only: never switches the AI on. Keyed by FoundEnemyId.
        void ScanFlightAi()
        {
            long enemy = 0;
            int enemies = 0;
            foreach (var c in combats)
            {
                if (!c.IsWorking || !c.GetValueBool("ActivateBehavior") || c.SearchEnemyComponent == null) continue;
                var id = c.SearchEnemyComponent.FoundEnemyId;
                if (!id.HasValue || id.Value == 0) continue;
                if (enemy != id.Value) enemies++;
                enemy = id.Value;
            }
            if (enemies != 1 || enemy == Me.CubeGrid.EntityId) return;
            foreach (var f in flights)
            {
                if (!f.IsWorking || !f.IsAutoPilotEnabled) continue;
                var wp = f.CurrentWaypoint;
                if (wp == null) continue;
                Vector3D p = wp.Matrix.Translation;
                if (p == Vector3D.Zero) continue;
                Target g = Get(enemy);
                // velocity estimate from consecutive waypoints (10 ticks apart)
                // only when no sensor/turret/CTC/scan sighting of this target in the last 2 s (those carry velocity)
                bool fresh = g.HasVel && (g.Sources & (SrcTurret | SrcCtc | SrcSensor | SrcScan)) != 0 && t - g.LastSeen < 2;
                if (!fresh && g.AiT >= 0 && t - g.AiT > 0.05)
                {
                    Vector3D v = (p - g.AiPos) / (t - g.AiT);
                    if (v.Length() < 1000) { g.Vel = (Vector3)v; g.HasVel = true; UpdateStation(g, v.Length()); }
                }
                g.AiPos = p; g.AiT = t;
                g.Pos = p;
                g.LastSeen = t;
                g.Sources |= SrcFlightAi;
                if (g.Name == null || g.Name == "") g.Name = wp.Name ?? "";
                return;
            }
        }

        // Non-station targets expire after TargetTimeout s (default 600). Stations stay until deleted.
        void Expire()
        {
            expired.Clear();
            foreach (var kv in store) if (!kv.Value.Station && t - kv.Value.LastSeen > targetTimeout) expired.Add(kv.Key);
            foreach (var id in expired) store.Remove(id);
            Vector3D me = Me.GetPosition();
            foreach (var g in store.Values) g.Dist = Vector3D.Distance(g.Pos, me);
        }

        void SortTargets(List<Target> into)
        {
            into.Clear();
            into.AddRange(store.Values);
            into.Sort((a, b) => a.Dist.CompareTo(b.Dist));
        }

        Target Find(long id) { Target g; return store.TryGetValue(id, out g) ? g : null; }

        void DeleteTarget(long id)
        {
            var g = Find(id);
            if (g == null) { msg = "target lost"; return; }
            store.Remove(id);
            msg = "deleted: " + DispName(g);
            SaveStore();
        }

        // Old = not seen for OldAfter s (default 60), stations included.
        void ClearOldTargets()
        {
            expired.Clear();
            foreach (var kv in store) if (t - kv.Value.LastSeen > oldAfter) expired.Add(kv.Key);
            foreach (var id in expired) store.Remove(id);
            msg = "cleared old targets: " + expired.Count;
            SaveStore();
        }

        void LoadTargetLine(string line)
        {
            if (!line.StartsWith("T|")) return;
            string[] p = line.Split('|');
            if (p.Length < 15) return;
            long id; double age, x, y, z, vx, vy, vz; int type, rel, src;
            if (!long.TryParse(p[1], out id)) return;
            if (!Num(p[3], out age) || !Num(p[4], out x) || !Num(p[5], out y) || !Num(p[6], out z)) return;
            if (!Num(p[7], out vx) || !Num(p[8], out vy) || !Num(p[9], out vz)) return;
            int.TryParse(p[11], out type); int.TryParse(p[12], out rel); int.TryParse(p[13], out src);
            var g = Get(id);
            g.Station = p[2] == "1";
            g.LastSeen = t - age;
            g.Pos = new Vector3D(x, y, z);
            g.Vel = new Vector3((float)vx, (float)vy, (float)vz);
            g.HasVel = p[10] == "1";
            g.Type = (MyDetectedEntityType)type;
            g.Rel = (MyRelationsBetweenPlayerAndBlock)rel;
            g.Sources = src;
            g.Name = p[14];
            if (!IsGrid(g.Type)) store.Remove(id);
        }

        // One forward raycast from the first working camera in Fire Control (same camera as the mother's paint).
        // Adds the hit to the store only; the mother's target is not changed.
        void Scan()
        {
            if (fc == null) { msg = "no '" + fcName + "' group"; return; }
            fc.GetBlocksOfType(cams, c => c.IsWorking);
            if (cams.Count == 0) { msg = "no camera in '" + fcName + "'"; return; }
            var cam = cams[0];
            if (!cam.EnableRaycast) cam.EnableRaycast = true;
            double range = scanRange;
            if (cam.RaycastDistanceLimit >= 0 && range > cam.RaycastDistanceLimit) range = cam.RaycastDistanceLimit;
            if (!cam.CanScan(range))
            {
                double need = range - cam.AvailableScanRange;
                double rate = cam.RaycastTimeMultiplier;
                double sec = rate > 0 ? need / (rate * 1000.0) : 0;
                if (sec < 1 && need > 0) sec = 1;
                msg = "charging " + sec.ToString("0") + "s";
                return;
            }
            var h = cam.Raycast(range);
            if (h.IsEmpty() || !h.HitPosition.HasValue || !IsGrid(h.Type)) { msg = "scan: no hit"; return; }
            if (h.EntityId == Me.CubeGrid.EntityId || Friendly(h.Relationship)) { msg = "scan: friendly"; return; }
            Note(h, SrcScan);
            Expire();
            msg = "scan: " + (h.Name ?? "") + " " + Vector3D.Distance(cam.GetPosition(), h.HitPosition.Value).ToString("0") + " m";
        }
    }
}
