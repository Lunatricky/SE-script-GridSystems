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
        static readonly string[] Keys = { "Gyro", "Thrust", "Warhead", "Battery", "Tank", "Reactor", "Remote", "FlightAI", "OffensiveAI", "Camera", "Antenna", "Beacon", "PB", "Sensor", "Timer", "Mass" };


        // ---- blocks ----
        IMyShipController ctrl;
        IMyFlightMovementBlock flight;
        IMyOffensiveCombatBlock combat;
        readonly List<IMyGyro> gyros = new List<IMyGyro>();
        readonly List<IMyThrust> thrusts = new List<IMyThrust>(), mains = new List<IMyThrust>(), revs = new List<IMyThrust>();
        readonly List<IMyWarhead> warheads = new List<IMyWarhead>();
        readonly List<IMyCameraBlock> cams = new List<IMyCameraBlock>();
        readonly List<IMyTerminalBlock> all = new List<IMyTerminalBlock>();
        IMyBlockGroup grp;


        // ---------- auto setup (docked, Idle) ----------

        // WHAM-style prefix on every block in the Missile N group. Applied once: an existing leading "(...)" tag is replaced, not stacked.
        // Programmable blocks stay visible in the terminal so Custom Data can be edited; they are hidden from the toolbar.
        // Projectors stay visible in both the terminal and the toolbar (restored if a previous setup hid them).
        // Other blocks in the group are hidden from both. Groups are found by group name, so renaming blocks is safe.
        void LabelGroup(IMyBlockGroup g, int n)
        {
            if (g == null || n < 0) return;
            string pfx = namePrefix.Replace("{N}", n.ToString());
            var blocks = new List<IMyTerminalBlock>();
            g.GetBlocks(blocks);
            foreach (var b in blocks)
            {
                string name = b.CustomName ?? "";
                if (name.StartsWith("("))
                {
                    int e = name.IndexOf(')');
                    if (e > 0) name = name.Substring(e + 1).TrimStart();
                }
                else if (pfx != "" && (name == pfx || name.StartsWith(pfx + " ")))
                    name = name.Substring(pfx.Length).TrimStart();
                string want = pfx == "" ? name : pfx + " " + name;
                if (b.CustomName != want) b.CustomName = want;
                bool pb = b is IMyProgrammableBlock;
                bool proj = b is IMyProjector;
                bool term = pb || proj;
                bool bar = proj;
                if (b.ShowInToolbarConfig != bar) b.ShowInToolbarConfig = bar;
                if (b.ShowInTerminal != term) b.ShowInTerminal = term;
            }
        }


        // Antenna block stays on so the missile can receive; broadcasting stays off (a faction.tag on the HUD otherwise).
        // Only the hit-report pulse turns broadcasting on, briefly, before detonation.
        void ClearAntennaHud()
        {
            foreach (var b in all)
            {
                var a = b as IMyRadioAntenna; if (a == null || !a.IsSameConstructAs(Me)) continue;
                a.ShowShipName = false; a.HudText = "";
                if (!a.Enabled) a.Enabled = true;
                if (a.EnableBroadcasting) a.EnableBroadcasting = false;
            }
        }


        int GroupNumber(string name) { int n; return name.StartsWith(grpTag + " ") && int.TryParse(name.Substring(grpTag.Length + 1), out n) ? n : -1; }


        IMyProgrammableBlock Mother()
        {
            var b = motherPb != 0 ? GridTerminalSystem.GetBlockWithId(motherPb) as IMyProgrammableBlock : null;
            if (b != null && b.IsFunctional) return b;
            var l = new List<IMyProgrammableBlock>();
            GridTerminalSystem.GetBlocksOfType(l, p => p != Me && p.IsFunctional && p.CustomData.Contains("[" + MSEC + "]"));
            b = l.Count > 0 ? l[0] : null;
            motherPb = b != null ? b.EntityId : 0;
            return b;
        }


        // Same keys as MotherShip's learn. Mother-side blocks (projector, welders, merge/connector/rotor bases) are not counted.
        static string Key(IMyTerminalBlock b)
        {
            if (b is IMyGyro) return "Gyro";
            if (b is IMyThrust) return "Thrust";
            if (b is IMyWarhead) return "Warhead";
            if (b is IMyBatteryBlock) return "Battery";
            if (b is IMyGasTank) return "Tank";
            if (b is IMyReactor) return "Reactor";
            if (b is IMyRemoteControl) return "Remote";
            if (b is IMyFlightMovementBlock) return "FlightAI";
            if (b is IMyOffensiveCombatBlock) return "OffensiveAI";
            if (b is IMyCameraBlock) return "Camera";
            if (b is IMyRadioAntenna) return "Antenna";
            if (b is IMyBeacon) return "Beacon";
            if (b is IMyProgrammableBlock) return b.CustomData.Contains("[" + MSEC + "]") ? null : "PB";
            if (b is IMySensorBlock) return "Sensor";
            if (b is IMyTimerBlock) return "Timer";
            if (b is IMyVirtualMass) return "Mass";
            return null;
        }


        // ---------- blocks ----------
        // WHAM convention: group "<MissileGroupTag> <number>" that contains this PB.
        IMyBlockGroup FindGroup()
        {
            var gs = new List<IMyBlockGroup>();
            var pbs = new List<IMyProgrammableBlock>();
            GridTerminalSystem.GetBlockGroups(gs, g =>
            {
                int n;
                if (!g.Name.StartsWith(grpTag + " ") || !int.TryParse(g.Name.Substring(grpTag.Length + 1), out n)) return false;
                g.GetBlocksOfType(pbs, b => b == Me);
                return pbs.Count > 0;
            });
            return gs.Count > 0 ? gs[0] : null;
        }


        // Blocks come from the WHAM group (works while still attached) or, without a group, from our construct after separation.
        string Scan()
        {
            if (grp != null) grp.GetBlocks(all, b => b.IsSameConstructAs(Me));
            else GridTerminalSystem.GetBlocks(all);
            ctrl = null; flight = null; combat = null;
            gyros.Clear(); thrusts.Clear(); warheads.Clear(); cams.Clear(); mains.Clear(); revs.Clear();
            foreach (var b in all)
            {
                if (!b.IsSameConstructAs(Me)) continue;
                var c = b as IMyShipController;
                if (c != null && c.IsFunctional && (ctrl == null || c is IMyRemoteControl)) ctrl = c;
                if (b is IMyGyro) gyros.Add((IMyGyro)b);
                if (b is IMyThrust) thrusts.Add((IMyThrust)b);
                if (b is IMyWarhead) warheads.Add((IMyWarhead)b);
                if (b is IMyCameraBlock) cams.Add((IMyCameraBlock)b);
                if (b is IMyFlightMovementBlock) flight = (IMyFlightMovementBlock)b;
                if (b is IMyOffensiveCombatBlock) combat = (IMyOffensiveCombatBlock)b;
            }
            if (ctrl == null) return "no ship controller (Remote Control)";
            Vector3D f = ctrl.WorldMatrix.Forward;
            cams.RemoveAll(c => Vector3D.Dot(c.WorldMatrix.Forward, f) < 0.99);
            foreach (var th in thrusts)
            {
                if (th.CustomName.Contains(detachTag)) continue;
                double d = Vector3D.Dot(th.WorldMatrix.Backward, f); // WorldMatrix.Backward = direction the thruster pushes the grid
                if (d > 0.9) mains.Add(th); else if (d < -0.9) revs.Add(th);
            }
            if (gyros.Count == 0) return "no gyros";
            if (mains.Count == 0) return "no forward thrusters";
            msg = flight == null || combat == null ? "no AI blocks: no AI lock" : "";
            return null;
        }


        // WHAM-style staging: power up, then detach (merge off, connector off, rotor detach, "Detach" thrusters on).
        void Launch()
        {
            foreach (var b in all)
            {
                if (!b.IsSameConstructAs(Me)) continue;
                var bat = b as IMyBatteryBlock; if (bat != null) { bat.Enabled = true; bat.ChargeMode = ChargeMode.Discharge; }
                var gt = b as IMyGasTank; if (gt != null) gt.Stockpile = false;
                var r = b as IMyReactor; if (r != null) r.Enabled = true;
                var m = b as IMyShipMergeBlock; if (m != null) m.Enabled = false;
                var c = b as IMyShipConnector; if (c != null) { c.Disconnect(); c.Enabled = false; }
                var ro = b as IMyMotorStator; if (ro != null) ro.Detach();
                var th = b as IMyThrust; if (th != null && th.CustomName.Contains(detachTag)) { th.Enabled = true; th.ThrustOverridePercentage = 1f; }
            }
            foreach (var g in gyros) g.Enabled = true;
            Arm(false); Cams(false); ClearAntennaHud();
        }


        void SetupAi()
        {
            if (combat == null || flight == null) return;
            combat.Enabled = true;
            combat.TargetPriority = OffensiveCombatTargetPriority.Largest;
            combat.UpdateTargetInterval = 0;
            if (combat.SearchEnemyComponent != null) combat.SearchEnemyComponent.TargetingLockOptions = MyGridTargetingRelationFiltering.Enemy;
            foreach (long id in combat.GetAttackPatternIds(new List<long>()))
            {
                IMyAttackPatternComponent c;
                var ic = combat.TryGetSelectedAttackPattern(id, out c) ? c as IMyOffensiveCombatIntercept : null;
                if (ic == null) continue;
                combat.SelectedAttackPattern = id;
                ic.GuidanceType = GuidanceType.Basic; // Basic: waypoint = target position (TargetPrediction would give the AI's intercept point)
                break;
            }
            combat.SetValueBool("ActivateBehavior", true);
            flight.Enabled = true;
            flight.CollisionAvoidance = false;
            flight.SpeedLimit = (float)speedLimit;
            fOn = true; FlightAi(false);
        }


        // Always apply: a stale fOn==false must not skip disabling a still-active Flight AI.
        void FlightAi(bool on)
        {
            if (flight == null) return;
            if (on) flight.Enabled = true;
            flight.SetValueBool("ActivateBehavior", on);
            fOn = on;
            if (!on) flight.Enabled = false;
        }


        // Turn off Remote autopilot (and waypoints) plus dampeners so the hold cannot be flown by the autopilot.
        void ClearAutoPilot()
        {
            FlightAi(false);
            sampling = false;
            for (int i = 0; i < all.Count; i++)
            {
                var rc = all[i] as IMyRemoteControl;
                if (rc != null)
                {
                    if (rc.IsAutoPilotEnabled) rc.SetAutoPilotEnabled(false);
                    rc.ClearWaypoints();
                }
                var sc = all[i] as IMyShipController;
                if (sc != null) sc.DampenersOverride = false;
            }
        }


        // Flight: mains at 100 % override, everything else off so the AI can't fight us during samples.
        void Fly()
        {
            foreach (var th in thrusts) { bool m = mains.Contains(th); th.Enabled = m; th.ThrustOverridePercentage = m ? 1f : 0f; }
            ctrl.DampenersOverride = false;
        }


        // Brake: all thrusters on, no override, dampeners do the stopping; Steer() flips if there are no reverse thrusters.
        void BrakeMode()
        {
            foreach (var th in thrusts) { th.Enabled = true; th.ThrustOverridePercentage = 0f; }
            ctrl.DampenersOverride = true;
        }


        void Release()
        {
            foreach (var th in thrusts) { th.Enabled = true; th.ThrustOverridePercentage = 0f; }
            foreach (var g in gyros) g.GyroOverride = false;
        }


        void Arm(bool on)
        {
            armed = on;
            foreach (var w in warheads) w.IsArmed = on;
        }

        void Cams(bool on) { camOn = on; foreach (var c in cams) c.EnableRaycast = on; }
    }
}
