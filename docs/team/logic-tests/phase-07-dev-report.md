# Phase 07 Dev report

Phase: 07 — Honeycomb (brick) layouts: AMSM `ShaftPlan` and AMSW `VeinPlanner`, plus the cheap phase 06 follow-ups.
Branch: `cursor/logic-tests-07-e552`
Base: `cursor/logic-tests-06-896f` at `1922f72` (PR #8 still open; PR #7, PR #6, PR #5, PR #4 and PR #3 still open; D-42)
PR: https://github.com/Lunatricky/SE-script-GridSystems/pull/9

This phase is not marked done. Phase 08 was not started. No script code was changed.

The final commit changes only this report file and was pushed with `[skip ci]`, so the runs on X are the final-head runs for all code.

## What changed

Code:

- `tests/AMSM.LogicTests/ShaftPlanLayoutTests.cs`: lattice table, world axes, clamps, ring seeding, 63-ring cap, six brick neighbours, nearest-first pick, assign/`Pause`, and `P|`/`F|`/`A|`/`U|` storage. Nested class in `partial class Program` with D-26 wrappers. Planners are created with `new ShaftPlan()`.
- `tests/AMSW.LogicTests/VeinPlannerLayoutTests.cs`: the same lattice table, world axes, clamps, `S|` storage including 19/20/21-field tails, `HexPacking` true vs false, `MatchesTarget` and `Assign` index edges. Nested class with D-26 wrappers. Planners are created with `new VeinPlanner()`.
- `tests/AMSW.LogicTests/AmsProtocolFormatTests.cs`: `FmtObb` round trip now checks `f` and `u`; JOB indexes 19–27 and DBCN indexes 22–30 cover all 9 OBB components; `Older_receiver_tails_still_pass_minimums` feeds a 13-field JOB through `ProcessIncomingIgc`.
- `tests/AMSM.LogicTests/ReceiverTailTests.cs`: cut REG (10 fields) and STAT (10 fields) through the AMSM receiver.

Docs allowed by the brief's report-back:

- `docs/team/logic-tests/phase-07-dev-report.md` (this file)

No new decision was logged. D-43 was not needed.

No file under `tests/` has the same content hash as a script source file. No `.dll`, `.exe` or `.pdb` is in the diff. `upload-artifact` paths are still only `TestResults`. The workflow file is unchanged.

D-13 holds by scope: the diff touches nothing compiled into AMSW, AMSM or Flight Systems.

## Shared lattice table

Both projects carry the same 32 literal rows. Columns: `spacingX`, `spacingY`, `rowShiftX`, `colShiftY`, `q`, `r`, `expectedX`, `expectedY`.

The cases cover:

- square (`RowShiftX = ColShiftY = 0`) at spacing 4
- brick (`RowShiftX = SpacingX/2 = 2`) at spacing 4
- negative `q` and `r`, including odd negative rows (`(r & 1) != 0` is true for `-1` and `-3`)
- `SpacingX = 5`, `SpacingY = 3`
- nonzero `ColShiftY` (`1.5` and `1`)

AMSM reads the offsets with `ShaftPlan.CellOffset`. AMSW sets `CurrentQ`/`CurrentR` and reads `CurrentEntryPos` on the aligned frame (dig `(0,0,-1)`, hint `(0,1,0)`), so the world point equals `(expectedX, expectedY, 0)`.

A byte comparison of the two `LatticeTable` blocks on this branch reports them equal.

## Hand computations

Lattice formula, both scripts: `x = SpacingX·q`, plus `RowShiftX` when `r` is odd; `y = SpacingY·r`, plus `ColShiftY` when `q` is odd.

World axes, dig `(0,0,-1)`, hint `(0,1,0)`: `Crs(dig, up) = (1,0,0)`, so cell `(1,0)` is `Origin + (SpacingX, 0, 0)`. Missing hint and a hint parallel to the dig direction fall back to `VUp` and give the same axes. Dig `(0,1,0)` has `|Dot(dig, VUp)| = 1 ≥ 0.9`, so the fallback reference is `Vector3D.Right`: right `(0,0,-1)`, up `(1,0,0)`.

`ShaftPlan.CellWorld` returns `Origin` when `DigDir.Lsq() < 0.25`. The test uses `Lsq = 0.25` (placed) and `Lsq = 0.499² = 0.249001` (returns `Origin`).

Square rings, `SpacingX = SpacingY = 4`, shifts 0. `CellDist = 16(q²+r²)`.

- Ring 1 radius `4.05`, `rad² = 16.4025`: `q²+r² ≤ 1.025` → `(0,0)`, `(±1,0)`, `(0,±1)`. Five cells.
- Ring 2 radius `8.05`, `rad² = 64.8025`: `q²+r² ≤ 4.050` → those five plus `(±1,±1)`, `(±2,0)`, `(0,±2)`. Thirteen cells.

Brick rings, `SpacingX = SpacingY = 4`, `RowShiftX = 2`.

- Ring 1: `(0,0)` at 0 and `(±1,0)` at 16. Odd-row cells are at least `2²+4² = 20 > 16.4025`. Three cells.
- Ring 2: row 0 `q = -2..2`; row `±1` `q = -2..1`; row `±2` `q = 0`. Fifteen cells.

Neighbours, same brick spacing, from `AcceptResult` (`o = +1` on odd rows, `-1` on even rows):

- `(0,0)` → `(1,0)`, `(-1,0)`, `(0,1)`, `(-1,1)`, `(0,-1)`, `(-1,-1)`, offsets `(±4, 0)` and `(±2, ±4)`.
- `(0,1)` sits at `(2, 4)` → `(1,1)`, `(-1,1)`, `(0,2)`, `(1,2)`, `(0,0)`, `(1,0)`, same offsets from `(2, 4)`.

Clamps, both sides: spacing `0`, `-1`, `1.5` and `NaN` become `3.2`; `1.51` stays `1.51`. Standoff `6` becomes `16`; `6.01` stays. Max depth `4.99` becomes `10`; `5` stays. Checked through `Begin`, `Reset` and both `Deserialize` paths.

`NoteSafe` accepts only values above `SafeStandoff` and `≤ 150`. `ExpandSafeStandoff` grows only when the clamped value is more than `0.25` above `SafeStandoff`, and clamps to `[standoff, 150]`. `NoteOre` / `NoteOreDepth` ignore depths `≤ -9000`.

`SeedForWorkers` with count `1000000` on the square spacing-4 plan finished in well under 5 s locally, so the 63-ring cap is pinned by running it: after the call, `OpenRing(63)` adds nothing and `OpenRing(64)` adds cells.

## HexPacking finding

`HexPacking` is dead data, not a bug.

- Stored and defaulted: `AMSW/Domain/VeinPlanner.cs` line 19 (`public bool HexPacking = Yes`).
- Written: line 148, `S|` index 9.
- Read: line 190, `HexPacking = hex != 0`. Also assigned in `Reset` (line 106) and from a matching JOB in `AMSW/Features/MiningOps.cs` line 495.
- Placement: `CurrentEntryPos` (lines 210–218) uses `SpacingX`, `SpacingY`, `RowShiftX`, `ColShiftY`, `CurrentQ` and `CurrentR` only.

A repo search of `*.cs` outside `tests/` finds no other reader. `HexPacking_true_and_false_give_identical_CurrentEntryPos` pins that true and false give the same `CurrentEntryPos` for `(1,1)` and `(-2,-3)` on a brick lattice.

The same pattern holds for AMSM `P|` index 11: `ReadHeader` parses `hex` (`ShaftPlan.cs` lines 457 and 469) and never reads it afterwards. `Serialize` writes `|0|` at that index (line 393). The storage test loads headers with hex `0` and hex `1` and checks that `CellOffset(0, 1)` is unchanged.

## Phase 06 notes

- `Older_receiver_tails_still_pass_minimums` is real. The cut 13-field JOB is fed through AMSW `ProcessIncomingIgc` with `ProgramFixture` and a functional sensor substitute. The test asserts the job was accepted (`_activeJobId`, bound mother, `HasPlan`) and that the missing tail took today's defaults: auto spacing, drill-head hex, shaft `(0,0)` index 1, `MotherUp` zero, no mother bounds, no OBB, shifts 0, no ore depths. The cut 10-field REG and STAT are fed through AMSM `ProcessIncomingIgc` in `ReceiverTailTests.cs`. REG asserts name, state and percents, and that spacing, hull, shifts and `HasHead` stay at `WorkerEntry` defaults. STAT asserts the 10-field body and that telemetry, dock, shadow and plane depth stay at defaults.
- `FmtObb_TryVec_and_TryParseObb_round_trip` now asserts `f.X/Y/Z` and `u.X/Y/Z` as well as `h`, using a non-identity world matrix so the components are distinct.
- `EncodeJob_and_EncodeJobTail_match_AMSW_receiver_indexes` asserts all nine OBB fields at indexes 19–27. `EncodeDockBcn_matches_AMSW_receiver_indexes` asserts all nine at indexes 22–30.

## How the tests were checked before skips

No new `bug:` skip was added. Every new test passed on the first run that compiled. Existing skips are unchanged.

## Skips

Only `bug:` skips, plus the existing `test-time only:` skip (D-36). No new skip in this phase.

- `GridSystems.GameTests.ScriptIniRuleTests.R3_ForeignByteForByte` — `bug: foreign sections rebuilt key by key; comments, blank lines and position lost`
- AMSW and AMSM `R3_ForeignByteForByte` — same reason
- AMSW and AMSM `R3_EmptyForeignSectionKept` — `bug: empty foreign section dropped because the snapshot is per key`
- AMSW and AMSM `R4_BrokenHeaderOnlyText` — `bug: header not treated as own section in MentionsOwnedSection`
- AMSM `D_4_9_under_de_DE_is_rejected` — `test-time only: not reachable in game (PB scripts run under InvariantCulture, D-36); D|4.9 under de-DE parses as 49`
- AMSW `TryParseObb_weak_axes_leave_defaults` — `bug: TryParseObb magnitude rejection leaves parsed f/u/h instead of Forward/Up/Zero`. Expected: false and Forward / Up / Zero. Actual: false and the parsed vectors (first failing case `f = (0.1, 0, 0)`).

## Local commands and results

Linux agent. Game projects are `net48`. They compiled against Dedicated Server DLLs and ran under Mono.

```text
dotnet test tests/GridSystems.LogicTests/GridSystems.LogicTests.csproj -c Release -f net8.0 --nologo
dotnet test tests/GridSystems.LogicTests/GridSystems.LogicTests.csproj -c Release -f net48 --nologo
```

```text
Passed!  - Failed:     0, Passed:    82, Skipped:     0, Total:    82, Duration: 62 ms - GridSystems.LogicTests.dll (net8.0)
Passed!  - Failed:     0, Passed:    82, Skipped:     0, Total:    82, Duration: 544 ms - GridSystems.LogicTests.dll (net48)
```

```text
SE_BIN=<DedicatedServer64> dotnet test tests/GridSystems.GameTests/GridSystems.GameTests.csproj -c Release --nologo
SE_BIN=<DedicatedServer64> dotnet test tests/AMSW.LogicTests/AMSW.LogicTests.csproj -c Release --nologo
SE_BIN=<DedicatedServer64> dotnet test tests/AMSM.LogicTests/AMSM.LogicTests.csproj -c Release --nologo
```

```text
Passed!  - Failed:     0, Passed:    47, Skipped:     1, Total:    48, Duration: 338 ms - GridSystems.GameTests.dll (net48)
Passed!  - Failed:     0, Passed:    93, Skipped:     4, Total:    97, Duration: 725 ms - AMSW.LogicTests.dll (net48)
Passed!  - Failed:     0, Passed:    70, Skipped:     4, Total:    74, Duration: 8 s - AMSM.LogicTests.dll (net48)
```

## CI on head X

X = `9ae2cae836c4a2c76f20565d4084d562f2c9fba9`

The final commit changes only this report file and was pushed with `[skip ci]`, so the runs on X are the final-head runs for all code.

- PR run: https://github.com/Lunatricky/SE-script-GridSystems/actions/runs/53101463932 — success, wall time 84 s (`created_at` 2027-01-01T06:35:45Z to `updated_at` 2027-01-01T06:37:09Z)
- Push run: https://github.com/Lunatricky/SE-script-GridSystems/actions/runs/53101452541 — success, wall time 137 s (`created_at` 2027-01-01T06:35:38Z to `updated_at` 2027-01-01T06:37:55Z)

PR game job: `Cache hit for: se-ds-dlls-298740-26815074-n19-eb1cec52`. Push game job: `Cache not found for input keys: se-ds-dlls-298740-26815074-n19-eb1cec52`, then a fresh Dedicated Server download. Both jobs: `se-bin` size 26821304 bytes, build id `26815074`.

PR run counts:

- Game-free `net48`: `Passed!  - Failed:     0, Passed:    82, Skipped:     0, Total:    82, Duration: 464 ms - GridSystems.LogicTests.dll (net48)`
- Game-free `net8.0`: `Passed!  - Failed:     0, Passed:    82, Skipped:     0, Total:    82, Duration: 101 ms - GridSystems.LogicTests.dll (net8.0)`
- `GridSystems.GameTests`: Total tests: 48, Passed: 47, Skipped: 1
- `AMSW.LogicTests`: Total tests: 97, Passed: 93, Skipped: 4 (`IGC setup: yes`)
- `AMSM.LogicTests`: Total tests: 74, Passed: 70, Skipped: 4

Push run counts: same. Game-free `net48` 82/82 in 366 ms, `net8.0` 82/82 in 98 ms.

Passed counts are higher than phase 06 (game-free 82, GameTests 47, AMSW 85, AMSM 53). AMSW rose by 8 (`VeinPlannerLayoutTests`). AMSM rose by 17 (`ShaftPlanLayoutTests` 15 facts and `ReceiverTailTests` 2 facts).

Skip list on X (PR and push, same): the nine skips listed above.

CI DLL identity matches phase 06: build id `26815074`, `se-bin` 26821304 bytes, same SHA-256 values for the printed subset (for example `VRage.Game.dll` 4421120 `1A05E5BB...`, `VRage.Math.dll` 583680 `D5BB21CF...`).

Game-free artifact upload: 2 files. Game artifact upload: 3 files. Both `upload-artifact` steps use `path: TestResults`.

## Diff stat

Before this report file:

```text
git diff --stat cursor/logic-tests-06-896f...HEAD
 tests/AMSM.LogicTests/ReceiverTailTests.cs      | 126 ++++
 tests/AMSM.LogicTests/ShaftPlanLayoutTests.cs   | 728 ++++++++++++++++++++++++
 tests/AMSW.LogicTests/AmsProtocolFormatTests.cs | 122 +++-
 tests/AMSW.LogicTests/VeinPlannerLayoutTests.cs | 343 +++++++++++
 4 files changed, 1289 insertions(+), 30 deletions(-)
```

## Pinned by reading only

- AMSM `P|` index 11 is parsed into local `hex` and never read after that (`ShaftPlan.cs` lines 457 and 469). The storage test also checks that hex `0` and hex `1` leave `CellOffset` unchanged.
- `HexPacking` has no reader outside store/load/assign, as listed above. The position test pins the placement half of that finding.

## Unclear, skipped, or partly done

- `workflow_dispatch` with `skip_game_dlls` was not run. It stays carried forward.
- The tester still needs to run the game-free tests and `tests/run-game-tests.ps1` (or the box equivalent) and write `phase-07-test-report.md`.
- Phase 07 is not marked done. Phase 08 was not started.

## Open questions

- `HexPacking` and AMSM `P|` index 11 are dead fields for the size cleanup, together with JOB index 50 and SHF index 10 from phase 06. Removing them changes Storage and JOB formats, so AMSM and AMSW would need to be updated together.
- The optional in-game culture check in `status.md` is still open.
