# Phase 02 Dev report

Phase: 02 — Recall docking stalls (Dock Control registry, bookings, sharing; Dock Pilot approach progress; Combat Drone yield).
Branch: `fix/combat-drone-recall-docking`
Base: `fix/combat-drone-slot-route` at `73288a6` (PR #14 still open)
PR: https://github.com/Lunatricky/SE-script-GridSystems/pull/15
Final code head: `4bd523350c86f3f29d1032ca7b1c4721e8e14658`

This phase is not marked done. The tester writes `phase-02-test-report.md`. No LCD and no menu were added.

CI on the final code head (green):
- push: https://github.com/Lunatricky/SE-script-GridSystems/actions/runs/53228056664
- pull_request: https://github.com/Lunatricky/SE-script-GridSystems/actions/runs/53228067729

This report is the last commit and is pushed with `[skip ci]`, so those runs are the final-head runs for all code.

## What changed

- `Dock Control/Domain/Ships.cs:9`, `:50-76`: registry keyed by grid EntityId. A new Dock Pilot PB on a known grid updates that entry and records the new PB id.
- `Dock Control/Domain/Registry.cs`: game-free merge, expiry, suffix, stuck-booking and sharing rules.
- `Dock Control/Features/Comms.cs:45`, `:59`, `:78-80`: DREQ/DSTA merge by grid. DREL `B` is "gave booking back".
- `Dock Control/UseCases/DockTraffic.cs:58`, `:71-76`, `:92-127`: docked entry removed when the grid is no longer connected; bound non-docked entries expire after `EntryExpireSec`; stuck clearance released after `ClearanceProgressSec`; give-back waits one grant cycle.
- `Dock Control/Features/Launch.cs:88-147`: sharing only when a waiting ship needs fuel; `LaunchOne` launches one connector, not a name match. `CmdLaunch` still launches every name match.
- `Dock Control/Features/Status.cs:22`, `:36-50`: duplicate names get `#` plus the last 4 grid digits, including escort `*` lines.
- `Dock Control/Domain/Settings.cs`: `EntryExpireSec` 120, `ClearanceProgressSec` 60, `FuelPct` 10.
- `Dock Control/Features/Escorts.cs:33-46`: escort lookup by grid for fuel; a new Combat Drone PB on a known grid updates that escort. MSTA layout unchanged.
- `Dock Pilot/Features/Progress.cs` and `Approach.cs:23`, `:62`, `:248`, `:456-457`, `:472-516`: progress watchdog; detour keeps the waypoint while the leg to it is clear.
- `Dock Pilot/Domain/Settings.cs`: `NoProgressSec` 20.
- `Combat Drone/Features/MotherRead.cs`: MSTA parse used by `Comms.cs:97-114`.
- `Combat Drone/Domain/State.cs:24-46`, `:64`: persist `H|1` while handed; `GoDock` clears all overrides.
- `Combat Drone/Features/DockHandoff.cs:40-67`: clear all overrides at hand-over; yield after restart from Storage or from a docking heartbeat.
- `Combat Drone/Features/Flight.cs:21-29`: `ClearAllOverrides`.
- `Combat Drone/UseCases/EscortMission.cs:57`: To last known passes `_mVel`.
- `Combat Drone/Features/StatusEcho.cs:16`: `Dock Pilot flies` / `Combat Drone flies`.
- Tests: `tests/GridSystems.LogicTests/DockRulesTests.cs`, `tests/GridSystems.GameTests/MotherReadTests.cs`, tighter `SlotRouteTests`.
- Logic docs: `combat-drone.md`, `dock-control.md`, `dock-pilot.md`.

`Shared/FlightMath.cs`, `Shared/GridGeom.cs` and files compiled into AMSW, AMSM or Flight Systems were not edited. `Shared/DockProtocol.cs` was not edited; DREL `B` is a new value on the existing reason field. Old Dock Control treats any non-`D` release as Idle.

## Registry key and expiry

- Key: grid EntityId from DREQ `[3]` and DSTA `[11]`. PB id is kept for replies.
- Unbound offers still drop after 10 s.
- Bound, not docked, silent for `EntryExpireSec` (default 120 s): entry removed, booking gone with it.
- Docked, not launching, grid no longer on our connectors: entry removed.
- Storage still saves bound ships. Load merges by grid.

## Booking release rules

A booking is released when:
1. the ship is lost (expiry or undocked-and-gone),
2. DREL `B` arrives,
3. a cleared ship has not got 5 m closer to its connector for `ClearanceProgressSec` (default 60 s) while still sending status.

After 2 or 3, that ship waits one grant cycle (`DeferGrant`) so two ships do not swap forever. The connector then goes to the next waiting ship.

## Sharing rule

Sharing runs only when at least one waiting (uncleared, docking) ship has escort fuel below `FuelPct` (default 10) on the same grid. If the escort is not reporting, that waiter is not treated as needing fuel (DSTA has no fuel field; none was added). Ammo is not used. Sharing launches one docked ship via `LaunchOne`. The `launch` command with a name part still launches every docked match, which is the existing command behaviour.

## Progress rule and defaults

- Goal: waiting spot, high approach point in transit, hover point on approach.
- Progress: distance drops by at least 5 m, or the goal is within 6 m.
- `NoProgressSec` default 20 s, Custom Data `Docking/NoProgressSec`.
- First timeout: clear kept detour waypoint and tier, Echo `No progress: re-planning`.
- Second timeout, cleared: stop, DREL `B`, Echo `No progress: booking released`, ask again.
- Second timeout, waiting: Echo `No progress to spot`, ask again, hold.
- Geometry only. No sensor.

## Hand-over override clearing

`ClearAllOverrides` writes every thruster override to 0 and turns every gyro override off, even when `_ovr` is false. Called from `GoDock` and from `HandoffCommand("dock")`, and once after a restart while handed. Storage `H|1` keeps the yield across a Combat Drone restart. If that flag is missing, an enabled Dock Pilot whose heartbeat state is Request through Final also yields.

## Carry-over

- T1: `Old_straight_line_*` now call `NextWaypoint` and assert the waypoint is not the slot.
- T2: sticky-side test asserts `detour2` unconditionally, and searches for a case where a fresh choice picks the other side while the kept side is held.
- T3: `Receiver_17_field_MSTA_sets_hasBox_false` and `Receiver_26_field_MSTA_sets_hasBox_and_box_values` feed split MSTA lines through `MotherRead.Read`, which `Comms.OnMsg` calls.
- B4: To last known uses `_mVel`. After a reload `_mVel` is Zero, so the cap is world speed until MSTA arrives.
- B5: 250 m unknown-radius hold is documented in `combat-drone.md`.

## Tests

Game-free, CI job `test`, head `4bd5233`: `net48` 89/89, `net8.0` 89/89. Local Linux `net8.0`: 89/89.

Game tests, CI job `game-tests`: GridSystems.GameTests 63 tests, 62 passed, 1 skipped (existing `ScriptIniRuleTests.R3_ForeignByteForByte`). AMSW 93 passed + 4 skipped. AMSM 71 passed + 4 skipped.

New or tightened facts, all passed:

- `Same_grid_is_one_entry`
- `Bound_not_docked_expires_after_entry_timeout`
- `Docked_entry_removed_when_grid_is_not_connected`
- `Duplicate_names_get_last_four_grid_digits`
- `Stuck_booking_releases_when_not_closer`
- `Sharing_only_when_waiting_drone_needs_fuel`
- `Progress_needs_five_metres_or_goal_reached`
- `Receiver_17_field_MSTA_sets_hasBox_false`
- `Receiver_26_field_MSTA_sets_hasBox_and_box_values`
- `Old_straight_line_from_right_hover_to_rear_slot_hits_padded_box`
- `Old_straight_line_from_right_hover_to_far_slot_hits_padded_box`
- `Sticky_side_is_kept_until_straight_leg_is_clear`

## Sizes (CI windows-latest MDK2 pack)

Before: phase 01 head sizes, Combat Drone 31456, Dock Control 23776, Dock Pilot 42397.
After, run https://github.com/Lunatricky/SE-script-GridSystems/actions/runs/53228056664
Same counts on the pull_request run 53228067729.

| Script | Before | After | Headroom after | Status |
| --- | ---: | ---: | ---: | --- |
| Combat Drone | 31456 | 32619 | 67381 | OK |
| Dock Control | 23776 | 26407 | 73593 | OK |
| Dock Pilot | 42397 | 43196 | 56804 | OK |

All under 100,000.

## D-13

Proof (a): the diff touches no file compiled into AMSW, AMSM or Flight Systems.
Proof (b), same CI size runs: AMSW `MATCH`, AMSM `MATCH`, Flight Systems `MATCH` against `tests/size-baseline.txt`. Mutation checks: changed character DIFFERENT, added GS line MATCH.

## LCD and menu

This phase adds no LCD and no menu. Echo text only.

## Unclear / notes

- Sharing fuel comes from escort ESTA of the same grid. If that escort is silent, the waiter is not treated as needing fuel. Confirm, or add a fuel field to DSTA in a later phase.
- Stuck-booking "closer" uses a 5 m drop, matching the Dock Pilot progress step, so connector jitter does not keep resetting the timer.
- Dock Pilot `_tick` counts Update1 runs while docking, so `NoProgressSec * 60` is about that many seconds while the PB is active.
- `launch` with a name part still launches every match. Sharing does not.
- T3 calls `MotherRead.Read`, which is the parse `Comms.OnMsg` uses. It does not construct a full Combat Drone `Program`.
- In-game checklist is for the tester.

## Fix round 1

Tester report: `docs/team/combat-drone/phase-02-test-report.md` (commit `1bc8c25`). Code head after the fixes: `a71ba1e18a03bd77710d2858590e940621bdaa23`. This phase is still not marked done.

CI on the new final code head (green):
- push: https://github.com/Lunatricky/SE-script-GridSystems/actions/runs/53231984889
- pull_request: https://github.com/Lunatricky/SE-script-GridSystems/actions/runs/53231988923

This report update is the last commit and is pushed with `[skip ci]`.

### Fixes

1. Medium, reload expiry. `Dock Control/Domain/Ships.cs:123` sets `Seen = DockRules.LoadedSeen(_tick)` (`Registry.cs:28-31`). A restored bound entry keeps the EntryExpireSec window.
2. T3. `Combat Drone/Features/MotherRecv.cs` is the receive step `Comms.OnMsg` calls (`Comms.cs:102`). Tests feed 17- and 26-field lines through `MotherRecv.TryReceive` and check `_hasBox`.
3. Goal-reached. `Progress_needs_five_metres_or_goal_reached` now asserts `Progressed(6, 8)`, which fails if `dist <= ReachM` is removed (`Progress.cs:12`).
4. Guards. `GetShipMsg` uses `DockRules.PickMerge` (`Ships.cs:68`). `TickShare` uses `ShareBlockedByLaunch` (`Launch.cs:95`). `TickProgress` uses `DockWatch.Next` (`Approach.cs:490`). `State.cs` saves and loads `H|1` through `HandStore`.
5. Suffix. `Registry.cs:49-72`. Start at 4 digits and add one digit until the suffix is unique among current entries. Names without `#` use ` #`. Names that already contain `#` use ` /`, so a second `#` is never added. Example: `Fighter #1 /4821`.
6. `combat-drone.md` Storage line now lists `H|1`.

### New tests

- `Loaded_bound_entry_survives_until_entry_expire`
- `Registry_merge_prefers_grid_over_pb`
- `Sharing_blocks_while_a_launch_is_pending`
- `Suffix_grows_until_unique_and_hash_names_use_slash`
- `Watchdog_replans_before_release`
- `Hand_flag_round_trips_in_storage`
- `Progress_needs_five_metres_or_goal_reached` tightened
- `Receiver_17_field_MSTA_sets_hasBox_false` and `Receiver_26_field_MSTA_sets_hasBox_and_box_values` now call `MotherRecv.TryReceive`

### Mutation results (scratch copy, not committed)

| Mutation | Test | Result |
|---|---|---|
| `LoadedSeen` returns -99999 | `Loaded_bound_entry_survives_until_entry_expire` | Failed (good) |
| remove `dist <= ReachM` | `Progress_needs_five_metres_or_goal_reached` | Failed (good) |
| `PickMerge` returns the PB index | `Registry_merge_prefers_grid_over_pb` | Failed (good) |
| `ShareBlockedByLaunch` returns false | `Sharing_blocks_while_a_launch_is_pending` | Failed (good) |
| `DockWatch.Next` always releases | `Watchdog_replans_before_release` | Failed (good) |
| `LoadHand` never sees `H\|1` | `Hand_flag_round_trips_in_storage` | Failed (good) |
| `SuffixSep` always ` #` | `Suffix_grows_until_unique_and_hash_names_use_slash` | Failed (good) |

After restoring the scratch copy, game-free tests passed 95/95.

### Test counts on `a71ba1e`

- Game-free: `net48` 95/95, `net8.0` 95/95, 0 skipped. Local Linux `net8.0`: 95/95.
- GameTests: 62 passed, 1 skipped, 63 total. Skip is the existing `ScriptIniRuleTests.R3_ForeignByteForByte`.
- AMSW: 93 passed, 4 skipped, 97 total.
- AMSM: 71 passed, 4 skipped, 75 total.

### Sizes (CI windows-latest MDK2 pack)

Before: phase 02 head `4bd5233`, Combat Drone 32619, Dock Control 26407, Dock Pilot 43196.
After: run 53231984889. Same counts on 53231988923.

| Script | Before | After | Headroom after | Status |
| --- | ---: | ---: | ---: | --- |
| Combat Drone | 32619 | 33201 | 66799 | OK |
| Dock Control | 26407 | 27031 | 72969 | OK |
| Dock Pilot | 43196 | 43338 | 56662 | OK |

### D-13

AMSW MATCH, AMSM MATCH, Flight Systems MATCH. No protected Shared file was edited.

## Fix round 2

Brief: `docs/team/combat-drone/phase-02-fix2-brief.md` (commit `2d3c19f`). Code head: `be792e0920c5084c0bb9ad3adb7e191ceafcf803`. This phase is still not marked done.

CI on the final code head (green):
- push: https://github.com/Lunatricky/SE-script-GridSystems/actions/runs/53244612973
- pull_request: https://github.com/Lunatricky/SE-script-GridSystems/actions/runs/53244616452

This report update is the last commit and is pushed with `[skip ci]`.

### Fixes

1. Construct scan. `Dock Pilot/Features/Flight.cs:9-15` `ClearConstructOverrides` rescans every thruster and gyro on the construct, then zeroes overrides. A stale cached list cannot skip a block.
2. G2, dock while active. `Dock Pilot/UseCases/DockRun.cs:21-24` clears before returning when `dock` arrives and Dock Pilot is already active.
3. Fresh dock. `Dock Pilot/UseCases/DockRun.cs:30-31` clears on the construct, then stops motion.
4. G1, reload into Request. `Dock Pilot/Domain/State.cs:75-76` restores Request through `OverrideOwn.RestoreState` and sets `_reloadClear`. `Dock Pilot/Program.cs:35-39` clears on the first `Main` after that load.
5. Launch start. `Dock Pilot/Features/Launch.cs:38-39` clears on the construct before undock.
6. Hand-back. `Dock Pilot/Features/Handoff.cs:11-12` clears on the construct before stop.
7. Docked completion. `Dock Pilot/Features/Approach.cs:167-168` clears on the construct before docked power mode.
8. G3. `Combat Drone/Features/DockHandoff.cs:48-60` calls `ClearAllOverrides` on `launched` and `dockfail`.
9. R1. `Dock Pilot/Features/Comms.cs:65-72` keeps the last connector grid id when the connector is missing, and falls back to the PB grid only if no grid was reported yet. The last id is kept in memory for the current run.
10. Sharing was not changed. The parked Low gaps (LoadShips call-site test, 3+ suffix clashes) were not started.

Rules live in `Dock Pilot/Domain/OverrideOwn.cs` and `Combat Drone/Domain/ReturnClear.cs`.

### New tests

`tests/GridSystems.LogicTests/OverrideOwnTests.cs`:

- `Fresh_dock_clears_leftover_overrides`
- `Dock_while_active_clears_leftover_overrides`
- `Reload_into_request_clears_leftover_overrides`
- `Launch_start_clears_leftover_overrides`
- `Hand_back_clears_leftover_overrides`
- `Docked_completion_clears_leftover_overrides`
- `Combat_drone_clears_on_launched_and_dockfail`
- `Missing_connector_keeps_last_grid_id`
- `Clear_call_sites_stay_in_the_scripts`

Each clear test fails if that clear rule returns false, or if `OverrideOwn.Apply` leaves a thrust override. The call-site test fails if a production clear, the construct scan, or the last-grid report is removed.

### Mutation results (scratch copy, not committed)

| Mutation | Test | Result |
|---|---|---|
| `ClearOnFreshDock` returns false | `Fresh_dock_clears_leftover_overrides` | Failed (good) |
| `ClearOnDockWhileActive` returns false | `Dock_while_active_clears_leftover_overrides` | Failed (good) |
| `ClearOnReloadRequest` returns false | `Reload_into_request_clears_leftover_overrides` | Failed (good) |
| `ClearOnLaunch` returns false | `Launch_start_clears_leftover_overrides` | Failed (good) |
| `ClearOnHandBack` returns false | `Hand_back_clears_leftover_overrides` | Failed (good) |
| `ClearOnDocked` returns false | `Docked_completion_clears_leftover_overrides` | Failed (good) |
| `OnLaunched` returns false | `Combat_drone_clears_on_launched_and_dockfail` | Failed (good) |
| `OnDockfail` returns false | `Combat_drone_clears_on_launched_and_dockfail` | Failed (good) |
| `Apply` leaves thrust overrides | all clear tests | Failed (good) |
| `ReportGrid` ignores the last grid | `Missing_connector_keeps_last_grid_id` | Failed (good) |
| remove active-dock `ClearConstructOverrides` | `Clear_call_sites_stay_in_the_scripts` | Failed (good) |
| remove reload `ClearConstructOverrides` | `Clear_call_sites_stay_in_the_scripts` | Failed (good) |
| remove launched `ClearAllOverrides` | `Clear_call_sites_stay_in_the_scripts` | Failed (good) |
| remove dockfail `ClearAllOverrides` | `Clear_call_sites_stay_in_the_scripts` | Failed (good) |
| remove hand-back `ClearConstructOverrides` | `Clear_call_sites_stay_in_the_scripts` | Failed (good) |
| remove docked `ClearConstructOverrides` | `Clear_call_sites_stay_in_the_scripts` | Failed (good) |
| remove construct thruster scan | `Clear_call_sites_stay_in_the_scripts` | Failed (good) |

After restoring the scratch copy, game-free tests passed 104/104.

### Test counts on `be792e0`

- Game-free: `net48` 104/104, `net8.0` 104/104, 0 skipped. Local Linux `net8.0`: 104/104.
- GameTests: 62 passed, 1 skipped, 63 total. Skip is the existing `ScriptIniRuleTests.R3_ForeignByteForByte`.
- AMSW: 93 passed, 4 skipped, 97 total.
- AMSM: 71 passed, 4 skipped, 75 total.
- Local game-DLL projects were skipped here (`SE_BIN` is not set). CI ran them.

### Sizes (CI windows-latest MDK2 pack)

Before: fix round 1 head, Combat Drone 33201, Dock Control 27031, Dock Pilot 43338.
After: run 53244612973. Same counts on 53244616452.

| Script | Before | After | Headroom after | Status |
| --- | ---: | ---: | ---: | --- |
| Combat Drone | 33201 | 33357 | 66643 | OK |
| Dock Control | 27031 | 27031 | 72969 | OK |
| Dock Pilot | 43338 | 44020 | 55980 | OK |

All under 100,000.

### D-13

AMSW MATCH, AMSM MATCH, Flight Systems MATCH. No protected Shared file was edited. `Shared/FlightMath.cs` was not edited.

### Notes

- In-game checks from the brief are still for the tester: recompile Dock Pilot during an approach, and check overrides after launch hand-back.
- R1 keeps the last grid id in memory. After a reload while the connector is missing, the first report uses the PB grid until the connector is seen again. Dock Control still merges a same-PB fallback onto the existing entry.
- Combat Drone `ReleaseFlight` stays conditional for coast and brake, as the brief allows. Hand-over and hand-back use the unconditional clear.

## Fix round 3

Brief: `docs/team/combat-drone/phase-02-fix3-brief.md` (commit `bfe495a`). Code head: `5e9dd451bbdf12995ae68d4e58d0f8f7b0a3440a`. This phase is still not marked done.

CI on the final code head (green):
- push: https://github.com/Lunatricky/SE-script-GridSystems/actions/runs/53247662682
- pull_request: https://github.com/Lunatricky/SE-script-GridSystems/actions/runs/53247667200

This report update is the last commit and is pushed with `[skip ci]`.

### Changes

- Echo diagnostic while in transit: `Dock Pilot/Features/Status.cs:19-29`. Shown only when Dock Pilot is in transit, state Approach, and a beacon and controller are present. Hover point and steering were not changed. Fix round 2 clears and the progress watchdog were not changed.
- Tests: `tests/GridSystems.GameTests/HighApproachTests.cs`, thruster stand-in `FakeThrust.cs`, FlightMath linked through `ProgramStub.cs`. GameTests now reference `Sandbox.Common` and `VRage` so the linked FlightMath can compile. Those Shared files were not edited.

### Echo line

Format:

`HP GPS:HP:<x>:<y>:<z>: ax <fx>,<fy>,<fz> d <distance m> c <closing m/s>`

`d` is the distance from the controller to the high approach point. `c` is closing speed along the line to that point, relative to the carrier velocity. Positive means closing.

Example:

`HP GPS:HP:-20.00:83.75:55.00: ax 0.00,1.00,0.00 d 648 c 0.1`

### Tests

Geometry, carrier box 150 x 30 x 70 m, fighter hull 11.5 x 3.5 x 13.5 m, ConnFront 1.75 m, HoverClearance 25 m:

- `Top_connector_high_point_is_clear_and_reachable`
- `Rear_connector_high_point_is_clear_and_reachable`
- `Left_tip_connector_high_point_is_clear_and_reachable`
- `Right_tip_connector_high_point_is_clear_and_reachable` (mirror of the left-tip connector; the save has no right-tip block)
- `Inward_facing_connector_high_point_is_clear_and_reachable`

Each checks the high point is outside the hull-padded box, lies on the outward normal, and a straight line from 650 m out on that side does not enter the padded box. All passed.

Sim uses `ComputeApproachVelocity`, `SumThrustAxes` and `ApplyVelocityControl` from `Shared/FlightMath.cs`, with the same gains as Dock Pilot transit (`0.85`, `1.8`) and 10 m/s. Point-mass integration, thrust per controller axis.

| Case | Closest | Time to within 6 m |
|---|---:|---:|
| rear identity | 5.98 m | 65.02 s |
| rear yaw-pitch-roll | 5.89 m | 64.97 s |
| bottom connector Forward=Down | 5.98 m | 65.02 s |
| top | 5.98 m | 65.02 s |
| left-tip | 5.98 m | 65.02 s |
| right-tip | 5.98 m | 65.02 s |
| inward | 5.96 m | 64.92 s |

The sim closes in every case. No steering bug was found. Hover point and steering were not changed.

### Test counts on `5e9dd45`

- Game-free: `net48` 104/104, `net8.0` 104/104, 0 skipped. Local Linux `net8.0`: 104/104.
- GameTests: 71 passed, 1 skipped, 72 total. Skip is the existing `ScriptIniRuleTests.R3_ForeignByteForByte`.
- AMSW: 93 passed, 4 skipped, 97 total.
- AMSM: 71 passed, 4 skipped, 75 total.

### Sizes (CI windows-latest MDK2 pack)

Before: fix round 2 head, Combat Drone 33357, Dock Control 27031, Dock Pilot 44020.
After: run 53247662682. Same counts on 53247667200.

| Script | Before | After | Headroom after | Status |
| --- | ---: | ---: | ---: | --- |
| Combat Drone | 33357 | 33357 | 66643 | OK |
| Dock Control | 27031 | 27031 | 72969 | OK |
| Dock Pilot | 44020 | 44504 | 55496 | OK |

All under 100,000.

### D-13

AMSW MATCH, AMSM MATCH, Flight Systems MATCH. No Shared file was edited.

### Notes

- The in-game read is still open: while a fighter says To high approach, compare the Echo GPS and closing speed with the carrier, and note which connector EntityId it was cleared to.
- Right-tip geometry uses a mirrored connector because the save only has the left-tip block.
- The Echo line is temporary diagnostic text. Remove it or gate it after the cause is found.

