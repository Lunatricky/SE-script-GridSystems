# Phase brief

Draft by the analyst, 2027-01-02. Dev works only from this file once it is agreed. Not committed.

## Phase

- Number: 01
- Name: Launch-to-slot route around the mother (Combat Drone + Dock Control MSTA)

## Goal

After launch, the leg from the undock/hover point to the escort slot must go around the mother's box, padded by the drone's hull, and must not run at high speed near the mother. Today Combat Drone flies that leg straight (`Combat Drone/Features/Flight.cs:35-54`). In the first in-game test a fighter launched from an inward-facing platform connector on the carrier's right side went over the top-right and hit the carrier's rear on the way to its slot.

## Inputs

- Repo `Lunatricky/SE-script-GridSystems`, base `refactor/consolidate-system-scripts` (`0fc8840` or later). New branch `fix/combat-drone-slot-route`.
- Plan: `docs/team/combat-drone/plan.md` (draft `/workspace/sso57/plan.md`).
- Code:
  - `Combat Drone/Features/Flight.cs:35-54` `FlyTo`; `:58-70` `SlotDir`.
  - `Combat Drone/UseCases/EscortMission.cs:47-54` "To last known" at `SpeedLimit`; `:92-102` `Patrol` at `PatrolSpeed`.
  - `Combat Drone/Features/Comms.cs:86-100` MSTA read; `:91` `_mRad` stored, never used; `:21` `_hasM`.
  - `Combat Drone/Features/LookAhead.cs:78` carrier hit counted as clear; `:100-120` `RockDetour`.
  - `Combat Drone/Domain/State.cs:47-54` `launched` hand-back; `Combat Drone/Features/DockHandoff.cs:45`.
  - `Combat Drone/Features/StatusEcho.cs:26` "No forward camera: look-ahead off".
  - `Dock Control/Features/Escorts.cs:70-94` MSTA send; `:84-91` fields. `Dock Control/Features/Connectors.cs:157-169` `MotherBox` (`_boxC`, `_boxH`, `_wm`).
  - `Shared/EscortProtocol.cs:13-16` MSTA layout, `MotherFields = 17`.
  - `Shared/FlightMath.cs:294-357` `IsInsideBox`, `SegmentHitsBox`; `:364-488` `ComputeBoxAvoidWaypoint`. Already compiled into Combat Drone. Read only; do not edit.
  - `Dock Pilot/Features/Launch.cs:33-52`, `:198-234`; `Dock Pilot/Features/Handoff.cs:9-21`. Read only unless the launch back-out point is shown not to be clear.
- Tests: `tests/GridSystems.LogicTests/EscMsgTests.cs:23`, `tests/GridSystems.GameTests/EscMsgFormatTests.cs:56-79`, `tests/run-size-report.ps1`, `tests/size-baseline.txt`.

## Required behaviour

1. **MSTA carries the mother box.** Dock Control appends to MSTA, after field 16: box forward (3), box up (3), box half-extents (3) = `_wm.Forward`, `_wm.Up`, `_boxH` from `MotherBox()`. Keep `MotherFields = 17` as the minimum accepted length, or add a separate constant for the new length. Update the format tests. Do not bump the protocol version.
2. **Route around the padded box.** Combat Drone builds the padded box: mother OBB half-extents expanded by the drone's bounding radius (half diagonal of its hull box) + `HullMargin` (new Custom Data key, default 5 m). For every leg to an escort slot (Patrol and "To last known"):
   - If the straight segment from the drone to the slot does not intersect the padded box, fly straight.
   - Otherwise route via waypoints outside the padded box (face or corner points, using `ComputeBoxAvoidWaypoint` or an equivalent), chaining legs until the straight leg to the slot is clear. Every flown leg must stay outside the padded box.
   - Keep the chosen side until the leg to the slot is clear, so the drone does not flip sides.
   - Rock detours stay, applied after the mother route.
