using System;
using Sandbox.ModAPI.Ingame;
using VRageMath;

namespace IngameScript
{
    sealed class WorkerFlight
    {
        public double LastAlignErrRad;
        public double LastFwdErrRad;
        public double LastRollErrRad;
        public double LastBrakeAccel;
        public double LastTransitSpeedCap;

        // Live reverse-thruster braking acceleration along the forward travel axis.
        public double ForwardBrakeAccel(WorkerBlocks b)
        {
            if (b.Controller == null) return 2.0;
            MyShipMass m = b.Controller.CalculateShipMass();
            double mass = m.PhysicalMass > 1.0 ? m.PhysicalMass : (m.TotalMass > 1.0 ? m.TotalMass : 1000.0);
            FlightMath.SumThrustAxes(b.Thrusters, b.Controller.WorldMatrix, b.AxisForce);
            // AxisForce[4] = +Backward thrust opposing forward travel
            double revForce = b.AxisForce[4];
            if (revForce <= 1.0) return 0.5;
            LastBrakeAccel = FlightMath.Clamp(revForce / mass, 0.5, 25.0);
            return LastBrakeAccel;
        }

        // Effective reverse braking acceleration under the shaft thrust/accel cap.
        public double ShaftBrakeAccel(WorkerBlocks b, WorkerSettings cfg)
        {
            double raw = ForwardBrakeAccel(b);
            double capPct = FlightMath.Clamp(cfg.ShaftThrustCapPct / 100.0, 0.1, 1.0);
            double capped = raw * capPct;
            if (cfg.ShaftMaxAccel > 0.1 && capped > cfg.ShaftMaxAccel) capped = cfg.ShaftMaxAccel;
            return Math.Max(0.4, capped);
        }

        // Caps transit cruise speed so the miner can always brake inside its sensor cone.
        public double ComputeSafeTransitSpeed(WorkerBlocks b, WorkerSettings cfg)
        {
            if (b.AvoidSensor == null || b.AvoidSensor.Closed || !b.AvoidSensor.IsWorking)
            {
                // Sensor lost/off: crawl home at a safe speed instead of cruising blind
                LastTransitSpeedCap = Math.Min(cfg.CruiseSpeed, b.SensorOk() ? cfg.CruiseSpeed : 10.0);
                return LastTransitSpeedCap;
            }
            double aBrake = ForwardBrakeAccel(b);
            double fwdExtend = b.GetSensorForwardExtend();
            double usableRange = Math.Max(10.0, fwdExtend - b.SensorNoseOffset - 4.0);
            double vSafe = Math.Sqrt(2.0 * aBrake * 0.65 * usableRange);
            double minCap = Math.Min(8.0, cfg.CruiseSpeed);
            LastTransitSpeedCap = FlightMath.Clamp(vSafe, minCap, cfg.CruiseSpeed);
            return LastTransitSpeedCap;
        }

        public double SafeBrakeAccel(WorkerBlocks b)
        {
            if (b.Controller == null) return 2.0;
            MyShipMass m = b.Controller.CalculateShipMass();
            double mass = m.PhysicalMass > 1.0 ? m.PhysicalMass : (m.TotalMass > 1.0 ? m.TotalMass : 1000.0);
            FlightMath.SumThrustAxes(b.Thrusters, b.Controller.WorldMatrix, b.AxisForce);

            double minF = double.MaxValue;
            for (int i = 0; i < 6; i++)
                if (b.AxisForce[i] > 1.0 && b.AxisForce[i] < minF) minF = b.AxisForce[i];
            if (minF == double.MaxValue) return 1.0;
            return FlightMath.Clamp(minF / mass, 0.5, 25.0);
        }

