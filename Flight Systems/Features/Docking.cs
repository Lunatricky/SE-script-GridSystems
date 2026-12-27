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
        private void DockToggle(GridContext gc, bool isDocked, bool anyConnected = false)
        {
            gc.SetBlocks(!isDocked, out isDockMode);
            gc.StockpileTanks(isDocked);
            if (anyConnected)
                gc.ChargeBatteries();
            else if (isDocked && GearDocking())
                gc.GearDockBatteries();
            else
                gc.AutoBatteries();
        }

        void OnDock()
        {
            if (dockPend > 0 || dockWarning && dockLow != null)
                return;
            if (isDockMode)
            {
                dockLow = LowReserve();
                if (dockLow == null)
                    ManualExitDock();
                else
                    ArmDockWarning();
                return;
            }

            if (rp == 0 && TryAutoDock())
                return;

            if (dockPressCount > 0 && ticksSinceDockPress <= 120)
                dockPressCount++;
            else
                dockPressCount = 1;
            ticksSinceDockPress = 0;

            if (dockPressCount >= 3)
            {
                ManualEnterDock();
                return;
            }

            ArmDockWarning();
        }

        void OnDockConfirm()
        {
            if (!dockWarning)
                return;
            if (dockLow != null)
                ManualExitDock();
            else if (!isDockMode)
                ManualEnterDock();
        }

        // Main batteries (backup excluded) and hydrogen against the low-fuel land threshold.
        string LowReserve()
        {
            double bc = 0, bf = 0, hc = 0, hf = 0, min = ic.MinimumAcceptedFuel;
            foreach (var b in gc.Batteries)
            {
                if (Hlp.D(b))
                    continue;
                bc += b.MaxStoredPower;
                bf += b.CurrentStoredPower;
            }
            foreach (var t in gc.H2Tanks)
            {
                if (Hlp.D(t))
                    continue;
                hc += t.Capacity;
                hf += t.Capacity * t.FilledRatio;
            }
            bool pw = bc > 0 && 100 * bf / bc < min, fl = hc > 0 && 100 * hf / hc < min;
            return pw && fl ? "Low power and fuel" : pw ? "Low power" : fl ? "Low fuel" : null;
        }

        // Connect and lock the tagged dock blocks. True when the dock command has taken over.
        bool TryAutoDock()
        {
            if (!ic.AllowDockMode || GridIsStatic())
                return false;
            if (TriggerConnectors(true) | DockGears(true))
            {
                dockPend = 5;
                return true;
            }
            if (!(ConnectorSafeToDock() || GearDocking()))
                return false;
            ManualEnterDock(false);
            return true;
        }

        void RestoreAutoLock()
        {
            foreach (var g in gc.Gears)
                if (!Hlp.D(g) && autoLockRestore.Contains(g.EntityId) && g.LockMode != LandingGearMode.Unlocked)
                    return;
            foreach (var g in gc.Gears)
                if (!Hlp.D(g) && autoLockRestore.Contains(g.EntityId) && !g.AutoLock)
                    g.AutoLock = true;
            autoLockRestore.Clear();
        }

        void ArmDockWarning()
        {
            dockWarning = true;
            dockWarningTicks = 0;
            dockWarningRow = 1;
            menuHud.ArmC();
            HoldDockSeats();
            DrawDockWarning();
        }

        void CancelDockWarning()
        {
            if (!dockWarning)
                return;
            ClearDockWarning();
            DrawFlightLcds();
        }

        void ClearDockWarning()
        {
            dockWarning = false;
            dockLow = null;
            dockWarningTicks = 0;
            dockWarningRow = 1;
            ReleaseDockSeats();
        }

        void HoldDockSeats()
        {
            if (dockSeatsHeld || gc.Cockpits.Count <= 1 || !CockpitOccupied())
                return;
            pi.HoldSeat(gc.Controllers);
            dockSeatsHeld = true;
        }

        void ReleaseDockSeats()
        {
            if (!dockSeatsHeld)
                return;
            dockSeatsHeld = false;
            // Menu or a key close still owns the seat. Resetting here would thrust up.
            if (menuToggle || menuSeatHold)
                return;
            if (ControlHeld())
            {
                BeginSeatHold();
                return;
            }
            pi.ResetControllers(gc.Controllers);
        }

        // latch false: the dock command found a real hold, so a hand disconnect still exits through the auto check.
        void ManualEnterDock(bool latch = true)
        {
            dockPressCount = 0;
            ticksSinceDockPress = 0;
            ClearDockWarning();
            dockLatch = latch;
            autoDockSuppress = false;
            suppressSawUnsafe = false;
            anyConnected = gc.IsAnyConnectorConnected();
            if (!latch && ConnectorSafeToDock())
                connectorSafePasses = 2;
            isDocked = true;
            AbortShipContext(gc);
            DockToggle(gc, true, anyConnected);
            lastDockMode = isDockMode;
            DrawFlightLcds();
        }

        void ManualExitDock()
        {
            dockPressCount = 0;
            ticksSinceDockPress = 0;
            ClearDockWarning();
            dockLatch = false;
            autoDockSuppress = true;
            // Same hold as the 50-tick check. A gear that is still locked must not count as already clear.
            suppressSawUnsafe = !(ConnectorSafeToDock() || GearDocking());
            isDocked = false;
            releaseDock = true;
            AbortShipContext(gc);
            DockToggle(gc, false);
            lastDockMode = isDockMode;
            DrawFlightLcds();
        }

        void HandleDockWarningInput()
        {
            if (menuIsLocked || !CockpitOccupied())
                return;

            // The only seat still flies. Leave W, S, Space, and Q on the thrusters.
            if (gc.Cockpits.Count <= 1)
                return;

            pi.OcupiedController(gc.Controllers);
            HoldDockSeats();
            // C leaves the warning (cancel), same as Q, whether or not the menu is open.
            menuHud.NoteSpace(pi);
            if (menuHud.CLeave || pi.Q())
            {
                LockInput();
                CancelDockWarning();
                return;
            }

            if (pi.W())
            {
                dockWarningRow = 1;
                LockInput();
            }
            else if (pi.S())
            {
                dockWarningRow = 2;
                LockInput();
            }

            if (gc.Cockpits.Count > 1 && pi.Space())
            {
                LockInput();
                if (dockWarningRow == 2)
                    CancelDockWarning();
                else
                    OnDockConfirm();
            }
        }


        IMyShipController OccupiedSeat()
        {
            for (int i = 0; i < gc.Controllers.Count; i++)
            {
                var seat = gc.Controllers[i];
                if (!Hlp.D(seat) && seat.IsUnderControl)
                    return seat;
            }
            return null;
        }

        bool PlayerInSeat() { return OccupiedSeat() != null; }

        bool PlayerInCockpit()
        {
            for (int i = 0; i < gc.Cockpits.Count; i++)
            {
                var seat = gc.Cockpits[i];
                if (!Hlp.D(seat) && seat.IsUnderControl)
                    return true;
            }
            return false;
        }

        void CloseMenuIfSeatEmpty()
        {
            if (!menuToggle || PlayerInSeat())
                return;
            menuHud.ReleaseScreenMarker();
            menuToggle = false;
            menuSeatHold = false;
            seatHoldKeys = 0;
            pi.ResetControllers(gc.Controllers);
            gc.ReleaseBorrowed();
            SaveSnaps();
            gc.ReloadLCDs();
        }

        bool CockpitOccupied()
        {
            for (int i = 0; i < gc.Controllers.Count; i++)
            {
                var seat = gc.Controllers[i];
                if (!Hlp.D(seat) && seat.IsUnderControl)
                    return true;
            }
            return false;
        }

        void DrawDockWarning()
        {
            Sprites.BindFlight(null, null, null, false, null, null, null);

            bool one = gc.Cockpits.Count <= 1, dock = dockLow == null;
            hudStack1.Clear();
            hudStack2.Clear();
            DockWarningLines(hudStack1);
            if (one && dock)
                AddDockPressCount(hudStack1);
            hudStack1.DrawTo(gc.Lcds1);
            hudStack1.DrawTo(gc.Lcds2);

            menuStack.Clear();
            DockWarningLines(menuStack);
            if (one)
            {
                if (dock)
                    AddDockPressCount(menuStack);
            }
            else
            {
                menuStack.Add("Confirm", WarningRowColor(1), Color.White);
                menuStack.Add("Cancel", WarningRowColor(2), Color.White);
            }
            menuStack.DrawTo(gc.LcdsMenu);
        }

        void DockWarningLines(Sprites s)
        {
            if (dockLow == null)
            {
                s.Add("DOCK UNSAFE", Color.DarkRed, Color.White);
                s.Add("Thrusters and tools will turn off");
                s.Add("No safe connector");
            }
            else
            {
                s.Add("UNDOCK WARNING", Color.DarkRed, Color.White);
                s.Add(dockLow);
            }
            s.Add("Send dock confirm");
            if (dockLow != null)
                s.Add("or dock cancel");
        }

        void AddDockPressCount(Sprites stack)
        {
            stack.Add("Press dock 3 times");
            // Read on every draw. A saved "1/3" would stay up after the second press.
            // Literals stay intact after MDK minify.
            if (dockPressCount >= 2)
                stack.Add("2/3");
            else
                stack.Add("1/3");
        }

        Color WarningRowColor(int row)
        {
            if (dockWarningRow == row)
                return Color.DarkOrange;
            return ic.SpriteBackgroundColor;
        }
        string gearLockNote;

        // Previous tag is still the Restore value. The reload writes Restore once after gears and connectors.
        void SyncDockConnectors()
        {
            if (gc == null || gc.GridTS == null || ic == null)
                return;

            string current = ic.DockTriggerTag ?? "", pad = ic.LandingPadTag ?? "";;

            FillConnectorGroup(dockTriggerConnectors, ic.DockTriggerGroup);
            FillConnectorGroup(landingPadConnectors, ic.LandingPadGroup);
            gc.GetSameConstructBlocks(constructConnectors, "");

            for (int i = 0; i < constructConnectors.Count; i++)
            {
                var connector = constructConnectors[i];
                if (Hlp.D(connector))
                    continue;
                StaticConnectorStamp.StripLegacyLines(connector);
            }

            WriteOwnConnectorStatic();
        }

        // Group ids only. Custom data is read later, and only when a list changed.
        void SyncDockGroupsIfChanged()
        {
            if (gc == null || gc.GridTS == null || ic == null)
                return;

            FillGearGroup(dockTriggerGroup, ic.DockTriggerGroup);
            FillConnectorGroup(dockTriggerConnectors, ic.DockTriggerGroup);
            FillConnectorGroup(landingPadConnectors, ic.LandingPadGroup);
            CopyBlockIds(sampleTriggerGearIds, dockTriggerGroup);
            CopyBlockIds(sampleTriggerConnectorIds, dockTriggerConnectors);
            CopyBlockIds(samplePadConnectorIds, landingPadConnectors);

            if (SameIds(lastTriggerGearIds, sampleTriggerGearIds)
                && SameIds(lastTriggerConnectorIds, sampleTriggerConnectorIds)
                && SameIds(lastPadConnectorIds, samplePadConnectorIds))
                return;

            SyncDockConnectors();
            RememberSyncedGroupIds();
        }

        void RememberSyncedGroupIds()
        {
            CopyBlockIds(lastTriggerGearIds, dockTriggerGroup);
            CopyBlockIds(lastTriggerConnectorIds, dockTriggerConnectors);
            CopyBlockIds(lastPadConnectorIds, landingPadConnectors);
        }

        void FillGearGroup(List<IMyLandingGear> dest, string groupName)
        {
            dest.Clear();
            if (Hlp.E(groupName) || gc.GridTS == null)
                return;
            var group = gc.GridTS.GetBlockGroupWithName(groupName);
            if (group == null)
                return;
            group.GetBlocksOfType(dest);
        }

        static void CopyBlockIds<T>(List<long> dest, List<T> blocks) where T : class, IMyTerminalBlock
        {
            dest.Clear();
            for (int i = 0; i < blocks.Count; i++)
            {
                T block = blocks[i];
                if (Hlp.D(block))
                    continue;
                dest.Add(block.EntityId);
            }
        }

        static bool SameIds(List<long> last, List<long> current)
        {
            if (last.Count != current.Count)
                return false;
            for (int i = 0; i < current.Count; i++)
            {
                var id = current[i];
                var found = false;
                for (int j = 0; j < last.Count; j++)
                {
                    if (last[j] == id)
                    {
                        found = true;
                        break;
                    }
                }
                if (!found)
                    return false;
            }
            return true;
        }

        void FillConnectorGroup(List<IMyShipConnector> dest, string groupName)
        {
            dest.Clear();
            if (Hlp.E(groupName))
                return;
            var group = gc.GridTS.GetBlockGroupWithName(groupName);
            if (group == null)
                return;
            group.GetBlocksOfType(dest);
        }

        static bool ConnectorInList(List<IMyShipConnector> list, long entityId)
        {
            for (int i = 0; i < list.Count; i++)
            {
                var member = list[i];
                if (!Hlp.D(member) && member.EntityId == entityId)
                    return true;
            }
            return false;
        }

        // Own grid only. A rotor or hinge arm is not this grid, so it keeps whatever the player wrote.
        void WriteOwnConnectorStatic()
        {
            if (gc.Me == null || Hlp.D(gc.Me.CubeGrid))
                return;

            var on = gc.Me.CubeGrid.IsStatic;
            gc.GetSameConstructBlocks(ownGridConnectors, "", true);
            for (int i = 0; i < ownGridConnectors.Count; i++)
            {
                var connector = ownGridConnectors[i];
                if (Hlp.D(connector))
                    continue;
                StaticConnectorStamp.WriteStatic(connector, on);
            }
        }

        bool GridIsStatic()
        {
            return gc != null && gc.Me != null && !Hlp.D(gc.Me.CubeGrid) && gc.Me.CubeGrid.IsStatic;
        }

        bool GearIgnored(IMyLandingGear gear)
        {
            var tag = ic.IgnoreTag;
            if (Hlp.E(tag))
                return false;
            if (gear.CustomName != null && Hlp.Has(gear.CustomName, tag))
                return true;
            var data = gear.CustomData;
            return data != null && Hlp.Has(data, tag);
        }

        // A locked gear counts when it is in the Dock trigger group, or it is not in that group and still has the tag.
        // A static grid does not auto-dock from its own gears.
        bool GearDocking()
        {
            if (ic == null || !ic.AllowDockMode || gc == null || GridIsStatic())
                return false;

            FillGearGroup(dockTriggerGroup, ic.DockTriggerGroup);
            for (int i = 0; i < gc.Gears.Count; i++)
            {
                var gear = gc.Gears[i];
                if (!Hlp.D(gear) && gear.IsLocked && IsDockGear(gear))
                    return true;
            }
            return false;
        }

        // Tagged dock gear: in the Dock trigger group, or carrying the tag line. Fill dockTriggerGroup first.
        bool IsDockGear(IMyLandingGear gear)
        {
            var line = ic.DockTriggerTag ?? "";
            return !Hlp.D(gear) && !GearIgnored(gear)
                && (GearInTriggerGroup(gear.EntityId) || line.Length > 0 && StaticConnectorStamp.HasExactLine(gear.CustomData, line));
        }

        // Lock every ReadyToLock dock gear, or unlock every locked one. Unlock turns AutoLock off or it would grab again.
        bool DockGears(bool on)
        {
            bool done = false;
            FillGearGroup(dockTriggerGroup, ic.DockTriggerGroup);
            for (int i = 0; i < gc.Gears.Count; i++)
            {
                var g = gc.Gears[i];
                if (!IsDockGear(g))
                    continue;
                if (on)
                {
                    if (g.LockMode != LandingGearMode.ReadyToLock)
                        continue;
                    g.Lock();
                }
                else
                {
                    if (!g.IsLocked)
                        continue;
                    if (g.AutoLock)
                    {
                        g.AutoLock = false;
                        autoLockRestore.Add(g.EntityId);
                    }
                    g.Unlock();
                }
                done = true;
            }
            return done;
        }

        bool GearInTriggerGroup(long entityId)
        {
            for (int g = 0; g < dockTriggerGroup.Count; g++)
            {
                var member = dockTriggerGroup[g];
                if (!Hlp.D(member) && member.EntityId == entityId)
                    return true;
            }
            return false;
        }

        long gpsDockId;

        // Save the connector we just docked to as a GPS. Fires once per new connection.
        void SaveDockGps()
        {
            IMyShipConnector other = null;
            foreach (var c in gc.Connectors)
                if (!Hlp.D(c) && c.Status == MyShipConnectorStatus.Connected && c.OtherConnector != null)
                    other = c.OtherConnector;
            var id = other == null ? 0 : other.EntityId;
            if (id == gpsDockId)
                return;
            gpsDockId = id;
            if (other == null || !other.CubeGrid.IsStatic)
                return;
            var n = other.CustomName;
            var i = n.IndexOf("connector", StringComparison.OrdinalIgnoreCase);
            if (i >= 0)
                n = n.Remove(i, 9);
            n = n.Trim();
            if (n.Length == 0 || !char.IsLetter(n[0]))
                n = other.CubeGrid.CustomName;
            ic.AddGps(other.GetPosition(), n.Replace(':', ' '));
        }

        // Own connector is a trigger by group or by tag. A pad group wins over the trigger group.
        // The other connector is a pad by its group, its tag, or Static=true.
        bool ConnectorSafeToDock()
        {
            if (gc == null || ic == null)
                return false;

            string trigger = ic.DockTriggerTag ?? "", pad = ic.LandingPadTag ?? "";
            FillConnectorGroup(dockTriggerConnectors, ic.DockTriggerGroup);
            FillConnectorGroup(landingPadConnectors, ic.LandingPadGroup);
            for (int i = 0; i < gc.Connectors.Count; i++)
            {
                var connector = gc.Connectors[i];
                if (Hlp.D(connector))
                    continue;
                if (connector.Status != MyShipConnectorStatus.Connected)
                    continue;
                if (ConnectorIsTrigger(connector, trigger, pad))
                    return true;

                var other = connector.OtherConnector;
                if (Hlp.D(other))
                    continue;
                if (ConnectorIsPad(other, pad))
                    return true;
            }
            return false;
        }

        bool ConnectorIsTrigger(IMyShipConnector connector, string trigger, string pad)
        {
            var inPad = ConnectorInList(landingPadConnectors, connector.EntityId);
            var inTrigger = ConnectorInList(dockTriggerConnectors, connector.EntityId);
            if (inPad)
                return false;
            if (inTrigger)
                return true;
            if (pad.Length > 0 && StaticConnectorStamp.HasExactLine(connector.CustomData, pad))
                return false;
            return trigger.Length > 0 && StaticConnectorStamp.HasExactLine(connector.CustomData, trigger);
        }

        bool ConnectorIsPad(IMyShipConnector connector, string pad)
        {
            if (ConnectorInList(landingPadConnectors, connector.EntityId))
                return true;
            var data = connector.CustomData;
            if (pad.Length > 0 && StaticConnectorStamp.HasExactLine(data, pad))
                return true;
            return StaticConnectorStamp.ReadsStatic(data);
        }

        void HandleLockGear(GridContext gc)
        {
            var agl = DescentAgl(gc);
            if (lockEntryAgl < 0)
            {
                lockEntryAgl = agl;
                stillTicks = 0;
            }

            // Only go back to Drop if we clearly climbed away.
            if (!GearHolding(gc) && agl > lockEntryAgl + 2.0 * gc.GridHeight)
            {
                lockEntryAgl = -1;
                stillTicks = 0;
                command.Param.AutoLandState = AutoLandState.Drop;
                return;
            }

            TriggerConnectors(true);
            if (TryLock(gc))
            {
                SettleLanded(gc, null);
                return;
            }

            // Asking for -2 m/s but not moving: sitting on something without a lock.
            if (OnGround(gc, SurfaceLeft(gc, agl), -2))
                SettleLanded(gc, "Landed - gear not locked");
        }

        // End the land and save fuel: dampeners off, overrides cleared, thrusters stay on.
        void SettleLanded(GridContext gc, string note)
        {
            lockEntryAgl = -1;
            stillTicks = 0;
            AbortShipContext(gc);
            if (gc.Controller != null)
                gc.Controller.DampenersOverride = false;
            gearLockNote = note;
        }

        // Connect every Connectable trigger connector, or disconnect every connected one. True when it sent any.
        bool TriggerConnectors(bool connect)
        {
            if (gc == null || ic == null)
                return false;
            bool done = false;
            string trigger = ic.DockTriggerTag ?? "", pad = ic.LandingPadTag ?? "";
            FillConnectorGroup(dockTriggerConnectors, ic.DockTriggerGroup);
            FillConnectorGroup(landingPadConnectors, ic.LandingPadGroup);
            for (int i = 0; i < gc.Connectors.Count; i++)
            {
                var connector = gc.Connectors[i];
                if (Hlp.D(connector))
                    continue;
                if (!ConnectorIsTrigger(connector, trigger, pad))
                    continue;
                if (connect && connector.Status == MyShipConnectorStatus.Connectable)
                    connector.Connect();
                else if (!connect && connector.Status == MyShipConnectorStatus.Connected)
                    connector.Disconnect();
                else
                    continue;
                done = true;
            }
            return done;
        }

        bool GearHolding(GridContext gc)
        {
            for (int i = 0; i < gc.Gears.Count; i++)
            {
                var g = gc.Gears[i];
                if (Hlp.D(g))
                    continue;
                if (g.IsLocked || g.LockMode == LandingGearMode.ReadyToLock)
                    return true;
            }
            return false;
        }

        bool TryLock(GridContext gc)
        {
            GravityAlignedOverride(gc);

            if (gc.Gears.Count == 0)
            {
                // No gear to grab. Dampeners only — do not keep the -2 descent.
                if (gc.Controller != null)
                    gc.Controller.DampenersOverride = true;
                gearLockNote = "No landing gear";
                return false;
            }

            gearLockNote = null;
            // Dampeners stay off so they don't fight the -2 m/s descent and leave us hovering.
            if (gc.Controller != null)
                gc.Controller.DampenersOverride = false;
            VectorHelper.MatchVerticalSpeed(gc, pc, -2, true);

            var grabbed = false;
            for (int i = 0; i < gc.Gears.Count; i++)
            {
                var g = gc.Gears[i];
                if (Hlp.D(g))
                    continue;

                g.Enabled = true;
                g.AutoLock = true;
                if (g.LockMode == LandingGearMode.ReadyToLock)
                    g.Lock();
                if (g.IsLocked)
                    grabbed = true;
            }

            return grabbed;
        }
    }
}
