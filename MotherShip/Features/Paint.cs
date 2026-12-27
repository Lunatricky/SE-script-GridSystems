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
        string paintLine = "";

        readonly List<IMyCameraBlock> paintCams = new List<IMyCameraBlock>();


        // Single forward raycast from the first working camera in Fire Control (LAMP's fire-control group).
        // Sets the mother's target only; does not broadcast GPS or any IGC message.
        bool Paint()
        {
            if (fc == null) { msg = "no '" + fcName + "' group"; return false; }
            fc.GetBlocksOfType(paintCams, c => c.IsWorking);
            if (paintCams.Count == 0) { msg = "no camera in '" + fcName + "'"; return false; }
            IMyCameraBlock cam = paintCams[0];
            if (!cam.EnableRaycast) cam.EnableRaycast = true;
            double range = paintRange;
            if (cam.RaycastDistanceLimit >= 0 && range > cam.RaycastDistanceLimit) range = cam.RaycastDistanceLimit;
            if (!cam.CanScan(range))
            {
                double need = range - cam.AvailableScanRange;
                double rate = cam.RaycastTimeMultiplier;
                double sec = rate > 0 ? need / (rate * 1000.0) : 0;
                if (sec < 1 && need > 0) sec = 1;
                msg = "charging " + sec.ToString("0") + "s";
                return false;
            }
            MyDetectedEntityInfo h = cam.Raycast(range);
            // Miss, non-grid, or friendly/own: keep the previously painted target. Only ClearTarget() drops it.
            if (h.IsEmpty() || !h.HitPosition.HasValue || (h.Type != MyDetectedEntityType.SmallGrid && h.Type != MyDetectedEntityType.LargeGrid))
            { msg = "no hit"; return false; }
            if (h.EntityId == Me.CubeGrid.EntityId
                || h.Relationship == MyRelationsBetweenPlayerAndBlock.Owner
                || h.Relationship == MyRelationsBetweenPlayerAndBlock.FactionShare
                || h.Relationship == MyRelationsBetweenPlayerAndBlock.Friends)
            { msg = "friendly"; return false; }
            Vector3D hit = h.HitPosition.Value;
            SetTarget(hit);
            double dist = Vector3D.Distance(cam.GetPosition(), hit);
            string name = h.Name ?? "";
            paintLine = "Paint " + dist.ToString("0") + " m" + (name != "" ? " " + name : "");
            msg = paintLine;
            lcdDirty = true;
            return true;
        }


        void SetTarget(Vector3D g)
        {
            tgt = g; hasTgt = true; paintLine = "";
            if (!hasRing) { ringCenter = g; hasRing = true; }
            lcdDirty = true;
            Save();
        }


        void ClearTarget()
        {
            CancelWave();
            hasTgt = false; hasRing = false; paintLine = ""; tgtVel = Vector3D.Zero;
            lcdDirty = true;
            Save();
            msg = "target cleared";
        }
    }
}