        public void FlyPointTo(
            WorkerBlocks b,
            Vector3D refPos,
            Vector3D targetPos,
            Vector3D targetVel,
            double maxSpeed,
            MatrixD alignRefMatrix,
            Vector3D desiredFwd,
            Vector3D desiredUp,
            bool matchRoll,
            double posGain,
            double velGain,
            double maxThrustPct = 1.0,
            double maxLinearAccel = 0.0)
        {
            if (b.Controller == null || b.Controller.Closed) return;
            if (!b.Controller.DampenersOverride) b.Controller.DampenersOverride = true;

            MyShipMass m = b.Controller.CalculateShipMass();
            double mass = m.PhysicalMass > 1.0 ? m.PhysicalMass : (m.TotalMass > 1.0 ? m.TotalMass : 1000.0);
            double brakeAccel = SafeBrakeAccel(b);
            if (maxThrustPct < 0.99) brakeAccel *= FlightMath.Clamp(maxThrustPct, 0.1, 1.0);
            if (maxLinearAccel > 0.1 && brakeAccel > maxLinearAccel) brakeAccel = maxLinearAccel;

            Vector3D curVel = b.Controller.GetShipVelocities().LinearVelocity;
            Vector3D grav = b.Controller.GetNaturalGravity();
            Vector3D desVel = FlightMath.ComputeApproachVelocity(refPos, targetPos, targetVel, maxSpeed, brakeAccel, posGain);

            FlightMath.ApplyVelocityControl(b.Thrusters, b.Controller.WorldMatrix, mass, curVel, desVel, grav, b.AxisForce, velGain, maxThrustPct, maxLinearAccel);
            LastAlignErrRad = FlightMath.ApplyGyroAlignment(b.Gyros, alignRefMatrix, desiredFwd, desiredUp, matchRoll, 2.2, 18.0, out LastFwdErrRad, out LastRollErrRad);
        }

        public void FlyVelocity(
            WorkerBlocks b,
            Vector3D desiredWorldVel,
            MatrixD alignRefMatrix,
            Vector3D desiredFwd,
            Vector3D desiredUp,
            bool matchRoll,
            double velGain,
            double maxThrustPct = 1.0,
            double maxLinearAccel = 0.0)
        {
            if (b.Controller == null || b.Controller.Closed) return;
            if (!b.Controller.DampenersOverride) b.Controller.DampenersOverride = true;

            MyShipMass m = b.Controller.CalculateShipMass();
            double mass = m.PhysicalMass > 1.0 ? m.PhysicalMass : (m.TotalMass > 1.0 ? m.TotalMass : 1000.0);
            FlightMath.SumThrustAxes(b.Thrusters, b.Controller.WorldMatrix, b.AxisForce);

            Vector3D curVel = b.Controller.GetShipVelocities().LinearVelocity;
            Vector3D grav = b.Controller.GetNaturalGravity();

            FlightMath.ApplyVelocityControl(b.Thrusters, b.Controller.WorldMatrix, mass, curVel, desiredWorldVel, grav, b.AxisForce, velGain, maxThrustPct, maxLinearAccel);
            LastAlignErrRad = FlightMath.ApplyGyroAlignment(b.Gyros, alignRefMatrix, desiredFwd, desiredUp, matchRoll, 2.2, 15.0, out LastFwdErrRad, out LastRollErrRad);
        }

        // Clears all linear thruster overrides while holding shaft orientation via gyros (used when wedged in shaft).
        public void HoldAlignmentOnly(
            WorkerBlocks b,
            MatrixD alignRefMatrix,
            Vector3D desiredFwd,
            Vector3D desiredUp)
        {
            if (b.Controller == null || b.Controller.Closed) return;
            SetDrills(b, false);
            FlightMath.ClearThrustOverrides(b.Thrusters);
            if (!b.Controller.DampenersOverride) b.Controller.DampenersOverride = true;
            LastAlignErrRad = FlightMath.ApplyGyroAlignment(b.Gyros, alignRefMatrix, desiredFwd, desiredUp, true, 2.0, 12.0, out LastFwdErrRad, out LastRollErrRad);
        }

        public void SetDrills(WorkerBlocks b, bool on, bool terrainClearing = false)
        {
            bool wantClear = on && terrainClearing;
            for (int i = 0; i < b.Drills.Count; i++)
            {
                IMyShipDrill d = b.Drills[i];
                if (d == null || d.Closed) continue;
                if (d.TerrainClearingMode != wantClear) d.TerrainClearingMode = wantClear;
                if (d.Enabled != on) d.Enabled = on;
            }
        }

        public void EnableStoneEjector(WorkerBlocks b, bool on)
        {
            for (int i = 0; i < b.StoneSorters.Count; i++)
            {
                IMyConveyorSorter s = b.StoneSorters[i];
                if (s != null && !s.Closed && s.Enabled != on) s.Enabled = on;
            }
            for (int i = 0; i < b.EjectConnectors.Count; i++)
            {
                IMyShipConnector c = b.EjectConnectors[i];
                if (c == null || c.Closed) continue;
                if (c.Enabled != on) c.Enabled = on;
                if (!on) continue;
                if (!c.ThrowOut) c.ThrowOut = true;
                if (!c.CollectAll) c.CollectAll = true;
            }
        }

