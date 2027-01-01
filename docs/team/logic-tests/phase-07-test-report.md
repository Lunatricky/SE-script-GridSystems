# Phase 07 test report: honeycomb layouts and phase 06 follow-ups

Written by the tester.

## Phase

- Number: 07
- Brief: `docs/team/logic-tests/phase-07-brief.md` (base branch `cursor/logic-tests-06-896f`, commit `1922f72`)

## Result

**CLEAN.** Every acceptance criterion holds, and CI is green on the code head `9ae2cae`. The final commit `b25303b` only adds the dev report and carries `[skip ci]`. The PR head has not moved (`git ls-remote`: `refs/pull/9/head` and `cursor/logic-tests-07-e552` are both `b25303b3594b8e6ddcf11e391dbd107c49b8a611`).

The phase 06 follow-ups are done: `Older_receiver_tails_still_pass_minimums` now feeds a real receiver, the `FmtObb` round trip checks `f`, `u` and `h`, and the JOB and DBCN OBB checks cover all 9 components. Each of these was confirmed by a mutation that makes the test fail.

Dead data confirmed: AMSW `HexPacking` (S| index 9) and AMSM P| index 11 are stored and parsed, but no placement path reads their values.

Nothing blocks the next phase. The `skip_game_dlls` dispatch run, the D-30 path and the `TickHoldHover` OBB leftover from phase 06 stay carried forward. This phase did not touch `TickHoldHover` or any script file.

## What was tested

- PR #9 in `SE-script-GridSystems`: `cursor/logic-tests-07-e552` into `cursor/logic-tests-06-896f`. Open, not merged. Head `b25303b`. Base `1922f72`, still the tip of the base branch.
- `git show --stat b25303b`: only `docs/team/logic-tests/phase-07-dev-report.md` (192 added lines). So `9ae2cae` is the last commit that changes code.
- CI on `9ae2cae`: PR run https://github.com/Lunatricky/SE-script-GridSystems/actions/runs/53101463932 and push run https://github.com/Lunatricky/SE-script-GridSystems/actions/runs/53101452541.
- Commits on the branch: `195c84a`, `4e6f876`, `9ae2cae`, `b25303b`.

## Checks run

