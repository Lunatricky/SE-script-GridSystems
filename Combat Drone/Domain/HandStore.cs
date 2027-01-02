namespace IngameScript
{
    // H|1 Storage round trip for the Dock Pilot hand-over flag. Game-free so LogicTests can link this file.
    static class HandStore
    {
        public static string SaveHand(bool handed)
        {
            return handed ? "H|1\n" : "";
        }

        public static bool LoadHand(string storage)
        {
            if (storage == null) return false;
            foreach (var line in storage.Split('\n'))
            {
                var p = line.Trim().Split('|');
                if (p.Length >= 2 && p[0] == "H" && p[1] == "1") return true;
            }
            return false;
        }
    }
}
