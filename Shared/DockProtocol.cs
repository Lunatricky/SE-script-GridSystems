using System.Text;
using VRageMath;

namespace IngameScript
{
    // Dock Control (mother) <-> Dock Pilot (drone) messages, versioned through FleetMsg ("<KIND>|<version>|<seq>|fields").
    // Every send repeats back to back (RepeatIgcSender). Only the first DREQ of an unbound Dock Pilot is a broadcast on
    // the dock channel tag; everything else is unicast to one PB, so nearby fleets never read each other's traffic.
    //   DREQ  pilot -> any/bound  [3] dock connector grid id  [4] largest hull half-size (legacy)  [5] ship name
    //                             [6..8] hull half-sizes in the connector frame (X width, Y height, Z length along its axis)
    //                             [9..11] hull half-sizes in the controller frame (X right, Y up, Z forward)
    //   DGNT  control -> pilot    [3] connector id (0 = none yet)  [4] slot (-1 offer, 0 cleared to dock, n = wait in spot n)  [5..7] spot (mother box local)
    //   DBCN  control -> pilot    [3] connector id  [4..6] dock pos  [7..9] approach fwd  [10..12] up  [13..15] mother velocity
    //                             [16] angular speed  [17] ready  [18..20] box centre  [21] radius  [22] clear distance  [23] grid id
    //                             [24..26] box forward  [27..29] box up  [30..32] half extents (X right, Y up, Z forward)
    //   DSTA  pilot -> control    [3] state  [4..6] pos  [7..9] velocity  [10] largest hull half-size (legacy)  [11] grid id  [12] name
    //                             [13..15] connector-frame half-sizes  [16..18] controller-frame half-sizes  [19..21] controller forward  [22..24] up
    //   DREL  pilot -> control    [3] D docked, L launched and clear, A aborted (handed back to the drone script)
    //   DPHB  pilot -> drone PB   [3] state (heartbeat on tag PilotTag; the drone script's watchdog)
    static class DockMsg
    {
        public const string Req = "DREQ", Grant = "DGNT", Beacon = "DBCN", Status = "DSTA", Release = "DREL", Heart = "DPHB", PilotTag = "DockPilot";
        public const int StIdle = 0, StRequest = 1, StWait = 2, StApproach = 3, StFinal = 4, StDocked = 5, StLaunch = 6;
        public static readonly string[] StateNames = { "Idle", "Requesting", "Waiting", "Approaching", "Final descent", "Docked", "Launching" };

        static readonly StringBuilder _sb = new StringBuilder(320);

        public static StringBuilder Start(string kind, int seq) { _sb.Clear(); _sb.Append(FleetMsg.Head(kind, seq)); return _sb; }
        public static void Add(StringBuilder sb, string s) { sb.Append(FleetMsg.Sep).Append((s ?? "").Replace(FleetMsg.Sep, '/')); }
        public static void Add(StringBuilder sb, long v) { sb.Append(FleetMsg.Sep).Append(v); }
        public static void Add(StringBuilder sb, double v) { sb.Append(FleetMsg.Sep).Append(v.ToString("R")); }
        public static void Add(StringBuilder sb, Vector3D v) { Add(sb, v.X); Add(sb, v.Y); Add(sb, v.Z); }

        public static double D(string[] p, int i) { double v; return i < p.Length && double.TryParse(p[i], out v) ? v : 0; }
        public static long L(string[] p, int i) { long v; return i < p.Length && long.TryParse(p[i], out v) ? v : 0; }
        public static Vector3D V(string[] p, int i) { return new Vector3D(D(p, i), D(p, i + 1), D(p, i + 2)); }
        public static string State(int s) { return s >= 0 && s < StateNames.Length ? StateNames[s] : "?"; }
    }
}
