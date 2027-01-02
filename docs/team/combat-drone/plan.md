# Plan

Project: Combat Drone launch-to-slot hull path (Grid Systems). Draft by the analyst, 2027-01-02. Lives at `docs/team/combat-drone/` once agreed. Not committed.

## Vision

From the liaison, corrected by the user after the first in-game test:

- Setup: carrier with TargetControl + Dock Control and 5 exposed connectors; 5 fighters with Dock Pilot + Combat Drone. `call`, and all 5 docked fine. Then `launch`.
- One fighter was on a 5x5 platform connector on the carrier's right side, the connector facing inward toward the carrier. It rose to gain distance (undock looked fine), hovered a bit as if waiting for the others to clear, then accelerated at max speed toward its escort slot and slammed into the carrier's rear. It went over the top-right and round toward the rear, where its slot was.
- Required:
  1. The path from the undock/hover point to the escort slot routes around the mother's box, padded by the drone's hull, in whichever script owns that leg.
  2. No max-speed runs near the mother: cap the speed inside a safety zone (padded box + margin) until the drone is clear.
  3. A sensor (or camera) is optional. Routing must work from geometry alone. If anything still needs a sensor, the script says so in its Echo instead of flying blind.
- Earlier docking-approach report (a fighter flying into the hull on approach) is not what happened. Docking approach routing is a secondary check only.

## Root cause (code read at `0fc8840`, `refactor/consolidate-system-scripts`)

Launch sequence:
1. Dock Control `launch`: waits while the connector's corridor is busy (`Dock Control/Features/Launch.cs:57`), captures the docked frame from the two connector positions (`:61`, `Connectors.cs:125-137`), turns Dock Pilot on and runs `launch` (`:60`, `:74`).
2. Dock Pilot `BeginUndock` (`Dock Pilot/Features/Launch.cs:33-52`): captures its own dock frame (`:39`, `Approach.cs:369-385`, axis from drone connector toward mother connector), sets the back-out axis to the opposite (`:43`), and sets the back-out distance to the mother box extent along that axis + hull ahead of the connector + HoverClearance (`:47`).
3. `TickLaunch` (`:198-234`): backs straight out at 3.5-6.5 m/s (`:226-231`). When within 2 m of the back-out point, or after 60 s, it hands back (`:233`).
4. `HandBack("launched")` (`Dock Pilot/Features/Handoff.cs:9-21`): stops all motion (`:11`), turns Combat Drone on (`:14`), runs `launched <Dock Control PB id>` (`:16`, `:29`), then turns itself off.
5. Combat Drone `Command` (`Combat Drone/Domain/State.cs:47-54`) binds to the carrier if needed and clears recall. `HandoffCommand` (`DockHandoff.cs:45`) gives control back. `_handed` is already false because the PB was off while docked.
6. `Mission` (`UseCases/EscortMission.cs:35-90`): until the first MSTA arrives after the restart, `_hasM` is false (`Comms.cs:21`). If a last-known carrier position was saved, it enters "To last known" and flies to `_lastKnown + slot * PatrolDist` at `SpeedLimit` (default 100 m/s) (`:47-54`). Otherwise it brakes and waits, unbound (`:40-46`). After MSTA it patrols to the slot at `PatrolSpeed` (default 40 m/s) (`:94-101`).
7. `FlyTo` (`Combat Drone/Features/Flight.cs:35-54`) detours only around known rocks (`:38`, `LookAhead.cs:100-120`). Nothing checks the carrier. The camera look-ahead treats a hit on the carrier grid as clear (`LookAhead.cs:78`). The carrier radius `_mRad` from MSTA is stored (`Comms.cs:91`) and never read.

