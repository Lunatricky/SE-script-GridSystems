# Test report

## Phase

- Number: 02
- Brief: `docs/team/combat-drone/phase-02-brief.md` (recall docking fix)
- PR: #15, branch `fix/combat-drone-recall-docking`, base `fix/combat-drone-slot-route` at `73288a6` (PR #14 still open). Code head `4bd5233`. PR head `bbbdb66`, which only adds `docs/team/combat-drone/phase-02-dev-report.md` with `[skip ci]`. The head has not moved past `bbbdb66`.

## Result

Pass with notes (offline), in-game checklist still pending

First round (`4bd5233`): Fail. See the findings below, kept unchanged.
Re-test (fix round 1, `a71ba1e`): all 6 earlier issues are fixed in code. No Medium issue remains. Two Low test gaps remain: the call sites of the reload fix and of the suffix growth are not covered by tests. The in-game checklist has not been run, so the phase is not fully verified until it is. Details are in "Re-test (fix round 1, a71ba1e)" at the end.
Re-test (fix rounds 2+3, `5e9dd45`): fix round 2 override clears and the R1 grid fallback, and the fix round 3 Echo line and tests, are in place. No Medium issue. New Low gaps: the thrust and gyro clears inside `ClearConstructOverrides`, the once-only reload clear, and the Combat Drone `ClearAllOverrides` body are not covered by tests, and the Echo line has no temporary note in code. The in-game checklist, including steps 10-12, has not been run. Details are in "Re-test (fix rounds 2+3, 5e9dd45)" at the end.

## Checks run

Automated checks and CI first, then judgment. Say how you know each result.

| Check | Result | How you know |
|---|---|---|
| CI on `4bd5233` | Pass | Push run 53228056664 and pull_request run 53228067729 both succeeded. The pull_request run tested merge `759ed65` (4bd5233 into 73288a6). No run on `bbbdb66` (docs only, skip ci). |
| Test counts | Pass | Game-free 89 (net48 and net8.0). GameTests 62 passed + 1 skipped. AMSW 93 + 4 skipped. AMSM 71 + 4 skipped. Same on CI, the PC temp clone and the box. Matches Dev. |
| Packs | Pass | PC and box, temp APPDATA, strip applied to the temp copies: Combat Drone 32,619 chars / 36,219 bytes / CR 0 / spare 67,381. Dock Control 26,407 / 29,402 / 0 / 73,593. Dock Pilot 43,196 / 48,845 / 0 / 56,804. Matches Dev. The build exit code 1 is only the post-build strip looking under the temp APPDATA, because `output=` sent the pack elsewhere; the strip was then run on the pack copies (exit 0). |
| D-13 | Pass | AMSW 98,030 MATCH, AMSM 95,580 MATCH, Flight Systems 99,383 NEAR MATCH. Raw SHA-256 AMSW `134d5bce…e8e1`, AMSM `183282c6…8bff`, Flight Systems `0b78c2a4…d7b7`, CR 0. Mutation checks: changed character DIFFERENT, added GS line MATCH. Same on CI, PC and box. |
| Diff vs `73288a6` | Pass | 35 files to `4bd5233` (36 with the dev report). Only Combat Drone, Dock Control, Dock Pilot, tests and docs. No Shared file, no AMSW/AMSM/Flight Systems/Combat Systems file. No LCD or menu code. No C# 7 syntax. New settings use MyIni with defaults and ranges: EntryExpireSec 120 (30–600), ClearanceProgressSec 60 (10–300), Sharing FuelPct 10 (1–60), NoProgressSec 20 (5–120). |
| Mutations of new and tightened tests | Pass with notes | See table. T1 and T2 now fail under their mutations. The goal-reached clause of the progress rule is not covered. |
| Main copy and deployed scripts | Pass | Before and after: main copy on `refactor/consolidate-system-scripts` at `32eeff1`, same status and reflog, 53 deployed files under `%APPDATA%\SpaceEngineers\IngameScripts\local` identical. Space Engineers was not running. |

## Acceptance criteria

