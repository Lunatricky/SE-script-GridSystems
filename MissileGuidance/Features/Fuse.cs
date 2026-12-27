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
        bool hitPulsing;


        // Safety gates. Null = OK. Unsafe(): no warhead or camera fuse at all. TargetBad(): no arming on this target estimate.
        string Unsafe()
        {
            if (hold) return "abort";
            if (st != S.Guide) return "no target (" + StateLabel(st) + ")";
            if (launchT < 0 || t - launchT < boostTime) return "boost";
            if (Vector3D.DistanceSquared(pos, launchPos) <= armDist * armDist) return "< ArmDistance from launch";
            return null;
        }

        string TargetBad()
        {
            if (!Tracking || !hasT) return "no target estimate";
            if (Locked) { long id = combat.SearchEnemyComponent.FoundEnemyId.Value; if (id == Me.CubeGrid.EntityId || id == launchGrid || id == motherGrid) return "lock on self/mother"; }
            Vector3D e = TEst();
            if (!e.IsValid() || e == Vector3D.Zero) return "bad estimate";
            if (Vector3D.DistanceSquared(e, launchPos) <= armDist * armDist) return "target near launch point";
            return null;
        }


        void Boom() { foreach (var w in warheads) { w.IsArmed = true; w.Detonate(); } }


        // Hit report: [Missile] ReportHit=true in this PB's Custom Data is set by TargetControl (it writes it on every
        // missile PB in the Missile N groups). When set, from HitPulseTicks (default 6) before the expected impact the
        // missile switches its antenna broadcasting on and sends "HIT|kind|missilePbId" every tick until it detonates,
        // because Keen sends IGC over several ticks. TargetControl dedups by missile PB id.
        // Only on the way to a fuse detonation (proximity or camera fuse), never on fuel-out.
        bool ReportHitEnabled()
        {
            return ini.TryParse(Me.CustomData) && ini.Get(SEC, "ReportHit").ToBoolean(false);
        }


        void SendHit(string kind)
        {
            foreach (var b in all)
            {
                var a = b as IMyRadioAntenna;
                if (a == null || !a.IsSameConstructAs(Me)) continue;
                a.Enabled = true;
                a.EnableBroadcasting = true;
            }
            IGC.SendBroadcastMessage(tag, "HIT|" + kind + "|" + Me.EntityId, TransmissionDistance.AntennaRelay);
        }


        // Starts the pulse when time to impact (distance / closing speed along the line of sight) <= HitPulseTicks / 60.
        void HitPulse()
        {
            if (!armed || (!hasAim && !hasT)) return;
            if (!hitPulsing)
            {
                Vector3D to = (hasAim ? AimPt() : TEst()) - pos;
                double dist = to.Length();
                double closing = dist > 1e-3 ? Vector3D.Dot(vel - AimVel(), to / dist) : 0;
                if (closing <= 1 || dist / closing > hitPulseTicks / 60.0) return;
                if (!ReportHitEnabled()) return;
                hitPulsing = true;
            }
            SendHit("pulse");
        }


        // At detonation: keep sending if the pulse is running, else start it now if hit reports are on.
        void ReportHit(string kind)
        {
            if (!hitPulsing)
            {
                if (!ReportHitEnabled()) return;
                hitPulsing = true;
            }
            SendHit(kind);
        }


        void Fuse()
        {
            // Proximity only on a raycast-validated hull point (never on an empty AABB offset).
            if (armed && hasAim && aimSt == "surface" && Vector3D.DistanceSquared(pos, AimPt()) < proxDist * proxDist) { ReportHit("prox"); Boom(); return; }
            if (cams.Count == 0) return;
            var cam = cams[0];
            Vector3D tgt = hasAim ? AimPt() : TEst();
            Vector3D to = tgt - pos;
            double dist = to.Length();
            double closing = dist > 1e-3 ? Math.Max(0, -Vector3D.Dot(vel, to / dist)) : 0;
            double r = fuseRange + closing / 60.0;
            if (!cam.CanScan(r)) return;
            var h = cam.Raycast(r);
            if (h.IsEmpty() || (h.Type != MyDetectedEntityType.LargeGrid && h.Type != MyDetectedEntityType.SmallGrid)) return;
            if (h.EntityId == Me.CubeGrid.EntityId || h.EntityId == launchGrid || h.EntityId == motherGrid) return;
            long want = aimId != 0 ? aimId : (Locked && enemyId != 0 ? enemyId : 0);
            if (want != 0) { if (h.EntityId != want) return; }
            else if (h.Relationship == MyRelationsBetweenPlayerAndBlock.Owner || h.Relationship == MyRelationsBetweenPlayerAndBlock.FactionShare || h.Relationship == MyRelationsBetweenPlayerAndBlock.Friends || h.Relationship == MyRelationsBetweenPlayerAndBlock.NoOwnership) return;
            ReportHit("fuse"); Boom();
        }
    }
}
