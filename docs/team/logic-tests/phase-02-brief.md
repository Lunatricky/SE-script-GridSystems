# Phase brief

Written by the analyst. Dev works only from this file.

## Phase

- Number: 02
- Name: Game DLL trial on CI (with a local check, a proof of concept on real script code, and a written fallback)

## Goal

Find out whether CI can build and run tests against the real Space Engineers assemblies without committing them, and prove it with:

- one real `MyIni` test
- one real `VRageMath` test
- one test against real AMSW code, with `Me` and `Storage` set up and IGC tried

The result (works, or fallback) decides how phases 03, 04, 07 and 09 are verified (D-11, D-14). Also fold in the cheap follow-ups from the phase 01 test report. No script code changes.

## Inputs

- Repo `Lunatricky/SE-script-GridSystems`. **Branch from `cursor/logic-tests-01-ffc7`** (PR #3, stacked) and open the PR against that branch. If PR #3 has been merged into `refactor/consolidate-system-scripts` when you start, branch from and target `refactor/consolidate-system-scripts` instead (D-20).
- Phase 01 output: `tests/GridSystems.LogicTests/`, `.github/workflows/logic-tests.yml`, `tests/README.md`, `docs/team/logic-tests/phase-01-dev-report.md` and `phase-01-test-report.md` (its non-blocking notes 1, 3, 4, 6 and the Linux `-f` note).
- Decisions: `docs/team/logic-tests/decisions.md`, especially D-05, D-07, D-11, D-13, D-14, D-18, D-20 and D-21.
- AMSW source for the proof of concept: `AMSW/AMSW.csproj` (its `<Compile>` list, plus linked `Shared/AmsProtocol.cs`, `FlightMath.cs` and `RepeatIgcSender.cs`). `CopiedStore()` is in `Shared/AmsProtocol.cs`.
- The Dedicated Server: Steam app **298740**, downloadable with SteamCMD using `+login anonymous`.

## Constraints

- **Deployed output unchanged (D-13):** the diff touches only `tests/`, `.github/workflows/` and `docs/team/logic-tests/`. Don't touch any script folder, `Shared/`, any `*.csproj` or `*.mdk.ini` outside `tests/`, `GridSystems.sln`, the root `README.md`, `.gitignore`, `AGENTS.md`, `nuget.config` or any root `Directory.Build.*`.
- **Never commit or publish game files.** No DLLs in git. Don't upload DLLs or the server folder as workflow artifacts (artifacts on a public repo can be downloaded). Only `actions/cache` may hold them, and only the DLL subset the tests reference.
- **Layout (D-21):**
  - New project `tests/GridSystems.GameTests/`: `net48` only, `<PlatformTarget>x64</PlatformTarget>` (the game DLLs are 64-bit), LangVersion 6, ImplicitUsings and Nullable disabled, and a RootNamespace that isn't `IngameScript`. It references the game DLLs with `<Reference Include="..."><HintPath>$(SE_BIN)\<dll></HintPath></Reference>`.
  - New project `tests/AMSW.LogicTests/`: same settings. It compiles the whole AMSW `<Compile>` list by linking (paths must match `AMSW/AMSW.csproj` exactly) plus one test file that declares `partial class Program` in namespace `IngameScript` with the nested test class inside.
  - `tests/GridSystems.LogicTests` stays game-free and unchanged, apart from the new follow-up tests.
  - Both new projects build only when `SE_BIN` is set, for example with a `<Target Name="RequireSeBin" BeforeTargets="Build" Condition="'$(SE_BIN)' == ''">` that prints a clear message and exits successfully without building. Locally, `dotnet test` without `SE_BIN` must still pass.
  - No `Mal.Mdk2.*` packages.
  - NSubstitute (current stable, pinned) is allowed only in `tests/AMSW.LogicTests/`, and only for game interfaces (D-14).
- **Workflow changes** (keep the existing job; add steps or a second job):
  1. Restore `actions/cache`. Key on the Dedicated Server build id (read with `steamcmd +login anonymous +app_info_update 1 +app_info_print 298740 +quit`, or a documented equivalent), with a weekly fallback key if the build id can't be read.
  2. On a cache miss: download `steamcmd.zip` from Valve's official URL, run `+force_install_dir <temp> +login anonymous +app_update 298740 validate +quit`, then copy only the needed DLLs into `se-bin/` (outside the checkout, or ignored).
  3. Set `SE_BIN` for the test steps.
  4. Run `dotnet test` on both new projects.
  5. If the download or cache fails, the job must still run the game-free tests and **print a clear `SKIPPED: game DLLs unavailable` line**. The game-free job must never go red because of SteamCMD. A separate step or job can carry the game tests.
  6. Keep `timeout-minutes` reasonable (the game job may need up to 30 on a cold cache).
- **Action versions:** move `actions/checkout`, `actions/setup-dotnet`, `actions/upload-artifact` and `actions/cache` to the newest major versions that no longer run on Node 20, if such versions exist. Check each action's official releases page and cite it in the dev report. If one has no newer major, keep it and say so.
- **DLL identification:** find which assembly holds `VRage.Game.ModAPI.Ingame.Utilities.MyIni` and which holds `VRageMath.Vector3D` by loading the DLLs (reflection, or `System.Reflection.Metadata` in a tiny helper under `tests/`). Don't guess from names. Reference the smallest set that compiles.
- **`Program` setup in the AMSW proof of concept:**
  - Create the instance without running its constructor (`System.Runtime.Serialization.FormatterServices.GetUninitializedObject`).
  - Set `Storage` and `Me` through the `IMyGridProgram` interface (or the real setters, whichever the DLLs expose). `Me` is an NSubstitute `IMyProgrammableBlock` returning a fixed `EntityId`.
  - Try to set up IGC (`IMyGridProgram.IGC_ContextGetter` or equivalent) with a substitute `IMyIntergridCommunicationSystem`, and report whether it works. IGC isn't required for this phase to pass.
  - Don't call the constructor, `Main` or `Save`.
- **If something can't work:** stop after one honest attempt per item and write down what failed (exact errors). A failed item is a documented result, not a reason to widen the scope.
- Tests use synthetic data only. No personal names, usernames or machine names in files or commit messages. Small commits prefixed `test:`, `ci:` and `docs:`.

## Acceptance criteria

- [ ] A new branch from `cursor/logic-tests-01-ffc7` (or from `refactor/consolidate-system-scripts` if PR #3 has merged) has a PR open against that same branch (D-20).
- [ ] **Deployed output unchanged:** `git diff --stat <base>...<branch>` lists only files under `tests/`, `.github/workflows/` and `docs/team/logic-tests/`. None of them is compiled into AMSW, AMSM or Flight Systems (D-13, proof (a)). The tester confirms this from the diff list.
- [ ] No `.dll`, `.exe` or `.pdb` file is in the diff, and no workflow step uploads `se-bin` or any server files as an artifact (`upload-artifact` paths are only `TestResults`).
- [ ] **DLL identification:** `phase-02-dev-report.md` names the assembly file that holds `MyIni` and the one that holds `Vector3D`, the full list of referenced DLLs and how each was confirmed. It also gives the Dedicated Server build id and the `FileVersion` of those DLLs as downloaded on CI.
- [ ] **Real `MyIni` test** in `tests/GridSystems.GameTests`: `TryParse` of a two-section text with a comment and a `---` end block, then `Get` of a value, `Set` of a new value, and `ToString()`. The output keeps the other section and the end content, and `TryParse` of broken text (for example an unclosed `[section`) returns false.
- [ ] **Real `VRageMath` test** in `tests/GridSystems.GameTests`: `Vector3D.Dot`, `Length` and `Normalize` on fixed values, compared with a tolerance.
- [ ] **AMSW proof of concept** in `tests/AMSW.LogicTests`: the whole AMSW compile list builds against `SE_BIN`. With an uninitialized `Program`, `Me.EntityId = 111`, and `Storage = "I|222\n..."`, `CopiedStore()` returns **true**. With `Storage = "I|111\n..."` it returns **false**. The dev report also states whether IGC could be set up (yes/no, with the exact error if no).
- [ ] **CI:** on the PR head, the workflow is green. The log shows the game-free project at 18 or more tests per framework (plus the new follow-up tests), and the game projects ran with a non-zero passed count. Cold-cache and warm-cache wall times are both reported (two runs, with links), plus the cache entry size.
- [ ] **Skip path:** a run without the DLLs (for example `workflow_dispatch` with an input that skips the download, or the dev's local run without `SE_BIN`) shows the game-free tests passing and the `SKIPPED: game DLLs unavailable` line, with a green result. Evidence is in the report.
- [ ] **Local check script:** `tests/run-game-tests.ps1 -SeBin <path>` sets `SE_BIN` and runs both game projects. Its default `-SeBin` is `C:\Program Files (x86)\Steam\steamapps\common\SpaceEngineers\Bin64`, and it prints the `FileVersion` of the referenced DLLs. Dev can't run the game, so the analyst or tester runs it on a PC with the game and adds the output (pass counts, DLL versions, and whether they match CI's) to `phase-02-test-report.md`.
- [ ] **Follow-ups from the phase 01 test report**, in `tests/GridSystems.LogicTests`:
  - `TryState(null, ...)`, `TryLand(null, ...)` and `TryStep(null, ...)` return false, with `Idle` / `Idle` / `Toggle`, and don't throw.
  - A test asserts that `MainState`, `AutoLandState` and `Step` are contiguous from their first to their last value, which is what the `Try*` scans rely on.
  - `Task` has no `Try*` method, so no test is added for it. The dev report says so.
- [ ] **Node 20:** the action versions are updated as described under Constraints, or the report cites why one stays. The Node 20 deprecation warning is gone from the run log, or the remaining cause is named.
- [ ] **Linux:** `tests/README.md` tells Linux users to run `dotnet test -f net8.0` (plain `dotnet test` exits 1 there because `net48` can't run). It also explains `SE_BIN` and `run-game-tests.ps1`. The dev report's local run uses `-f net8.0`.
- [ ] `decisions.md` gets Dev's entries for the pinned versions (actions, NSubstitute), the DLL list, and the cache key choice.
- [ ] **Result line:** the dev report ends with **"DLL trial: WORKS"** or **"DLL trial: FALLBACK"**. If FALLBACK, it names the failing step and the exact error, and the analyst logs the fallback from D-11: DLL-dependent tests (phases 03, 04, 07) run locally through `run-game-tests.ps1` with a visible skip on CI, and phase 09 is dropped.
- [ ] The dev report cites CI runs **on the final PR head** (not an earlier commit).
- [ ] No personal names, usernames or machine names appear in the added files or commit messages.

## Rules to follow

- `universal/` in `Lunatricky/SE-Policies`: [safety-and-privacy.md](https://github.com/Lunatricky/SE-Policies/blob/main/universal/safety-and-privacy.md), [communication.md](https://github.com/Lunatricky/SE-Policies/blob/main/universal/communication.md) (honest reports, never claim unmeasured numbers), [work-style.md](https://github.com/Lunatricky/SE-Policies/blob/main/universal/work-style.md)
- Role: [roles/dev.md](https://github.com/Lunatricky/SE-Policies/blob/main/roles/dev.md)
- Coding: [categories/coding/testing.md](https://github.com/Lunatricky/SE-Policies/blob/main/categories/coding/testing.md), [git.md](https://github.com/Lunatricky/SE-Policies/blob/main/categories/coding/git.md), [security.md](https://github.com/Lunatricky/SE-Policies/blob/main/categories/coding/security.md), [definition-of-done.md](https://github.com/Lunatricky/SE-Policies/blob/main/categories/coding/definition-of-done.md)
- Space Engineers: [common-rules.md](https://github.com/Lunatricky/SE-Policies/blob/main/categories/coding/domains/space-engineers/common-rules.md), [scripts/data.md](https://github.com/Lunatricky/SE-Policies/blob/main/categories/coding/domains/space-engineers/scripts/data.md) (the `MyIni` rules later phases pin), [scripts/settled.md](https://github.com/Lunatricky/SE-Policies/blob/main/categories/coding/domains/space-engineers/scripts/settled.md)
- Project: [projects/grid-systems/logic/amsw.md](https://github.com/Lunatricky/SE-Policies/blob/main/projects/grid-systems/logic/amsw.md)
- This project: `docs/team/logic-tests/plan.md` and `decisions.md` (D-11, D-13, D-14, D-20, D-21)

## Report back

- Dev writes `docs/team/logic-tests/phase-02-dev-report.md` on the same branch and pastes it into the PR description. It covers what changed, exact commands and outputs, CI run links on the final head, the DLL findings, the IGC result, the action versions, the result line, and anything unclear or skipped. Dev doesn't mark the phase done.
- The tester writes `docs/team/logic-tests/phase-02-test-report.md` from `templates/test-report.md`: CI first, then each criterion, then the local `run-game-tests.ps1` run on a PC with the game.
