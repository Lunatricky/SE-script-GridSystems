# Test report

## Phase

- Number: 01
- Brief: `docs/team/combat-drone/phase-01-brief.md` (plan: `docs/team/combat-drone/plan.md`). PR #14, `fix/combat-drone-slot-route` into `refactor/consolidate-system-scripts`.
- Template: `templates/test-report.md` from SE-Policies `main` (`bd247d8`). The Grid Systems repo has no `test-report.md`. The template sections are kept; the extra sections the request asked for sit under Evidence.

## Result

**Pass, with notes. No blocking issue.** Every acceptance criterion passes on the evidence below. Offline checks cannot show the flown path, the real speed near the mother, or contact with the hull; those stay for the in-game checklist.

PR #14 is open, not merged. Base `refactor/consolidate-system-scripts` at `0fc8840`. The head is `16a9a2b`, not `079727d`: `16a9a2b` only adds `docs/team/combat-drone/phase-01-dev-report.md` (110 lines, `[skip ci]`). The code head is `079727d`.

Notes (none blocking):

1. Low, tests: `Old_straight_line_from_right_hover_to_rear_slot_hits_padded_box` and `Old_straight_line_from_right_hover_to_far_slot_hits_padded_box` (`tests/GridSystems.GameTests/SlotRouteTests.cs:51-66`) still pass when the route logic is reverted to the old straight-line goal. They assert that the straight segment hits the padded box, which is a property of the geometry, not of the route. The criterion "fail on the old straight-line behaviour" is met by the five route tests, which do fail under that revert.
2. Low, tests: `Sticky_side_is_kept_until_straight_leg_is_clear` (`SlotRouteTests.cs:114-135`) asserts only inside `if (detour2)`, and only that the kept waypoint is no farther from the preference than a fresh choice. It does not show that the side is kept when the fresh choice would pick the other side.
3. Low, tests: no test feeds an MSTA message through the Combat Drone receiver. Both compatibility directions are shown by code reading (`FleetMsg.Is` accepts longer messages; the new receiver sets `_hasBox = No` below 26 fields).
4. Low, behaviour: in "To last known" the goal velocity is `Zero` (`Combat Drone/UseCases/EscortMission.cs:57`), so `MotherSafeSpeed` caps world speed there, not speed relative to the mother. After launch this branch holds instead, because no box is known yet. It matters only when the carrier has gone silent for `LostSec` while a box is still known.
5. Low, behaviour: after a reload or launch, `_mRad` is 0 and the hold test uses 250 m as the mother radius (`EscortMission.cs:116-117`). The brief says "use `_mRad` if known, else the last known position", which gives no radius. 250 m is a safe default for holding, but it is a deviation to confirm.
6. Info: a start inside the padded box flies straight out to the exit face point (`SlotRoute.cs:98-125`). That exit leg crosses the pad by design.
7. Info: docked ships are not part of the mother box, so a route around the box can pass close to a docked ship (noted by Dev).

## Checks run

Automated checks and CI first, then judgment. Say how you know each result.