Ranked causes:
1. **Main cause: Combat Drone owns the leg from the launch hover point to the escort slot and flies it straight, with no mother-box check.** Evidence: `Flight.cs:35-54`, `LookAhead.cs:78`, `EscortMission.cs:51-53` and `:94`. From a hover point above the right-side connector, a straight line to a slot at the rear passes over the top-right and clips the rear hull, which matches the observed path.
2. **Speed: the first leg after hand-back can run at `SpeedLimit` (100 m/s) in "To last known"** (`EscortMission.cs:53`), because `_hasM` is false after Combat Drone was off while docked. That fits "accelerated at max speed". If MSTA arrived first, the leg ran at `PatrolSpeed` (40 m/s). Either way nothing caps speed near the mother. The hover before the run fits the hand-back stop (`Handoff.cs:11`) plus the wait for the first MSTA, or Dock Pilot holding for another ship in its back-out path (`Launch.cs:217-224`).
3. **Missing data: MSTA carries only the box centre and a bounding radius** (`Dock Control/Features/Escorts.cs:84-91`, `Shared/EscortProtocol.cs:13-14`). Combat Drone has no oriented box to route around, so Dock Control must send the box axes and half-extents.
4. **Inward-facing connector: not a cause of the crash, but it shapes the start.** The undock axis comes from the vector between the two connectors while docked (`Approach.cs:374-376`, `Connectors.cs:128-131`), not from the block's facing, so an inward-facing platform connector still backs out away from the mother. The user's "rose up, undock looked fine" agrees. It does put the hover point close beside the hull on that side, so the straight leg to a rear slot crosses the hull. If the frame was not captured, the guess for platform/pad/deck/flat connectors is Up (`Shared/DockAxes.cs:71-80`), which could be wrong; worth a check, not the main fix.
5. **Sensor: not a cause.** Combat Drone uses no sensor. Its cameras ignore the carrier (`LookAhead.cs:78`) and do nothing without cameras (`:40`, `:93`). Dock Pilot's sensor path hold and transit avoidance do nothing without a sensor (`Dock Pilot/Features/Approach.cs:329`, `Avoidance.cs:27`) and ignore the mother grid even with one (`Approach.cs:347`, `Avoidance.cs:40`). Dock Pilot's route around the mother is geometry from the beacon box (`Approach.cs:404-419`).

Secondary check (docking approach, lower priority): Dock Pilot routes approach, transit and waiting through `RouteAroundMother` (`Approach.cs:24`, `:61`, `:242`). Gaps to check in game later: the tight tier shrinks padding to hull + 2 m when the drone or goal is inside the outer box (`:410-418`); the route starts at the controller, padded by half-sizes (`Beacon.cs:105`); `TryDirectDock` checks the box only beyond hover + 5 m and with no margin (`Beacon.cs:97-98`); final descent does no box check (`Approach.cs:110-158`).

## Scope

- In:
  - Combat Drone: route from the current position to the escort slot (patrol, and "To last known") around the mother's padded box; speed cap near the mother; hold and Echo when no box is known; Echo for missing camera/sensor.
  - Dock Control: append the mother box axes and half-extents to MSTA.
  - Dock Pilot: only if needed for the launch leg. Default: no change, because it already backs out along the connector axis to outside the box + HoverClearance and then hands back. Change it only if the in-game test shows the hand-back point is not clear of the padded box (for example an inward-facing connector whose back-out ends beside the hull).
  - Offline geometry tests for the new route helper, in `tests/GridSystems.GameTests` (needs `VRageMath`).
  - Logic docs: SE-Policies `projects/grid-systems/logic/combat-drone.md` and `dock-control.md` (and `dock-pilot.md` if Dock Pilot changes).
- Out:
  - Docking-approach routing changes (secondary check; separate later phase only if the in-game test shows a problem).
  - AMSW/AMSM and any change to `Shared/FlightMath.cs`, `Shared/GridGeom.cs`, `Shared/AmsProtocol.cs`, `Shared/RepeatIgcSender.cs`, `Shared/SeatHold.cs`.
  - Protocol version bump. New MSTA fields are appended; old readers accept longer messages (`Shared/FleetMsg.cs:16-17`).

## Constraints

- Each deployed script stays under 100,000 characters. Last recorded at `1a88cc2`: Dock Pilot 42,363, Dock Control 23,703, Combat Drone 27,033. The stamp (`71853ef`) added one `Echo` line. Report current sizes from `tests/run-size-report.ps1`.
- AMSW, AMSM and Flight Systems deployed output stays byte-identical (D-13). Do not edit shared code they compile unless the before/after hashes match.
- New git branch off `refactor/consolidate-system-scripts`, suggested name `fix/combat-drone-slot-route`. Grok Build cloud agents do the coding. Commit, push and PR only when the user asks.
- No personal names or usernames in repo files. Paths use `C:\Users\[UserName]\...`.
- C# 6, no `System.Globalization`. Delete replaced code in the same change.

## Phases

