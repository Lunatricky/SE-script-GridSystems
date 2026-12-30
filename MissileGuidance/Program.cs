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
    // Missile Guidance - one PB per missile. Draft v0.1
    // Program only wires things: construct, tick, commands (switch), Echo.
    //   Domain/Settings.cs    PB Custom Data [Missile], Storage, F/Num
    //   Domain/Blocks.cs      group scan, launch staging, thrusters / gyros / AI / warheads
    //   Features/Commands.cs  fire / gps / abort / setup / reset, IGC and LAMP homing
    //   Features/Flight.cs    state machine (boost, cruise, guide, brake, sleep, detach)
    //   Features/Ring.cs      salvo ring arrive-and-stop / idle hold
    //   Features/Setup.cs     docked recipe, fueling, Ready report
    //   Features/Fuse.cs      arming gates, proximity / camera fuse, ReportHit pulse
    //   Features/Guidance.cs  PN, lidar aim, tracking samples, gravity-aware brake
    //   Enums/Kinds.cs        S, Cmd and their labels
    partial class Program : MyGridProgram
    {
        public Program()
        {
            Load();
            lsn = IGC.RegisterBroadcastListener(tag);
            lsn.SetMessageCallback("igc");
            homLsn = IGC.RegisterBroadcastListener(IgcHoming);
            homLsn.SetMessageCallback("igc");
            IGC.UnicastListener.SetMessageCallback("igc");
            Runtime.UpdateFrequency = UpdateFrequency.None;
            Restore();
            if (st == S.Idle) Idle();
        }


        void Idle() { Runtime.UpdateFrequency = autoSetup ? UpdateFrequency.Update100 : UpdateFrequency.None; }


        public void Main(string arg, UpdateType ut)
        {
            Echo(GsStamp);
            if ((ut & (UpdateType.Trigger | UpdateType.Terminal | UpdateType.Script)) != 0) Command(arg ?? "");
            while (lsn.HasPendingMessage) Igc(lsn.AcceptMessage());
            while (homLsn.HasPendingMessage) Homing(homLsn.AcceptMessage());
            while (IGC.UnicastListener.HasPendingMessage)
            {
                var m = IGC.UnicastListener.AcceptMessage();
                // LAMP / our mother: unicast fire from a PB we're still attached to
                if (m.Tag == IgcFire && st == S.Idle && GridTerminalSystem.GetBlockWithId(m.Source) != null) Command("fire id:" + m.Source + " " + (m.Data as string ?? ""));
            }
            if ((ut & (UpdateType.Update1 | UpdateType.Update10 | UpdateType.Update100)) != 0)
            {
                t += Runtime.TimeSinceLastRun.TotalSeconds;
                if ((ut & UpdateType.Update1) != 0) tick++;
                if (st == S.Idle) { if (autoSetup) Setup(); }
                else if (st == S.Detach || (ctrl != null && ctrl.IsFunctional)) Step();
                else Stop("controller lost");
            }
            if (st == S.Idle) { Echo("Missile [" + tag + "] Idle - setup: " + setupSt + (grp != null ? " (" + grp.Name + ")" : "") + (reported != "" ? "\nReported: " + reported : "") + "\n" + recipeMsg + (gravWarn != "" ? "\n" + gravWarn : "") + "\n" + msg); return; }
            Echo("Missile [" + tag + "] " + StateLabel(st) + (armed ? " ARMED" : "") + (Locked ? " LOCK" : Ext ? " TRACK" : "") + (hold ? " HOLD" : "")
                + "\nSpeed " + vel.Length().ToString("0") + " m/s  Range " + Vector3D.Distance(pos, launchPos).ToString("0") + " m"
                + (hasT ? "\nTarget " + Vector3D.Distance(pos, TEst()).ToString("0") + " m" : "")
                + (st != S.Idle ? "\nArm: " + armWhy + "\nAim: " + aimSt : "") + (useGps ? "\nGPS " + Vector3D.Distance(pos, gps).ToString("0") + " m" : "") + (gravWarn != "" ? "\n" + gravWarn : "") + "\n" + msg
                + "\nLoad " + Runtime.LastRunTimeMs.ToString("0.000") + " ms");
        }
    }
}
