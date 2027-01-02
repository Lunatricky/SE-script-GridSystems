# Phase 02 fix round 3 (addendum)

Draft by the analyst, 2027-01-02. Analysis only. Not committed.

## What the owner added

- The LEFT/DOWN/FORWARD overrides changed over time, and the other thrusters had no override. So this is live Dock Pilot steering, not stale overrides.
- Fighter (c) is an exact copy of the two that docked.
- (c) was assigned the rear connector at the top centre rear. The two that docked used the connectors on the left and right tips of the carrier's centre.
- Dock Pilot Echo stayed "To high approach 648-649 m" for 7+ minutes. Carrier stationary. Combat Drone said 591 m to the carrier.

## Save geometry (read-only copy of "OnTheLine 2 survival", saved 2027-01-02 03:50 local time)

Carrier "Assault Craft", grid 142308072971859437. Construct box, subgrids included, in the carrier's grid axes (X right, Y up, Z backward): size 150 x 30 x 70 m, half-extents 75 x 15 x 35 m.

Tagged connectors (name contains "drone dock"), all `LargeBlockStructural_PlatformConnector`, default orientation, so block Up = grid Up:

| Connector | Grid cell | Local position (m) | Relative to box centre | Captured axis in Dock Control storage |
|---|---|---|---|---|
| 80302556241525684 | -8, 18, 22 | -20, 45, 55 | -13.75, +1.25, -21.25 | Up |
| 104875879794474113 | -8, 18, 36 | -20, 45, 90 | -13.75, +1.25, +13.75 | Up (docked at save time) |
| 137129269501776679 | -29, 18, 29 | -72.5, 45, 72.5 | -66.25, +1.25, -3.75 | Up |

The third is near the -X end, about 66 m from the centre along the 150 m axis, and near the middle along Z. The first two share X and sit on opposite sides along Z. Which one the owner calls "rear" is not certain from the save. All three face grid Up, and all three have a captured frame with axis Up, so the axis is the same for all three.

Fighters: hull 11.5 x 3.5 x 13.5 m. Dock connector `SmallBlockInsetConnectorMedium` on the bottom, block Forward = Down. Remote control and cockpit have default orientation.

Computed high approach point (`Dock Pilot/Features/Beacon.cs:112-121`): connector dock point + Up × (extent to the top face + ConnFront + 25). For all three connectors the point is about 25 m above the top face (local Y about 83.75, top face Y 58.75), outside the box and outside the box padded by the fighter hull. A wrong axis (Forward, Backward or Down) still lands outside the box, 20-25 m beyond a face. None of these gives a 648 m offset.

Dock Control storage on this save has 16 ship lines for 5 fighters, with old Dock Pilot PB ids. That matches stale entries from earlier spawns or copies.

## Findings at `0fc8840`

1. **High approach point.** Built from the beacon connector pose and axis (`Dock Control/Features/Beacons.cs:44`, `Connectors.cs:140-148`). Axis comes from the captured dock frame, else the platform fallback Up (`Shared/DockAxes.cs:71-80`). The save shows the captured axis is Up and outward for every tagged connector. The point is outside the padded box. Not the cause.
2. **648 m.** It is the distance from the drone controller to that point (`Dock Pilot/Features/Approach.cs:245`, `:256`). With Combat Drone reporting 591 m to the carrier, a drone a few hundred metres out reads about 650 m to a point near the carrier. Not a sign of a huge offset.
3. **Detour.** The note "To high approach" means `isDetour` was false (`Approach.cs:256`), so the route around the box was not steering at those readings. A detour would say "Routing around mother".
4. **Command.** Transit flies the controller to the nav target (`Approach.cs:257`). `ComputeApproachVelocity` adds a speed toward the target (`Shared/FlightMath.cs:67`). No lane rule, corridor hold or zero speed along the axis exists in Dock Pilot transit. Without a sensor the transit speed is 10 m/s (`Dock Pilot/Features/Flight.cs:42`), which still closes.
5. **Corridor rules.** Dock Control corridor checks only decide whether to grant or keep clearance (`Dock Control/Features/Connectors.cs:61-72`, `:75-102`; `DockTraffic.cs:86-90`). (c) was cleared, so they were not holding it. Waiting spots sit off the face least aligned with any connector lane (`Dock Control/Features/Comms.cs:86-100`, `:116-124`). All lanes point Up, so spots go to a side face. They do not move (c)'s goal.
6. **Not explained by the code read.** With a fixed point outside the box and a command toward it, the distance should fall. A steady distance while moving means the point (c) was flying to was not fixed relative to the carrier, or the thrust did not follow the command. The changing LEFT/DOWN/FORWARD overrides show steering was active.

PR #15 head: hover computation, beacon pose and connector axis are unchanged. It adds the progress watchdog (`Approach.cs` TickProgress), which re-plans and then releases the booking, and it changes detour waypoint keeping (drops the `outClear` test). It does not change where the high approach point is.

## Ranked causes

1. The high approach point is wrong or moving for this connector. Not supported by the save: the point is outside, along Up, about 25 m above the top. Confirm in game.
2. Dock Pilot steering does not close the distance even though the point is valid. Possible if the controller used for thrust axes differs from the one assumed, but the remote control has default orientation. Not shown by code.
3. Detour loop. Unlikely, because the note was not "Routing around mother".
4. Corridor or waiting-spot conflict. Unlikely, because (c) was cleared and spots do not set its goal.

## Quick in-game read

- On (c), while it says "To high approach", note its GPS and the carrier GPS, and whether the distance falls over 30 s.
- Add a temporary Dock Pilot Echo line: high approach point as a GPS, the beacon axis, and the distance. If the point stays fixed and the distance does not fall, the steering is the cause. If the point moves, the beacon pose or axis is the cause.
- Check which tagged connector (c) was cleared to, by connector EntityId, and compare with the table above.

## Required changes

1. Keep the progress watchdog from PR #15. It stops an endless orbit whatever the cause.
2. Add a Dock Pilot Echo line while approaching: the high approach point offset from the carrier centre, and the beacon axis. Remove it or gate it behind a Custom Data flag after the cause is found.
3. If the in-game read shows the point is wrong, fix the axis or pose. Do not change the hover formula before that.
4. Geometry tests, pure geometry, for top, rear, left tip, right tip and inward-facing connectors:
   - the high approach point is outside the box padded by the fighter hull;
   - it lies along the connector's outward normal;
   - the straight line from a point outside the padded box on that side to the high approach point does not enter the padded box;
   - a simulated approach from 650 m, stepping toward the point at the transit speed, reaches within 6 m.
   Use the carrier box 150 x 30 x 70 m and the connector positions from the table.

## Constraints

- Branch `fix/combat-drone-recall-docking`. Do not commit, push or open a PR unless asked.
- Do not edit files compiled into AMSW, AMSM or Flight Systems (D-13).
- Scripts under 100,000 characters. C# 6. No personal names in repo files.
- No new LCD or menu.

## Fold into fix round 2?

The debug line and the geometry tests are small and touch Dock Pilot and tests only. They can fold into fix round 2 on the same branch. A change to the hover point should wait for the in-game read.

## Report back

- Dev reports file:line, test names and results, and sizes.
- Tester runs the geometry tests and the in-game read above.
