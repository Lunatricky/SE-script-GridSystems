namespace IngameScript
{
    // Versioned message header for the new Grid Systems scripts: "<KIND>|<version>|<seq>|fields...".
    // A receiver accepts a message only when kind and version match, so protocols can change without old
    // and new scripts misreading each other. Kinds are defined by each protocol file (e.g. DockProtocol.cs).
    static class FleetMsg
    {
        public const string Version = "1";
        public const char Sep = '|';

        public static string Head(string kind, int seq)
        {
            return kind + Sep + Version + Sep + seq;
        }

        // p = message split on Sep. True when it is this kind at this version (and has at least min fields).
        public static bool Is(string[] p, string kind, int min)
        {
            return p.Length >= 3 && p.Length >= min && p[0] == kind && p[1] == Version;
        }

        public static int Seq(string[] p)
        {
            int s;
            return p.Length > 2 && int.TryParse(p[2], out s) ? s : 0;
        }
    }
}