        public void EnterDockedPowerMode(WorkerBlocks b)
        {
            SetDrills(b, false);
            EnableStoneEjector(b, false);
            FlightMath.ClearThrustOverrides(b.Thrusters);
            FlightMath.ClearGyroOverrides(b.Gyros);

            for (int i = 0; i < b.DockedToolBlocks.Count; i++)
            {
                IMyShipToolBase tool = b.DockedToolBlocks[i];
                if (tool != null && !tool.Closed && tool.Enabled)
                    tool.Enabled = false;
            }

            for (int i = 0; i < b.DockedOffBlocks.Count; i++)
            {
                IMyFunctionalBlock fb = b.DockedOffBlocks[i];
                if (fb != null && !fb.Closed && fb.Enabled)
                    fb.Enabled = false;
            }

            if (b.BackupBattery != null && !b.BackupBattery.Closed)
            {
                if (!b.BackupBattery.Enabled) b.BackupBattery.Enabled = true;
                if (b.BackupBattery.ChargeMode != ChargeMode.Auto)
                    b.BackupBattery.ChargeMode = ChargeMode.Auto;
            }

            for (int i = 0; i < b.Batteries.Count; i++)
            {
                IMyBatteryBlock bat = b.Batteries[i];
                if (bat != null && !bat.Closed && bat.ChargeMode != ChargeMode.Recharge)
                    bat.ChargeMode = ChargeMode.Recharge;
            }

            for (int i = 0; i < b.AllGasTanks.Count; i++)
            {
                IMyGasTank tank = b.AllGasTanks[i];
                if (tank != null && !tank.Closed && tank.IsFunctional && !tank.Stockpile)
                    tank.Stockpile = true;
            }
        }

        public void ExitDockedPowerMode(WorkerBlocks b)
        {
            if (b.BackupBattery != null && !b.BackupBattery.Closed)
            {
                if (!b.BackupBattery.Enabled) b.BackupBattery.Enabled = true;
                if (b.BackupBattery.ChargeMode != ChargeMode.Recharge)
                    b.BackupBattery.ChargeMode = ChargeMode.Recharge;
            }

            for (int i = 0; i < b.Batteries.Count; i++)
            {
                IMyBatteryBlock bat = b.Batteries[i];
                if (bat != null && !bat.Closed && bat.ChargeMode != ChargeMode.Auto)
                    bat.ChargeMode = ChargeMode.Auto;
            }

            for (int i = 0; i < b.AllGasTanks.Count; i++)
            {
                IMyGasTank tank = b.AllGasTanks[i];
                if (tank != null && !tank.Closed && tank.IsFunctional && tank.Stockpile)
                    tank.Stockpile = false;
            }

            // Always keep tools off on undock (mirrors Flight Systems)
            for (int i = 0; i < b.DockedToolBlocks.Count; i++)
            {
                IMyShipToolBase tool = b.DockedToolBlocks[i];
                if (tool != null && !tool.Closed && tool.Enabled)
                    tool.Enabled = false;
            }

            for (int i = 0; i < b.DockedOffBlocks.Count; i++)
            {
                IMyFunctionalBlock fb = b.DockedOffBlocks[i];
                if (fb != null && !fb.Closed && !fb.Enabled)
                    fb.Enabled = true;
            }

            for (int i = 0; i < b.Thrusters.Count; i++)
            {
                IMyThrust t = b.Thrusters[i];
                if (t != null && !t.Closed && !t.Enabled) t.Enabled = true;
            }
            for (int i = 0; i < b.Gyros.Count; i++)
            {
                IMyGyro g = b.Gyros[i];
                if (g != null && !g.Closed && !g.Enabled) g.Enabled = true;
            }
            FlightMath.ClearThrustOverrides(b.Thrusters);
            FlightMath.ClearGyroOverrides(b.Gyros);
        }

        public void StopAllMotion(WorkerBlocks b)
        {
            SetDrills(b, false);
            FlightMath.ClearThrustOverrides(b.Thrusters);
            FlightMath.ClearGyroOverrides(b.Gyros);
            if (b.Controller != null && !b.Controller.Closed && !b.Controller.DampenersOverride)
                b.Controller.DampenersOverride = true;
        }
    }
}
