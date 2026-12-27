using System;
using System.Collections.Generic;
using Sandbox.ModAPI.Ingame;
using SpaceEngineers.Game.ModAPI.Ingame;
using VRage;
using VRage.Game;
using VRage.Game.ModAPI.Ingame;
using VRage.Game.ModAPI.Ingame.Utilities;
using VRage.Game.GUI.TextPanel;
using VRageMath;

namespace IngameScript
{
    partial class Program
    {
        enum Cmd { None, State, FireOn, FireOff, Paint, PaintClear, Fire, Salvo, Gps, Abort, Learn, Reload, Go }


        // Player argument -> command. Explicit map: enum names are stripped by MDK minify.
        static Cmd ParseCmd(string[] w)
        {
            if (w == null || w.Length == 0) return Cmd.None;
            string c = w[0];
            if (c == "state") return Cmd.State;
            if (c == "fire" && w.Length > 1 && w[1] == "on") return Cmd.FireOn;
            if (c == "fire" && w.Length > 1 && w[1] == "off") return Cmd.FireOff;
            if (c == "paint" && w.Length > 1 && (w[1] == "clear" || w[1] == "drop")) return Cmd.PaintClear;
            if (c == "paint") return Cmd.Paint;
            if (c == "fire") return Cmd.Fire;
            if (c == "salvo") return Cmd.Salvo;
            if (c == "gps") return Cmd.Gps;
            if (c == "abort") return Cmd.Abort;
            if (c == "learn") return Cmd.Learn;
            if (c == "reload") return Cmd.Reload;
            if (c == "go") return Cmd.Go;
            return Cmd.None;
        }
    }
}
