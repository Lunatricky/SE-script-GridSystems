# Phase 01 Dev report

Phase: 01 — Launch-to-slot route around the mother (Combat Drone + Dock Control MSTA).
Branch: `fix/combat-drone-slot-route`
Base: `refactor/consolidate-system-scripts` at `0fc8840`
PR: https://github.com/Lunatricky/SE-script-GridSystems/pull/14
Final code head: `079727dff3f8320b004ca55dd41bd63e4fa4667b`

This phase is not marked done. The tester writes `phase-01-test-report.md`. No LCD and no menu were added.

CI on the final code head (green):
- push: https://github.com/Lunatricky/SE-script-GridSystems/actions/runs/53224041195
- pull_request: https://github.com/Lunatricky/SE-script-GridSystems/actions/runs/53224047294

This report is the last commit and is pushed with `[skip ci]`, so those runs are the final-head runs for all code.

## What changed

- `Shared/EscortProtocol.cs:9-16`: MSTA comment and `MotherBoxFields = 26`. `MotherFields` stays 17. Protocol version unchanged.
- `Dock Control/Features/Escorts.cs:91-94`: after mode, append `_wm.Forward`, `_wm.Up`, `_boxH`.
- `Combat Drone/Features/Comms.cs:99-112`: read the box when `p.Length >= MotherBoxFields` and the axes are usable.
- `Combat Drone/Features/SlotRoute.cs`: padded-box math, next waypoint, speed cap, hold test, look-ahead hit rule. VRageMath only.
- `Combat Drone/Features/Flight.cs:35-51`: on a slot leg with a known box, route, keep the chosen side, then apply the speed cap. Rock detour still runs after that (`:51`).
- `Combat Drone/UseCases/EscortMission.cs:54-58`, `:107-110`, `:114-123`: hold when no box is known and the drone is near the carrier; Patrol and To last known set `_slotLeg`.
- `Combat Drone/Features/LookAhead.cs:78`: a mother hit is clear only while `_slotDetour` is set.
- `Combat Drone/Features/StatusEcho.cs:26-29`: keep `No forward camera: look-ahead off`; add `Mother routing uses the carrier box`; add `Waiting for carrier box` while holding.
- `Combat Drone/Domain/Settings.cs:11`, `:27-29`: `HullMargin` 5, `MotherSafeMargin` 20, `MotherSafeSpeed` 10.
- Tests: `tests/GridSystems.GameTests/SlotRouteTests.cs`, MSTA format tests, `EscMsg.MotherBoxFields`.
- Logic docs in this repo: `docs/team/combat-drone/combat-drone.md`, `docs/team/combat-drone/dock-control.md`. SE-Policies itself was not edited (sibling repo).

Dock Pilot was not changed. `Shared/FlightMath.cs` and `Shared/GridGeom.cs` were not edited.

## MSTA layout

Unchanged prefix, minimum `MotherFields` = 17:
`[3]` grid id, `[4..6]` box centre, `[7..9]` velocity, `[10]` radius, `[11..13]` pole, `[14]` slot, `[15]` slot count, `[16]` mode.

Appended, `MotherBoxFields` = 26:
`[17..19]` `_wm.Forward`, `[20..22]` `_wm.Up`, `[23..25]` `_boxH`.

An old Combat Drone still accepts length 17. A new Combat Drone with an old Dock Control gets no box and holds near the carrier.

## Route and cap rules as built

- Padded half-extents = mother half-extents + drone bounding radius (`_bh.Length()`, half diagonal of the hull box) + `HullMargin`.
- If the straight segment from the drone to the slot misses the padded box, fly straight.
- Otherwise `SlotRoute.NextWaypoint` returns a face point 3 m outside the padded box and keeps that side (`_prefL`) until the straight leg is clear. Hops repeat each tick until the slot leg is clear.
- Rock detour is applied to that waypoint.
- Speed is capped at `MotherSafeSpeed` while inside the padded box expanded by `MotherSafeMargin`, or while the straight leg to the slot still hits the padded box. The cap lifts only when both are clear. Patrol and To last known both use this.
- No box: hold and Echo `Waiting for carrier box` when distance to the carrier is less than mother radius + drone radius + `MotherSafeMargin`. `_mRad` is used when known. After a reload `_mRad` is 0, so this build uses 250 m as the unknown mother radius (`EscortMission.cs:116-117`).
- Look-ahead: empty hit and own grid stay clear. Mother hit is blocked on a straight leg (clear distance shrinks, LookCap can brake). Mother hit is ignored only while flying a planned detour around the padded box.
- Routing and the cap do not use a sensor or a camera.