- Rebuilding or replacing a Dock Pilot PB on the same grid does not add a second entry: Pass (code). `Dock Control/Domain/Ships.cs:59-77` finds by grid, then by PB, updates the PB id and drops duplicate grids. DREQ `Comms.cs:45`, DSTA `Comms.cs:59`, load `Ships.cs:105`. Only `SameGrid` is tested, not the merge.
- A bound entry that is not docked and is silent for EntryExpireSec is removed, and its booking is released: Pass in normal running, Fail after a Dock Control reload (issue 1). `DockTraffic.cs:71-75` removes the entry; the booking is on the entry. Boundary: `Registry.cs:19` uses `>`, so exactly 120 s does not expire. After reload, `Seen` is the default -99999 (`Ships.cs:15`, `Ships.cs:96-116` does not set it).
- Docked entries disappear when the grid undocks and is gone: Pass (code). `DockTraffic.cs:58`, `Registry.cs:23-26`.
- After repeated recall/relaunch cycles and PB recompiles, one entry per live drone: Not verified. Needs the in-game run; the reload issue affects Dock Control recompiles.
- Repeated names show a short id suffix: Pass, with notes. `Registry.cs:28-44`, `Status.cs:39-52`. Suffix is the last 4 digits, zero-padded, so ids under 4 digits are fine. Two grids with the same last 4 digits get the same suffix. A name that already contains `#` gets a second `#`.
- A cleared drone that makes no progress toward its connector for ClearanceProgressSec loses its booking, and the connector goes to a waiting drone: Pass (code). `DockTraffic.cs:102-112`; `Closer` needs at least 5 m (`Registry.cs:49`); `StuckBooking` uses `>` (`Registry.cs:54`), so exactly 60 s does not release. Progress resets `CloseAt` (`DockTraffic.cs:103`). The released drone is deferred for one tick and re-queued at the back (`:108-110`, `:118`). Hand-off to a waiting drone is in game only.
- Sharing launches a docked drone only when a waiting drone needs fuel, and only one even with identical names: Pass (code). `Launch.cs:95` returns while any ship is launching or queued to launch; `:100` uses escort fuel of the same grid; `NeedsFuel` is `<` so exactly 10% does not count (`Registry.cs:59`); `LaunchOne` picks by connector (`Launch.cs:116-133`). A waiting drone whose escort is silent is not treated as needing fuel.
- With all waiting drones fuelled, recall fills every free connector and extras hold; no docked drone is queued: Pass (code), `ShareAllowed` needs a waiting drone that needs fuel (`Registry.cs:64`). In game to confirm.
- Dock Pilot re-plans after NoProgressSec, then releases the booking and says so; default 20 s: Pass (code). `Approach.cs:475-519`: stage 0 re-plans (`:493-501`), stage 1 releases with DREL `B` (`:509`). Echo `No progress: re-planning` and `No progress: booking released`. Waiting drone: `No progress to spot` (`:506`). Default and range `Dock Pilot/Domain/Settings.cs`. Not tested offline beyond the helper.
- No waiting drone stays on "Clearing mother hull" indefinitely: Pass (code). The waiting path calls `TickProgress` (`Approach.cs:23`) and re-requests a spot. The kept detour waypoint is held while the leg to it is clear (`Approach.cs:457`). In game to confirm.
- After a Combat Drone restart while Dock Pilot is docking, Combat Drone does not fly and leftover overrides are cleared: Pass (code). `H|1` saved and loaded (`State.cs:28`, `:42-46`); heartbeat docking re-yields (`DockHandoff.cs:54-64`); overrides cleared once while handed (`:67`); `TickMission` skips `Mission()` while handed (`EscortMission.cs:25`). No round-trip test for `H|1`.
- Offline tests cover registry merge, expiry, stuck-booking release, sharing, progress: Partial. The rule helpers are tested (`DockRulesTests.cs`). The merge in `GetShipMsg`, the one-at-a-time sharing guard, the watchdog order and the `H|1` round trip are not.
- CI logic-tests green: Pass.
- Sizes reported, all under 100,000: Pass.
- D-13 unchanged: Pass.
- Logic docs updated: Pass. `dock-control.md:25-29`, `dock-pilot.md:22`, `combat-drone.md:35,38,42`. `combat-drone.md:30` still lists Storage as `I|` + `B|` only and does not mention `H|1` (Low).
- T1: Pass. `SlotRouteTests.cs:60-62` and `:73-75` call `NextWaypoint` and assert detour and not the slot. Reverting `NextWaypoint` to return the slot fails both.
- T2: Pass. `SlotRouteTests.cs:124-188` asserts unconditionally and requires a case where the fresh choice differs (`:187`). Forcing a fresh side choice fails it.
- T3: Partial (Low). `MotherReadTests.cs:21,37` call `MotherRead.Read`, which `Comms.cs:104` uses, but not `OnMsg` itself. GameTests does not compile `Comms.cs`. The tests do fail when the box parse is broken.
- B4: Pass (code). `EscortMission.cs:57` uses `_mVel`. After a reload `_mVel` is Zero until MSTA arrives, so the cap is world speed. Documented in `combat-drone.md:35`.
- B5: Pass. `combat-drone.md:38` documents the 250 m default.

## Mutation table

