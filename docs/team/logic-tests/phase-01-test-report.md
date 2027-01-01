# Phase 01 test report: Test project and CI, kept tiny

Written by the tester.

## Phase

- Number: 01
- Brief: `docs/team/logic-tests/phase-01-brief.md` (base branch `refactor/consolidate-system-scripts`, commit `32eeff1`)

## Result

**CLEAN.** Every acceptance criterion in the brief and every extra check from the analyst holds, and the `logic-tests` CI run on the PR head is green for both `net48` and `net8.0` (18/18 each, 0 skipped).

## What was tested

- PR #3 in `SE-script-GridSystems`: `cursor/logic-tests-01-ffc7` into `refactor/consolidate-system-scripts`. Open, not merged. Head `2eee39e4e5eebe824ed65ce6dd8bb2e172a7a853` (same as the head named in the request). Base `32eeff1`, which is still the tip of the base branch.
- CI: PR run https://github.com/Lunatricky/SE-script-GridSystems/actions/runs/53079631726 and push run https://github.com/Lunatricky/SE-script-GridSystems/actions/runs/53079627527, both on head `2eee39e`.
- Analyst rulings applied: the diff may also contain `docs/team/logic-tests/phase-01-dev-report.md` and Dev's D-18 and D-19 entries in `decisions.md`; the Node.js 20 deprecation warning on the `@v4` actions is not a fail.
- Policies read: `universal/`, `roles/tester.md`, `teams.md`, `templates/test-report.md`, `categories/coding/testing.md`, `categories/coding/definition-of-done.md`, and the Space Engineers domain files (`README.md`, `common-rules.md`, `testing.md`, `scripts/`).

## Checks run

CI first, then the diff, then each criterion, then the extra checks, then a local run and judgment.

### CI

| Check | Result | How you know |
|---|---|---|
| Check runs on head `2eee39e` | Pass | Two check runs named `test`, both `completed` / `success`. |
| PR run 53079631726 | Pass | `pull_request`, head `2eee39e`, `success`. Job `test` on `windows-latest` (Windows Server 2025 image), all steps success. Run 03:03:15 to 03:04:14 (UTC), wall time 59 s; job 54 s. Log: checked out `refs/remotes/pull/3/merge`, "HEAD is now at c1bf13d Merge 2eee39e... into 32eeff1...". |
| Push run 53079627527 | Pass | `push`, head `2eee39e`, `success`. Run 03:03:13 to 03:04:33 (UTC), wall time 80 s. |
| `net48` count | Pass | PR run log: `Passed!  - Failed:     0, Passed:    18, Skipped:     0, Total:    18, Duration: 179 ms - GridSystems.LogicTests.dll (net48)`. Push run: same, 18/18, 238 ms. |
| `net8.0` count | Pass | PR run log: `Passed!  - Failed:     0, Passed:    18, Skipped:     0, Total:    18, Duration: 39 ms - GridSystems.LogicTests.dll (net8.0)`. Push run: same, 18/18, 26 ms. |
| TRX artifact | Pass | PR run log: "With the provided path, there will be 2 files uploaded" and "Artifact TestResults has been successfully uploaded!". The artifacts API lists `TestResults` (id 18375879851, 6798 bytes, not expired) for run 53079631726 on head `2eee39e`. The zip itself could not be downloaded (download needs authentication), so the TRX contents were not opened; the counts above come from the job logs. |

### Diff scope

`git diff --name-status origin/refactor/consolidate-system-scripts...2eee39e` (merge base `32eeff1`; two-dot diff gives the same list):

```text
A  .github/workflows/logic-tests.yml
M  docs/team/logic-tests/decisions.md
A  docs/team/logic-tests/phase-01-dev-report.md
A  tests/GridSystems.LogicTests/EnumLabelsTests.cs
A  tests/GridSystems.LogicTests/FleetMsgTests.cs
A  tests/GridSystems.LogicTests/GridSystems.LogicTests.csproj
A  tests/README.md
7 files changed, 440 insertions(+)
```

