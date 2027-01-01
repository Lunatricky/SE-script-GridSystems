# Phase 01 Dev report

Phase: 01 — Test project and CI, kept tiny.
Branch: `cursor/logic-tests-01-ffc7`
Base: `refactor/consolidate-system-scripts` at `32eeff1`
PR: https://github.com/Lunatricky/SE-script-GridSystems/pull/3

This phase is not marked done. Phase 02 was not started.

## What changed

Code and config:

- `tests/GridSystems.LogicTests/GridSystems.LogicTests.csproj`
- `tests/GridSystems.LogicTests/FleetMsgTests.cs`
- `tests/GridSystems.LogicTests/EnumLabelsTests.cs`
- `tests/README.md`
- `.github/workflows/logic-tests.yml`

Docs allowed by the brief's report-back:

- `docs/team/logic-tests/decisions.md` (D-18, D-19)
- `docs/team/logic-tests/phase-01-dev-report.md` (this file)

The test project links these 6 files and does not copy them:

- `Shared/FleetMsg.cs`
- `Flight Systems/Enums/EnumLabels.cs`
- `Flight Systems/Enums/MainState.cs`
- `Flight Systems/Enums/AutoLandState.cs`
- `Flight Systems/Enums/Step.cs`
- `Flight Systems/Enums/Task.cs`

No script folder, `Shared/`, `GridSystems.sln`, `README.md`, `.gitignore`, `AGENTS.md`, `nuget.config` or `*.mdk.ini` was edited. The mutation in `Flight Systems/Enums/EnumLabels.cs` was reverted and is not in any commit.

## Package versions

- `xunit` 2.9.3
- `xunit.runner.visualstudio` 2.8.2
- `Microsoft.NET.Test.Sdk` 17.14.2
- `Microsoft.NETFramework.ReferenceAssemblies` 1.0.3 (PrivateAssets all)

Logged as D-18. LangVersion 6 compiled with no workaround (D-19).

## Local commands and results

Linux agent, .NET SDK 8.0.428. `net48` tests were not run locally: `dotnet test` without `-f` built both targets, then aborted the `net48` run because the `mono` host is not installed. `net48` did compile. CI on Windows ran both frameworks.

```text
dotnet test tests/GridSystems.LogicTests/GridSystems.LogicTests.csproj -c Release -f net8.0
```

Summary line:

```text
Passed!  - Failed:     0, Passed:    18, Skipped:     0, Total:    18, Duration: 32 ms - GridSystems.LogicTests.dll (net8.0)
```

```text
dotnet build tests/GridSystems.LogicTests/GridSystems.LogicTests.csproj -c Release -f net48
```

```text
Build succeeded.
    0 Warning(s)
    0 Error(s)
```

After revert of the mutation check:

```text
dotnet test tests/GridSystems.LogicTests/GridSystems.LogicTests.csproj -c Release -f net8.0 --nologo
```

```text
Passed!  - Failed:     0, Passed:    18, Skipped:     0, Total:    18, Duration: 28 ms - GridSystems.LogicTests.dll (net8.0)
```

No test was skipped. No script bug was found.

## Mutation check

Temporarily changed `case MainState.Cruise: return "Cruise";` to `return "Orbit";` in `Flight Systems/Enums/EnumLabels.cs`, then ran:

```text
dotnet test tests/GridSystems.LogicTests/GridSystems.LogicTests.csproj -c Release -f net8.0 --nologo
```

Failing tests:

- `GridSystems.LogicTests.EnumLabelsTests.TryState_accepts_every_MainState_label`
- `GridSystems.LogicTests.EnumLabelsTests.MainState_labels_are_nonempty_and_unique`

Summary line:

```text
Failed!  - Failed:     2, Passed:    16, Skipped:     0, Total:    18, Duration: 30 ms - GridSystems.LogicTests.dll (net8.0)
```

The label was then restored to `"Cruise"`. `git diff -- "Flight Systems/Enums/EnumLabels.cs"` was empty afterwards.

## Version.cs check

On this branch there is no root `Directory.Build.targets`, and after `dotnet test` / `dotnet build` of the test project there was no `tests/GridSystems.LogicTests/Version.cs`.