| Test | Mutation | Result |
|---|---|---|
| Old_straight_line_from_right_hover_to_rear_slot_hits_padded_box | NextWaypoint returns the slot | Fails (good) |
| Old_straight_line_from_right_hover_to_far_slot_hits_padded_box | NextWaypoint returns the slot | Fails (good) |
| Sticky_side_is_kept_until_straight_leg_is_clear | hasPrefer forced false (fresh side) | Fails (good) |
| Receiver_17_field_MSTA_sets_hasBox_false | hasBox starts true | Fails (good) |
| Receiver_26_field_MSTA_sets_hasBox_and_box_values | box parse skipped | Fails (good) |
| Same_grid_is_one_entry | drop `a != 0` | Fails (good) |
| Bound_not_docked_expires_after_entry_timeout | `>` to `>=`; never expire; ignore docked | Fails each (good) |
| Docked_entry_removed_when_grid_is_not_connected | ignore launching | Fails (good) |
| Duplicate_names_get_last_four_grid_digits | no suffix; no zero pad | Fails each (good) |
| Stuck_booking_releases_when_not_closer | Closer without 5 m; `>` to `>=`; never stuck | Fails each (good) |
| Sharing_only_when_waiting_drone_needs_fuel | `<` to `<=`; ignore known; ignore free connectors; ignore need | Fails each (good) |
| Progress_needs_five_metres_or_goal_reached | progress without 5 m; `>` to `>=` | Fails each (good) |
| Progress_needs_five_metres_or_goal_reached | remove the goal-reached clause (`dist <= 6`) | Still passes (vacuous for that clause: 6 <= 100 - 5) |
| (none) | skip the re-plan stage, release on first timeout | All tests pass |
| (none) | remove the one-launch-at-a-time guard in TickShare | All tests pass |

## Issues

- Medium: `Dock Control/Domain/Ships.cs:15`, `:96-116`, `Dock Control/UseCases/DockTraffic.cs:71`. Storage does not save `Seen`, and loaded entries keep `Seen = -99999`. A bound entry restored as not docked (flying states are saved as Idle) is removed on the first `Expire()` unless a status arrived in that same run. The 120 s window is lost across a Dock Control recompile or world reload, and a booking is not relevant because flying states restart Idle, but the entry count dips until the drone reports again (about 1 s while Dock Pilot is active). Suggest setting `Seen = _tick` on load.
- Low: T3 calls `MotherRead.Read`, not the Combat Drone receiver `OnMsg` (`tests/GridSystems.GameTests/MotherReadTests.cs:21,37`).
- Low: the goal-reached clause of `DockProgress.Progressed` (`Dock Pilot/Features/Progress.cs:12`) is not covered; removing it leaves all tests passing.
- Low: no offline test for the registry merge (`Ships.cs:59-77`), the one-at-a-time sharing guard (`Launch.cs:95`), the watchdog order (`Approach.cs:493-519`) or the `H|1` round trip (`State.cs:28,42-46`).
- Low: suffix edge cases. Two grids whose last 4 digits match show the same suffix, and a name that already contains `#` gets another one (`Registry.cs:28-44`).
- Low: `docs/team/combat-drone/combat-drone.md:30` does not list `H|1` in Storage.
- Note: DREL is looked up by PB id (`Dock Control/Features/Comms.cs:74`), not by grid. A DREL from a PB that was rebuilt before it sent DSTA is ignored. Same as before this phase.
- Note: `DeferGrant` lasts until the next tick (`DockTraffic.cs:92`), and the drone goes to the back of the queue. Whether that stops two drones swapping is in game only.

## Look-hard items

- Registry by grid and expiry: keyed by grid (`Ships.cs:59-77`). Expiry boundary correct (`>` 120 s). Any DREQ, DSTA or DREL refreshes `Seen` (`Comms.cs:50,69,76`), so a re-registering drone refreshes its timer. An expired drone that comes back is added as a new entry by `GetShipMsg`. Reload loses the timer (Medium issue).
- Stuck booking: boundaries correct (5 m inclusive, 60 s exclusive). Progress resets the timer. Pass.
- DREL `B`: old Dock Control at `73288a6` (`Comms.cs:79-80`) sets Docked only for `D`; any other reason, including `B` and unknown reasons, sets Idle and clears launching. So old DC reads `B` as Idle and releases the clearance. New DC adds the deferral for `B` (`Comms.cs:81`). New DC with old Dock Pilot: old DP never sends `B`, and its reasons behave as before. Field count stays 4. Compatible both ways.
- Duplicate names: see notes above.
- Sharing: only below 10%, exactly 10 does not share; blocked while any launch is pending. Pass in code.
- Dock Pilot watchdog: re-plan first, release second. After release it resets and requests again, so it can repeat the cycle, but each cycle gives the booking back rather than orbiting. Echo texts as in the brief.
- Combat Drone: `ClearAllOverrides` clears thrust and gyro overrides on the construct (`Flight.cs:22-29`). `H|1` round trip is in code, untested. While handed, `Mission()` is not called, so Combat Drone issues no thrust or gyro commands.

## Protocol compatibility

No message layout changed. MSTA stays 17/26 fields, DREL stays 4 fields with a new reason value `B`, DREQ/DSTA unchanged. No version bump.

## In-game checklist

Setup: carrier with 3 tagged connectors, 5 fighters all named "Assault Craft Fighter", new Dock Control, Dock Pilot and Combat Drone scripts, no sensors needed.