| # | Goal | Done when |
|---|---|---|
| 01 | Launch-to-slot route around the mother. Dock Control appends the mother OBB (forward, up, half-extents) to MSTA. Combat Drone routes patrol and "To last known" legs around the mother box padded by the drone hull + margin, caps speed inside the safety zone until clear, stops look-ahead from treating a carrier hit dead ahead as clear (except on a planned route around the box), holds and reports in Echo when no box is known. Offline geometry tests. | Brief `phase-01-brief.md` acceptance criteria pass; tester report clean; in-game checklist passes, including no sensors and the inward-facing connector. |
| 02 | Recall docking stalls: Dock Control registry keyed by a stable id, updated in place, lost entries removed; display suffix for identical names; bookings released when the drone is lost or stops progressing; sharing only when a waiting drone needs fuel; Combat Drone yields fully to Dock Pilot while docking; Dock Pilot approach progress watchdog that re-plans and then gives the booking back. See "Phase 02" below. | Brief `phase-02-brief.md` acceptance criteria pass; tester report clean; in-game checklist passes (5 drones / 3 connectors, identical names, recall/relaunch cycles, expiry, sharing only when fuel is low, no endless orbit). |
| 03 | Wrap-up: big-picture check, logic docs, lessons, liaison vision check. Also decide whether the secondary docking-approach check needs its own fix phase. | Docs updated, status Done, liaison confirms. |

## Deferred to the TargetControl hub phase (not this project)

- Drone panel on a mother LCD (owner-approved vision, 2027-01-02). It shows one line per drone with its name, state (docked/launching/patrol/engaging/refuel/returning/lost), fuel %, ammo %, and assigned connector or slot, plus a header with the counts per state. It belongs in the TargetControl combined-arms hub when carrier control merges in. Do not add it to Dock Control now. Use the same or a similar layout as the AMSM sprite LCD, not a new text format: reuse AMSM's sprite layout and drawing approach, with shared code where it makes sense, and adapt the rows to the drone fields. Follow the LCD and menu consistency policy (scripts/lcd.md, scripts/menu.md): minimal setup and a tagged surface. (Owner update 2027-01-02.) Final layout is NOT locked: AMSW's LCD and menu get improved first, and the improved AMS style becomes the reference.

## Test plan (tester)

Offline:
- CI `logic-tests` green, including the updated MSTA format tests (`EscMsg.MotherFields`).
- New geometry tests: far-side slot from a right-side hover point; slot behind the rear; start inside the padded box; straight line already clear (no detour); route legs never enter the padded box; speed cap inside the safety zone and released outside; no box known -> hold.
- Size report: Combat Drone, Dock Control, Dock Pilot under 100,000. D-13 hashes for AMSW, AMSM, Flight Systems unchanged.

In-game checklist (one setup: the carrier and 5 fighters from the first test):
1. Launch the fighter from the inward-facing 5x5 platform connector on the right side, with its slot on the far side or rear. Pass: backs out, then goes around the padded box to the slot; never touches the hull; speed near the mother stays at the cap.
2. Launch all 5 together. Pass: all reach their slots without touching the carrier or each other.
3. Fighters with no sensors (and no cameras if possible). Pass: same routes as with sensors; Echo says look-ahead is off but routing uses the carrier box.
4. Different drone sizes (small fighter and a larger drone). Pass: clearance grows with the drone hull.
5. Secondary: dock all 5 again, including far-side connectors. Record any hull contact for a later phase.
6. Report Echo of Combat Drone and Dock Pilot during the run, and the speed seen near the mother.

## Risks

- MSTA change: format tests pin `MotherFields` = 17 (`tests/GridSystems.LogicTests/EscMsgTests.cs:23`, `tests/GridSystems.GameTests/EscMsgFormatTests.cs`). Update them in the same phase.
- Mixed versions: a new Dock Control with an old Combat Drone is fine (extra fields ignored). A new Combat Drone with an old Dock Control gets no box: it must hold near the mother and say so, not fly blind.
- Routing around a box can oscillate between sides. Keep the chosen side until the leg is clear (sticky waypoint, as AMSW does).
- Size: Combat Drone has about 73,000 characters spare; still report.
- Speed cap could make launches slow. Keep the cap only inside the safety zone.
- Docked fighters and subgrids are not in the mother box (connector docks are not followed, `Shared/GridGeom.cs:26`). A route around the box can still pass close to a ship docked on the carrier. Note it; not in this phase unless seen.

## Decisions (analyst, reversible)

