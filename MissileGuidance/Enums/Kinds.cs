using System;
using System.Collections.Generic;
using System.Text;
using Sandbox.ModAPI.Ingame;
using Sandbox.ModAPI.Interfaces;
using SpaceEngineers.Game.ModAPI.Ingame;
using VRage;
using VRage.Game;
using VRage.Game.ModAPI.Ingame;
using VRage.Game.ModAPI.Ingame.Utilities;
using VRageMath;

namespace IngameScript
{
    partial class Program
    {
        enum S { Idle, Detach, Boost, Cruise, Guide, Brake, Sleep, Ring }

        enum Cmd { None, Fire, Gps, Abort, Setup, Reset }


        // Echo / messages: enum names are stripped by MDK minify.
        static string StateLabel(S s)
        {
            switch (s)
            {
                case S.Idle: return "Idle";
                case S.Detach: return "Detach";
                case S.Boost: return "Boost";
                case S.Cruise: return "Cruise";
                case S.Guide: return "Guide";
                case S.Brake: return "Brake";
                case S.Sleep: return "Sleep";
                case S.Ring: return "Ring";
                default: return "Idle";
            }
        }


        // Player argument -> command. Explicit map: enum names are stripped by MDK minify.
        static Cmd ParseCmd(string verb)
        {
            switch ((verb ?? "").ToLowerInvariant())
            {
                case "fire": return Cmd.Fire;
                case "gps": return Cmd.Gps;
                case "abort": return Cmd.Abort;
                case "setup": return Cmd.Setup;
                case "reset": return Cmd.Reset;
                default: return Cmd.None;
            }
        }
    }
}
