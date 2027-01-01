# Phase brief

Written by the analyst. Dev works only from this file.

## Phase

- Number: 01
- Name: Test project and CI, kept tiny (Flight Systems label maps, FleetMsg format and version tag)

## Goal

Add a plain C# test project that compiles two existing game-free script files by linking them. Add tests for them and a GitHub Actions workflow that runs the tests on every push and pull request. This proves the pattern (linked sources, no game DLLs, CI on Windows) that later phases build on. No script code changes.

`FleetMsg` belongs to Combat Drone, Dock Pilot and Dock Control, which have never run in game and will change. Test only its message format round trip and its version tag. Don't lock in anything else about it (D-12).

## Inputs

- Repo `Lunatricky/SE-script-GridSystems`. Start a **new branch from the tip of `refactor/consolidate-system-scripts`** (1a88cc2 or newer), for example `feat/logic-tests-01` (a Grok Build `cursor/<slug>` name is fine). Open the PR **into `refactor/consolidate-system-scripts`**, not `main`. (`main` is an old snapshot with only AMSM/AMSW.)
- Source files under test (link them, don't copy them):
  - `Shared/FleetMsg.cs`: `static class FleetMsg` (`Version = "1"`, `Sep = '|'`, `Head(kind, seq)`, `Is(parts, kind, min)`, `Seq(parts)`).
  - `Flight Systems/Enums/EnumLabels.cs`: `State`, `Land`, `StepName`, `TaskName`, `TryState`, `TryLand`, `TryStep`.
  - Its enums: `Flight Systems/Enums/MainState.cs`, `AutoLandState.cs`, `Step.cs`, `Task.cs`.
- Existing csproj pattern for links: `Combat Drone/Combat Drone.csproj` (`<Compile Include="..\Shared\FleetMsg.cs" Link="Shared\FleetMsg.cs" />`).
- Behavior references: `projects/grid-systems/logic/shared.md` and `logic/flight-systems.md` in the policy repo `Lunatricky/SE-Policies`.
- Decisions: `docs/team/logic-tests/decisions.md` (D-04 framework, D-05 target frameworks, D-06 linking, D-08 CI runner, D-12 scope freeze, D-13 deployed output unchanged).
- Note: the repo's `AGENTS.md` still points to old policy paths (`GROK_SE_BUILD.md`, `domains/.../00-guidelines.md`). Use the rule links in this brief instead. Don't edit `AGENTS.md` in this phase.

## Constraints

- **Deployed output must not change (D-13):** adding these tests must not change the deployed `script.cs` of AMSW, AMSM or Flight Systems. In this phase that is guaranteed by the scope rule below, because nothing they compile is touched.
- Add files only under `tests/` and `.github/workflows/`. **Don't change** any script folder, `Shared/`, `GridSystems.sln`, `README.md`, `.gitignore`, `AGENTS.md`, `nuget.config` or any `*.mdk.ini`. Open PRs #1 and #2 touch those files.
- Don't add the test project to `GridSystems.sln` in this phase.
- The test project must not reference any `Mal.Mdk2.*` package or any Space Engineers DLL, and must build and run on a machine without the game.
- Test project settings:
  - `<TargetFrameworks>net48;net8.0</TargetFrameworks>`. `net48` matches the game runtime. `net8.0` lets Linux agents run the tests. Add `Microsoft.NETFramework.ReferenceAssemblies` (PrivateAssets all) so `net48` restores and builds anywhere.
  - `<LangVersion>6</LangVersion>`, so the linked script files are also checked as C# 6. Test code is C# 6 too. If SDK- or xUnit-generated code fails to compile under 6, stop, report the exact error, and use `latest` only for generated code if possible. Otherwise report and wait.
  - `<ImplicitUsings>disable</ImplicitUsings>` and `<Nullable>disable</Nullable>`. Global usings need C# 10, and `System.Threading.Tasks.Task` would clash with the script's `Task` enum.
  - `<RootNamespace>GridSystems.LogicTests</RootNamespace>`, **not** `IngameScript`. PR #2's root `Directory.Build.targets` stamps any project whose RootNamespace is `IngameScript`.
  - Link the source files with explicit `<Compile Include="..\..\Shared\FleetMsg.cs" Link="Linked\Shared\FleetMsg.cs" />` items, one per file. Paths contain spaces (`Flight Systems`), so check they resolve on Windows and Linux.
  - xUnit v2 (`xunit` 2.9.x, `xunit.runner.visualstudio` 2.8.x, `Microsoft.NET.Test.Sdk` 17.x, the current stable at build time; pin exact versions).
- The script types are `internal` (no modifier). Public test methods must not take internal types as parameters (error CS0051). Pass strings or ints into `[Theory]` data and convert inside the test, or loop over `Enum.GetValues` inside a `[Fact]`.
- Tests use synthetic data only. Test code may use `System.Globalization` and reflection (it isn't PB code), but must not set a global culture that leaks between tests.
- If a test reveals a real bug in script code, **don't fix the script**. Mark that test `Skip = "bug: <one line>"` and report it.
- Workflow `.github/workflows/logic-tests.yml`: name `logic-tests`. Triggers: `push` (all branches), `pull_request` and `workflow_dispatch`. `runs-on: windows-latest`, `timeout-minutes: 10`, `concurrency` per ref with cancel-in-progress, `permissions: contents: read`. Steps: `actions/checkout@v4`, `actions/setup-dotnet@v4` (8.0.x), then `dotnet test tests/GridSystems.LogicTests/GridSystems.LogicTests.csproj -c Release --logger trx --results-directory TestResults`, which must run both target frameworks. Upload `TestResults` with `actions/upload-artifact@v4` (`if: always()`). No secrets and no self-hosted runner.
- No personal names, usernames or machine names in any file or commit message. Small atomic commits with prefixed messages (`test:`, `ci:`).

## Acceptance criteria

- [ ] A new branch from `refactor/consolidate-system-scripts`, and a PR into `refactor/consolidate-system-scripts`, are open.
- [ ] `git diff --stat origin/refactor/consolidate-system-scripts...<branch>` lists only files under `tests/` and `.github/workflows/`.
- [ ] **D-13 deployed output unchanged:** the diff touches nothing compiled into AMSW, AMSM or Flight Systems (their folders, csproj, `.mdk.ini`, `Shared/AmsProtocol.cs`, `FlightMath.cs`, `RepeatIgcSender.cs`, `SeatHold.cs`, any root `Directory.Build.*`, `GridSystems.sln`). The tester confirms this from the diff list. No build comparison is needed in this phase.
- [ ] `tests/GridSystems.LogicTests/GridSystems.LogicTests.csproj` has all the settings listed under Constraints (TargetFrameworks `net48;net8.0`, LangVersion 6, ImplicitUsings and Nullable disabled, RootNamespace `GridSystems.LogicTests`, no `Mal.Mdk2` or game references). It links exactly these 6 files and contains no copies of them: `Shared/FleetMsg.cs`, `Flight Systems/Enums/EnumLabels.cs`, `MainState.cs`, `AutoLandState.cs`, `Step.cs`, `Task.cs`.
- [ ] **FleetMsg tests** (`FleetMsgTests.cs`), limited to format and version, one test per line:
  - Round trip: `Head("DREQ", 7)` plus two appended fields (joined with `Sep`), split on `Sep`, gives `Is(parts, "DREQ", 5) == true` and `Seq(parts) == 7`, and the text starts with `"DREQ|1|7"`.
  - Version tag: the same message with the version part changed to `"2"` gives `Is == false`.
  - Nothing else about `FleetMsg` is tested (no field-count edge cases, no `Seq` fallbacks).
- [ ] **EnumLabels tests** (`EnumLabelsTests.cs`):
  - For each of `MainState`, `AutoLandState`, `Step` and `Task`: every enum value has a non-empty label, and labels are unique within the enum (this catches a missing `case` falling back to the default label).
  - `TryState`, `TryLand` and `TryStep` return true and the same value for the label of every value in their enum.
  - Unknown text (`""`, `"nope"`, a label in the wrong case) returns false, with `Idle` / `Idle` / `Toggle` as the out value.
- [ ] `dotnet test` passes locally on at least `net8.0`. The Dev report pastes the summary line (total, passed, skipped, failed) and the exact command.
- [ ] A mutation check was done and then reverted: Dev temporarily changed one label in `EnumLabels.cs` (for example `Cruise` to `Orbit` in `State`), ran the tests, saw at least one failure, and reverted. The report pastes the failing test names. The change is not committed.
- [ ] The PR's `logic-tests` run on `windows-latest` is green, and the log shows tests ran for **both** `net48` and `net8.0`, with a non-zero count for each. The TRX artifact is uploaded. The run's wall time is reported.
- [ ] No test is skipped, or every skip has a `bug:` reason that is also listed in the report.
- [ ] After building the test project, there is no `tests/GridSystems.LogicTests/Version.cs` (checked on the PR #2 branch or stated as checked by reading the RootNamespace condition).
- [ ] `tests/README.md` (at most about 30 lines) explains how to run the tests (`dotnet test`, and `-f net8.0` on Linux) and how to add a linked source file, and says game DLLs aren't available yet.
- [ ] No personal names, usernames or machine names appear in the added files or commit messages.

## Rules to follow

- `universal/` in `Lunatricky/SE-Policies`: [safety-and-privacy.md](https://github.com/Lunatricky/SE-Policies/blob/main/universal/safety-and-privacy.md), [communication.md](https://github.com/Lunatricky/SE-Policies/blob/main/universal/communication.md) (honest reports), [work-style.md](https://github.com/Lunatricky/SE-Policies/blob/main/universal/work-style.md)
- Role: [roles/dev.md](https://github.com/Lunatricky/SE-Policies/blob/main/roles/dev.md)
- Coding: [categories/coding/testing.md](https://github.com/Lunatricky/SE-Policies/blob/main/categories/coding/testing.md), [git.md](https://github.com/Lunatricky/SE-Policies/blob/main/categories/coding/git.md), [definition-of-done.md](https://github.com/Lunatricky/SE-Policies/blob/main/categories/coding/definition-of-done.md)
- Space Engineers: [common-rules.md](https://github.com/Lunatricky/SE-Policies/blob/main/categories/coding/domains/space-engineers/common-rules.md), [scripts/language.md](https://github.com/Lunatricky/SE-Policies/blob/main/categories/coding/domains/space-engineers/scripts/language.md), [scripts/obfuscation.md](https://github.com/Lunatricky/SE-Policies/blob/main/categories/coding/domains/space-engineers/scripts/obfuscation.md) (why label maps exist)
- Project: [projects/grid-systems/README.md](https://github.com/Lunatricky/SE-Policies/blob/main/projects/grid-systems/README.md)

## Report back

- Dev writes `docs/team/logic-tests/phase-01-dev-report.md` on the same branch and pastes the same into the PR description. It covers what changed, the exact commands and their output summaries, the CI run link, the mutation-check output, package versions, and anything unclear, skipped or partly done. Dev doesn't mark the phase done.
- The tester writes `docs/team/logic-tests/phase-01-test-report.md` from `templates/test-report.md`, CI first, then each criterion above.