- Combat Drone owns the fix, because it flies the leg after hand-back. Dock Pilot ends at the back-out point.
- Send the oriented box in MSTA rather than using the bounding radius, because the vision asks for the mother's box and a sphere is much larger than a long carrier.
- Append fields without a version bump, so mixed versions keep working.
- Pad by the drone's bounding radius + margin for the route, as the brief asks; per-axis padding is acceptable if the route point is the drone hull centre.
- Offline geometry tests go in phase 01, since the in-game pass has now happened (D-12 no longer defers them).

## Open questions

For the user, each with a recommendation:
1. Speed seen: was the run at about 100 m/s ("To last known") or about 40 m/s (Patrol)? Recommendation: treat both the same; cap near the mother either way. The Combat Drone Echo state during the run answers it.
2. Did the fighter have forward cameras? Recommendation: assume none; routing must not use cameras.
3. Near-mother speed cap value. Recommendation: 10 m/s relative to the mother inside the safety zone (Dock Pilot uses 10 m/s without a sensor and 3.5 m/s inside the box).
4. Safety zone margin beyond the padded box. Recommendation: 20 m.

## Phase 02: recall docking stalls (added 2027-01-02)

### What the owner saw

5 fighters, all named "Assault Craft Fighter", recalled to a carrier with 3 tagged connectors. Only 2 docked. The 3rd connector never got its drone, and 3 fighters kept hovering around the mother.

- Dock Control Echo: "Connectors: 3 (free 0)". 18 drone entries: 13 "Idle", 2 "Docked (launch queued)", "Waiting (spot 2)", "Approaching (cleared)", "Waiting (spot 1)". 3 lines "* ... Docking fuel 100% ammo 0%". "Sharing: Launch: 2 ship(s)".
- Dock Pilot Echoes on the hovering fighters: (a) Waiting, "Clearing mother hull", waiting spot 1; (b) Waiting in spot 2; (c) Approaching, "To high approach 648 m", cleared. 7 minutes later (c) still said "To high approach 649 m". (c) was moving, orbiting the stationary carrier, and never converged.

### Findings (code at `0fc8840`)