`decisions.md` diff: only appended lines, the two entries `## 2027-01-01 — D-18 Phase 01 package versions pinned` and `## 2027-01-01 — D-19 LangVersion 6 compiled with no workaround` (12 added lines, no removed or changed lines). Every path is under `tests/` or `.github/workflows/`, or is one of the two docs paths the analyst allowed.

### Acceptance criteria

| # | Criterion | Result | Reason / evidence |
|---|---|---|---|
| 1 | New branch from `refactor/consolidate-system-scripts`, PR into it, open | Pass | PR #3 is open, base `refactor/consolidate-system-scripts` at `32eeff1`. The first branch commit `7f6e9e8` has parent `32eeff1`, the base tip. |
| 2 | Diff lists only `tests/` and `.github/workflows/` | Pass | Literal list also has the dev report and `decisions.md`; both are allowed by the analyst ruling, and the `decisions.md` change is only D-18 and D-19 (see Diff scope). |
| 3 | D-13: diff touches nothing compiled into AMSW, AMSM or Flight Systems | Pass | Diff has no file under `AMSW/`, `AMSM/`, `Flight Systems/` or `Shared/`, no `.mdk.ini`, no `Directory.Build.*` (none exist on the base), no `GridSystems.sln`. See extra check E5 for the compile lists. |
| 4 | Test csproj settings; links exactly the 6 files, no copies | Pass | `tests/GridSystems.LogicTests/GridSystems.LogicTests.csproj`: line 3 `<TargetFrameworks>net48;net8.0</TargetFrameworks>`, line 4 `<LangVersion>6</LangVersion>`, lines 5–6 `ImplicitUsings` and `Nullable` `disable`, line 7 `<RootNamespace>GridSystems.LogicTests</RootNamespace>`, lines 18–20 `Microsoft.NETFramework.ReferenceAssemblies` 1.0.3 with PrivateAssets all, lines 12–14 xUnit 2.9.3, runner 2.8.2, Test.Sdk 17.14.2 (exact pins). Lines 23–28: six `<Compile Include=... Link=...>` items for `Shared/FleetMsg.cs`, `Flight Systems/Enums/EnumLabels.cs`, `MainState.cs`, `AutoLandState.cs`, `Step.cs`, `Task.cs`. `tests/` holds only the csproj, the two test files and `tests/README.md`, so no copies. `dotnet msbuild -getItem:Compile` resolves exactly those 8 files (2 test files + 6 linked), including the paths with spaces, on Linux. |
| 5 | FleetMsg tests: round trip and version tag only | Pass | `FleetMsgTests.cs` lines 8–17: `Head("DREQ", 7)` + `Sep` + two fields, split on `Sep`, asserts `Is(parts, "DREQ", 5)` true, `Seq(parts) == 7`, text starts with `"DREQ|1|7"`. Lines 19–27: `parts[1] = "2"`, asserts `Is` false. Only these two tests; no field-count or `Seq` fallback tests. |
| 6 | EnumLabels tests | Pass | `EnumLabelsTests.cs` lines 10–32: non-empty and unique labels for `MainState`, `AutoLandState`, `Step`, `Task` (helper lines 131–141). Lines 34–74: `TryState`, `TryLand`, `TryStep` return true and the same value for every value's label. Lines 76–107: `""`, `"nope"` and a wrong-case label (`"cruise"`, `"idle"`, `"toggle"`) return false with out value `Idle` / `Idle` / `Toggle`. Public test methods take only strings; enum values come from `Enum.GetValues` inside the tests. |
| 7 | `dotnet test` passes locally on at least `net8.0`, summary pasted in Dev report | Pass | Dev report lines 49–57 give the command and `Passed! ... Passed: 18 ... Total: 18 ... (net8.0)`. Reproduced by the tester: `Passed!  - Failed:     0, Passed:    18, Skipped:     0, Total:    18, Duration: 29 ms - GridSystems.LogicTests.dll (net8.0)`. |
| 8 | Mutation check done and reverted | Pass | Dev report lines 81–100 describe `Cruise` to `Orbit` and two failing tests. Reproduced by the tester on `net8.0`: that change failed `TryState_accepts_every_MainState_label` and `MainState_labels_are_nonempty_and_unique`. `EnumLabels.cs` is unchanged in every commit of the branch (`git log` per commit), so the mutation is not committed. |
| 9 | PR `logic-tests` run on `windows-latest` green, both frameworks with non-zero counts, TRX uploaded, wall time reported | Pass | Run 53079631726 on head `2eee39e`: success, `net48` 18/18, `net8.0` 18/18, artifact uploaded (see CI). Dev report gives a wall time (56 s), but for the earlier head `9bc187b`; see Notes for later. |
| 10 | No skipped test, or skips have a `bug:` reason | Pass | CI logs: `Skipped: 0` for both frameworks. No `Skip` in `tests/`. |
| 11 | No `tests/GridSystems.LogicTests/Version.cs` after build | Pass | None on this branch (no root `Directory.Build.targets`), and none after building on a local merge of the test files into the PR #2 branch. See extra check E3. |
| 12 | `tests/README.md` | Pass | 29 lines. Run command (lines 9–11), `-f net8.0` on Linux (lines 13–17), adding a linked source file (lines 21–29), and "Game DLLs are not available yet" (line 3). |
| 13 | No personal names, usernames or machine names in added files or commit messages | Pass | Searched the diff and the 11 commit messages for personal names, user paths and machine names: none found. The only account-like string is the repository owner in GitHub URLs in the dev report. Commit author is the build agent identity, not a person. |

