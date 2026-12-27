using System.Collections.Generic;
using System;
using Sandbox.ModAPI.Ingame;
using VRage.Game.ModAPI.Ingame;

namespace IngameScript
{
    partial class Program
    {
        // Screens page (modeled on the Flight Systems Screens page): pick Info or Menu, then a surface from every
        // text surface on the construct. The highlighted surface shows a marker so the player can find it.
        // Space switches that surface on or off by writing Info= / Menu= into that block's [TargetControl] Custom Data.
        int screenSlot;   // 0 = info, 1 = menu
        readonly List<IMyTerminalBlock> scrBlocks = new List<IMyTerminalBlock>();
        readonly List<int> scrIdx = new List<int>();
        readonly List<string> scrState = new List<string>();
        readonly List<Row> markRows = new List<Row>();

        void FillScreens()
        {
            scrBlocks.Clear(); scrIdx.Clear(); scrState.Clear();
            surfaceBlocks.Clear();
            GridTerminalSystem.GetBlocksOfType<IMyTextSurfaceProvider>(surfaceBlocks, b => b.IsSameConstructAs(Me));
            foreach (var b in surfaceBlocks)
            {
                if (b == Me) continue;
                var sp = b as IMyTextSurfaceProvider;
                if (sp == null) continue;
                string name = b.CustomName ?? "";
                bool cockpit = b is IMyCockpit;
                bool occ = menuCockpit != null && b.EntityId == menuCockpit.EntityId;
                int mv, iv;
                ReadSlots(b, sp.SurfaceCount, cockpit, NameHas(name, "[TC_menu]"), NameHasTc(name), out mv, out iv);
                for (int s = 0; s < sp.SurfaceCount; s++)
                {
                    if (sp.GetSurface(s) == null) continue;
                    string st = "";
                    if (iv == s) st += " [Info]";
                    if (mv == s) st += " [Menu]";
                    else if (mv == -1 && occ && s == 0) st += " [Menu auto]";
                    scrBlocks.Add(b); scrIdx.Add(s); scrState.Add(st);
                }
            }
        }

        void BuildScreenRows()
        {
            if (view == View.Slots)
            {
                rows.Add(new Row { Kind = Kind.Title, Text = "SCREENS" });
                rows.Add(new Row { Kind = Kind.ScreenSlot, Id = 0, Text = "Info (targets + tally)" });
                rows.Add(new Row { Kind = Kind.ScreenSlot, Id = 1, Text = "Menu" });
                rows.Add(new Row { Kind = Kind.Back, Text = "Back (C)" });
                return;
            }
            rows.Add(new Row { Kind = Kind.Title, Text = (screenSlot == 0 ? "INFO" : "MENU") + " SCREENS   Space on/off" });
            for (int i = 0; i < scrBlocks.Count; i++)
                rows.Add(new Row { Kind = Kind.ScreenSurface, Id = i, Text = (scrBlocks[i].CustomName ?? "") + " " + scrIdx[i] + scrState[i] });
            if (scrBlocks.Count == 0) rows.Add(new Row { Kind = Kind.Info, Text = "No screens" });
            rows.Add(new Row { Kind = Kind.Back, Text = "Back (C)" });
        }

        // Space on a surface row: switch it on for the chosen slot, or off if it is already used for it.
        void ToggleScreen(int i)
        {
            if (i < 0 || i >= scrBlocks.Count) return;
            var b = scrBlocks[i];
            int s = scrIdx[i];
            var sp = b as IMyTextSurfaceProvider;
            if (b.Closed || sp == null) { msg = "screen gone"; FillScreens(); return; }
            string name = b.CustomName ?? "";
            bool cockpit = b is IMyCockpit, occ = menuCockpit != null && b.EntityId == menuCockpit.EntityId;
            bool tagMenu = NameHas(name, "[TC_menu]"), tagInfo = NameHasTc(name);
            int mv, iv;
            if (!ReadSlots(b, sp.SurfaceCount, cockpit, tagMenu, tagInfo, out mv, out iv)) { msg = "unreadable Custom Data on " + name + " (left unchanged)"; return; }
            bool menuSlot = screenSlot == 1;
            bool used = menuSlot ? mv == s || (occ && mv == -1 && s == 0) : iv == s;
            if (used && menuSlot && occ && menuSurfaces.Count == 0) { msg = "this screen shows the menu: pick another surface first"; return; }
            if (!WriteSurfKey(b, menuSlot ? "Menu" : "Info", used ? "" : s.ToString(), cockpit, tagMenu, tagInfo)) return;
            msg = (menuSlot ? "Menu " : "Info ") + (used ? "off: " : "on: ") + name + " " + s;
            CollectLcds();   // also refreshes this page
        }

        // Writes one key into [TargetControl]. Other sections and keys are kept. A new section also gets the other key at
        // its default for this block. Unreadable Custom Data is never rewritten.
        bool WriteSurfKey(IMyTerminalBlock b, string key, string val, bool cockpit, bool tagMenu, bool tagInfo)
        {
            string data = b.CustomData ?? "";
            cockpitIni.Clear();
            bool parsed = cockpitIni.TryParse(data);
            if (!parsed && data.Trim() != "") { msg = "unreadable Custom Data on " + b.CustomName + " (left unchanged)"; return false; }
            if (!parsed) cockpitIni.Clear();
            if (!cockpitIni.ContainsSection(SEC))
            {
                cockpitIni.Set(SEC, "Menu", cockpit ? "-1" : tagMenu ? "0" : "");
                cockpitIni.Set(SEC, "Info", tagInfo ? "0" : "");
            }
            cockpitIni.Set(SEC, key, val);
            b.CustomData = cockpitIni.ToString();
            return true;
        }

        // The highlighted surface row gets a marker (borrowed through the snapshot store, restored on move / leave).
        void UpdateMarker()
        {
            long id = 0;
            int idx = -1;
            if (view == View.Surfaces && cursor > 0 && cursor < rows.Count && rows[cursor].Kind == Kind.ScreenSurface)
            {
                int i = (int)rows[cursor].Id;
                if (i >= 0 && i < scrBlocks.Count && !scrBlocks[i].Closed)
                {
                    id = scrBlocks[i].EntityId; idx = scrIdx[i];
                    markName = (scrBlocks[i].CustomName ?? "") + " " + idx;
                }
            }
            if (id == markId && idx == markIdx) return;
            markId = id; markIdx = idx;
            SyncSnaps();
        }

        void DrawMark(IMyTextSurface s)
        {
            markRows.Clear();
            markRows.Add(new Row { Kind = Kind.Title, Text = "TARGETCONTROL" });
            markRows.Add(new Row { Kind = Kind.Info, Text = markName });
            DrawSurface(s, markRows, -1);
        }
    }
}