| Check | Result | How you know |
|---|---|---|
| CI on `079727d` | Pass | PR run 53224047294 and push run 53224041195, both `success`, jobs `test` and `game-tests` `success`. `16a9a2b` has no runs (`[skip ci]`). |
| Game-free tests | Pass | CI both runs: `net48` 82/82, `net8.0` 82/82. Box and PC temp clone: same, exit 0. |
| GameTests | Pass | CI both runs, box and PC: 60 passed, 1 skipped, 61 total. The skip is the existing `ScriptIniRuleTests.R3_ForeignByteForByte`. |
| AMSW / AMSM | Pass | CI both runs, box and PC: AMSW 93 passed + 4 skipped, AMSM 71 passed + 4 skipped. Unchanged from the logic-tests final state. |
| MSTA carries the mother box; Combat Drone reads it | Pass | `Dock Control/Features/Escorts.cs:92-94` appends `_wm.Forward`, `_wm.Up`, `_boxH`. `Combat Drone/Features/Comms.cs:99-112` reads them when `p.Length >= MotherBoxFields` (26) and the axes are usable. `Shared/EscortProtocol.cs:16` keeps `MotherFields = 17` and adds `MotherBoxFields = 26`. Version unchanged (`FleetMsg.Version` = "1"). |
| Route around the padded box from a right-side hover to a rear or far slot | Pass (offline) | `Far_side_slot_from_right_hover_routes_around_padded_box`, `Rear_slot_from_right_hover_routes_around_padded_box`, `Route_legs_never_enter_padded_box` pass. All five route tests fail when `NextWaypoint` is changed to return the slot. Flown path: in-game. |
| Straight legs that miss the padded box are unchanged | Pass | `Straight_line_already_clear_returns_slot` passes. `SlotRoute.cs:96` returns the goal when the segment misses the box. |
| Speed cap near the mother | Pass (offline) | `Flight.cs:48-49` caps when inside the safety zone or while the straight leg still hits the pad. `Speed_cap_inside_safety_zone_and_released_outside_when_straight_clear` passes. Patrol passes `_mVel`, so the cap is relative to the mother there; see note 4 for "To last known". |
| No box known, near the mother: hold and Echo | Pass (offline) | `EscortMission.cs:54`, `:107`, `:114-123`; `StatusEcho.cs:29` adds `Waiting for carrier box`. `No_box_known_near_mother_holds_far_does_not` passes. See note 5 for the 250 m default. |
| Cameras: mother hit on a straight leg is blocked, ignored only on a planned detour | Pass | `LookAhead.cs:78` calls `SlotRoute.LookHitClear(..., _slotDetour)`; `SlotRoute.cs:76-81`. `Flight.cs:39`, `:46` set `_slotDetour` only while the slot leg returns a detour waypoint. Mutation below. |
| No sensor and no camera | Pass | Route and cap use only MSTA geometry (`Flight.cs:40-49`). `StatusEcho.cs:26` keeps `No forward camera: look-ahead off`; `:28` adds `Mother routing uses the carrier box`. |
| Offline geometry tests cover the plan and fail on the old behaviour | Pass, with note 1 | Five route tests fail under the straight-line revert. The two `Old_straight_line_*` tests do not. |
| CI green, MSTA format tests updated | Pass | `EscMsgFormatTests.MSTA_with_box_fields_has_MotherBoxFields_parts_and_reads_back`, `Field_count_constants_are_15_17_26_and_10`. |
| Sizes | Pass | Combat Drone 31,456; Dock Control 23,776; Dock Pilot 42,397. Match the expected values. |
| D-13 | Pass | Diff touches no file compiled into AMSW, AMSM or Flight Systems. Size report: MATCH for all three, on CI, PC and box. |
| Logic docs | Pass | `docs/team/combat-drone/combat-drone.md` and `dock-control.md` added and describe the new route, cap, hold, look-ahead and MSTA layout. |
| No LCD or menu | Pass | Added lines contain no `IMyTextSurface`, `GetSurface`, `DrawFrame`, sprite or menu code. The only LCD mentions are in the plan and logic docs, as deferred. |
| Script rules | Pass | `LangVersion` 6 in both changed projects; added code uses no C# 7 feature (`out` parameters are C# 6). No new enum. No `System.Globalization`. New Custom Data keys use `_ini.Num` with defaults and ranges, in the `Escort` section. |

## Issues

- Note 1: `SlotRouteTests.cs:51-66`, low.
- Note 2: `SlotRouteTests.cs:129-134`, low.
- Note 3: no receiver-level MSTA test, low.
- Note 4: `Combat Drone/UseCases/EscortMission.cs:57`, low.
- Note 5: `Combat Drone/UseCases/EscortMission.cs:116-117`, low.

## Evidence

### Diff

`git diff --name-status 0fc8840 079727d`:

```text
M  Combat Drone/Combat Drone.csproj
M  Combat Drone/Domain/Settings.cs
M  Combat Drone/Domain/State.cs
M  Combat Drone/Features/Comms.cs
M  Combat Drone/Features/Flight.cs
M  Combat Drone/Features/LookAhead.cs
A  Combat Drone/Features/SlotRoute.cs
M  Combat Drone/Features/StatusEcho.cs
M  Combat Drone/UseCases/EscortMission.cs
M  Dock Control/Features/Escorts.cs
M  Shared/EscortProtocol.cs
A  docs/team/combat-drone/combat-drone.md
A  docs/team/combat-drone/dock-control.md
A  docs/team/combat-drone/phase-01-brief.md
A  docs/team/combat-drone/plan.md
M  tests/GridSystems.GameTests/EscMsgFormatTests.cs
M  tests/GridSystems.GameTests/GridSystems.GameTests.csproj
A  tests/GridSystems.GameTests/SlotRouteTests.cs
M  tests/GridSystems.LogicTests/EscMsgTests.cs
```

