using System.Collections.Generic;
using System;
using Sandbox.ModAPI.Ingame;
using SpaceEngineers.Game.ModAPI.Ingame;
using VRage.Game.ModAPI.Ingame.Utilities;
using VRage.Game.ModAPI.Ingame;

namespace IngameScript
{
    partial class Program
    {
        IMyProgrammableBlock mother;
        IMyBlockGroup fc;
        IMyBroadcastListener hitLsn;
        readonly List<IMyLargeTurretBase> turrets = new List<IMyLargeTurretBase>();
        readonly List<IMyTurretControlBlock> ctcs = new List<IMyTurretControlBlock>();
        readonly List<IMySensorBlock> sensors = new List<IMySensorBlock>();
        readonly List<MyDetectedEntityInfo> detected = new List<MyDetectedEntityInfo>();
        readonly List<IMyCameraBlock> cams = new List<IMyCameraBlock>();
        readonly List<IMyCameraBlock> desCams = new List<IMyCameraBlock>();   // designator camera(s), name tag DesignatorTag
        readonly List<IMyFlightMovementBlock> flights = new List<IMyFlightMovementBlock>();
        readonly List<IMyOffensiveCombatBlock> combats = new List<IMyOffensiveCombatBlock>();
        readonly List<IMyShipController> seats = new List<IMyShipController>();
        readonly List<IMyBlockGroup> groups = new List<IMyBlockGroup>();
        readonly List<IMyProgrammableBlock> pbs = new List<IMyProgrammableBlock>();

        // Occupied seat that opened the menu (input). Surfaces come from name tags and Custom Data.
        IMyShipController menuCockpit;
        readonly List<IMyTerminalBlock> surfaceBlocks = new List<IMyTerminalBlock>();
        readonly List<IMyTextSurface> infoSurfaces = new List<IMyTextSurface>();     // always-on info
        readonly List<IMyTextSurface> menuSurfaces = new List<IMyTextSurface>();     // dedicated menu LCDs (idle info when closed)
        readonly List<IMyTerminalBlock> menuCandB = new List<IMyTerminalBlock>();    // cockpits: menu only while open
        readonly List<int> menuCandV = new List<int>();                              // -1 auto (occupied only), n >= 0 fixed
        readonly List<long> iniWarnIds = new List<long>();
        readonly MyIni cockpitIni = new MyIni();
        bool surfacesDirty;

        void FindBlocks()
        {
            GridTerminalSystem.GetBlocksOfType(pbs, p => p != Me && p.IsFunctional && p.CustomData.Contains("[" + MotherSec + "]")
                && (motherName == "" || p.CustomName.Contains(motherName)));
            mother = pbs.Count > 0 ? pbs[0] : null;
            fc = GridTerminalSystem.GetBlockGroupWithName(fcName);
            desCams.Clear();
            if (desTag != "") GridTerminalSystem.GetBlocksOfType(desCams, c => c.IsSameConstructAs(Me) && NameHas(c.CustomName ?? "", desTag));
            // Raycast charge only builds while EnableRaycast is on, so designate can fire at once.
            foreach (var c in desCams) if (!c.EnableRaycast) c.EnableRaycast = true;
            if (useTurrets) GridTerminalSystem.GetBlocksOfType(turrets, b => b.IsSameConstructAs(Me));
            if (useCtcs) GridTerminalSystem.GetBlocksOfType(ctcs, b => b.IsSameConstructAs(Me));
            if (useSensors) GridTerminalSystem.GetBlocksOfType(sensors, b => b.IsSameConstructAs(Me));
            if (useFlightAi)
            {
                GridTerminalSystem.GetBlocksOfType(flights, b => b.IsSameConstructAs(Me));
                GridTerminalSystem.GetBlocksOfType(combats, b => b.IsSameConstructAs(Me));
            }
            GridTerminalSystem.GetBlocksOfType(seats, c => c.IsSameConstructAs(Me));
            CollectLcds();
        }

        // Surfaces come from [TC] / [TC_menu] name tags (check the menu tag first: it contains "[TC]"),
        // cockpits, and any block whose Custom Data already has a [TargetControl] section (Screens page).
        // Menu=: cockpit -1 auto (surface 0, occupied cockpit only), n >= 0 fixed surface, empty never;
        // other blocks n >= 0 = dedicated menu LCD. Info=n = always-on info. A cockpit with no section still
        // behaves as Menu=-1. Defaults are written only when the section is missing on a tagged [TC] / [TC_menu]
        // block (on scan) or on the seat the player opens the menu from (Menu=-1). An existing section or
        // unreadable data is never rewritten.
        void CollectLcds()
        {
            infoSurfaces.Clear();
            menuSurfaces.Clear();
            menuCandB.Clear();
            menuCandV.Clear();
            surfaceBlocks.Clear();
            GridTerminalSystem.GetBlocksOfType<IMyTextSurfaceProvider>(surfaceBlocks, b => b.IsSameConstructAs(Me));
            foreach (var b in surfaceBlocks)
            {
                if (b == Me) continue;
                var sp = b as IMyTextSurfaceProvider;
                if (sp == null || sp.SurfaceCount == 0) continue;
                string name = b.CustomName ?? "";
                bool tagMenu = NameHas(name, "[TC_menu]");
                bool tagInfo = NameHasTc(name);
                bool isCockpit = b is IMyCockpit;
                bool keyed = (b.CustomData ?? "").IndexOf("[" + SEC + "]", StringComparison.Ordinal) >= 0;
                if (!tagMenu && !tagInfo && !isCockpit && !keyed) continue;
                if (tagMenu || tagInfo) EnsureSection(b, isCockpit, tagMenu, tagInfo);
                int menuVal, infoVal;
                if (!ReadSlots(b, sp.SurfaceCount, isCockpit, tagMenu, tagInfo, out menuVal, out infoVal)) WarnIni(b);
                if (infoVal >= 0) AddSurf(infoSurfaces, sp.GetSurface(infoVal));
                if (isCockpit)
                {
                    if (menuVal != -2) { menuCandB.Add(b); menuCandV.Add(menuVal); }
                }
                else if (menuVal >= 0) AddSurf(menuSurfaces, sp.GetSurface(menuVal));
            }
            surfacesDirty = true;
            SyncSnaps();
            if (menuOpen && view == View.Surfaces) FillScreens();
        }