1. Five drones on three connectors. Launch all 5, then `call` (recall). Watch Dock Control Echo. Pass: 3 dock, 2 hold at waiting spots, 5 entries with `#` suffixes, no "launch queued" while the waiting drones are fuelled.
2. Identical names. In step 1, read the entry and escort lines. Pass: each repeated name shows ` #`. Note whether two suffixes collide.
3. Recall and relaunch cycles. Launch and recall 3 times, recompiling the drone PBs between cycles. Pass: entry count equals live drones each time.
4. Dock Control recompile. While 2 drones hold at waiting spots, recompile Dock Control. Watch the entry list for the next few seconds. Pass: entries stay listed (expected to fail per issue 1 if they vanish and return).
5. Destroyed or out of range. Destroy a waiting or approaching drone, or fly it out of range. Watch the clock. Pass: its entry stays at 120 s and is gone shortly after, and any booking it held goes to a waiting drone.
6. Sharing only when fuel is low. With 2 drones waiting and fuelled, watch for launches: none. Drain one waiting drone to just under 10% (and separately check exactly 10% if possible). Pass: one charged docked drone launches, only one, and no second sharing launch starts until the first is done.
7. Stuck or orbit. Watch any approach that does not close in. Pass: after about 20 s Dock Pilot Echo shows `No progress: re-planning`; after about 20 s more, `No progress: booking released`, and another waiting drone gets the connector. No endless orbit.
8. Waiting detour. Watch waiting drones. Pass: none stays on "Clearing mother hull" for more than about 40 s.
9. Combat Drone restart while docking. Recompile Combat Drone while a drone is approaching. Pass: Echo says `Dock Pilot flies`, state Docking, and the drone keeps closing in. Save and reload the world while docking and check the same.

## Evidence

- CI logs for runs 53228056664 and 53228067729.
- PC temp clone `%TEMP%\cd2-clone` at `bbbdb66`, temp APPDATA and pack folder under `%TEMP%`.
- Box clone `/workspace/cd2/repo`, mutation copy `/workspace/cd2/mut`.
- In-game steps not run by the tester.

## Recommendation

Fix this phase (Medium reload issue), or have the analyst accept it with the in-game check 4. Then run the in-game checklist.

## Re-test (fix round 1, a71ba1e)

### Scope

- PR #15 head is now `007d5fa`. It has moved past `a71ba1e`, and the later commit only adds the "Fix round 1" section to `docs/team/combat-drone/phase-02-dev-report.md` (`[skip ci]`).
- Commits since `bbbdb66`: `1bc8c25` test report, `a71ba1e` fixes, `007d5fa` dev report update.
- The committed test report at `1bc8c25` is identical to the tester's `/workspace/cd2/phase-02-test-report.md` from the first round.
- Diff `4bd5233..007d5fa` touches only Combat Drone, Dock Control, Dock Pilot, tests and docs. No Shared, AMSW, AMSM, Flight Systems or Combat Systems file. No LCD or menu code. No C# 7 syntax.

### Checks

| Check | Result | How you know |
|---|---|---|
| CI on `a71ba1e` | Pass | Push 53231984889 and pull_request 53231988923 both succeeded. The pull_request run tested merge `95b8e93` (a71ba1e into 73288a6). No run on `007d5fa` (docs only). |
| Test counts | Pass | Game-free 95 (net48 and net8.0), GameTests 62 + 1 skipped, AMSW 93 + 4 skipped, AMSM 71 + 4 skipped. Same on CI, the PC temp clone and the box. |
| Packs | Pass | PC temp clone and box, temp APPDATA, strip run on the pack copies: Combat Drone 33,201 chars / 36,861 bytes / CR 0 / spare 66,799. Dock Control 27,031 / 30,137 / 0 / 72,969. Dock Pilot 43,338 / 49,008 / 0 / 56,662. Matches Dev. Build exit 1 is only the post-build strip looking under the temp APPDATA because `output=` sent the pack elsewhere. |
| D-13 | Pass | AMSW 98,030 MATCH, AMSM 95,580 MATCH, Flight Systems 99,383 NEAR MATCH. Raw SHA-256 unchanged from the first round (AMSW `134d5bce…e8e1`, AMSM `183282c6…8bff`, Flight Systems `0b78c2a4…d7b7`). |
| Main copy and deployed scripts | Pass | Before and after: main copy on `refactor/consolidate-system-scripts` at `32eeff1`, same status and reflog, 53 deployed files identical. Space Engineers was not running. |

### Fix verdicts