Also checked on the PR #2 branch (`cursor/script-version-stamp-adb2`, commit `8b16b17`):

- Read `Directory.Build.targets`: stamp generation is gated by `<_StampEnabled Condition="'$(RootNamespace)' == 'IngameScript'">true</_StampEnabled>`.
- The test project's RootNamespace is `GridSystems.LogicTests`.
- Built `tests/GridSystems.LogicTests/GridSystems.LogicTests.csproj -c Release` in a worktree of that PR #2 branch (both `net48` and `net8.0` succeeded). `tests/GridSystems.LogicTests/Version.cs` was not created.

## CI

PR `logic-tests` run on `windows-latest` for head `9bc187b`: https://github.com/Lunatricky/SE-script-GridSystems/actions/runs/53079406060

- Conclusion: success
- Wall time: 56 s (`created_at` 2027-01-01T03:01:07Z to `updated_at` 2027-01-01T03:02:03Z). Job `test` ran 53 s (`started_at` 03:01:10Z to `completed_at` 03:02:03Z).
- `net48`: `Passed!  - Failed:     0, Passed:    18, Skipped:     0, Total:    18, Duration: 200 ms - GridSystems.LogicTests.dll (net48)`
- `net8.0`: `Passed!  - Failed:     0, Passed:    18, Skipped:     0, Total:    18, Duration: 39 ms - GridSystems.LogicTests.dll (net8.0)`
- TRX artifact `TestResults` uploaded (2 files, artifact id 18376124246)

The matching push run was also green: https://github.com/Lunatricky/SE-script-GridSystems/actions/runs/53079401614 (wall time 49 s; TRX artifact uploaded).

The first green PR run, before the report files, was https://github.com/Lunatricky/SE-script-GridSystems/actions/runs/53079113750 (wall time 50 s; `net48` 18/18 in 135 ms; `net8.0` 18/18 in 30 ms; TRX artifact uploaded).

GitHub Actions printed a Node.js 20 deprecation warning for `actions/checkout@v4`, `actions/setup-dotnet@v4` and `actions/upload-artifact@v4`. The brief requires those action versions. The warning did not fail the run.

Updating this CI section retriggers `logic-tests`. The run listed first is the green PR run on the head that already contained the report files.

## Diff stat

Code and config only, before the report files:

```text
git diff --stat origin/refactor/consolidate-system-scripts...cursor/logic-tests-01-ffc7
 .github/workflows/logic-tests.yml                  |  31 +++++
 tests/GridSystems.LogicTests/EnumLabelsTests.cs    | 143 +++++++++++++++++++++
 tests/GridSystems.LogicTests/FleetMsgTests.cs      |  29 +++++
 .../GridSystems.LogicTests.csproj                  |  30 +++++
 tests/README.md                                    |  29 +++++
 5 files changed, 262 insertions(+)
```

Full branch diff, including the report-back docs:

```text
git diff --stat origin/refactor/consolidate-system-scripts...cursor/logic-tests-01-ffc7
 .github/workflows/logic-tests.yml                  |  31 ++++
 docs/team/logic-tests/decisions.md                 |  12 ++
 docs/team/logic-tests/phase-01-dev-report.md       | 164 +++++++++++++++++++++
 tests/GridSystems.LogicTests/EnumLabelsTests.cs    | 143 ++++++++++++++++++
 tests/GridSystems.LogicTests/FleetMsgTests.cs      |  29 ++++
 .../GridSystems.LogicTests.csproj                  |  30 ++++
 tests/README.md                                    |  29 ++++
 7 files changed, 438 insertions(+)
```

The brief's acceptance list asks that this stat show only `tests/` and `.github/workflows/`. The same brief's report-back, and the phase task, also require this report and the decision-log entries. Those two docs files are the only extra paths.

D-13 holds by scope: the diff touches nothing compiled into AMSW, AMSM or Flight Systems.

## Unclear, skipped, or partly done

- Local `net48` test execution was not possible on this Linux agent (`mono` missing). `net48` compiled locally and ran on Windows CI.
- The brief's `git diff --stat` criterion lists only `tests/` and `.github/workflows/`. This report and D-18/D-19 are extra, as the report-back requires.
- Phase 01 is not marked done. Phase 02 was not started.