`16a9a2b` adds only `docs/team/combat-drone/phase-01-dev-report.md`.

Compiled files of the protected scripts, from their csproj files (there are no `.projitems`):

- AMSW: `Shared/AmsProtocol.cs`, `Shared/RepeatIgcSender.cs`, `Shared/FlightMath.cs`.
- AMSM: `Shared/AmsProtocol.cs`, `Shared/RepeatIgcSender.cs`, `Shared/SeatHold.cs`.
- Flight Systems: `Shared/SeatHold.cs`.

None of these changed. `Shared/EscortProtocol.cs` is compiled only by Combat Drone, Dock Control and the test projects. Dock Pilot compiles `Shared/FlightMath.cs` and `Shared/GridGeom.cs`, which are unchanged, and Dock Pilot itself is unchanged.

No personal names, usernames or machine names in the added lines or commit messages.

### Sizes

Windows PC, standalone clone in `%TEMP%` at `16a9a2b`. `tests/run-size-report.ps1 -MutationCheck -RawHash`, exit 0. The script points `APPDATA` at its own temp folder and writes per-project `output=` to that folder. Before the run: no `*.mdk.local.ini` in the clone, and no `%APPDATA%\MDK2\settings.json`. The strip target writes under `$(APPDATA)`, which was the temp folder.

A separate pack of the three scripts with `output=` set to another temp folder produced unstripped files, because the strip target looks under `$(APPDATA)`, not under `output=`. Running `Shared/strip-deploy-newlines.ps1` on those temp copies gave the same counts as the size report:

| Script | Chars | Bytes | CR | Spare to 100,000 | Expected |
|---|---:|---:|---:|---:|---:|
| Combat Drone | 31456 | 34915 | 0 | 68544 | 31456 |
| Dock Control | 23776 | 26391 | 0 | 76224 | 23776 |
| Dock Pilot | 42397 | 47954 | 0 | 57603 | 42397 |

Linux box, same size script with the Dedicated Server DLL folder, exit 0: Combat Drone 31456, Dock Control 23776, Dock Pilot 42397. Same as the PC and CI.

### D-13

`run-size-report.ps1 -RawHash`:

```text
AMSM                    95580       4420 OK       MATCH
AMSW                    98030       1970 OK       MATCH
Flight Systems          99383        617 NEAR     MATCH
RAW AMSW chars=98030 bytes=116760 cr=0 sha256=134d5bcea96d4ac0279eadd5718f43e6995677adbe0d9b36f4385a8e50b2e8e1
RAW AMSM chars=95580 bytes=109820 cr=0 sha256=183282c699a96fd8068ae994a2aac59aad051f919f1969c6468a1a63545a8bff
RAW Flight Systems chars=99383 bytes=113670 cr=0 sha256=0b78c2a429d9b3d6ee0aa39766fd93646472c7155a98783fea5315d129bed7b7
```

Same on the PC, the box and both CI runs. `tests/size-baseline.txt` on this base lists AMSW 98030, AMSM 95580, Flight Systems 99383 (after the stamp merge). Mutation checks: changed character DIFFERENT, added GS line MATCH.

### Old straight-line revert

Scratch copy of `16a9a2b`. `SlotRoute.NextWaypoint` changed to return the goal at once, which is the old `FlyTo` goal (`StraightGoal`). GameTests: 5 failed, 55 passed, 1 skipped.

| Test | Under the revert |
|---|---|
| `Old_straight_line_from_right_hover_to_rear_slot_hits_padded_box` | passed (does not test the route) |
| `Old_straight_line_from_right_hover_to_far_slot_hits_padded_box` | passed (does not test the route) |
| `Far_side_slot_from_right_hover_routes_around_padded_box` | failed |
| `Rear_slot_from_right_hover_routes_around_padded_box` | failed |
| `Route_legs_never_enter_padded_box` | failed |
| `Start_inside_padded_box_exits_then_stays_outside` | failed |
| `Sticky_side_is_kept_until_straight_leg_is_clear` | failed |
| `Straight_line_already_clear_returns_slot` | passed, as expected: a clear straight leg is the same in both behaviours |