1. Reload expiry: Fixed. `Dock Control/Domain/Ships.cs:123` sets `s.Seen = DockRules.LoadedSeen(_tick)`, and `LoadedSeen` returns the tick (`Registry.cs:28-31`). Load runs in the constructor, so `_tick` is 0 and the restored entry gets a full EntryExpireSec window. The 120 s boundary still holds: `Loaded_bound_entry_survives_until_entry_expire` (`DockRulesTests.cs:46-55`) checks 120 s not expired and 120 s + 1 expired, and changing `>` to `>=` fails it. Gap (Low): removing the call at `Ships.cs:123` leaves all tests passing, because the test only checks the helper.
2. T3: Fixed. `Combat Drone/Features/Comms.cs:102` calls `MotherRecv.TryReceive`, which checks unicast, bound PB and message type, then calls `MotherRead.Read` (`MotherRecv.cs:23-26`). The tests call `MotherRecv.TryReceive` (`MotherReadTests.cs`), and the 17-field test also checks a broadcast is rejected. Removing the unicast/bound gate fails the 17-field test. Dropping the unicast and bound checks from `OnMsg` is no longer possible without changing `MotherRecv`, so the tested path is the real receiver path.
3. Goal-reached clause: Fixed. `DockRulesTests.cs:133-134` adds `Progressed(6, 8)` true and `Progressed(7, 8)` false. Removing `dist <= ReachM` (`Progress.cs:12`) fails the test.
4. Guard tests: Fixed at helper level. `Registry_merge_prefers_grid_over_pb` covers `PickMerge` (`Registry.cs:34-37`, used at `Ships.cs:68`). `Sharing_blocks_while_a_launch_is_pending` covers `ShareBlockedByLaunch` (`Registry.cs:39-42`, used at `Launch.cs:95`). `Watchdog_replans_before_release` covers `DockWatch.Next` (`Progress.cs`, used at `Approach.cs:490`). `Hand_flag_round_trips_in_storage` covers `HandStore` (`State.cs` save and load). Each fails under its mutation, including reordering re-plan and release, and not saving `H|1`.
5. Suffix: Fixed in code. `SuffixDigits` (`Registry.cs:49-59`) pads to the requested digits, so ids under 4 digits are fine. `ShipSuffix` and `EscortSuffix` (`Status.cs`) start at 4 digits and add one digit while another current entry has the same suffix, up to 18. `SuffixSep` (`Registry.cs:68-72`) uses ` /` when the name contains `#`. The suffix is computed from the grid ids each time the echo is built, so it is deterministic and the same after a reload with the same entries. It is Echo text only, with no length limit involved; the longest suffix is the full id. A name that already ends in a suffix-like pattern gets the suffix appended again when it is a duplicate, which is acceptable. The test covers a last-4 clash resolved at 5 digits, ids under 4 digits (`0007`) and a name with `#`. Gap (Low): the growth loop itself is not tested. Making `ShipLabel` skip `ShipSuffix`, or stopping the loop at 5 digits, leaves all tests passing.
6. `combat-drone.md:30` now lists `H|1` while Dock Pilot flies. Fixed.

### Mutation table

| Test | Mutation | Result |
|---|---|---|
| Loaded_bound_entry_survives_until_entry_expire | Dev 1: LoadedSeen returns -99999 | Fails (good) |
| Loaded_bound_entry_survives_until_entry_expire | expiry `>` to `>=` | Fails (good) |
| (none) | remove `s.Seen = DockRules.LoadedSeen(_tick)` in LoadShips | All tests pass (Low gap) |
| Progress_needs_five_metres_or_goal_reached | Dev 2: remove `dist <= ReachM` | Fails (good) |
| Registry_merge_prefers_grid_over_pb | Dev 3: PickMerge returns the PB index | Fails (good) |
| Sharing_blocks_while_a_launch_is_pending | Dev 4: ShareBlockedByLaunch returns false | Fails (good) |
| Watchdog_replans_before_release | Dev 5: DockWatch.Next always releases | Fails (good) |
| Watchdog_replans_before_release | swap re-plan and release | Fails (good) |
| Hand_flag_round_trips_in_storage | Dev 6: LoadHand never sees `H\|1` | Fails (good) |
| Hand_flag_round_trips_in_storage | SaveHand never writes `H\|1` | Fails (good) |
| Suffix_grows_until_unique_and_hash_names_use_slash | Dev 7: SuffixSep always ` #` | Fails (good) |
| Suffix_grows_until_unique_and_hash_names_use_slash | SuffixClash never clashes | Fails (good) |
| (none) | ShipLabel uses the plain 4-digit suffix | All tests pass (Low gap) |
| (none) | ShipSuffix loop stops at 5 digits | All tests pass (Low gap) |
| Receiver_17_field_MSTA_sets_hasBox_false | remove unicast/bound gate in TryReceive | Fails (good) |
| Receiver_17_field and Receiver_26_field | TryReceive skips MotherRead | Both fail (good) |
| Receiver_17_field_MSTA_sets_hasBox_false | hasBox starts true | Fails (good) |
| Old_straight_line rear and far (T1) | NextWaypoint returns the slot | Both fail (good) |
| Sticky_side (T2) | force a fresh side choice | Fails (good) |
| Stuck_booking_releases_when_not_closer | Closer without 5 m; `>` to `>=` | Fails each (good) |
| Sharing_only_when_waiting_drone_needs_fuel | `<` to `<=` | Fails (good) |
| Bound_not_docked_expires_after_entry_timeout | `>` to `>=` | Fails (good) |
| (none) | DREL `B` branch disabled | All tests pass; DREL code unchanged since `4bd5233` (`Dock Control/Features/Comms.cs:81`), compatibility as in the first round |