### Analyst's extra checks

| # | Check | Result | Reason / evidence |
|---|---|---|---|
| E1 | Test project RootNamespace is not `IngameScript` | Pass | csproj line 7: `<RootNamespace>GridSystems.LogicTests</RootNamespace>`. Evaluated with `dotnet msbuild -getProperty:RootNamespace`: `GridSystems.LogicTests`. |
| E2 | No game assembly references and no MDK packages in the test project | Pass | csproj package references are only Test.Sdk, xunit, xunit.runner.visualstudio and Microsoft.NETFramework.ReferenceAssemblies. No `<Reference>` or `<ProjectReference>`. The built `net8.0` and `net48` test DLLs contain no `Sandbox*`, `VRage*` or `SpaceEngineers*` names. The linked sources use no game types (build succeeds without game DLLs). |
| E3 | No `Version.cs` anywhere under `tests/` | Pass | `git ls-tree -r pr3` has no `Version.cs`. After local builds, `find tests -name Version.cs` finds none. On the PR #2 branch (`cursor/script-version-stamp-adb2`, `8b16b17`), `Directory.Build.targets` line 10 enables the stamp only when `RootNamespace == 'IngameScript'`. PR #2 alone lacks `Shared/FleetMsg.cs`, so the tester merged PR #3 into a local copy of PR #2 (script conflicts only; `Directory.Build.targets` and `tests/` merged cleanly) and built the test project: succeeded, 0 warnings, no `Version.cs` under `tests/`. Control: running the stamp target on `AMSW/AMSW.csproj` in that merge did create `AMSW/Version.cs`, so the stamp was active. Evaluated `_StampEnabled` was empty for the test project and `true` for AMSW. |
| E4 | `tests/README.md` exists | Pass | Present in the PR head, 29 lines. |
| E5 | AMSW, AMSM and Flight Systems deployed output unchanged; tests not pulled into those builds | Pass | All three csproj files set `<EnableDefaultCompileItems>false</EnableDefaultCompileItems>` and list their sources explicitly. AMSW compiles its own folder plus `Shared/AmsProtocol.cs`, `RepeatIgcSender.cs`, `FlightMath.cs`. AMSM compiles its own folder plus `Shared/AmsProtocol.cs`, `RepeatIgcSender.cs`, `SeatHold.cs`. Flight Systems compiles its own folder (including `Enums/EnumLabels.cs`, `MainState.cs`, `AutoLandState.cs`, `Step.cs`, `Task.cs`) plus `Shared/SeatHold.cs`. None of these files, the three `.mdk.ini` files, `Shared/strip-deploy-newlines.ps1`, `GridSystems.sln` or `nuget.config` is in the diff. No `.projitems` or `Directory.Build.*` files exist. No script project, the solution or any `.mdk.ini` mentions `tests`. The test project is not in `GridSystems.sln`. The three `.mdk.ini` files ignore only `obj`, `bin`, `MDK` and `*.debug.cs`, but `tests/` is outside the script folders. |

