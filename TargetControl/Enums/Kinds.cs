using System.Collections.Generic;
using System;
using Sandbox.ModAPI.Ingame;
using VRage.Game.ModAPI.Ingame;
using VRageMath;

namespace IngameScript
{
    partial class Program
    {
        enum View { List, Target, Slots, Surfaces }
        enum Kind { Title, Target, Fire, Salvo, PaintClear, Abort, DeleteTarget, ClearOld, Back, Info, Screens, ScreenSlot, ScreenSurface, Designate }
        enum Cmd { None, Menu, Scan, TallyClear, Reload, Designate }

        // Player argument -> command. Explicit map: enum names are stripped by MDK minify.
        static Cmd ParseCmd(string arg)
        {
            switch (arg.ToLowerInvariant())
            {
                case "menu": return Cmd.Menu;
                case "scan": return Cmd.Scan;
                case "tally clear":
                case "clear tally": return Cmd.TallyClear;
                case "reload": return Cmd.Reload;
                case "designate": return Cmd.Designate;
            }
            return Cmd.None;
        }
    }
}