### Remaining issues

- Low: the reload fix call site `Dock Control/Domain/Ships.cs:123` is not covered; removing it leaves all tests passing.
- Low: the suffix growth loops in `Dock Control/Features/Status.cs` (`ShipSuffix`, `EscortSuffix`) are not covered.
- Pending: in-game checklist from the first round, including step 4 (Dock Control recompile while drones wait).

### Recommendation

Offline checks pass with two Low test gaps. Run the in-game checklist before the next phase.

## Re-test (fix rounds 2+3, 5e9dd45)

### Scope

- PR #15 head is now `e8ffb7e`. It has moved past `5e9dd45`; the later commit only adds the "Fix round 3" section to the dev report (`[skip ci]`). Fix 2 code is `be792e0`.
- The committed report at `7ae3356` is identical to the tester's `/workspace/cd2/phase-02-test-report.md` after the fix round 1 re-test.
- Diff `007d5fa..e8ffb7e`: Combat Drone (`ReturnClear.cs`, `DockHandoff.cs`, csproj), Dock Pilot (new `OverrideOwn.cs`, `State.cs`, `Approach.cs`, `Comms.cs`, `Flight.cs`, `Handoff.cs`, `Launch.cs`, `Status.cs`, `Program.cs`, `DockRun.cs`, csproj), tests and docs. Dock Control, Shared, AMSW, AMSM and Flight Systems unchanged since `007d5fa` and `a71ba1e`. No LCD or menu code. No C# 7 syntax.

### Checks

| Check | Result | How you know |
|---|---|---|
| CI on `5e9dd45` | Pass | Push 53247662682 and pull_request 53247667200 both succeeded. The pull_request run tested merge `148cc3a`. No run on `e8ffb7e`. |
| Test counts | Pass | Game-free 104, GameTests 71 + 1 skipped, AMSW 93 + 4 skipped, AMSM 71 + 4 skipped. Same on CI, the PC temp clone (`run-game-tests.ps1 -SeBin`) and the box. |
| Packs | Pass | PC temp clone and box, temp APPDATA, strip on the pack copies: Combat Drone 33,357 chars / 37,033 bytes / CR 0 / spare 66,643. Dock Control 27,031 / 30,137 / 0 / 72,969. Dock Pilot 44,504 / 50,294 / 0 / 55,496. Matches Dev. |
| D-13 | Pass | AMSW 98,030 MATCH, AMSM 95,580 MATCH, Flight Systems 99,383 NEAR MATCH. Raw SHA-256 unchanged from earlier rounds. |
| References | Pass | GameTests references `Sandbox.Common` and `VRage` by `HintPath` `$(SE_BIN)\...` inside `ItemGroup Condition="'$(SE_BIN)' != ''"` (`tests/GridSystems.GameTests/GridSystems.GameTests.csproj:42-55`). `Sandbox.Common.dll` is copied to the test output only (`:63-65`). `Sandbox.Common.dll` is listed in `tests/se-dll-subset.txt`. CI cache key `se-ds-dlls-298740-26815074-n19-eb1cec52` hit on both runs. No DLL is tracked in the repo, and the temp clone stayed clean after the runs. |
| Main copy and deployed scripts | Pass | Before and after: main copy on `refactor/consolidate-system-scripts` at `32eeff1`, same status and reflog, 53 deployed files identical. Space Engineers was not running. |

### Fix round 2 criteria

- Dock Pilot zeroes every thruster and gyro override on its construct whenever it takes control: Pass in code. `ClearConstructOverrides` (`Dock Pilot/Features/Flight.cs:9-15`) rescans thrusters and gyros on the construct, then calls `ClearThrustOverrides` and `ClearGyroOverrides`.
  - Fresh dock: `DockRun.cs:30`, Idle to Request.
  - Dock while active (G2): `DockRun.cs:21-24`, clears before returning.
  - First Main after reload into Request (G1): `State.cs:75-76` sets `_reloadClear`; `Program.cs:35-39` clears and sets the flag false first, so it runs once, not every tick. If the PB is a copy, `LoadState` returns early (`State.cs:60`) and nothing is cleared, which is fine for a copy.
  - Launch start: `Launch.cs:38`.
  - Hand-back: `Handoff.cs:11`.
  - Docked completion: `Approach.cs:167`.