## Tests

Game-free, CI job `test`, head `079727d`: 82 passed.

Game tests, CI job `game-tests`: GridSystems.GameTests 61 tests, 60 passed, 1 skipped (existing ScriptIni skip). New facts, all passed:

- `Old_straight_line_from_right_hover_to_rear_slot_hits_padded_box`
- `Old_straight_line_from_right_hover_to_far_slot_hits_padded_box`
- `Far_side_slot_from_right_hover_routes_around_padded_box`
- `Rear_slot_from_right_hover_routes_around_padded_box`
- `Start_inside_padded_box_exits_then_stays_outside`
- `Straight_line_already_clear_returns_slot`
- `Route_legs_never_enter_padded_box`
- `Sticky_side_is_kept_until_straight_leg_is_clear`
- `Speed_cap_inside_safety_zone_and_released_outside_when_straight_clear`
- `No_box_known_near_mother_holds_far_does_not`
- `Mother_hit_on_straight_leg_is_blocked_planned_route_may_ignore`
- `Larger_hull_grows_padded_box`
- `MSTA_with_box_fields_has_MotherBoxFields_parts_and_reads_back`
- `Field_count_constants_are_15_17_26_and_10`

Old straight-line behaviour: the two `Old_straight_line_*` facts assert that `SlotRoute.StraightGoal` (the old FlyTo goal) hits the padded box. The route facts fail if `NextWaypoint` returns that same slot, because the chained legs would then enter the box. First CI on `0d5b984` failed two geometry facts because the rear-slot line missed the box; `079727d` moved the hover and slot so the straight line hits. After that, CI was green.

Look-ahead item 6 is covered offline by `Mother_hit_on_straight_leg_is_blocked_planned_route_may_ignore` (`LookHitClear`). Camera raycasts themselves are not run offline.

## Sizes (CI windows-latest MDK2 pack)

Base `0fc8840`, run https://github.com/Lunatricky/SE-script-GridSystems/actions/runs/53183403193
After, run https://github.com/Lunatricky/SE-script-GridSystems/actions/runs/53224041195

| Script | Before | After | Headroom after | Status |
| --- | ---: | ---: | ---: | --- |
| Combat Drone | 27067 | 31456 | 68544 | OK |
| Dock Control | 23737 | 23776 | 76224 | OK |
| Dock Pilot | 42397 | 42397 | 57603 | OK |

All under 100,000. Dock Pilot size is unchanged.

## D-13

Proof (a): the diff touches no file compiled into AMSW, AMSM or Flight Systems.
Proof (b), same CI size runs: AMSW `MATCH`, AMSM `MATCH`, Flight Systems `MATCH` against `tests/size-baseline.txt`.

## Dock Pilot hand-back

Dock Pilot backs out to mother-box extent + `ConnFront` + `HoverClearance` (default 25 m) and hands back within 2 m of that point (`Dock Pilot/Features/Launch.cs:47`, `:233`). Clearance from the unpadded face is about `ConnFront + 23` m. The padded box extends drone bounding radius + `HullMargin` (5 m). If the drone radius is large, or `HoverClearance` is tuned down toward 5 m, the hand-back point can sit inside the padded box. Combat Drone then starts inside the pad and the route first exits. Dock Pilot was not changed.

## LCD and menu

This phase adds no LCD and no menu. Echo text only. If a panel or menu later seems necessary, it is an open question: do not build it until the analyst agrees, and it would have to reuse the AMSM sprite layout and the existing menu style. The plan already defers a drone LCD panel to the TargetControl hub.

## Unclear / notes

- Unknown `_mRad` after launch uses 250 m so the hover still holds. The brief says use `_mRad` if known, else the last known position. Confirm 250 m, or store radius in Storage in a later phase.
- Logic docs were updated in this repo under `docs/team/combat-drone/`. SE-Policies `projects/grid-systems/logic/` was not written from this run.
- Docked ships are not in the mother box. A route around the box can still pass close to a ship docked on the carrier.
- In-game checklist is for the tester.