1. **Registry.** Dock Control keys ships by the sending PB's IGC address, which is the Dock Pilot PB id (`Dock Control/Domain/Ships.cs:9`, `:38-49`; `Dock Control/Features/Comms.cs:45`, `:59`). Entries are updated in place for the same PB id. A new entry appears for every new Dock Pilot PB id: a rebuilt, pasted or replaced PB, or a re-created fighter. Bound entries are saved to Storage (`Ships.cs:51-66`) and loaded again (`:68-89`), so they survive recompiles and reloads. Expiry never removes a bound entry: `Expire` removes only unbound offers after 10 s, and a silent flying ship is only set to Idle with its clearance released (`UseCases/DockTraffic.cs:61-75`). So old PB ids pile up as "Idle". 18 entries for 5 drones means 13 stale entries from earlier PB ids. The Echo shows the grid name only (`Features/Status.cs:22`), so identical names cannot be told apart. The 3 "*" lines are the escort registry, keyed by the Combat Drone PB id (`Features/Escorts.cs:33-37`), dropped after ShipTimeoutSec of silence (`:72`). Docked drones have Combat Drone off, so only the 3 hovering fighters report. Their intent "Docking" means Combat Drone had handed control to Dock Pilot (`Combat Drone/UseCases/EscortMission.cs:25`).
2. **3rd connector booked.** A connector is not free if it is connected, or if another entry is cleared or launching on it (`Features/Connectors.cs:51-56`, `:117-121`). With 2 docked and (c) "Approaching (cleared)", free = 0. The booking is held by (c) itself, which keeps sending status, so it never times out (`DockTraffic.cs:25`). Stale Idle entries do not hold bookings, because Idle is not cleared. A cleared drone loses clearance only if its connector is gone or busy, or another ship sits in the corridor (`DockTraffic.cs:86-90`). Nothing releases a booking because the drone makes no progress.
3. **Why (c) orbits.** (c) is in transit, flying the controller to the nav target (`Dock Pilot/Features/Approach.cs:232-258`). The note "To high approach" means the route around the mother was not detouring on that tick (`:256`). Avoidance and path hold would replace the note (`:247-253`), so they were not active. The hover point is connector + axis × (box extent along the axis + hull ahead of the connector + HoverClearance) (`Features/Beacon.cs:112-121`). It is normally a few tens of metres outside the hull. 648 m is the distance from the drone to that point (`Approach.cs:245`), not the hover distance. Holding about 650 m for 7 minutes means (c) circles at roughly that radius and never closes in. Transit ends only within 6 m of the hover point (`:258`). There is no progress check and no timeout for a cleared approach. Dock Pilot's request timeout only fires when nothing is heard (`UseCases/DockRun.cs:59-63`), and grants and beacons keep arriving.
   - Two-controller conflict, checked first. Both PBs run during docking: Combat Drone stays enabled and hands to Dock Pilot (`Combat Drone/Features/DockHandoff.cs:35-43`); Dock Pilot turns Combat Drone off only once docked (`Dock Pilot/Features/Handoff.cs:34`). Recall (`call`) only sets the escort recall flag in MSTA (`Dock Control/Features/Escorts.cs:55-62`); Combat Drone reads it (`Combat Drone/Features/Comms.cs:96`) and calls `GoDock` (`EscortMission.cs:39`), which turns the AI flight block off, releases its own overrides and hands over (`Combat Drone/Domain/State.cs:61-68`). Recall does not turn Combat Drone off.
     - While `_handed` is true, Combat Drone does not fly (`EscortMission.cs:25`). The 3 "*" lines said "Docking", which is that state, so at that reading Combat Drone had yielded.
     - `_handed` is not saved (`Combat Drone/Domain/State.cs:25-28`, `DockHandoff.cs:19`). After a Combat Drone restart while recall is still set, the next MSTA sets `_recall` and `GoDock` runs again, so it yields again. The retry `TryRun("dock")` does not restart an active Dock Pilot (`Dock Pilot/UseCases/DockRun.cs:21`), which is harmless.
     - Real gap: `GoDock` releases overrides only if Combat Drone's own `_ovr` is set (`Combat Drone/Features/Flight.cs:13-19`). After a restart `_ovr` is false, so overrides Combat Drone wrote before the restart stay until Dock Pilot overwrites those thrusters. Dock Pilot's velocity control writes the thrusters it commands; a thruster it does not command keeps its old override. That can add a steady sideways push, which with a pull toward the hover point can settle into a circle. Not proven.
     - Other gap: if Combat Drone restarts and recall is no longer set (for example after a `patrol` command, `State.cs:55`), it patrols to its slot (`EscortMission.cs:88-102`) while Dock Pilot approaches. Both write the same thrusters and gyros.
     - Watchdog: if Dock Pilot goes quiet for 10 s, Combat Drone takes back and turns Dock Pilot off (`DockHandoff.cs:51-55`, `:61-64`). Dock Pilot was still updating its note (648 to 649), so it was running and the watchdog had not taken over.
   - Avoidance pushing sideways: transit avoidance needs a working sensor (`Dock Pilot/Features/Avoidance.cs:27`) and sets its own note (`Approach.cs:247-251`). Path hold sets "Path blocked" (`:185`, called at `:253`). Mother dodge sets "Dodge mother" (`:290`) and needs the mother closing faster than 3 m/s (`:273-275`), which a stationary carrier does not do. None of these notes was shown, so they were not steering (c) at those readings.
   - Distance shown: "To high approach N m" is the distance from the drone's controller to the high approach point (`Approach.cs:239`, `:245`, `:256`), not from the connector and not the hover offset. The hover point itself is connector + axis × (box extent along the axis + hull ahead of the connector + 25 m) (`Beacon.cs:112-121`), normally tens of metres from the hull. So about 650 m means (c) stayed about 650 m from a point near the carrier. Nothing in Dock Pilot holds a fixed standoff: transit flies toward the nav target (`Approach.cs:257`, `Shared/FlightMath.cs:67` adds a velocity toward the target) and ends transit only within 6 m (`:258`). A steady radius while moving means something keeps a sideways velocity, or the commanded motion is overwritten.
   - Routing fighting the goal: less likely for (c), because the note shows no detour. It is more likely for (a), "Clearing mother hull", which is the waiting-spot detour (`Approach.cs:24`, `:39`). A detour stays active while the line to the goal is blocked (`:419-433`), and a kept waypoint is dropped and re-picked when a leg is blocked (`:451-457`).
   - Moving frame: deprioritised, the carrier was stationary.
   - Tolerance: 6 m at transit speed is reachable; not a likely cause of a 650 m orbit.
