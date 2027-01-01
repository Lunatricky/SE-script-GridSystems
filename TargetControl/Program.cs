using System.Collections.Generic;
using System;
using Sandbox.ModAPI.Ingame;
using SpaceEngineers.Game.ModAPI.Ingame;
using VRage.Game.GUI.TextPanel;
using VRage.Game.ModAPI.Ingame.Utilities;
using VRage.Game.ModAPI.Ingame;
using VRage.Game;
using VRage;
using VRageMath;

namespace IngameScript
{
    // Target Control - companion to MotherShip / MissileGuidance, runs on the mother's grid.
    // Program only wires things: construct (Domain/), tick, commands (switch), draw (LCDInfo/).
    //   Domain/Settings.cs    PB Custom Data [TargetControl] and Storage (tally + saved targets)
    //   Domain/Blocks.cs      mother PB, Fire Control group, turrets, custom turret controllers, sensors, Flight / Offensive AI, [TC] / [TC_menu] LCDs
    //   Domain/TargetStore.cs target store (grids only), expiry, station heuristic, Flight AI waypoint source, manual scan
    //   Domain/Tally.cs       HIT broadcasts (deduped by missile PB id), launch count, ReportHit=true on missile PBs
    //   Features/Menu.cs      cockpit menu rows, input, orders to the mother
    //   Features/Designate.cs designator camera ([TC_cam]): fire at an enemy hit or along the camera direction
    //   Shared/SeatHold.cs    menu seat hold shared with Flight Systems and AMSM
    //   Features/SurfaceSnap.cs  snapshot / restore of surfaces the menu borrows (cockpit screen, Screens marker)
    //   Features/Screens.cs   Screens page: assign Info / Menu surfaces in game
    //   LCDInfo/Draw.cs       sprite menu / idle list
    //   Enums/Kinds.cs        View, Kind, Cmd and their labels
    partial class Program : MyGridProgram
    {
        public Program()
        {
            Load();
            hold = new SeatHold(GridTerminalSystem, Me, "TargetControl");
            LoadStorage();
            hitLsn = IGC.RegisterBroadcastListener(tag);
            Runtime.UpdateFrequency = UpdateFrequency.Update1;
            FindBlocks();
            // The menu starts closed: hand back a seat hold saved before the recompile.
            hold.Start();
        }

        public void Save() { SaveStore(); }

        public void Main(string arg, UpdateType ut)
        {
            Echo(GsStamp);
            t += Runtime.TimeSinceLastRun.TotalSeconds;
            if ((ut & (UpdateType.Trigger | UpdateType.Terminal | UpdateType.Script)) != 0) Command((arg ?? "").Trim());
            ReadHits();
            if ((ut & UpdateType.Update1) != 0)
            {
                if (++scanTick >= 10)
                {
                    scanTick = 0;
                    FindBlocks();
                    ScanSources();
                    CountLaunches();
                    Expire();
                    SaveStore();
                }
                LockInputTick();
                // Seat hold: reapplied every tick while the menu is open and during the key wait after it closes.
                hold.Tick(seats);
                if (hold.Changed) SaveStore();
                // The hold ends at once when the menu seat empties or is removed; the menu closes with it.
                if (menuOpen) { if (hold.Active) MenuInput(); else CloseMenu(); }
                Draw();
            }
            Echo("Target Control [" + tag + "]"
                + "\nMother: " + (mother != null ? mother.CustomName : "not found")
                + "\nTargets: " + store.Count + "   Menu: " + (menuOpen ? "open on " + (menuCockpit != null ? menuCockpit.CustomName : "?") : "closed")
                + "\nLCDs: " + infoSurfaces.Count + " info  " + (menuSurfaces.Count + transientMenu.Count) + " menu"
                + "\nHits " + hits + " / launched " + launches
                + (fc == null ? "\nno '" + fcName + "' group" : "")
                + (desCams.Count == 0 ? "\nno " + desTag + " camera (designate)" : "")
                + "\n" + msg);
        }

        // ---------- commands (plain arguments, no script prefix) ----------
        void Command(string arg)
        {
            Cmd c = ParseCmd(arg);
            switch (c)
            {
                case Cmd.Menu:
                    if (menuOpen) CloseMenu(); else OpenMenu();
                    break;
                case Cmd.Scan:
                    Scan();
                    break;
                case Cmd.Designate:
                    Designate();
                    break;
                case Cmd.TallyClear:
                    hits = 0; launches = 0; hitIds.Clear();
                    SaveStore();
                    msg = "tally cleared";
                    break;
                case Cmd.Reload:
                    string old = tag;
                    Load();
                    if (tag != old) { IGC.DisableBroadcastListener(hitLsn); hitLsn = IGC.RegisterBroadcastListener(tag); }
                    FindBlocks();
                    msg = "settings reloaded";
                    break;
                default:
                    msg = "unknown: " + arg;
                    break;
            }
        }
    }
}
