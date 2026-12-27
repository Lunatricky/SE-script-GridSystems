using Sandbox.ModAPI.Ingame;
using VRage.Game.ModAPI.Ingame.Utilities;

namespace IngameScript
{
    /// <summary>
    /// Copy-paste helper: tagged-cockpit Custom Data for sprite slots.
    /// Writes LCD1 / LCD2 (empty until the player sets a surface index). Menu is not
    /// inserted by Sync: a missing Menu key means auto (-1); empty means never.
    /// Sync() rewrites the template and returns true when a value changed.
    /// </summary>
    public class CockpitSpriteIni
    {
        public const string Section = "Flight Systems",
            LCD1 = "LCD1",
            LCD2 = "LCD2",
            MENU = "Menu";

        MyIni ini = new MyIni();
        IniSnapshot snapshot = new IniSnapshot();

        public string Lcd1 { get; private set; }
        public string Lcd2 { get; private set; }
        public string LcdMenu { get; private set; }

        public bool Sync(IMyTerminalBlock block)
        {
            ini.Clear();
            if (block == null || !ini.TryParse(Hlp.Cd(block)))
                ini.Clear();

            var changed = ReadSlots();

            var iniText = ini.ToString();
            if (iniText != block.CustomData)
                block.CustomData = iniText;
            return changed;
        }

        public void WriteSlot(IMyTerminalBlock block, string key, int index)
        {
            if (Hlp.D(block) || Hlp.E(key))
                return;

            ini.Clear();
            string data = Hlp.Cd(block);
            bool parsed = ini.TryParse(data);
            if (!parsed && data.Trim() != "")
                return;
            if (!parsed)
                ini.Clear();

            ini.Set(Section, key, index.ToString());
            ReadSlots();
            block.CustomData = ini.ToString();
        }

        // Reads LCD1 / LCD2 / Menu from the parsed ini and writes them back through the snapshot.
        // Menu is only written when the key is present. True when a value changed.
        bool ReadSlots()
        {
            Lcd1 = Hlp.G(ini, Section, LCD1, "");
            Lcd2 = Hlp.G(ini, Section, LCD2, "");
            bool hasMenu = ini.ContainsKey(Section, MENU);
            LcdMenu = hasMenu ? Hlp.G(ini, Section, MENU, "") : "";
            bool changed = snapshot.ReadAndDetectChange(ini, Section, LCD1, Lcd1);
            changed |= snapshot.ReadAndDetectChange(ini, Section, LCD2, Lcd2);
            if (hasMenu)
                changed |= snapshot.ReadAndDetectChange(ini, Section, MENU, LcdMenu);
            return changed;
        }

        // First time the player runs the menu from this seat: write Menu=-1 if the key is missing.
        // Existing section is kept. A present Menu key (including empty) is not overwritten.
        // Unreadable Custom Data is left unchanged.
        public static bool EnsureMenuAuto(IMyTerminalBlock block)
        {
            if (Hlp.D(block))
                return false;
            var ini = new MyIni();
            string data = Hlp.Cd(block);
            bool parsed = ini.TryParse(data);
            if (!parsed && data.Trim() != "")
                return false;
            if (!parsed)
                ini.Clear();
            if (ini.ContainsKey(Section, MENU))
                return false;
            ini.Set(Section, MENU, "-1");
            block.CustomData = ini.ToString();
            return true;
        }

        // -1 auto (missing section or missing key), -2 never (empty / invalid), n >= 0 that surface.
        public static int ReadMenuSlot(string customData, int surfaceCount)
        {
            var ini = new MyIni();
            string data = customData ?? "";
            if (!ini.TryParse(data))
                return -1;
            if (!ini.ContainsKey(Section, MENU))
                return -1;
            string v = Hlp.G(ini, Section, MENU, "").Trim();
            int n;
            if (v == "" || !int.TryParse(v, out n))
                return -2;
            if (n == -1)
                return -1;
            if (n < 0 || n >= surfaceCount)
                return -2;
            return n;
        }

        public static bool TryParseSlot(string value, int surfaceCount, out int index)
        {
            index = -1;
            if (Hlp.W(value))
                return false;

            int parsed;
            if (!int.TryParse(value.Trim(), out parsed))
                return false;

            if (parsed < 0 || parsed >= surfaceCount)
                return false;

            index = parsed;
            return true;
        }
    }
}