CI first, then the diff, then each criterion, then the lattice table, coverage and mutations, dead data, receiver tails, OBB checks, local runs (Linux box and the user's Windows PC), and judgment.

### CI

| Check | Result | How you know |
|---|---|---|
| Runs on `9ae2cae` | Pass | Two runs, both `completed` / `success`, each with jobs `test` and `game-tests` `success`. `b25303b` has no runs, as expected with `[skip ci]`. |
| PR run 53101463932 | Pass | `pull_request`, head `9ae2cae`, `success`. 06:35:45 to 06:37:09 (UTC). The log checked out the merge of `9ae2cae` into `1922f72` ("HEAD is now at 61d61ac Merge 9ae2cae... into 1922f72..."). |
| Push run 53101452541 | Pass | `push`, head `9ae2cae`, `success`. 06:35:38 to 06:37:55 (UTC). |
| Game-free `net48` | Pass | PR and push: `Passed!  - Failed:     0, Passed:    82, Skipped:     0, Total:    82`. |
| Game-free `net8.0` | Pass | PR and push: `Passed!  - Failed:     0, Passed:    82, Skipped:     0, Total:    82`. |
| `GridSystems.GameTests` | Pass (unchanged) | PR and push: 47 passed, 1 skipped, 48 total. Skipped: `ScriptIniRuleTests.R3_ForeignByteForByte` (`bug:`). |
| `AMSW.LogicTests` | Pass | PR and push: 93 passed, 4 skipped, 97 total. Phase 06: 85 passed of 89. |
| `AMSM.LogicTests` | Pass | PR and push: 70 passed, 4 skipped, 74 total. Phase 06: 53 passed of 57. |
| Skips | Pass | Same nine skips as phase 06 in both runs: GameTests `R3_ForeignByteForByte`; AMSW `TryParseObb_weak_axes_leave_defaults` plus three Custom Data `bug:` skips; AMSM three Custom Data `bug:` skips plus `D_4_9_under_de_DE_is_rejected`. No new skips. |
| Culture | Pass | New classes `ShaftPlanLayoutTests`, `VeinPlannerLayoutTests`, `ReceiverTailTests` and their discovery wrappers carry `[InvariantCulture]`. |
| Cache | Info | PR game job hit `se-ds-dlls-298740-26815074-n19-eb1cec52`. Push game job: cache not found, then a fresh download. |
| Artifacts | Pass | Game job uploads `TestResults-game`; game-free job uploads `TestResults`. Both `upload-artifact` steps use `path: TestResults`. The workflow is unchanged from the base. |

The counts match the dev report (game-free 82/82 both targets, GameTests 47+1, AMSW 93+4, AMSM 70+4, no new skips). The dev report cites both runs on `9ae2cae`.

### Diff scope

`git diff --stat 1922f72 HEAD`: 5 files, 1481 insertions, 30 deletions. `git diff --name-status 1922f72 HEAD`:

```text
A  docs/team/logic-tests/phase-07-dev-report.md
A  tests/AMSM.LogicTests/ReceiverTailTests.cs
A  tests/AMSM.LogicTests/ShaftPlanLayoutTests.cs
M  tests/AMSW.LogicTests/AmsProtocolFormatTests.cs
A  tests/AMSW.LogicTests/VeinPlannerLayoutTests.cs
```

Every path is under `tests/` or `docs/team/logic-tests/`.

### Acceptance criteria

| # | Criterion | Result | Reason / evidence |
|---|---|---|---|
| 1 | Branch and PR follow D-42 | Pass | PR #9 is open, base `cursor/logic-tests-06-896f` at `1922f72`. PRs #3 to #8 are all still open, so this is the lowest unmerged base. |
| 2 | Deployed output unchanged | Pass | See Diff scope. `git diff --quiet 1922f72 HEAD` over the script folders reports no change. Nothing under `tests/` is compiled into a script. |
| 3 | No binaries, no copied sources, artifacts only `TestResults` | Pass | No `.dll`, `.exe` or `.pdb` in the diff. Content hashes of every `.cs` file under `tests/` compared with every script `.cs` file: 0 matches. Every `Compile Include` that points outside a test project has `Link=`. No test project file changed. |
| 4 | Lattice offsets, both scripts, same table | Pass | Both projects hold 32 literal rows. The extracted rows are identical (sha256 `b35ac243f34b7fce0421dcc34e9331e23733516b02b0603db88090f7efde16e4` for both). An independent recomputation of x = SpacingX·q + RowShiftX (r odd), y = SpacingY·r + ColShiftY (q odd) gives 32 rows and 0 mismatches. The table covers square, brick (`RowShiftX = SpacingX/2`), negative q and r including odd negative rows, `SpacingX ≠ SpacingY` (5, 3), and nonzero `ColShiftY` (1.5 and 1). Mutating the row shift in each script fails that script's `Lattice_offsets_match_shared_table`. |
| 5 | World axes, both | Pass | AMSM `World_axes_hand_example_missing_parallel_and_near_VUp` and `CellWorld_short_dig_returns_Origin_on_both_sides_of_0_25`; AMSW `World_axes_hand_example_missing_parallel_and_near_VUp`. Both cover the hand example, a missing hint, a parallel hint and a dig direction near `VUp`. |
| 6 | Clamps | Pass | AMSM `Begin_clamps_spacing_standoff_and_max_depth_on_both_sides` and `Deserialize_clamps_spacing_standoff_and_max_depth_on_both_sides`; AMSW `Reset_clamps_spacing_standoff_and_max_depth_on_both_sides` and `Deserialize_clamps_spacing_standoff_and_max_depth_on_both_sides`. Spacing 0, -1, 1.5, 1.51 and NaN; standoff 6 → 16 and 6.01 stays; depth 4.99 → 10 and 5 stays. Bounds: `NoteSafe_and_NoteOre_bounds_on_both_sides` (AMSM) and `NoteOreDepth_and_ExpandSafeStandoff_bounds_on_both_sides` (AMSW). Changing each comparison (`>` to `>=` for spacing and standoff, `>=` to `>` for depth) fails both clamp tests on that side. |
| 7 | Seeding | Pass | `Seed_rings_1_and_2_exact_sets_on_square_and_brick` (hand sets in comments), `Seed_rings_1_to_5_have_no_duplicates_and_match_the_radius` (no duplicates, every cell inside the radius, every lattice cell inside the radius present, scanned over q, r in -20..20), `SeedForWorkers_noop_stop_resume_and_63_ring_cap` (count ≤ 1, inactive, stop after ring 1 for count 2, resume skips dug and assigned, cap: `SeedForWorkers(1000000)`, `OpenRing(63)` adds nothing, `OpenRing(64)` adds cells), `OpenRing_ignores_rings_below_1_and_inactive_plans`. Cap mutation `ring < 64` → `ring < 63` fails the cap test. Radius mutation fails the exact-set and property tests. |
| 8 | Neighbours | Pass | `Neighbours_match_hand_sets_spacing_expand_and_repeat`: hand sets for (0,0) and (0,1), pairwise spacing, `expand == false` adds none, repeat result only updates ore and safe standoff. Flipping the odd-row offset sign fails it. |
| 9 | Spacing property | Pass | `Spacing_property_holds_for_rings_1_to_5`: brick uses `min(SpacingX, √(RowShiftX² + SpacingY²))`, square uses `min(SpacingX, SpacingY)`. |
| 10 | Pick and assign | Pass | `Pick_nearest_first_ties_keep_queue_order_and_allowed_skips` (nearest is index 1; first tie skipped picks index 2; short `allowed` picks index 0; all false returns false) and `Assign_same_worker_index_refuse_and_pause` (same worker same cell, `NextIndex`, worker 0 / inactive / empty refused, `Pause` returns assigned cells). Tie-break mutation `<` → `<=` fails the pick test. |
| 11 | Lattice Storage | Pass, with a note | AMSM `Storage_round_trip_exact_P_old_headers_and_P_after_F`: exact 25-field `P|` text including 3-decimal rounding (`1.23456` → `1.235`), old headers of 18, 21 and 23 fields, `P|` after `F|` wipes the queue. AMSW `Storage_S_round_trip_and_older_tails`: exact 21-field `S|` text and 18-, 19-, 20- and 21-field tails. `HexPacking_true_and_false_give_identical_CurrentEntryPos`. Note: the `F|`/`A|`/`U|` part of the round trip compares frontier and visited counts only, and the setup finishes the assigned cell, so `A|` is empty. See Judgment. |
| 12 | Phase 06 notes | Pass | Receiver tails, `FmtObb` and OBB components: see the sections below. |
| 13 | Skips | Pass | No new skips. The existing skips are `bug:` skips plus the existing `test-time only:` skip. |
| 14 | CI on the final PR head | Pass | See CI. AMSW 93 > 85 and AMSM 70 > 53 compared with phase 06; game-free 82 and GameTests 47+1 unchanged. |
| 15 | Local check | Pass | Box and Windows counts equal CI. See the local-run sections. |
| 16 | No personal names, usernames or machine names | Pass | Added files and commit messages contain none. The commit trailer names the repository account, as in earlier phases. |

### Lattice table and mutations

All mutations were made in a scratch copy (`git archive` of the head) and reverted by recreating the copy. The PR tree was not changed.

| Mutation | Side | Result |
|---|---|---|
| Baseline, `ShaftPlanLayout` filter | AMSM | 15/15 pass |
| `CellOffset`: drop the odd-row `RowShiftX` | AMSM | Fail: `Lattice_offsets_match_shared_table`, `Neighbours_match_hand_sets_spacing_expand_and_repeat`, `Seed_rings_1_and_2_exact_sets_on_square_and_brick` |
| `CurrentEntryPos`: drop the odd-row `RowShiftX` | AMSW | Fail: `Lattice_offsets_match_shared_table` |
| `SeedForWorkers` cap `ring < 64` → `ring < 63` | AMSM | Fail: `SeedForWorkers_noop_stop_resume_and_63_ring_cap` |
| Ring radius `+ 0.05` → `+ 0.5` | AMSM | Fail: `Seed_rings_1_and_2_exact_sets_on_square_and_brick`, `Seed_rings_1_to_5_have_no_duplicates_and_match_the_radius` |
| Neighbour odd-row offset sign flipped | AMSM | Fail: `Neighbours_match_hand_sets_spacing_expand_and_repeat` |
| Pick tie-break `score < bestScore` → `<=` | AMSM | Fail: `Pick_nearest_first_ties_keep_queue_order_and_allowed_skips` |
| Spacing clamp `> 1.5` → `>= 1.5` (Begin/Reset and Deserialize) | AMSM and AMSW | Fail: both clamp tests on each side |
| Standoff clamp `> 6.0` → `>= 6.0` | AMSM and AMSW | Fail: both clamp tests on each side |
| Depth clamp `>= 5.0` → `> 5.0` | AMSM and AMSW | Fail: both clamp tests on each side |
| JOB minimum `p.Length >= 13` → `>= 14` (`AMSW/Features/Comms.cs` line 254) | AMSW | Fail: `Older_receiver_tails_still_pass_minimums` |
| REG minimum `p.Length >= 10` → `>= 11` (`AMSM/Features/DockBeacon.cs` line 69) | AMSM | Fail: `Older_REG_tail_is_accepted_and_missing_fields_keep_defaults` |
| STAT minimum `p.Length >= 10` → `>= 11` (`AMSM/Features/DockBeacon.cs` line 182) | AMSM | Fail: `Older_STAT_tail_is_accepted_and_missing_fields_keep_defaults` |
| `FmtObb`: `f.Y` written as `f.X` | Shared | Fail: `FmtObb_TryVec_and_TryParseObb_round_trip`, `EncodeJob_and_EncodeJobTail_match_AMSW_receiver_indexes`, `EncodeDockBcn_matches_AMSW_receiver_indexes` |
| `FmtObb`: `u.Z` written as `u.X` | Shared | Fail: the same three tests |
| `FmtObb`: `h.Y` written as `h.X` | Shared | Fail: the same three tests |
| AMSM parsed hex flipped (`hex = 1 - hex` after `ShaftPlan.cs` line 469) | AMSM | All 15 pass: the parsed value is unused |
| AMSM serializer writes `\|1\|` instead of `\|0\|` at P| index 11 | AMSM | Fail only `Storage_round_trip_exact_P_old_headers_and_P_after_F`, on the exact `P|` text. No position assertion failed. |
| AMSW `HexPacking` forced false on write, inverted on load | AMSW | Fail: `HexPacking_true_and_false_give_identical_CurrentEntryPos` and `Storage_S_round_trip_and_older_tails`, both on assertions about the flag itself, not on a position |
| AMSW `CurrentEntryPos` made to depend on `HexPacking` (+0.001 when true) | AMSW | Fail: `HexPacking_true_and_false_give_identical_CurrentEntryPos`, `Lattice_offsets_match_shared_table`, `World_axes_hand_example_missing_parallel_and_near_VUp`. So the identity test would catch a placement read. |

### Dead data: HexPacking and P| index 11

**AMSW `HexPacking` (S| index 9).** Every mention in script code:

- `AMSW/Domain/VeinPlanner.cs` line 19: field default `Yes`.
- Line 106: `Reset` stores the argument.
- Line 148: `Serialize` writes it at S| index 9.
- Line 190: `DeserializeLine` stores the parsed value.
- `AMSW/Features/MiningOps.cs` line 495: a job update stores it.

No other script line reads it. `CurrentEntryPos` (lines 210–218) uses `SpacingX`, `SpacingY`, `RowShiftX`, `ColShiftY`, `CurrentQ` and `CurrentR` only. The value is dead for placement. One caveat: line 175 rejects the whole S| line if index 9 is not an integer, so the field still gates loading, but its value is not used.

**AMSM P| index 11.** `ReadHeader` declares `hex` at `AMSM/Domain/ShaftPlan.cs` line 457 and parses `p[11]` at line 469. `hex` is not used again anywhere in the file. `Serialize` writes the constant `|0|` at line 393. As with S| index 9, a non-integer at index 11 rejects the header (line 469), but the value is not used. The other `p[11]` reads in AMSM (`WorkerRegistry.cs` line 229, `DockBeacon.cs` lines 103 and 224, `Lidar.cs` line 137) are other message formats, not the `P|` header.

Mutation: flipping the parsed AMSM hex leaves all layout tests passing. Changing the serialized constant only changes the exact `P|` text. The existing storage test also loads headers with hex 0 and hex 1 and checks `CellOffset(0, 1)` is the same. Verdict: both fields are dead data, as the dev report says.

### Receiver tails

`Older_receiver_tails_still_pass_minimums` (AMSW) now builds a 13-field JOB, enqueues it on the fixture unicast queue and calls `ProcessIncomingIgc`. It asserts the queue was drained, `_activeJobId` 22, `_motherPbId` 303, `HasPlan`, origin, depth and standoff, and the defaults for the missing tail (auto spacing, drill-head hex, shaft (0,0) index 1, `MotherUp` zero, no mother bounds, no OBB, shifts 0, no ore depths).

`ReceiverTailTests` (AMSM) cuts REG and STAT to 10 fields, enqueues each and calls `ProcessIncomingIgc`. REG asserts the worker was registered with the 10-field body and that spacing, hull, shifts and `HasHead` keep defaults. STAT asserts the body and that telemetry, dock, shadow and plane depth keep defaults.

Raising each minimum by 1 fails the matching test (table above). Verdict: the test is real.

### OBB checks

`FmtObb_TryVec_and_TryParseObb_round_trip` now uses `DistinctObb()` and asserts all three components of `f`, `u` and `h`. The JOB check calls `AssertObbFields(p, 19, ...)` and the DBCN check `AssertObbFields(p, 22, ...)`, which compare all 9 components. Mutating `f.Y`, `u.Z` or `h.Y` in `FmtObb` fails the round trip and both index checks. Verdict: pass.

### Local run on the Linux box (.NET SDK 8, Mono, Dedicated Server DLLs)

- Game-free, `SE_BIN` unset: `net48` 82/82 and `net8.0` 82/82.
- With `SE_BIN` set to the Dedicated Server folder: GameTests 47 passed, 1 skipped, 48 total; AMSW 93 passed, 4 skipped, 97 total; AMSM 70 passed, 4 skipped, 74 total. All exit 0. Same as CI.

### Local run on the user's Windows PC

- Space Engineers was not running (`tasklist`: no `SpaceEngineers.exe` or `SpaceEngineersDedicated.exe`).
- Main working copy before: branch `refactor/consolidate-system-scripts`, HEAD `32eeff1`, with staged Combat Systems files, unstaged AMSM/AMSW changes and untracked recipe and blueprint files.
- `git fetch origin cursor/logic-tests-07-e552` gave `FETCH_HEAD` `b25303b`. The detached worktree `%TEMP%\st7-wt` was at `b25303b3594b8e6ddcf11e391dbd107c49b8a611`.
- `powershell -NoProfile -File tests/run-game-tests.ps1 -SeBin "<install>\Bin64"`, exit 0:

```text
Passed!  - Failed:     0, Passed:    47, Skipped:     1, Total:    48, Duration: 1 s - GridSystems.GameTests.dll (net48)
Passed!  - Failed:     0, Passed:    93, Skipped:     4, Total:    97, Duration: 1 s - AMSW.LogicTests.dll (net48)
Passed!  - Failed:     0, Passed:    70, Skipped:     4, Total:    74, Duration: 4 s - AMSM.LogicTests.dll (net48)
```

- The skipped tests are the same as in CI.
- Game-free tests on the same worktree, `SE_BIN` unset: `net8.0` 82/82 and `net48` 82/82, exit 0.
- Cleanup: after the game run, `git worktree remove --force` unregistered the worktree but left the folder ("Permission denied"). A later retry deleted it. The game-free run needed the worktree again, so it was recreated at the same commit. After that run the same removal left an empty folder, and a later retry deleted it (`Test-Path` false). `git worktree prune` was run. `git worktree list` shows only the main copy and the older `ams-size/base` worktree. The main working copy's status after cleanup is identical to the one captured before, and HEAD is still `32eeff1` on `refactor/consolidate-system-scripts`. The temporary status and log files were deleted. Nothing was installed.

### Judgment

- The storage round trip checks `F|` and `U|` by count only, and `A|` is empty in that setup because the assigned cell is finished before serializing. A wrong `A|` owner or index, or a swapped `F|` cell with the same count, would not be caught. Not blocking: the exact `P|` text and the old-header cases are checked, and the queue behavior is covered by the pick, assign and seeding tests. Worth strengthening later by serializing with a live assignment and comparing the `F|`, `A|` and `U|` lines.
- The ring property tests use the script's own `CellOffset` to decide which cells should be inside a ring, so they are not independent of the lattice formula. The hand-computed ring sets and the shared table are independent, and the lattice mutation fails those.
- The cap test shows ring 63 adds nothing and ring 64 adds cells, which pins the loop bound `ring < 64` (at most 63 rings). The cap mutation confirms it.
- Determinism: CI (both runs), the box and Windows gave the same counts.
- In-game testing: none needed for this phase. The phase changes tests only.

## Issues

None blocking.

## Notes for later

- Storage round trip: compare `F|`, `A|` and `U|` line contents, with a live assignment so `A|` is not empty.
- Dead data: AMSW `HexPacking` and AMSM P| index 11 are confirmed dead for placement. Removing them is the user's call, as a separate fix project.
- Carried forward, not blocking: the `skip_game_dlls` `workflow_dispatch` run, the D-30 "build id unavailable" path, and the phase 06 `TickHoldHover` OBB leftover (`AMSW/Features/DockingOps.cs`). This phase changed no script file, so that leftover is unchanged.

## In-game testing

Not needed for this phase.

## Recommendation

Phase 07 is clean. The next phase can start.
