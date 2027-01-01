# Phase 05 test report: remaining game-free code, guard test, and phase 04 follow-ups

Written by the tester.

## Phase

- Number: 05
- Brief: `docs/team/logic-tests/phase-05-brief.md` (base branch `cursor/logic-tests-04-ebdf`, commit `6a4fd23`)

## Result

**CLEAN.** Every acceptance criterion holds, and CI is green on the code head `51ad89e`. The final commit `c711ac5` only adds the dev report and carries `[skip ci]`. The guard reads the csproj links at run time, enforces a minimum of 18 linked files, ignores comments, strings and `ParamType.Vector3D`, and fails on a game namespace. Each phase 04 follow-up is now covered by a real test, and the AMSM copy test fails when the copy filter stops skipping `W|` rows.

Nothing blocks the next phase. The `skip_game_dlls` dispatch run and the D-30 "build id unavailable" path stay carried forward.

## What was tested

- PR #7 in `SE-script-GridSystems`: `cursor/logic-tests-05-65bc` into `cursor/logic-tests-04-ebdf`. Open, not merged. Head `c711ac5c0fcd7b6063b02b214d1d34186a3f92dd`, as expected; it has not moved (checked again with `git ls-remote` during this test). Base `6a4fd23`, still the tip of the base branch.
- `git show --stat c711ac5`: only `docs/team/logic-tests/phase-05-dev-report.md` (208 added lines). `git diff --name-only 51ad89e c711ac5` lists only that file. So `51ad89e` is the last commit that changes code or CI, and its runs count for the final head.
- CI on `51ad89e`: PR run https://github.com/Lunatricky/SE-script-GridSystems/actions/runs/53095832033 and push run https://github.com/Lunatricky/SE-script-GridSystems/actions/runs/53095828660.
- Decisions D-38, D-39 and D-40 in `docs/team/logic-tests/decisions.md`.
- Policies read for this project in earlier phases: `universal/`, `roles/tester.md`, `teams.md`, `templates/test-report.md`, `categories/coding/testing.md`, `categories/coding/definition-of-done.md`, and the Space Engineers domain files.

## Checks run

