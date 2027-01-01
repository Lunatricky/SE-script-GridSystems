# Phase 05 Dev report

Phase: 05 — The remaining game-free code, the game-free guard test, and the phase 04 follow-ups.
Branch: `cursor/logic-tests-05-65bc`
Base: `cursor/logic-tests-04-ebdf` at `6a4fd23` (PR #6 still open; PR #5, PR #4 and PR #3 still open; D-37)
PR: https://github.com/Lunatricky/SE-script-GridSystems/pull/7

This phase is not marked done. Phase 06 was not started. No script code was changed.

The final commit changes only this report file and was pushed with `[skip ci]`, so the runs on X are the final-head runs for all code.

## What changed

Code and config:

- `tests/GridSystems.LogicTests/` links the remaining game-free files, adds `SystemBools`, `SpeedTimeTracker`, AMSM `AlertLabel`, Railgun GAU / remaining enum tests, the game-namespace guard, and an invariant-culture check.
- `tests/AMSW.LogicTests/` adds `MinerLabels` tests, `RaiseStuckAlarm` / `reset` / `BeginJob` `_stkRec` tests, and restores fixture defaults.
- `tests/AMSM.LogicTests/` registers mother connector 777 in the copy test, restores `_jobCounter = 1`, starts a new job with id 2, and reclassifies the `D|4.9` `de-DE` skip.
- All four assemblies apply invariant culture through `InvariantCultureAttribute` (D-40).
- `.github/workflows/logic-tests.yml` adds a short content hash of `tests/se-dll-subset.txt` to the cache key (D-39).
- `tests/README.md` describes the culture mechanism.

Docs allowed by the brief's report-back:

- `docs/team/logic-tests/decisions.md` (D-38 to D-40)
- `docs/team/logic-tests/phase-05-dev-report.md` (this file)

No file under `tests/` has the same content hash as a script source file. No `.dll`, `.exe` or `.pdb` is in the diff. `upload-artifact` paths are still only `TestResults`.

D-13 holds by scope: the diff touches nothing compiled into AMSW, AMSM or Flight Systems.

Railgun GAU stayed in `GridSystems.LogicTests`. No linked type name clashed, so `tests/RailgunGau.LogicTests` was not added.

## Linked game-free files

`tests/GridSystems.LogicTests` now links 18 files, never copies:

- `Shared/FleetMsg.cs`
- `Flight Systems/Enums/EnumLabels.cs`, `MainState.cs`, `AutoLandState.cs`, `Step.cs`, `Task.cs`, `ParamType.cs`, `ShipType.cs`
- `Flight Systems/Domain/SystemBools.cs`, `SpeedTime.cs`, `SpeedTimeTracker.cs`
- `AMSM/Enums/Kinds.cs`
- `Railgun GAU/Enums/FireStages.cs`, `GAUActionEnum.cs`, `RailgunChargeStateEnum.cs`, `RailgunChargeStateEnumLG.cs`, `RailgunChargeStateEnumSG.cs`
- `Railgun GAU/Domain/InGameValues.cs`

AMSW `Enums/Kinds.cs` is not game-free (`MinerLabels` calls `StateCodeLabel` / `RtbCodeLabel` in `Shared/AmsProtocol.cs`). Those label tests live in `tests/AMSW.LogicTests`. `GauExhaust` is not pure and is not tested.

## Guard test

`GameFreeGuardTests.Linked_game_free_files_use_no_game_namespace` walks up from the test output folder, reads every `<Compile Include>` that points outside the test folder, and scans each linked file. The detector strips comments and string literals first. Detector unit tests cover `using VRageMath;`, a commented using, a string `"VRageMath."`, `Vector3D` as an enum member, `using static`, an alias, a qualified `Sandbox.` use, and `ParamType.Vector3D`. The scan also asserts at least 18 linked files.

Local demonstration: `using VRageMath;` was added as line 1 of `Shared/FleetMsg.cs` and was not committed. After a successful build, `dotnet test ... --no-build --filter FullyQualifiedName~Linked_game_free_files_use_no_game_namespace` failed with:

```text
Failed GridSystems.LogicTests.GameFreeGuardTests.Linked_game_free_files_use_no_game_namespace [10 ms]
Error Message:
 /agent/repos/SE-script-GridSystems/Shared/FleetMsg.cs line 1: using VRageMath
Failed!  - Failed:     1, Passed:     0, Skipped:     0, Total:     1
```

A rebuild after the same mutation also failed, because `VRageMath` is not referenced by the game-free project:

```text
Shared/FleetMsg.cs(1,7): error CS0246: The type or namespace name 'VRageMath' could not be found (are you missing a using directive or an assembly reference?)
```

The mutation was reverted. `git status` after the revert showed no change under `Shared/`.

## Culture mechanism

Each of the four assemblies has an `InvariantCulture` attribute derived from xUnit `BeforeAfterTestAttribute`. It sets `CultureInfo.CurrentCulture` and `CurrentUICulture` to `CultureInfo.InvariantCulture` before each test and restores the previous values afterwards. The attribute is on every test class, including the AMSW/AMSM discovery wrappers. Tests that document culture-variant parsing still use `WithCulture`. Parallelization stays off in all four assemblies (D-33, D-40).

`Culture_is_invariant_outside_WithCulture` asserts both cultures equal `CultureInfo.InvariantCulture` outside `WithCulture`. The same check exists in `GridSystems.LogicTests`. `GridSystems.GameTests` also has `Invariant_culture_parses_and_formats_dot_decimal`.

## Phase 04 follow-ups

- `RaiseStuckAlarm`: one `IMyShipController` substitute, `Closed` false, linear velocity (3, 4, 0), angular (0, 0, 0.5). `_stkRec` is `Idle: |None|0.0|0.0|0|0|none|5.0|0.50` (9 fields) and Storage has the matching `X|` line. D-38 replaces D-35's "pinned by reading" for this record.
- `HandleCommand("reset")` clears a preset `_stkRec`, and the next `Save` has no `X|` line.
- `BeginJob` on a new target clears `_stkRec`. `BeginJob` on the saved target keeps it.
- AMSM copy `W|` test registers connector 777 on the grid. The copy drops the row (0 workers). The same Storage with `I|<own id>` keeps it (1 worker).
- Fresh AMSW fixture `Save` writes `F|0|0|2`. AMSM `TryMine` new job gets id 2. Fixture also restores AMSW `_dockNote` / `_shaftNote` to `""` and AMSM `_rate` to `new double[OreCount]`, because `GetUninitializedObject` skips those initializers and the new-job path writes `_rate`.
- `D_4_9_under_de_DE_is_rejected` skip is now `test-time only: not reachable in game (PB scripts run under InvariantCulture, D-36); D|4.9 under de-DE parses as 49`. `D_4_9_under_invariant_culture_is_rejected` passes (`MaxDepth` stays 10).
- Cache key is `se-ds-dlls-298740-<buildid>-n19-eb1cec52`. `eb1cec52` is the first 8 hex digits of the SHA-256 of `tests/se-dll-subset.txt` after LF normalization.

## How the tests were checked before skips

No new `bug:` skip was added. The reclassified `D|4.9` case was run without `Skip` and failed:

- AMSM `D_4_9_under_de_DE_is_rejected`: `Assert.Equal` Expected 10, Actual 49

Then the skip was restored with the D-36 reason.

## Skips

Only `bug:` skips, plus the one `test-time only:` skip from D-36.

- `GridSystems.GameTests.ScriptIniRuleTests.R3_ForeignByteForByte` — `bug: foreign sections rebuilt key by key; comments, blank lines and position lost`
- AMSW and AMSM `R3_ForeignByteForByte` — same reason
- AMSW and AMSM `R3_EmptyForeignSectionKept` — `bug: empty foreign section dropped because the snapshot is per key`
- AMSW and AMSM `R4_BrokenHeaderOnlyText` — `bug: header not treated as own section in MentionsOwnedSection`
- AMSM `D_4_9_under_de_DE_is_rejected` — `test-time only: not reachable in game (PB scripts run under InvariantCulture, D-36); D|4.9 under de-DE parses as 49`

## Local commands and results

Linux agent. Game projects are `net48`. They compiled against Dedicated Server DLLs and ran under Mono.

```text
dotnet test tests/GridSystems.LogicTests/GridSystems.LogicTests.csproj -c Release -f net8.0 --nologo
dotnet test tests/GridSystems.LogicTests/GridSystems.LogicTests.csproj -c Release -f net48 --nologo
```

```text
Passed!  - Failed:     0, Passed:    57, Skipped:     0, Total:    57, Duration: 122 ms - GridSystems.LogicTests.dll (net8.0)
Passed!  - Failed:     0, Passed:    57, Skipped:     0, Total:    57, Duration: 617 ms - GridSystems.LogicTests.dll (net48)
```

```text
SE_BIN=<DedicatedServer64> dotnet test tests/GridSystems.GameTests/GridSystems.GameTests.csproj -c Release --nologo
SE_BIN=<DedicatedServer64> dotnet test tests/AMSW.LogicTests/AMSW.LogicTests.csproj -c Release --nologo
SE_BIN=<DedicatedServer64> dotnet test tests/AMSM.LogicTests/AMSM.LogicTests.csproj -c Release --nologo
```

```text
Passed!  - Failed:     0, Passed:    16, Skipped:     1, Total:    17 - GridSystems.GameTests.dll (net48)
Passed!  - Failed:     0, Passed:    63, Skipped:     3, Total:    66 - AMSW.LogicTests.dll (net48)
Passed!  - Failed:     0, Passed:    53, Skipped:     4, Total:    57 - AMSM.LogicTests.dll (net48)
```

## CI on head X

X = `51ad89eec228048f86090d9853da21bc4316c41a`

The final commit changes only this report file and was pushed with `[skip ci]`, so the runs on X are the final-head runs for all code.

- PR run: https://github.com/Lunatricky/SE-script-GridSystems/actions/runs/53095832033 — success, wall time 85 s (`created_at` 2027-01-01T05:40:44Z to `updated_at` 2027-01-01T05:42:09Z)
- Push run: https://github.com/Lunatricky/SE-script-GridSystems/actions/runs/53095828660 — success, wall time 95 s (`created_at` 2027-01-01T05:40:42Z to `updated_at` 2027-01-01T05:42:17Z)

Both game jobs hit `Cache hit for: se-ds-dlls-298740-26815074-n19-eb1cec52`. `se-bin` size 26821304 bytes, build id `26815074`. The earlier runs on `7bda42d` saved that key after a cold download.

PR run counts:

- Game-free `net48`: `Passed!  - Failed:     0, Passed:    57, Skipped:     0, Total:    57, Duration: 379 ms - GridSystems.LogicTests.dll (net48)`
- Game-free `net8.0`: `Passed!  - Failed:     0, Passed:    57, Skipped:     0, Total:    57, Duration: 89 ms - GridSystems.LogicTests.dll (net8.0)`
- `GridSystems.GameTests`: Total tests: 17, Passed: 16, Skipped: 1
- `AMSW.LogicTests`: Total tests: 66, Passed: 63, Skipped: 3 (`IGC setup: yes`)
- `AMSM.LogicTests`: Total tests: 57, Passed: 53, Skipped: 4

Push run counts: same. Game-free `net48` 57/57 in 320 ms, `net8.0` 57/57 in 61 ms.

Passed counts are higher than phase 04 (game-free 24, GameTests 15, AMSW 55, AMSM 51).

Skip list on X (PR and push, same): the eight skips listed above.

CI DLL identity matches phase 04: build id `26815074`, `se-bin` 26821304 bytes, same SHA-256 values for the printed subset (for example `VRage.Game.dll` 4421120 `1A05E5BB...`, `VRage.Math.dll` 583680 `D5BB21CF...`).

Game-free artifact upload: 2 files. Game artifact upload: 3 files. Both `path: TestResults`.

## Diff stat

Before this report file:

```text
git diff --stat cursor/logic-tests-04-ebdf...HEAD
 .github/workflows/logic-tests.yml                  |   4 +-
 docs/team/logic-tests/decisions.md                 |  18 ++
 tests/AMSM.LogicTests/CustomDataTests.cs           |  14 +-
 tests/AMSM.LogicTests/IgcFilterTests.cs            |   2 +
 tests/AMSM.LogicTests/InvariantCultureAttribute.cs |  27 ++
 tests/AMSM.LogicTests/ProgramFixture.cs            |   2 +
 tests/AMSM.LogicTests/ResumeTests.cs               |  22 ++
 tests/AMSM.LogicTests/StorageTests.cs              |  22 +-
 tests/AMSW.LogicTests/BindingTests.cs              |   2 +
 tests/AMSW.LogicTests/CopiedStoreTests.cs          |   2 +
 tests/AMSW.LogicTests/CustomDataTests.cs           |  14 +-
 tests/AMSW.LogicTests/InvariantCultureAttribute.cs |  27 ++
 tests/AMSW.LogicTests/MinerLabelTests.cs           |  88 +++++++
 tests/AMSW.LogicTests/ProgramFixture.cs            |   3 +
 tests/AMSW.LogicTests/StorageTests.cs              |   2 +
 tests/AMSW.LogicTests/StuckAndJobTests.cs          | 121 +++++++++
 .../InvariantCultureAttribute.cs                   |  27 ++
 tests/GridSystems.GameTests/MyIniTests.cs          |   1 +
 tests/GridSystems.GameTests/ScriptIniRuleTests.cs  |  18 +-
 tests/GridSystems.GameTests/Vector3DTests.cs       |   1 +
 tests/GridSystems.LogicTests/CultureTests.cs       |  16 ++
 tests/GridSystems.LogicTests/EnumLabelsTests.cs    |   1 +
 tests/GridSystems.LogicTests/FleetMsgTests.cs      |   1 +
 tests/GridSystems.LogicTests/GameFreeGuard.cs      | 272 +++++++++++++++++++++
 tests/GridSystems.LogicTests/GameFreeGuardTests.cs | 101 ++++++++
 .../GridSystems.LogicTests.csproj                  |  17 ++
 .../InvariantCultureAttribute.cs                   |  27 ++
 .../MotherAlertLabelTests.cs                       |  73 ++++++
 tests/GridSystems.LogicTests/RemainingEnumTests.cs |  81 ++++++
 .../SpeedTimeTrackerTests.cs                       |  39 +++
 tests/GridSystems.LogicTests/SystemBoolsTests.cs   | 114 +++++++++
 tests/GridSystems.LogicTests/xunit.runner.json     |   4 +
 tests/README.md                                    |   2 +-
 33 files changed, 1148 insertions(+), 17 deletions(-)
```

## Unclear, skipped, or partly done

- `workflow_dispatch` with `skip_game_dlls` was not run. It stays carried forward.
- The tester still needs to run the game-free tests and `tests/run-game-tests.ps1` (or the box equivalent) and write `phase-05-test-report.md`.
- Phase 05 is not marked done. Phase 06 was not started.
- Constructor order `LoadStorage` then `Listen` remains pinned by reading (D-38).

## Open questions

- None for this phase. The optional in-game culture check in `status.md` is still open.