        void AddSurf(List<IMyTextSurface> list, IMyTextSurface s)
        {
            if (s != null && !list.Contains(s)) list.Add(s);
        }

        static bool NameHas(string name, string tag)
        {
            return name.IndexOf(tag, StringComparison.OrdinalIgnoreCase) >= 0;
        }

        // True if the name contains [TC] that is not the start of [TC_menu].
        static bool NameHasTc(string name)
        {
            int i = 0;
            while (i < name.Length)
            {
                int p = name.IndexOf("[TC]", i, StringComparison.OrdinalIgnoreCase);
                if (p < 0) return false;
                if (p + 9 <= name.Length && string.Compare(name, p, "[TC_menu]", 0, 9, StringComparison.OrdinalIgnoreCase) == 0)
                {
                    i = p + 9;
                    continue;
                }
                return true;
            }
            return false;
        }

        // Missing section: write defaults. Tagged LCDs on scan ([TC_menu] Menu=0, [TC] Info=0, the rest empty);
        // a seat only when the player runs menu from it (Menu=-1, Info empty). Never touches an existing
        // section or unreadable Custom Data.
        void EnsureSection(IMyTerminalBlock b, bool isCockpit, bool tagMenu, bool tagInfo)
        {
            string data = b.CustomData ?? "";
            cockpitIni.Clear();
            bool parsed = cockpitIni.TryParse(data);
            if (!parsed && data.Trim() != "") return;
            if (!parsed) cockpitIni.Clear();
            if (cockpitIni.ContainsSection(SEC)) return;
            cockpitIni.Set(SEC, "Menu", isCockpit ? "-1" : tagMenu ? "0" : "");
            cockpitIni.Set(SEC, "Info", tagInfo ? "0" : "");
            b.CustomData = cockpitIni.ToString();
        }

        // Pure read. -2 = none, -1 = auto (Menu only), n >= 0 = surface. A key that is absent uses the block's default,
        // a key that is present but empty (or invalid) means none. Returns false if the Custom Data cannot be parsed.
        bool ReadSlots(IMyTerminalBlock b, int surfaceCount, bool isCockpit, bool tagMenu, bool tagInfo, out int menuVal, out int infoVal)
        {
            string data = b.CustomData ?? "";
            int defMenu = isCockpit ? -1 : tagMenu ? 0 : -2;
            int defInfo = tagInfo ? 0 : -2;
            menuVal = defMenu;
            infoVal = defInfo;
            cockpitIni.Clear();
            bool parsed = cockpitIni.TryParse(data);
            if (!parsed && data.Trim() != "") return false;
            if (!parsed) return true;
            if (cockpitIni.ContainsKey(SEC, "Menu")) menuVal = ParseSlot(cockpitIni.Get(SEC, "Menu").ToString(""), surfaceCount, true);
            if (cockpitIni.ContainsKey(SEC, "Info")) infoVal = ParseSlot(cockpitIni.Get(SEC, "Info").ToString(""), surfaceCount, false);
            return true;
        }

        static int ParseSlot(string v, int surfaceCount, bool allowAuto)
        {
            v = (v ?? "").Trim();
            int n;
            if (v == "" || !int.TryParse(v, out n)) return -2;
            if (n == -1) return allowAuto ? -1 : -2;
            if (n < 0 || n >= surfaceCount) return -2;
            return n;
        }

        void WarnIni(IMyTerminalBlock b)
        {
            if (iniWarnIds.Contains(b.EntityId)) return;
            iniWarnIds.Add(b.EntityId);
            msg = "unreadable Custom Data on " + b.CustomName + " (left unchanged)";
        }

        IMyTextSurface SurfAt(long id, int idx)
        {
            var sp = GridTerminalSystem.GetBlockWithId(id) as IMyTextSurfaceProvider;
            if (sp == null || idx < 0 || idx >= sp.SurfaceCount) return null;
            return sp.GetSurface(idx);
        }

        // Bind input to the occupied seat. Does not write Custom Data and does not force a cockpit screen.
        bool BindMenuCockpit()
        {
            GridTerminalSystem.GetBlocksOfType(seats, c => c.IsSameConstructAs(Me));
            // Any ship controller a player sits in (cockpit, seat, control station). No type or subtype filter.
            IMyShipController occ = null;
            foreach (var c in seats) if (c.IsUnderControl) { occ = c; break; }
            if (occ == null) { msg = "sit in a cockpit to open the menu"; return false; }
            menuCockpit = occ;
            return true;
        }
    }
}