### Local run (tester, Linux, .NET SDK 8.0.428)

- `dotnet test tests/GridSystems.LogicTests/GridSystems.LogicTests.csproj -c Release -f net8.0`: `Passed!  - Failed:     0, Passed:    18, Skipped:     0, Total:    18, Duration: 29 ms - GridSystems.LogicTests.dll (net8.0)`.
- `dotnet build tests/GridSystems.LogicTests/GridSystems.LogicTests.csproj -c Release -f net48`: `Build succeeded. 0 Warning(s) 0 Error(s)`.
- `dotnet test ... -c Release` (both targets): `net8.0` 18/18 passed, but the `net48` run aborted with "Could not find 'mono' host" and the command exits 1. `net48` tests cannot run on this Linux box; `net48` execution is verified only by Windows CI.
- Extra mutations, each reverted afterwards (working tree clean, 18/18 again): removing the `AutoLandState.Drop` case failed the `AutoLandState` uniqueness test and `TryLand_accepts_every_AutoLandState_label`; removing `Step.Lift` failed the `Step` uniqueness test and `TryStep_accepts_every_Step_label`; removing `Task.CheckIni` failed the `Task` uniqueness test; changing the `TryState` failure out value from `Idle` to `Abort` failed all three `TryState_rejects_unknown_text` cases; making `TryLand` case-insensitive failed `TryLand_rejects_unknown_text(text: "idle")`; changing `FleetMsg.Version` to `"2"` failed both FleetMsg tests; making `FleetMsg.Is` ignore the version failed `Is_rejects_wrong_version_tag`.

## Issues

None that block the next phase.

## Notes for later

1. The Node.js 20 deprecation warning appears on both runs for `actions/checkout@v4`, `actions/setup-dotnet@v4` and `actions/upload-artifact@v4`. Not a fail (analyst ruling); plan an action-version update in a later phase.
2. The Dev report's CI section (lines 114–117) names the run for head `9bc187b`. The two later commits (`a8ba4c9`, `2eee39e`) changed only the dev report, and the tester verified the runs on the final head `2eee39e` directly. Documentation lag only.
3. On Linux, `dotnet test` without `-f` exits 1 because `net48` needs mono. `tests/README.md` already tells Linux users to pass `-f net8.0`. Fine for now.
4. `TryState`, `TryLand` and `TryStep` are not tested with `null` (they would throw). Not required by the brief.
5. The uniqueness tests catch a missing `case` only because each map's default label equals one real label (`Idle`, `Idle`, `Toggle`, `LCDs`). If a later change makes a default label unique, a missing case would no longer be caught by uniqueness alone; the `Try*` round-trip tests would still catch it for `MainState`, `AutoLandState` and `Step`, but `Task` has no `Try*`.
6. `TryState`, `TryLand` and `TryStep` scan enum ranges by numeric order. The tests pass today because the enums are contiguous from their first value; worth keeping in mind if enum values are ever reordered or given explicit numbers.
7. Test quality: tests are deterministic, use only literal synthetic data, set no culture, and cover the failure paths the brief asks for (wrong version, unknown and wrong-case text). The mutation runs above show they catch real label and version regressions.

## In-game testing

Not needed for this phase. The PR adds only tests, CI config and docs, and changes no script code or deployed output.

## Recommendation

Next phase. Merging PR #3 is the user's call.
