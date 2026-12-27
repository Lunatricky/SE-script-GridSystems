using Sandbox.ModAPI.Ingame;
using SpaceEngineers.Game.ModAPI.Ingame;
using System;
using System.Collections.Generic;
using System.Linq;
using VRageMath;

namespace IngameScript
{
    partial class Program : MyGridProgram
    {
        private bool IsShipControlled()
        {
            foreach (var controller in gc.Controllers)
            {
                if (controller.IsUnderControl) return true;
            }
            return false;
        }

        bool CheckIni()
        {
            tickCount = 0;

            var hasIniChanged = ic.ParseIni();

            if (!Hlp.W(gc.GridName) && !gc.GridName.Contains(" Grid "))
                gc.Me.CubeGrid.CustomName = gc.GridName;
            else
                gc.Me.CubeGrid.CustomName = gc.ShipType.ToString();

            if (hasIniChanged || Hlp.D(gc.Controller))
            {
                if (!ic.AllowDockMode && !dockLatch)
                {
                    AbortShipContext(gc);
                    DockToggle(gc, false);
                    lastDockMode = isDockMode;
                }
                Reload();
                return true;
            }

            ic.ApplySavedCommand(command, ref sb);

            if (gc.SyncTaggedCockpitIni())
            {
                gc.ReloadLCDs();
                if (menuToggle)
                {
                    gc.BindOccupiedMenuSeat(OccupiedSeat());
                    SaveSnaps();
                }
                RedrawSpriteLcds();
                return true;
            }

            return false;
        }

        void RefreshHudLines()
        {
            if (pc == null)
            {
                hudStack1.Clear();
                hudStack2.Clear();
                Sprites.BindFlight(gc.Lcds1, gc.Lcds2, gc.LcdsMenu, menuToggle, null, null, menuStack);
                return;
            }

            Lcd1Display.Fill(hudStack1, ic, gc, pc, command);
            Lcd2Display.Fill(hudStack2, pc, command, sb, isDockMode);
            Sprites.BindFlight(gc.Lcds1, gc.Lcds2, gc.LcdsMenu, menuToggle, hudStack1, hudStack2, menuStack);
        }

        void DrawFlightLcds()
        {
            PaintPbBars();
            if (dockWarning)
            {
                DrawDockWarning();
                return;
            }

            RefreshHudLines();
            if (!menuToggle)
                menuHud.FlightSystemIdle(ic, gc, sb, menuStack);
            Sprites.PaintHud();
        }

        // Bars-only page on the PB's second surface, at the LCD 1 cadence. Reuses hudStack1 after the HUD is painted.
        void PaintPbBars()
        {
            if (gc.PbBars == null || pc == null)
                return;
            hudStack1.Clear();
            Lcd1Display.AddBars(hudStack1, ic, pc);
            hudStack1.DrawOne(gc.PbBars);
        }

        void RedrawSpriteLcds()
        {
            menuHud.IsDefaultScreen = false;
            DrawFlightLcds();
        }

        void AnalogThrust()
        {
            pi.OcupiedController(gc.Controllers);
            if (gc.ForwardThrusters.Count == 0)
                return;

            if (pi.W())
            {
                foreach (var t in gc.ForwardThrusters)
                    t.ThrustOverridePercentage = t.ThrustOverridePercentage + 0.01f;
            }

            if (pi.S())
            {
                foreach (var t in gc.ForwardThrusters)
                    t.ThrustOverridePercentage = t.ThrustOverridePercentage - 0.01f;
            }

            // No W/S this tick leaves the last override. Abort is what clears it.
            if (gc.ForwardThrusters[0].ThrustOverridePercentage > 0) gc.KillThrusters(gc.BreakingThrusters);
            else gc.ResetThrusters(gc.BreakingThrusters);
        }

        double TickCounter,
            MaxRuntime,
            MaxInstruction,
            RunTimeSum,
            InstructionSum;
        int SumCounter;
        string maxTask;

        private String GetRuntimeInfo()
        {
            if (++TickCounter % 200 == 1)
            {
                MaxRuntime = MaxInstruction = RunTimeSum = InstructionSum = 0;
                SumCounter = 0;
            }

            var lastRunTimeMs = Runtime.LastRunTimeMs;
            double currentInstructions = Runtime.CurrentInstructionCount;

            RunTimeSum += lastRunTimeMs;
            InstructionSum += currentInstructions;
            SumCounter++;

            if (lastRunTimeMs > MaxRuntime)
            {
                MaxRuntime = lastRunTimeMs;
                maxTask = EnumLabels.TaskName(task);
            }

            if (currentInstructions > MaxInstruction)
                MaxInstruction = currentInstructions;

            double avgRuntime = RunTimeSum / SumCounter, avgInstructions = InstructionSum / SumCounter;

            ic.SaveCommand(command);
            var report = $"Local Max\nTask: {maxTask}\nRuntime: {MaxRuntime} Ms\nInstructions: {MaxInstruction}\n\nAverage\nRuntime: {avgRuntime:F4} Ms\nInstructions: {avgInstructions:0}";
            if (gearLockNote != null)
                report = report + "\n" + gearLockNote;
            if (textModeEcho != null)
                report = report + "\n" + textModeEcho;
            if (ic.BadCustomData)
                report = report + "\nBad custom data";
            return report;
        }
    }
}