CI first, then the diff, then each criterion, then the linked files and type-name clashes, the guard mutations, the phase 04 follow-ups, local runs (Linux box and the user's Windows PC), and judgment.

### CI

| Check | Result | How you know |
|---|---|---|
| Runs on `51ad89e` | Pass | Two runs, both `completed` / `success`, each with jobs `test` and `game-tests` `success`. `c711ac5` has no runs, as expected with `[skip ci]`. |
| PR run 53095832033 | Pass | `pull_request`, head `51ad89e`, `success`. 05:40:44 to 05:42:09 (UTC), wall time 85 s. The log checked out the merge of `51ad89e` into `6a4fd23` ("HEAD is now at 3d25e71 Merge 51ad89e... into 6a4fd23..."). |
| Push run 53095828660 | Pass | `push`, head `51ad89e`, `success`. 05:40:42 to 05:42:17 (UTC), wall time 95 s. |
| Game-free `net48` | Pass | PR run: `Passed!  - Failed:     0, Passed:    57, Skipped:     0, Total:    57, Duration: 379 ms - GridSystems.LogicTests.dll (net48)`. Push run: 57/57, 320 ms. |
| Game-free `net8.0` | Pass | PR run: `Passed!  - Failed:     0, Passed:    57, Skipped:     0, Total:    57, Duration: 89 ms - GridSystems.LogicTests.dll (net8.0)`. Push run: 57/57, 61 ms. |
| `GridSystems.GameTests` | Pass | PR and push: `Total tests: 17  Passed: 16  Skipped: 1`. Skipped: `ScriptIniRuleTests.R3_ForeignByteForByte` (`bug:`). Phase 04: 15 passed of 16. |
| `AMSW.LogicTests` | Pass | PR and push: `Total tests: 66  Passed: 63  Skipped: 3`, `IGC setup: yes`. Skipped: `R3_EmptyForeignSectionKept`, `R4_BrokenHeaderOnlyText`, `R3_ForeignByteForByte`, each `bug:`. Phase 04: 55 passed of 58. |
| `AMSM.LogicTests` | Pass | PR and push: `Total tests: 57  Passed: 53  Skipped: 4`. Skipped: the three `bug:` Custom Data skips, plus `StorageDiscoveryTests.D_4_9_under_de_DE_is_rejected` with the new `test-time only:` reason. Phase 04: 51 passed of 55. |
| Culture checks | Pass | Both game logs show `Passed` for `Culture_is_invariant_outside_WithCulture` in GameTests, AMSW and AMSM, for `Invariant_culture_parses_and_formats_dot_decimal` in GameTests, and for `D_4_9_under_invariant_culture_is_rejected` in AMSM. The `en-US` and `de-DE` theory cases still pass. |
| Cache | Info | Both game jobs: `Cache hit for: se-ds-dlls-298740-26815074-n19-eb1cec52`. Build id `26815074`, `se-bin` 26821304 bytes, as in phase 04. |
| Artifacts | Pass | Game job: "With the provided path, there will be 3 files uploaded" (`TestResults-game`). Game-free job: 2 files (`TestResults`). Both `upload-artifact` steps use `path: TestResults`. |

The counts match the dev report (57/57 both targets, GameTests 16+1, AMSW 63+3, AMSM 53+4), and every passed count is higher than in phase 04.

### Diff scope

`git diff --stat 6a4fd23 HEAD`: 34 files, 1356 insertions, 17 deletions. `git diff --name-status 6a4fd23 HEAD`:

```text
M  .github/workflows/logic-tests.yml
M  docs/team/logic-tests/decisions.md
A  docs/team/logic-tests/phase-05-dev-report.md
M  tests/AMSM.LogicTests/CustomDataTests.cs
M  tests/AMSM.LogicTests/IgcFilterTests.cs
A  tests/AMSM.LogicTests/InvariantCultureAttribute.cs
M  tests/AMSM.LogicTests/ProgramFixture.cs
M  tests/AMSM.LogicTests/ResumeTests.cs
M  tests/AMSM.LogicTests/StorageTests.cs
M  tests/AMSW.LogicTests/BindingTests.cs
M  tests/AMSW.LogicTests/CopiedStoreTests.cs
M  tests/AMSW.LogicTests/CustomDataTests.cs
A  tests/AMSW.LogicTests/InvariantCultureAttribute.cs
A  tests/AMSW.LogicTests/MinerLabelTests.cs
M  tests/AMSW.LogicTests/ProgramFixture.cs
M  tests/AMSW.LogicTests/StorageTests.cs
A  tests/AMSW.LogicTests/StuckAndJobTests.cs
A  tests/GridSystems.GameTests/InvariantCultureAttribute.cs
M  tests/GridSystems.GameTests/MyIniTests.cs
M  tests/GridSystems.GameTests/ScriptIniRuleTests.cs
M  tests/GridSystems.GameTests/Vector3DTests.cs
A  tests/GridSystems.LogicTests/CultureTests.cs
M  tests/GridSystems.LogicTests/EnumLabelsTests.cs
M  tests/GridSystems.LogicTests/FleetMsgTests.cs
A  tests/GridSystems.LogicTests/GameFreeGuard.cs
A  tests/GridSystems.LogicTests/GameFreeGuardTests.cs
M  tests/GridSystems.LogicTests/GridSystems.LogicTests.csproj
A  tests/GridSystems.LogicTests/InvariantCultureAttribute.cs
A  tests/GridSystems.LogicTests/MotherAlertLabelTests.cs
A  tests/GridSystems.LogicTests/RemainingEnumTests.cs
A  tests/GridSystems.LogicTests/SpeedTimeTrackerTests.cs
A  tests/GridSystems.LogicTests/SystemBoolsTests.cs
A  tests/GridSystems.LogicTests/xunit.runner.json
M  tests/README.md
```

Every path is under `tests/`, `.github/workflows/` or `docs/team/logic-tests/`. `decisions.md` only gains lines (D-38 to D-40).

### Acceptance criteria

| # | Criterion | Result | Reason / evidence |
|---|---|---|---|
| 1 | Branch and PR follow D-37 | Pass | PR #7 is open, base `cursor/logic-tests-04-ebdf` at `6a4fd23`. PRs #3 to #6 are all still open, so this is the lowest unmerged base. |
| 2 | Deployed output unchanged | Pass | See Diff scope. `git diff --quiet 6a4fd23 HEAD -- AMSW AMSM Shared "Flight Systems" "Railgun GAU"` reports no change. No script folder, script `.csproj`, `.mdk.ini`, `GridSystems.sln` or root file is in the diff, and nothing under `tests/` is compiled into a script. |
| 3 | No binaries, no copied sources, artifacts only `TestResults` | Pass | No `.dll`, `.exe` or `.pdb` in the diff. Content hashes of every `.cs` file under `tests/` compared with every script `.cs` file: 0 matches. All 18 `Compile Include` entries of `GridSystems.LogicTests` that point outside the test folder have `Link=`; the only other compile entry is the project's own code. AMSW.LogicTests has 19 `Link=` entries and AMSM.LogicTests 20, as before. |
| 4 | `SystemBools` | Pass | `SystemBoolsTests.cs`: `SetModeOn_sets_exactly_that_mode` (theory over Cruise, Orbit, CNav, Land, Gps; starts with all five flags on, so clearing is checked), `SetModeOn_non_mode_leaves_all_five_false` (Abort, Reload, Idle), `SetActiveMode_twice_on_the_same_mode_turns_it_off`, `SetActiveMode_to_mode_B_while_A_is_on_switches_to_B_only` (Orbit on, switch to Land), `GetModeState_mirrors_the_flags_and_is_false_for_non_mode_states`, `Mode_methods_leave_the_two_gravity_flags_untouched`. |
| 5 | `SpeedTimeTracker` | Pass | `SpeedTimeTrackerTests.cs`: average of 10, 20, 30 is 20.0. After values 1..101 the average is 51.5 (values 2..101); if the newest were dropped instead the mean would be 51, so the test tells the two apart. Empty tracker returns `NaN`, with a comment that this is unreachable because `PhysicsContext.cs` line 239 calls `AddValue` first; not marked `bug:`. `SpeedTime.cs` is linked and used by the tracker (`new SpeedTime(speed, time)`, `value.Speed`). |
| 6 | Label maps | Pass | AMSM `MotherAlertLabelTests.cs`: None "OK", NoCamera "NO CAMERA", NoController "NO CONTROLLER", NoConnector "NO CONNECTOR", cast 99 "OK", and the four labels are distinct. AMSW `MinerLabelTests.cs` (in `tests/AMSW.LogicTests`, nested in `partial class Program` with discovery wrappers): states 0–10 Idle, Docked, Undocking, Transit, Digging, Ejecting, BackingOut, Returning, DockApproach, FinalDock, Stopped, and out of range "Unknown"; RTB 0–7 None, Cargo Full, No Ore, Low Fuel, Block Damaged, Recalled, Stuck, HELP Stuck, and out of range "RTB"; uniqueness of both maps. `MinerState` 0–10 and `RtbReason` 0–7 match `AMSW/Enums/Kinds.cs`. |
| 7 | Railgun GAU and remaining enums | Pass | `RemainingEnumTests.cs`: LG "Stored Power: 4" / "Stored Power: 500", SG "Stored Power: 1" / "Stored Power: 16" (matches `RailgunChargeStateEnumSG.cs`), `RailgunChargeStateEnum` ALMOST and CHARGED start "", `InGameValues` LG 2.00, SG 0.50, rotationAngleLG 5.5, rotationAngleSG 6.5. `GauActionEnum` (15 members), `FireStages` (3), `ParamType` (5, last `Vector3D`) and `ShipType` (3) are checked for count, name at each index, value equal to index, and uniqueness. The expected orders match the source files. |
| 8 | Guard | Pass | See "Guard test and mutations". The guard passes on the branch, its 7 detector tests pass, and each mutation behaves as required. |
| 9 | Phase 04 follow-ups | Pass | See "Phase 04 follow-ups". All items hold. |
| 10 | Skips | Pass | Skips in source: GameTests 1 `bug:`; AMSW 3 `bug:` (each on the nested test and its wrapper); AMSM 3 `bug:` (nested and wrapper) plus `D_4_9_under_de_DE_is_rejected` (nested and wrapper) with `test-time only: not reachable in game (PB scripts run under InvariantCulture, D-36); D|4.9 under de-DE parses as 49`. No new skip. The run counts agree (1, 3, 4). |
| 11 | CI on the final PR head | Pass | See CI. Green on the code head `51ad89e`; `c711ac5` is docs-only `[skip ci]`. Counts are higher than phase 04. The dev report cites both runs. |
| 12 | Local check | Pass | Linux box and the user's Windows PC give the same counts as CI. See the local run sections. |
| 13 | No personal names, usernames or machine names | Pass | Searched the diff and commit messages of `6a4fd23..HEAD`: no match. |

### Linked files, locations and type-name clashes

`tests/GridSystems.LogicTests/GridSystems.LogicTests.csproj` links 18 files, all as `<Compile Include="..\..\<path>" Link="Linked\<path>" />`, and has no game DLL reference:

| Source | Linked by | Covered by |
|---|---|---|
| `Shared/FleetMsg.cs` | GridSystems.LogicTests | `FleetMsgTests` (phase 02) |
| `Flight Systems/Enums/EnumLabels.cs`, `MainState.cs`, `AutoLandState.cs`, `Step.cs`, `Task.cs` | GridSystems.LogicTests | `EnumLabelsTests` (earlier phases) |
| `Flight Systems/Domain/SystemBools.cs` | GridSystems.LogicTests only | `SystemBoolsTests` |
| `Flight Systems/Domain/SpeedTime.cs` | GridSystems.LogicTests only | used through `SpeedTimeTrackerTests` |
| `Flight Systems/Domain/SpeedTimeTracker.cs` | GridSystems.LogicTests only | `SpeedTimeTrackerTests` |
| `Flight Systems/Enums/ParamType.cs` | GridSystems.LogicTests only | `RemainingEnumTests.ParamType_values_are_unique_and_in_current_order` |
| `Flight Systems/Enums/ShipType.cs` | GridSystems.LogicTests only | `RemainingEnumTests.ShipType_values_are_unique_and_in_current_order` |
| `AMSM/Enums/Kinds.cs` | GridSystems.LogicTests and AMSM.LogicTests (line 57, `Link="Enums\Kinds.cs"`) | `MotherAlertLabelTests` in GridSystems.LogicTests |
| `Railgun GAU/Enums/FireStages.cs`, `GAUActionEnum.cs`, `RailgunChargeStateEnum.cs`, `RailgunChargeStateEnumLG.cs`, `RailgunChargeStateEnumSG.cs`, `Railgun GAU/Domain/InGameValues.cs` | GridSystems.LogicTests only | `RemainingEnumTests` |

Railgun GAU is in this repository, as the folder `Railgun GAU/` with its own `Railgun GAU.csproj`. It is tracked as ordinary files (mode 100644), not a submodule, so nothing extra is fetched. AMSW `Enums/Kinds.cs` is linked only by AMSW.LogicTests (line 54) and tested there by `MinerLabelTests`, as the brief requires, because its labels call `StateCodeLabel` / `RtbCodeLabel`, which use game namespaces.

Clash handling: no clash arose, and no special mechanism was needed. All 18 linked files declare their types in `namespace IngameScript`. Listing every `class`, `enum` and `struct` name across them gives no duplicate. The only `Program` is the `partial class Program` in `AMSM/Enums/Kinds.cs`, which holds `MotherAlert` and `MotherLabels`; no other linked file declares `Program`. The Railgun charge types are three differently named partial classes (`RailgunChargeStateEnum`, `...LG`, `...SG`). So there is no separate `tests/RailgunGau.LogicTests`, no `extern alias`, and no namespace change. AMSM.LogicTests also compiles `AMSM/Enums/Kinds.cs`, but in its own assembly, so the two projects never meet. Because the files are compiled unchanged from their original paths, the compiled meaning is the same as in the scripts.

### Guard test and mutations

`GameFreeGuardTests.Linked_game_free_files_use_no_game_namespace`:

- (a) Reads the links at run time: `GameFreeGuard.FindLogicTestsCsproj(AppDomain.CurrentDomain.BaseDirectory)` walks up from the output folder, then `ReadLinkedCompileIncludes` parses every `<Compile Include="...">` from the csproj text and keeps those whose full path is outside the test project folder. There is no hard-coded file list.
- (b) Minimum count: `const int MinimumLinkedFiles = 18`, asserted with "Expected at least 18 linked files, found N". A missing linked file also fails ("Linked file missing").
- (c) `StripCommentsAndStrings` blanks `//` and `/* */` comments, normal and verbatim strings, and char literals before scanning. The qualified-use check needs the namespace followed by a dot, so `ParamType.Vector3D` is not flagged; detector tests cover the enum member and `ParamType.Vector3D`.
- (d) Flags `using`, `using static` and `using X = ...` of `VRageMath`, `VRageRender`, `VRage`, `Sandbox`, `SpaceEngineers` and `Malware`, and qualified uses such as `VRageMath.` or `Sandbox.`, and reports the file and line.

Mutations were done in a scratch copy (`/workspace/st5/mut`), on `Flight Systems/Domain/SystemBools.cs`. A normal `dotnet test` rebuilds first, and a game namespace then fails the build (CS0246, "The type or namespace name 'VRageMath' could not be found"), so the guard never runs. To see the guard itself, the project was built once clean and each mutation was run with `dotnet test --no-build --filter FullyQualifiedName~GameFreeGuard`, the same way the dev report did. Results on both `net48` and `net8.0`:

| Mutation | Expected | Result |
|---|---|---|
| `using VRageMath;` as line 1 | fail | Fail. `...SystemBools.cs line 1: using VRageMath`, 7 passed, 1 failed |
| `class GuardProbe { VRageMath.Vector3D x; }` | fail | Fail. `...SystemBools.cs line 73: VRageMath.` |
| `class GuardProbe2 { Sandbox.ModAPI.Ingame.IMyTerminalBlock b; }` | fail | Fail. `...SystemBools.cs line 73: Sandbox.` |
| `// using VRageMath; VRageMath.Vector3D in a comment` and `/* Sandbox.ModAPI.Ingame */` | pass | Pass, 8/8 |
| string `"VRage VRageMath. Sandbox.ModAPI.Ingame"` and verbatim `@"VRageMath. using VRageMath;"` | pass | Pass, 8/8 |
| remove the `InGameValues.cs` link (17 links left) | fail | Fail. `Expected at least 18 linked files, found 17` |
| `using static VRageMath.MathHelper;` (extra) | fail | Fail. `line 1: using VRageMath` |
| `using VM = VRageMath;` (extra) | fail | Fail. `line 1: using VRageMath` |
| `global::VRageMath.Vector3D x;` (extra) | fail | Fail. `line 73: VRageMath.` |
| after reverting all | pass | Pass, 8/8. Every tracked file in the scratch copy matches `HEAD` byte for byte (0 mismatches). |

### Phase 04 follow-ups

| Follow-up | Verdict | Evidence |
|---|---|---|
| `RaiseStuckAlarm` 9 fields in order | Pass | `StuckAndJobTests.RaiseStuckAlarm_writes_nine_fields_in_order`: `IMyShipController` substitute, `Closed` false, linear (3, 4, 0), angular (0, 0, 0.5). Checks 9 fields, each field (`Idle: `, `None`, `0.0`, `0.0`, `0`, `0`, `none`, `5.0`, `0.50`), the whole record `Idle: \|None\|0.0\|0.0\|0\|0\|none\|5.0\|0.50`, and `X|` + record in Storage. Speed 5.0 and turn 0.50 differ, so a swap of the last two fields would fail. Matches `StuckAlarm.cs` lines 73–76. D-38 supersedes D-35's "pinned by reading" for this record. |
| `_stkRec` cleared by `reset` | Pass | `Reset_clears_stkRec_and_the_next_Save_has_no_X_line`: preset record, `HandleCommand("reset")`, `_stkRec` is "", next `Save` has no `X|`. |
| `BeginJob` clears only for a new target | Pass | `BeginJob_on_a_new_target_clears_stkRec` (fresh fixture, record preset, cleared) and `BeginJob_on_the_saved_target_keeps_stkRec` (first `BeginJob` saves the target, record preset, same hit and direction again, record kept). Both sides tested. Matches `MiningOps.cs` lines 481–484. |
| AMSM copy `W|` test | Pass | `Copy_keeps_D_O_G_and_skips_the_rest` registers `fx.BlocksById[777]`, loads `I\|222` storage with `W\|555\|666\|777\|Miner`, expects no workers; then the same storage with `I\|111` and connector 777 expects one worker 555. Mutation in the scratch copy: the copy filter (`AMSM/Program.cs` line 68) changed to still skip copy rows except `W|`. The test failed with `Assert.Empty() Failure: Collection was not empty`. Removing the filter entirely also failed the test (`Assert.False()` on `_jobClosing`, from the `K\|1` row). Restored; file matches `HEAD`. |
| Helper defaults | Pass | AMSW fixture sets `_workerDockUpAxis` = 2 (source default `DockingOps.cs` line 35), and also `_dockNote` = "" and `_shaftNote` = "". `Fresh_fixture_Save_writes_F_0_0_2` passes; `Save` writes `F\|` + frame flag + `_workerDockAxis` + `_workerDockUpAxis`. AMSM fixture sets `_jobCounter` = 1 (source default `Dispatch.cs` line 9), and also `_rate` = `new double[Program.OreCount]`. `TryMine_new_job_gets_id_2_when_counter_starts_at_1` passes. |
| Invariant culture in all four assemblies | Pass | Each assembly has `InvariantCultureAttribute : BeforeAfterTestAttribute` setting `CurrentCulture` and `CurrentUICulture` to invariant before each test and restoring after. Every test class carries `[InvariantCulture]`, including the nested AMSW/AMSM classes and their discovery wrappers; the classes without it are the outer `partial class Program` containers, the fixtures, `PbDouble` helpers and static helpers, none of which hold tests. All four `xunit.runner.json` files set `parallelizeAssembly` and `parallelizeTestCollections` false. `Culture_is_invariant_outside_WithCulture` asserts both cultures equal `CultureInfo.InvariantCulture` before and after `WithCulture("de-DE")` in GameTests, AMSW and AMSM, and `CultureTests` does the same in GridSystems.LogicTests. D-40 records the mechanism. |
| D\|4.9 skip and invariant test | Pass | Skip reason is now `test-time only: not reachable in game (PB scripts run under InvariantCulture, D-36); D\|4.9 under de-DE parses as 49`. New `D_4_9_under_invariant_culture_is_rejected` calls `AssertDepthKept("D\|4.9")` (MaxDepth preset 10, stays 10) and passes in CI and locally. |
| Cache key hashes the subset file | Pass | Workflow lines 93–95: `$subsetText = [System.IO.File]::ReadAllText("tests/se-dll-subset.txt") -replace "`r`n", "`n" -replace "`r", "`n"`, then `$subsetHash = ...SHA256...Substring(0, 8)`, then `"key=se-ds-dlls-298740-$buildId-n$($needed.Count)-$subsetHash"`. Computed locally: the file hashes to `eb1cec52`, the same as the CI key `se-ds-dlls-298740-26815074-n19-eb1cec52`. Renaming `Sandbox.Common.dll` to `RenamedSandbox.Common.dll` keeps 19 lines but changes the hash to `1d2b2e6b`. A CRLF copy still hashes to `eb1cec52`. D-39 records it. |

### Local run on the Linux box (.NET SDK 8, Mono, Dedicated Server DLLs)

- Game-free, `SE_BIN` unset: `net48` 57/57 and `net8.0` 57/57, exit 0.
- With `SE_BIN` unset, the three game projects print `SKIPPED: game DLLs unavailable (SE_BIN is not set).` and exit 0.
- With `SE_BIN` set to the Dedicated Server folder: GameTests 16 passed, 1 skipped, 17 total; AMSW 63 passed, 3 skipped, 66 total, `IGC setup: yes`; AMSM 53 passed, 4 skipped, 57 total. All exit 0. Same counts and skip reasons as CI.

### Local run on the user's Windows PC

- Space Engineers was not running.
- Main working copy before: branch `refactor/consolidate-system-scripts`, HEAD `32eeff1`, with staged Combat Systems files, unstaged AMSM/AMSW changes and untracked recipe and blueprint files.
- `git fetch origin cursor/logic-tests-05-65bc` gave `FETCH_HEAD` `c711ac5`. The detached worktree `%TEMP%\gs-phase05` was at `c711ac5`.
- `powershell -NoProfile -File tests/run-game-tests.ps1 -SeBin "<install>\Bin64"`, exit 0:

```text
  VRage.Game.dll  FileVersion=1.0.0.0 Size=4431000 SHA256=B8D8FDDFAF62BC246A60C81C60135F46DBA8FE226BDCB2DB233A4C27FCE3E559
  VRage.Math.dll  FileVersion=1.0.0.0 Size=593560 SHA256=FE9422FB16B10EC4294EDBED1B7F4CFD3DA3D39D5C2505E0DD3847ACEB10382E
  VRage.Library.dll  FileVersion=1.0.0.0 Size=562840 SHA256=153BD86852D63D7D4C8B9CC76E50A64DD5E7443BA7362A674793B4B1C4733C07
  Sandbox.Common.dll  FileVersion=1.0.0.0 Size=120472 SHA256=95324BEF086C3793DA6574D2CCE2B3E8CCBA07504D5DC85067B7FFCF47FB7A94
  Sandbox.Game.dll  FileVersion=0.1.1 Size=11013784 SHA256=FD7D520416CB58EF6AC19D34FC7A08F4E6B382807B06898E1D250D4321254000
  SpaceEngineers.Game.dll  FileVersion=1.0.0.0 Size=2994328 SHA256=343330E55BA3C5F81394E668D8DB43877490D5C43677F4C69037108E1DF6657E

Passed!  - Failed:     0, Passed:    16, Skipped:     1, Total:    17 - GridSystems.GameTests.dll (net48)
Passed!  - Failed:     0, Passed:    63, Skipped:     3, Total:    66 - AMSW.LogicTests.dll (net48)
Passed!  - Failed:     0, Passed:    53, Skipped:     4, Total:    57 - AMSM.LogicTests.dll (net48)
```

- Game-free tests on the same worktree: `net8.0` 57/57 and `net48` 57/57, exit 0.
- The DLL hashes are the installed game DLLs, the same as in earlier phases. CI uses the Dedicated Server DLLs, which have different hashes; the counts agree anyway.
- Cleanup: `git worktree remove --force` left the folder locked ("Permission denied"). After a short wait, `Remove-Item -Recurse -Force` deleted it. `git worktree prune` was run. `git worktree list` shows only the main copy and the older `ams-size/base` worktree that was already there. `%TEMP%\gs-phase05` no longer exists (checked again after the run). The main working copy is still on `refactor/consolidate-system-scripts` at `32eeff1` with the same status as before. Nothing was installed.

### Judgment

- The new tests check real behavior, not just that code runs. The 101-value test tells "oldest dropped" from "newest dropped", the stuck record test checks every field, and the copy test now has a control load that keeps the worker.
- `AssertEnumOrder` uses `Enum.GetValues`, which returns members sorted by value. For these enums the values are the implicit 0..n, so a reordered declaration changes the values and is caught. If a later edit gave members explicit values, declaration order and value order could differ; not a problem today.
- The guard only reads `<Compile Include="...">` with double quotes. The minimum count would catch a link written differently only if the count fell below 18. All current links use that form.
- With a normal `dotnet test`, adding a game namespace to a linked file fails the build before the guard runs. The guard's file-and-line message appears with `--no-build`, as the dev report shows. The guard still adds value for cases the compiler accepts, and it names the file and line.
- `RailgunChargeStateEnum` has mutable static strings. Its "starts empty" test depends on no other test writing them; none does, and parallelization is off.
- Determinism: no time, random or ordering dependence was seen; repeated runs on the box, CI and Windows gave the same counts.
- In-game testing: none needed. No script code changed, and the tests describe today's behavior.

## Issues

None blocking.

## Notes for later

- Carried forward, not blocking: the `skip_game_dlls` `workflow_dispatch` run and the D-30 "build id unavailable" path.
- The phase 03 Custom Data `bug:` skips are unchanged and still wait for a separate fix decision.

## In-game testing

Not needed for this phase.

## Recommendation

Phase 05 is clean. The next phase can start.