3. **Speed cap near the mother.** Inside the safety zone (padded box expanded by `MotherSafeMargin`, default 20 m), cap speed relative to the mother at `MotherSafeSpeed` (default 10 m/s, confirmed by the owner). Release the cap once outside the zone and the straight leg to the slot is clear. This applies to both "To last known" (today `SpeedLimit`, 100) and Patrol (`PatrolSpeed`, 40).
4. **No box known: do not fly blind.** If no MSTA with the box fields has arrived (for example right after launch, or an older Dock Control), and the drone is within the mother's bounding radius + drone radius + `MotherSafeMargin` of the carrier (use `_mRad` if known, else the last known position), hold position and show `Waiting for carrier box` in Echo. Far from the mother, fly as today.
5. **Sensors and cameras optional.** Routing and the speed cap use only MSTA geometry. No sensor or camera is required. Keep `No forward camera: look-ahead off`, and add that mother routing uses the carrier box. If any part ends up needing a sensor or camera, Echo must say so.
6. **Look-ahead must not call the carrier clear.** Today `LookAhead.cs:78` counts a camera hit on the mother as clear. Change it so that a hit on the mother dead ahead along the current leg is reported as blocked (and routes or brakes), unless the drone is flying a planned waypoint route around the padded mother box. Only then may the mother hit be ignored. The fighters in the test had 4 forward cameras ("Look-ahead: 4 cam"), so this mattered in the run.
7. **Launch leg.** Dock Pilot is unchanged unless you find that its hand-back point can be inside the padded box. If so, report it; do not change Dock Pilot in this phase without the analyst's OK.

## Constraints

- Touch only `Combat Drone/`, `Dock Control/Features/Escorts.cs`, `Shared/EscortProtocol.cs` (compiled by Combat Drone, Dock Control and Dock Pilot only), `tests/`, and the logic docs named in the plan.
- Do not edit `Shared/FlightMath.cs`, `Shared/GridGeom.cs` or any file compiled into AMSW, AMSM or Flight Systems. Their deployed output must stay byte-identical (D-13).
- Each deployed script under 100,000 characters. Report sizes before and after.
- C# 6. No `System.Globalization`. No per-tick allocations beyond what exists. Small diffs, no style reformatting.
- Do not commit, push or open a PR unless asked.
- No personal names or usernames in repo files; use `C:\Users\[UserName]`.

## Acceptance criteria

- [ ] MSTA from Dock Control carries the mother box forward, up and half-extents; Combat Drone reads them when present.
- [ ] From a hover point above a right-side connector to a slot at the rear or far side, the planned path goes around the padded box; no leg enters it.
- [ ] Straight legs that miss the padded box are unchanged.
- [ ] Speed relative to the mother is at most `MotherSafeSpeed` inside the safety zone, including right after launch in "To last known".
- [ ] With no box known and the drone near the mother, Combat Drone holds and Echo shows `Waiting for carrier box`.
- [ ] With cameras, a mother hit dead ahead on a straight leg is reported as blocked, not clear. It is ignored only while flying a planned route around the padded box.
- [ ] With no sensor and no camera, routing and the cap work the same; Echo says look-ahead is off and mother routing uses the carrier box.
- [ ] Offline geometry tests cover the cases in the plan's test plan and fail on the old straight-line behaviour.
- [ ] CI `logic-tests` green. MSTA format tests updated.
- [ ] Sizes reported for Combat Drone, Dock Control, Dock Pilot; all under 100,000.
- [ ] D-13: AMSW, AMSM, Flight Systems hashes unchanged (diff touches no file they compile, or hashes match).
- [ ] Logic docs updated: `combat-drone.md`, `dock-control.md`.

## Rules to follow

- SE-Policies `universal/` (safety-and-privacy, communication, work-style), `roles/dev.md`, `teams.md`.
- `categories/coding/`: workflow, git, testing, definition-of-done, logic-docs.
- `categories/coding/domains/space-engineers/`: common-rules, testing, and `scripts/` (language, layout, performance, workflow, settled).

## Report back

- Dev writes `docs/team/combat-drone/phase-01-dev-report.md` on the branch: what changed, with file:line; the MSTA layout; route and cap rules as built; test names and results; sizes before and after; D-13 proof; anything unclear.
- The tester writes `docs/team/combat-drone/phase-01-test-report.md` from `templates/test-report.md`: offline checks first, then the in-game checklist in the plan (inward-facing right-side connector with slot at the rear, all 5 launching together, no sensors, different drone sizes, secondary docking check).