### MSTA compatibility

- Old receiver, new 26-field MSTA: at `0fc8840`, `Combat Drone/Features/Comms.cs` accepts MSTA with `FleetMsg.Is(p, EscMsg.Mother, EscMsg.MotherFields)`. `Shared/FleetMsg.cs:17-20` accepts `p.Length >= min`, so 26 fields pass the minimum of 17. The old receiver reads only fields 3 to 16 and ignores the rest. Compatible.
- New receiver, old 17-field MSTA: `Comms.cs:88` still uses `MotherFields`, so 17 fields are accepted. `Comms.cs:99-112`: below 26 fields, `_hasBox = No`. With no box and the drone near the carrier, it holds (`EscortMission.cs:114-123`). Safe default.
- Tests: `MSTA_with_box_fields_has_MotherBoxFields_parts_and_reads_back` checks 26 parts and `FleetMsg.Is` with minimum 17 and 26. `MSTA_built_with_DockMsg_has_MotherFields_parts_and_reads_back` checks the 17-field message.
- Mutations: `MotherBoxFields` 26 to 27 fails the box-fields format test and the constants test. `MotherFields` 17 to 18 fails the 17-field format test and the constants test.
- Gap: no test calls the receiver (note 3).

### LookAhead

- `LookAhead.cs:78`: `SlotRoute.LookHitClear(hit.IsEmpty() ? 0 : hit.EntityId, Me.CubeGrid.EntityId, _mGrid, _slotDetour)`.
- `SlotRoute.cs:78-79`: empty or own grid is clear; a mother hit returns `plannedRoute`.
- `Flight.cs:39` clears `_slotDetour` each `FlyTo`; `:46` sets it only when the slot leg returns a detour waypoint.
- `Mother_hit_on_straight_leg_is_blocked_planned_route_may_ignore` covers both sides, plus empty, own grid and other grids.
- Mutation: `return plannedRoute` changed to `return true` (old behaviour). That test fails; 59 passed, 1 skipped.
- The raycast aims along the velocity direction (`LookAhead.cs:50`), and only above 3 m/s (`:49`).

### Judgment

- Determinism: `NextWaypoint` loops in a fixed order and has no randomness or time input. The sticky preference is a local point kept between ticks.
- Per-tick cost: no raycast is added; look-ahead still casts at most one per tick. `NextWaypoint` runs a bounded set of segment tests (12 candidates, twice, plus a fallback pass) with `Vector3D` values only. No new list, array or LINQ in the added code. The Echo adds two short lines.
- Edge cases from the plan: start inside the padded box is covered by a test; side flipping is covered weakly (note 2); mixed versions are covered by code reading; large drones grow the pad (`Larger_hull_grows_padded_box`).
- Dock Pilot hand-back: Dock Pilot backs out to the box extent + hull ahead + `HoverClearance` (25 m). A drone whose bounding radius + `HullMargin` is larger than that clearance can be handed back inside the padded box. The route then exits first. Worth watching in game for large drones.
- Only in game: the real flown path and clearance, speed near the mother, drone-to-drone contact when all 5 launch, behaviour with a moving or turning carrier, and docked ships near the route.

### Deployed scripts and main working copy

- Space Engineers was not running before or after.
- Main working copy, read-only: branch `refactor/consolidate-system-scripts`, HEAD `32eeff1`, reflog tip `32eeff1 HEAD@{2027-01-01 08:58:57 +0000}`. Before and after: same branch, HEAD, status and full reflog (diff count 0). No command ran in it. All work used a standalone clone in `%TEMP%` with `git -C`.
- `%APPDATA%\SpaceEngineers\IngameScripts\local`: 53 files. Before and after lists (path, size, `LastWriteTimeUtc`, SHA-256) are identical, list SHA-256 `7FD476CC...C47438`.
- Cleanup: the temp clone, temp APPDATA and LOCALAPPDATA folders, temp pack folder and size output were removed. No worktree was added.