- Does not fight Combat Drone while CD owns flight: Pass. Every call is inside a Dock Pilot takeover, launch, hand-back or docked path. Reload clears only when the restored state is Request. After launch, Dock Pilot saves Launch, which restores as Idle, so no clear on reload while CD flies.
- Combat Drone clears all overrides on launched and dockfail (G3): Pass. `Combat Drone/Features/DockHandoff.cs:48-60`.
- R1 report grid falls back to the last connector grid: Pass. `Dock Pilot/Features/Comms.cs:65-72`, `OverrideOwn.ReportGrid` (`OverrideOwn.cs:50-54`). When both are missing it reports the PB grid, as before. `_gridId` is not saved, so after a reload with the connector missing the first report uses the PB grid until the connector is seen again (Dev notes this).
- Sharing unchanged: Pass. Dock Control unchanged.
- Tests fail if clears are removed: Partial. All 17 of Dev's mutations fail. The call-site test is a source-text check (`OverrideOwnTests.cs:75-100`). Removing the gyro clear or the thrust clear inside `ClearConstructOverrides` (`Flight.cs:13-14`), removing `_reloadClear = false` (`Program.cs:37`), or emptying Combat Drone `ClearAllOverrides` is not caught (Low).
- Scripts under 100,000, C# 6, no LCD/menu, D-13: Pass.

### Fix round 3 criteria

- Keep the progress watchdog: Pass. `Approach.cs:249`, unchanged.
- Temporary Echo line while approaching: Pass, with a note. `Dock Pilot/Features/Status.cs:19-29`. Shown only when `_transit && _st == Approach` with a beacon and controller. Format: `HP GPS:HP:<x>:<y>:<z>: ax <fx>,<fy>,<fz> d <distance m> c <closing m/s>`. Example: `HP GPS:HP:-20.00:83.75:55.00: ax 0.00,1.00,0.00 d 648 c 0.1`. Built only when the cached Echo is rebuilt (every 30 ticks or on a state change), a few string allocations then. The code has no "temporary" comment or removal note; only the dev report says it is temporary (Low).
- Do not change the hover formula: Pass. `Beacon.cs:112-121` unchanged.
- Geometry tests for top, rear, left tip, right tip, inward: Pass. `HighApproachTests.cs:33-63`. Each asserts the high point is outside the hull-padded box, lies on the outward normal (dot > 0.999), and the straight line from 650 m out on that side does not enter the padded box. Right tip is a mirror, since the save has no right-tip block. The inward case passes the outward normal +X directly, so it does not test how the beacon axis is chosen for an inward-facing block.
- Simulated approach from 650 m reaches within 6 m: Pass. Four sim tests (`:65-95`) use `ComputeApproachVelocity`, `SumThrustAxes` and `ApplyVelocityControl` from the real `Shared/FlightMath.cs`, linked by path (`GridSystems.GameTests.csproj:31`), unchanged. The sim misses a velocity-gain scale of 10, because it still arrives within 6 m. It catches sign flips, axis swaps and a forward flip.

### Mutation table

| Test | Mutation | Result |
|---|---|---|
| Fresh_dock_clears_leftover_overrides | Dev 1: ClearOnFreshDock false | Fails |
| Dock_while_active_clears_leftover_overrides | Dev 2: ClearOnDockWhileActive false | Fails |
| Reload_into_request_clears_leftover_overrides | Dev 3: ClearOnReloadRequest false | Fails |
| Launch_start_clears_leftover_overrides | Dev 4: ClearOnLaunch false | Fails |
| Hand_back_clears_leftover_overrides | Dev 5: ClearOnHandBack false | Fails |
| Docked_completion_clears_leftover_overrides | Dev 6: ClearOnDocked false | Fails |
| Combat_drone_clears_on_launched_and_dockfail | Dev 7: OnLaunched false | Fails |
| Combat_drone_clears_on_launched_and_dockfail | Dev 8: OnDockfail false | Fails |
| all clear tests | Dev 9: Apply leaves thrust overrides | All 7 fail |
| Missing_connector_keeps_last_grid_id | Dev 10: ReportGrid ignores last grid | Fails |
| Clear_call_sites_stay_in_the_scripts | Dev 11: remove active-dock call | Fails |
| Clear_call_sites_stay_in_the_scripts | Dev 12: remove reload call | Fails |
| Clear_call_sites_stay_in_the_scripts | Dev 13: remove launched call | Fails |
| Clear_call_sites_stay_in_the_scripts | Dev 14: remove dockfail call | Fails |
| Clear_call_sites_stay_in_the_scripts | Dev 15: remove hand-back call | Fails |
| Clear_call_sites_stay_in_the_scripts | Dev 16: remove docked call | Fails |
| Clear_call_sites_stay_in_the_scripts | Dev 17: remove thruster scan | Fails |
| Clear_call_sites_stay_in_the_scripts | remove fresh-dock call (`DockRun.cs:30`) | Fails |
| Clear_call_sites_stay_in_the_scripts | remove launch call (`Launch.cs:38`) | Fails |
| Clear_call_sites_stay_in_the_scripts | remove gyro scan (`Flight.cs:12`) | Fails |
| Clear_call_sites_stay_in_the_scripts | never set `_reloadClear` (`State.cs:76`) | Fails |
| (none) | remove `ClearGyroOverrides` in `ClearConstructOverrides` (`Flight.cs:14`) | All pass (Low gap) |
| (none) | remove `ClearThrustOverrides` in `ClearConstructOverrides` (`Flight.cs:13`) | All pass (Low gap) |
| (none) | remove `_reloadClear = false` (`Program.cs:37`), clear every tick | All pass (Low gap) |
| all clear tests | Apply leaves gyro overrides | All 7 fail |
| Missing_connector_keeps_last_grid_id | ReportGrid returns PB grid | Fails |
| (none) | Combat Drone ClearAllOverrides leaves thrust | All pass (Low gap) |
| Old_straight_line rear and far (T1) | NextWaypoint returns the slot | Both fail |
| Sticky_side (T2) | force fresh side | Fails |
| Stuck_booking | Closer without 5 m; `>` to `>=` | Fails each |
| Sharing_only_when_waiting | `<` to `<=` | Fails |
| expiry tests | `>` to `>=` | Both fail |
| Loaded_bound_entry_survives_until_entry_expire | LoadedSeen returns -99999 | Fails |
| Suffix test | SuffixSep always ` #`; SuffixClash never | Fails each |
| Hand_flag_round_trips_in_storage | LoadHand never sees `H\|1` | Fails |
| Watchdog_replans_before_release | always release | Fails |
| (none) | DREL `B` branch disabled | All pass; Dock Control unchanged since `a71ba1e` |