4. **Sharing.** `TickShare` launches a docked ship when any docking ship has waited uncleared for more than 5 s and no connector is free (`Features/Launch.cs:88-97`). It picks the docked ship with the highest fill, the lower of battery and hydrogen, at or above ReadyPct 95 (`:98-105`, `:110-124`). It never checks whether the waiting drone needs fuel. The waiting drones were at 100% fuel. `CmdLaunch` matches by name part (`:33`, `Shared/Mini.cs:16`), so with identical names it marks every docked ship with that name: "Launch: 2 ship(s)". Both show "Docked (launch queued)".

Ranked causes:
1. (c) holds the 3rd connector while orbiting, and nothing detects the lack of progress or releases the booking (`DockTraffic.cs:86-90`, `Approach.cs:258`).
2. The orbit itself is not pinned to one line. Dock Pilot was commanding flight toward the hover point (`Approach.cs:257`) and showed no detour, avoidance, dodge or path-hold note. The remaining code paths are a second writer of the thrusters: Combat Drone flying because it is not handed, or leftover overrides that `ReleaseFlight` does not clear after a Combat Drone restart (`Combat Drone/Features/Flight.cs:13-19`). The "Docking" escort intent argues Combat Drone had yielded, so this needs Combat Drone's Echo and the thruster overrides on (c). Whatever the cause, nothing stops an approach that never converges.
3. Registry growth: bound entries are never removed (`DockTraffic.cs:62-75`, `Ships.cs:51-66`). Display has no id suffix (`Status.cs:22`).
4. Sharing ignores the waiting drone's fuel (`Launch.cs:88-97`) and launches every docked ship with the same name (`Launch.cs:33`).

### Required behaviour (owner vision)

- Dock Control keys drones by a stable id (grid EntityId, or the Dock Pilot PB id while it stays the same block), updates entries in place, and removes lost entries after a timeout.
- Identical names get a short id suffix on display.
- Sharing starts only when a waiting drone actually needs fuel (or ammo). Otherwise, on recall, every connector is filled and extras hold at their waiting spots with no launch churn.
- A booked connector is never blocked by a stale entry. Bookings expire or are released when their drone is lost.
- The approach must converge. If there is no progress toward the goal for N seconds (recommended default 20 s, configurable), re-plan. If that fails, give the booking back to Dock Control and say so in Echo. Never circle indefinitely.
- While Dock Pilot is docking, Combat Drone must not fly, including after a Combat Drone restart.

### Branch and overlap with phase 01

- Phase 02 branches from `fix/combat-drone-slot-route` (phase 01), or from `refactor/consolidate-system-scripts` after phase 01 merges.
- Overlap: phase 01 touches `Dock Control/Features/Escorts.cs` and `Shared/EscortProtocol.cs` (MSTA box fields), and Combat Drone flight and look-ahead. Phase 02 touches Dock Control `Ships.cs`, `Status.cs`, `Comms.cs`, `DockTraffic.cs`, `Launch.cs`, `Settings.cs`; Dock Pilot approach and hand-off; Combat Drone hand-off and state. `Escorts.cs` overlaps if escort entries are merged with ship entries or fuel is read from them. `EscortProtocol.cs` overlaps only if ESTA gains a field. Keep phase 02 changes in those files minimal and rebase on phase 01.

### Phase 02 test plan (tester)

In game, one setup: carrier with 3 tagged connectors, 5 fighters with identical names.
1. Recall all 5. Pass: 3 dock, 2 hold at waiting spots. Dock Control lists 5 drone entries, each with an id suffix. No launch of docked drones while the waiting ones are fuelled.
2. Repeat recall/relaunch cycles 3 times, including recompiling the drone PBs. Pass: entry count stays at the number of live drones.
3. Destroy a waiting or approaching drone, or fly it out of range. Pass: its entry disappears after the timeout and its booking is released.
4. Make one waiting drone low on fuel. Pass: sharing launches one charged docked drone, and only one even with identical names.
5. Force or observe an approach that does not converge. Pass: after about 20 s without progress Dock Pilot re-plans; if still stuck it releases the booking, Echo says so, and another waiting drone gets the connector.
6. Recompile Combat Drone while a drone is docking. Pass: Combat Drone does not fly; Dock Pilot keeps control.
7. Watch (a)-style waiting detours. Pass: no endless "Clearing mother hull".

## Backlog

- Sharing: fuel-only now; consider ammo later (owner decision 2027-01-02).
- Phase 02 fix round 2: override ownership on Dock Pilot takeover and hand-back (draft `phase-02-fix2-brief.md`).
