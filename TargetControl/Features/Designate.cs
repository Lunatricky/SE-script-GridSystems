using System.Collections.Generic;
using System;
using Sandbox.ModAPI.Ingame;
using VRage.Game;
using VRage.Game.ModAPI.Ingame;
using VRageMath;

namespace IngameScript
{
    partial class Program
    {
        // Designator camera: fire and forget without a target lock. Plain argument `designate` or the menu row.
        // One forward raycast from the first working camera named DesignatorTag ([TC_cam]) at ScanRange, then:
        //   enemy grid          fire at the hit point, fixed at this moment (no tracking)
        //   friendly / own grid not fired, warning only
        //   anything else       (neutral grid, ground, asteroid, no hit) fire along the camera's forward direction.
        //                       The missiles take that direction only after their launch clear (detach + BoostTime)
        //                       and switch to their AI seeker if it locks an enemy grid.
        // Count = the menu fire count (A/D on the Designate or Fire row). Same order path as menu Fire.
        void Designate()
        {
            IMyCameraBlock cam = null;
            foreach (var c in desCams) if (c.IsWorking) { cam = c; break; }
            if (cam == null) { msg = "designate: no working camera named " + desTag; return; }
            if (!cam.EnableRaycast) cam.EnableRaycast = true;
            double range = scanRange;
            if (cam.RaycastDistanceLimit >= 0 && range > cam.RaycastDistanceLimit) range = cam.RaycastDistanceLimit;
            if (!cam.CanScan(range))
            {
                double need = range - cam.AvailableScanRange;
                double rate = cam.RaycastTimeMultiplier;
                double sec = rate > 0 ? need / (rate * 1000.0) : 0;
                if (sec < 1 && need > 0) sec = 1;
                msg = "designate: charging " + sec.ToString("0") + "s, not fired";
                return;
            }
            Vector3D dir = cam.WorldMatrix.Forward;
            var h = cam.Raycast(range);
            string n = fireCount == 0 ? "all" : fireCount.ToString();
            string what = "direction";
            if (!h.IsEmpty() && h.HitPosition.HasValue && IsGrid(h.Type))
            {
                string name = (h.Name ?? "").Replace(":", "_").Replace(" ", "_");
                if (name == "") name = "T";
                if (h.EntityId == Me.CubeGrid.EntityId || Friendly(h.Relationship)) { msg = "designate: friendly " + name + ", not fired"; return; }
                if (h.Relationship == MyRelationsBetweenPlayerAndBlock.Enemies)
                {
                    Vector3D p = h.HitPosition.Value;
                    Note(h, SrcScan);
                    SendMother("fire " + n + " GPS:" + name + ":" + F(p.X) + ":" + F(p.Y) + ":" + F(p.Z) + ":");
                    what = name + " " + Vector3D.Distance(cam.GetPosition(), p).ToString("0") + " m";
                    msg = "designate: " + what + (msg.StartsWith("sent") ? ", fired " + n : ", " + msg);
                    return;
                }
            }
            SendMother("fire " + n + " DIR:" + F(dir.X) + ":" + F(dir.Y) + ":" + F(dir.Z) + ":");
            msg = "designate: " + what + (msg.StartsWith("sent") ? ", fired " + n : ", " + msg);
        }
    }
}