### Sim mutations (scratch copy of Shared/FlightMath.cs, not committed)

| Mutation | Sim tests failing |
|---|---|
| velocity gain sign flipped (`FlightMath.cs:100`) | 4 of 4 |
| velocity gain x10 | 0 of 4 (missed; still reaches within 6 m) |
| approach gain sign flipped (`:65`) | 4 of 4 |
| swap Right/Up in force mapping (`:110-111`) | 4 of 4 |
| flip Backward (`:112`) | 2 of 4 (the two identity-orientation rear cases pass) |
| approach direction flipped (`:67`) | 4 of 4 |
| thrust push direction sign flipped (`:129`) | 4 of 4 |

### Remaining issues

- Low: `Dock Pilot/Features/Flight.cs:13-14`. No test fails if the thrust clear or the gyro clear inside `ClearConstructOverrides` is removed.
- Low: `Dock Pilot/Program.cs:37`. No test fails if the reload clear repeats every tick.
- Low: Combat Drone `ClearAllOverrides` body is not covered by a test.
- Low: `Dock Pilot/Features/Status.cs:19-29` has no temporary or removal note in code.
- Note: the sim checks arrival within 6 m, not overshoot or oscillation, so a 10x velocity gain passes.
- Carried Low gaps from fix round 1: LoadShips call site and suffix growth loop untested.
- Pending: in-game checklist.

### In-game checklist additions

10. Recompile Dock Pilot mid-approach. Setup: one fighter recalled and approaching, Dock Pilot Echo "To high approach". Action: recompile Dock Pilot on that fighter. Watch: thruster override sliders and gyro override in the terminal, Dock Pilot Echo state, distance. Pass: no thruster or gyro keeps an override Dock Pilot is not commanding, the drone re-requests or resumes and closes in, and there is no runaway thrust. Fail: a leftover override stays, the drone drifts or accelerates away, or it never re-requests.
11. Overrides after launch hand-back. Setup: a docked fighter. Action: launch it from Dock Control and wait until Combat Drone Echo says "Combat Drone flies". Watch: each thruster's override slider and each gyro's override in the terminal, just after hand-back and before Combat Drone starts patrol. Pass: every thrust override is 0 and every gyro override is off, or only the overrides Combat Drone is commanding for its own flight. Fail: a thruster or gyro keeps an override from Dock Pilot.
12. Orbit read. Setup: recall the fighters so one goes to the rear connector and orbits or holds "To high approach". Action: while it says "To high approach", record for 30 s or more:
    - the exact Dock Pilot HP line, field by field: `HP GPS:HP:<x>:<y>:<z>:` is the high approach point in world coordinates; `ax <fx>,<fy>,<fz>` is the beacon axis (outward connector normal); `d` is the distance from the controller to that point; `c` is the closing speed along the line to the point, relative to the carrier, positive when closing;
    - whether the GPS coordinates in the HP line stay fixed relative to the carrier (add a GPS at those coordinates);
    - whether `c` stays near 0;
    - which connector EntityId the drone is cleared to, from Dock Control.
    Reading: if the HP GPS moves while the carrier is still, the beacon pose or axis is the cause. If the HP GPS stays fixed and `c` stays near 0 while `d` does not fall, the steering is the cause. If `ax` is not the outward normal of that connector, the axis is wrong. If `d` stays near 648 and `c` is near 0, the drone is circling at that radius.

### Recommendation

Offline checks pass with Low test gaps. Run the in-game checklist, including steps 10-12, before the next phase.