### In-game checklist for the user

One setup: the carrier with TargetControl and Dock Control and its 5 exposed connectors, and the 5 fighters with Dock Pilot and Combat Drone, as in the first test. Load the new Combat Drone and Dock Control builds. Keep the Combat Drone Custom Data defaults unless a step says otherwise (`HullMargin` 5, `MotherSafeMargin` 20, `MotherSafeSpeed` 10).

1. **Inward-facing connector on the right side, slot at the rear.**
   - Set up: the fighter docked on the 5x5 platform connector on the carrier's right side, the connector facing inward. Pick a slot on the far side or rear if the slot order allows; otherwise note which slot it gets.
   - Do: `call`, wait until docked, then `launch` for that fighter.
   - Watch: the back-out, the path to the slot, the Combat Drone Echo state, and the speed near the carrier.
   - Pass: it backs out, then goes around the carrier without touching the hull, and its speed near the carrier stays at or below about 10 m/s relative to the carrier until it is clear. Fail: any hull contact, or a fast run near the carrier.
2. **All 5 drones launching together.**
   - Set up: all 5 docked.
   - Do: `launch`.
   - Watch: each fighter's path, contact with the carrier, and contact between fighters.
   - Pass: all 5 reach their slots without touching the carrier or each other. Fail: any contact. Record near misses between fighters.
3. **Mother with no sensors.**
   - Set up: fighters without sensors; if possible, also without forward cameras.
   - Do: repeat steps 1 and 2.
   - Watch: the routes, and the Combat Drone Echo.
   - Pass: the same routes as with sensors. With no camera, Echo shows `No forward camera: look-ahead off` and `Mother routing uses the carrier box`. Fail: a different route, a straight run through the hull, or Echo asking for a sensor.
4. **Cameras fitted (raycast path).**
   - Set up: the fighters that have forward cameras (the first test showed "Look-ahead: 4 cam").
   - Do: repeat step 1.
   - Watch: whether the drone brakes or turns when the carrier is ahead on a straight leg, and whether it still follows the planned route around the box without stopping at each waypoint.
   - Pass: on a straight leg toward the carrier the drone slows or avoids it; on the planned route around the box it keeps moving. Fail: it flies into the carrier as if the hit were clear, or it brakes to a stop on every detour leg and never reaches the slot.
5. **Different drone sizes.**
   - Set up: one small fighter and one larger drone, both with the new Combat Drone.
   - Do: launch each from the same right-side connector toward a rear or far slot.
   - Watch: how far each path stays from the hull.
   - Pass: the larger drone keeps a visibly larger clearance. Fail: the larger drone passes as close as the small one, or touches the hull.
6. **Large drone hand-back point.**
   - Set up: the largest drone.
   - Do: launch it and watch where Dock Pilot hands back to Combat Drone.
   - Watch: whether the hand-back point is already clear of the hull plus the drone size, and whether Combat Drone first moves outward.
   - Pass: the hand-back point is clear, or Combat Drone moves out and around without contact. Fail: contact while leaving the hand-back point. Record it; Dock Pilot was not changed in this phase.
7. **Old Dock Control with new Combat Drone (no box known).**
   - Set up: if possible, a carrier whose Dock Control is the previous build, with fighters on the new Combat Drone.
   - Do: `launch`.
   - Watch: the Combat Drone Echo right after hand-back.
   - Pass: near the carrier the drone holds and Echo shows `Waiting for carrier box`; it does not fly straight to the slot. Fail: it flies off at speed near the carrier.
8. **Secondary docking check.**
   - Set up: all 5 at their slots.
   - Do: `recall`, and dock all 5 again, including far-side connectors.
   - Watch: the approach paths and any hull contact.
   - Pass: all dock. Record any hull contact for a later phase; docking-approach routing is not changed in this phase.
9. **Echo and speed record.**
   - Do: during steps 1 to 5, note the Combat Drone and Dock Pilot Echo, and the speed seen near the carrier.
   - Pass: Echo matches the states above. Record the speed; the plan asks whether the first run was near 100 m/s or near 40 m/s.

## Recommendation

Next phase, after the in-game checklist passes. The notes above are small test and documentation points and do not block the in-game test.
