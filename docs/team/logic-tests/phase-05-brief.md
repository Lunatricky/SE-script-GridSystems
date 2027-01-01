# Phase brief

Written by the analyst. Dev works only from this file.

## Phase

- Number: 05
- Name: The remaining game-free code, the game-free guard test, and the phase 04 follow-ups

## Goal

Cover the pure, game-free code that phase 01 didn't reach (plan row 05, D-15), and add a guard test that fails when a file linked as game-free starts using a game namespace. Also fold in the cheap follow-ups from `phase-04-test-report.md`, and apply D-36: tests of script code run under the invariant culture, as the game does. Tests describe today's behavior. Anything that looks wrong is skipped with `bug: <one line>` and reported, and the script is not fixed (D-10). No script code changes (D-13).

## Inputs

- Repo `Lunatricky/SE-script-GridSystems`. **Branch from `cursor/logic-tests-04-ebdf`** (PR #6) and open the PR against it. If PRs have merged when you start, use the lowest unmerged base: `cursor/logic-tests-04-ebdf` while PR #6 is open, otherwise `refactor/consolidate-system-scripts` (D-37).
- Earlier output:
  - `tests/GridSystems.LogicTests/` (game-free, `net48` and `net8.0`; it already links `Shared/FleetMsg.cs` and Flight Systems `Enums/EnumLabels.cs`, `MainState.cs`, `AutoLandState.cs`, `Step.cs` and `Task.cs`).
  - `tests/AMSW.LogicTests/` and `tests/AMSM.LogicTests/` (`ProgramFixture.cs`, `StorageTests.cs`, `xunit.runner.json`).
  - `tests/GridSystems.GameTests/`, `tests/se-dll-subset.txt`, `.github/workflows/logic-tests.yml`.
  - `phase-04-dev-report.md` and `phase-04-test-report.md` (its notes for later and the "Script culture research" section).
- Decisions: `docs/team/logic-tests/decisions.md`, especially D-06, D-10, D-12, D-13, D-14, D-26, D-32 to D-37.
- Code (line numbers at `23d565d`; the script files are the same as on `refactor/consolidate-system-scripts` `32eeff1`). Game-free files to add:
  - Flight Systems:
    - `Domain/SystemBools.cs`: `SetModeOn`, `SetActiveMode`, `GetModeState`, private `SetModeState`.
    - `Domain/SpeedTime.cs` and `Domain/SpeedTimeTracker.cs`: `AddValue` keeps at most 100 values, dropping the oldest; `GetAverageSpeed`. Used by `Domain/PhysicsContext.cs` line 239, which always calls `AddValue` before `GetAverageSpeed`.
    - `Enums/ParamType.cs` and `Enums/ShipType.cs`. `ParamType` has a member named `Vector3D`; the guard must not mistake that for a game type.
  - AMSM `Enums/Kinds.cs`: `MotherAlert` and `MotherLabels.AlertLabel`. Pure, but nested in `partial class Program`.
  - Railgun GAU: `Enums/FireStages.cs`, `Enums/GAUActionEnum.cs`, `Enums/RailgunChargeStateEnum.cs`, `Enums/RailgunChargeStateEnumLG.cs`, `Enums/RailgunChargeStateEnumSG.cs`, `Domain/InGameValues.cs`.
- Not game-free, so tested in the per-script game assemblies instead:
  - AMSW `Enums/Kinds.cs`: `MinerLabels` calls `StateCodeLabel` / `RtbCodeLabel` in `Shared/AmsProtocol.cs` (lines 608–640), which uses `Sandbox.ModAPI.Ingame`, `VRage.Game.ModAPI.Ingame` and `VRageMath`.
  - The same label functions back AMSM's worker display.
- Excluded: Railgun GAU `Features/GauExhaust.cs` isn't pure. It's part of `partial class Gau` and switches exhaust blocks (`exhaust.Enabled`). The plan's "if pure" condition fails, so it's not tested in this phase.
- Phase 04 follow-up code:
  - AMSW `Features/StuckAlarm.cs` `RaiseStuckAlarm` (line 71, record built at lines 73–76).
  - AMSW `Features/Commands.cs` `HandleCommand` (line 42; `reset` clears `_stkRec` at line 90).
  - AMSW `Features/MiningOps.cs` `BeginJob` (line 467; clears `_stkRec` only when the target doesn't match the saved job, lines 481–484).
  - AMSM `Program.cs` `LoadStorage` lines 68 and 99–102.
  - Field defaults: AMSW `Features/DockingOps.cs` line 35 (`_workerDockUpAxis = 2`), AMSM `Features/Dispatch.cs` line 9 (`_jobCounter = 1`).
  - AMSM `D|` parse: `AMSM/Program.cs` lines 69–73 → `Shared/AmsProtocol.cs` lines 51–56.

### What the code does today (analyst's reading, to be confirmed by the tests)

- **`SystemBools`:**
  - `SetModeOn(mode)` clears the five mode flags (Cruise, Orbit, CNav, Land, Gps) and sets only the one for `mode`. Other `MainState` values leave all five false.
  - `SetActiveMode(mode)` reads the target's current flag, clears all five, and sets the target to the opposite. So calling it twice turns the mode off, and calling it for mode B while A is on switches to B.
  - `GetModeState` returns false for non-mode states.
  - `LastCheckIsOnNatGrav` and `StopCruiseWhenOutOfGrav` are never touched by these methods.
- **`SpeedTimeTracker`:** keeps the last 100 values. `GetAverageSpeed` is the mean of their speeds. With no values it returns `NaN` (0/0), which the script never hits because `AddValue` always runs first. `SpeedTime.Time` is private and unused by the average.
- **AMSM `MotherLabels.AlertLabel`:** NoCamera → "NO CAMERA", NoController → "NO CONTROLLER", NoConnector → "NO CONNECTOR", None and anything else → "OK".
- **AMSW `MinerLabels`** via `StateCodeLabel` / `RtbCodeLabel`:
  - States 0–10 map to Idle, Docked, Undocking, Transit, Digging, Ejecting, BackingOut, Returning, DockApproach, FinalDock, Stopped; anything else → "Unknown".
  - RTB 0–7 map to None, Cargo Full, No Ore, Low Fuel, Block Damaged, Recalled, Stuck, HELP Stuck; anything else → "RTB".
- **Railgun GAU:**
  - `RailgunChargeStateEnumLG`: `ALMOST` "Stored Power: 4", `CHARGED` "Stored Power: 500". `RailgunChargeStateEnumSG` holds the small-grid pair.
  - `RailgunChargeStateEnum` has mutable static strings that start empty.
  - `InGameValues`: LG 2.00, SG 0.50, rotation angles LG 5.5 and SG 6.5.
  - `GauActionEnum` and `FireStages` are plain enums with no label map.

## Constraints

- **Deployed output unchanged (D-13):** the diff touches only `tests/`, `.github/workflows/` and `docs/team/logic-tests/`. Don't touch any script folder, `Shared/`, any `*.csproj` or `*.mdk.ini` outside `tests/`, `GridSystems.sln`, the root `README.md`, `.gitignore`, `AGENTS.md`, `nuget.config` or any root `Directory.Build.*`.
- **No game files** in git or artifacts (D-27). Artifacts stay `TestResults` only.
- **Game-free linking:**
  - Add the game-free files above to `tests/GridSystems.LogicTests` as `<Compile Include="..\..\<path>" Link="Linked\<path>" />`. Link, never copy.
  - The project keeps no reference to game DLLs and still builds for `net48` and `net8.0`.
  - AMSM `Kinds.cs` needs a test-side `partial class Program` (no base class) with the nested test class and public D-26 discovery wrappers.
  - If two linked scripts clash on a type name, put Railgun GAU in its own game-free project `tests/RailgunGau.LogicTests` (same settings), add it to the CI game-free job, and log a decision.
- **Guard test** in `tests/GridSystems.LogicTests` (`GameFreeGuardTests.cs`):
  - At run time, find `tests/GridSystems.LogicTests/GridSystems.LogicTests.csproj` by walking up from the test output folder. Read every `<Compile Include>` that points outside the test folder, and scan each linked file.
  - Fail, naming the file and line, if a file has a `using` of `VRage`, `VRageMath`, `VRageRender`, `Sandbox`, `SpaceEngineers` or `Malware` (including `using static` and aliases), or a qualified use of those namespaces (`VRageMath.Vector3D`, `Sandbox.ModAPI...`).
  - Strip comments and string literals first, so a comment or string doesn't trip it. An identifier such as `ParamType.Vector3D` must not trip it either.
  - Put the detector in one small method, and unit-test it on in-memory source: `using VRageMath;` is flagged, `// using VRageMath;` is not, `"VRageMath."` is not, `Vector3D,` as an enum member is not.
  - Also assert the scan found at least the expected number of linked files, so a broken csproj path can't pass silently.
- **D-36, invariant culture:**
  - Every test in the four test assemblies (`GridSystems.LogicTests`, `GridSystems.GameTests`, `AMSW.LogicTests`, `AMSM.LogicTests`) runs under `CultureInfo.InvariantCulture` and the invariant UI culture unless it explicitly uses `WithCulture`.
  - Use one mechanism per assembly, for example a `BeforeAfterTestAttribute` applied to every test class including the discovery wrappers, or setting the culture in each fixture and test base. Say which in the dev report.
  - Parallelization stays off (D-33).
- **Program fixtures** (`tests/AMSW.LogicTests/ProgramFixture.cs`, `tests/AMSM.LogicTests/ProgramFixture.cs`) also restore these field-initializer defaults: AMSW `_workerDockUpAxis = 2`, AMSM `_jobCounter = 1`. List any other initializer you restore.
- Synthetic data only. No personal names, usernames or machine names in files or commits. Small commits prefixed `test:`, `ci:` and `docs:`.

## Acceptance criteria

- [ ] The branch and PR follow D-37 (base `cursor/logic-tests-04-ebdf`, or the lowest unmerged base).
- [ ] **Deployed output unchanged:** `git diff --stat <base>...<branch>` lists only files under `tests/`, `.github/workflows/` and `docs/team/logic-tests/`. None of them is compiled into any script (D-13, proof (a)). The tester confirms this from the diff list.
- [ ] No `.dll`, `.exe` or `.pdb` in the diff. No copied script sources under `tests/` (content-hash check as in phases 03–04). `upload-artifact` paths are still only `TestResults`.
- [ ] **`SystemBools`:**
  - `SetModeOn` for each of the five modes sets exactly that flag.
  - `SetModeOn` with a non-mode `MainState` leaves all five false.
  - `SetActiveMode` twice on the same mode turns it off.
  - `SetActiveMode` to mode B while A is on switches to B only.
  - `GetModeState` mirrors the flags and returns false for non-mode states.
  - The two gravity flags are untouched.
- [ ] **`SpeedTimeTracker`:**
  - The average of a few values is right.
  - After 101 values the oldest is gone: checked by its effect on the average.
  - With no values it returns `NaN`. This is pinned as today's behavior, noted as unreachable in the script (`PhysicsContext.cs` line 239), and isn't a `bug:`.
- [ ] **Label maps:**
  - AMSM `AlertLabel` covers all four values plus an out-of-range cast.
  - AMSW `MinerLabels.StateLabel` / `RtbLabel` cover every `MinerState` and `RtbReason` value, plus out-of-range codes ("Unknown" / "RTB"). These go in `tests/AMSW.LogicTests`.
  - Every label in each map is unique.
- [ ] **Railgun GAU and the remaining enums:**
  - The LG and SG charge strings and `InGameValues` are pinned.
  - `RailgunChargeStateEnum` starts empty.
  - `GauActionEnum`, `FireStages`, `ParamType` and `ShipType` have unique underlying values and their current member order.
  - Keep these tests few; they catch accidental edits.
- [ ] **Guard:**
  - The guard test passes on the branch.
  - Its detector unit tests pass.
  - Locally, adding `using VRageMath;` to one linked game-free file (not committed) makes the guard report that file and line. The dev report shows the output. It also notes that the game-free build breaks too, because `VRageMath` isn't referenced there; the guard gives the clear message.
- [ ] **Phase 04 follow-ups, folded in:**
  - `RaiseStuckAlarm`: with one `IMyShipController` substitute on `_blocks.Controller` (not closed, linear velocity (3, 4, 0), angular (0, 0, 0.5)), `_stkRec` has exactly 9 `|`-separated fields in the order `<state>: <note>|<rtb>|<live depth>|<saved depth>|<shaft>|<probe tries>|none/rock/ship|<speed>|<turn>` (for example `Idle: |None|0.0|0.0|0|0|none|5.0|0.50`), and `Storage` has the matching `X|` line. This replaces D-35's "pinned by reading". Dev logs a decision that supersedes that part of D-35.
  - `HandleCommand("reset")` clears a preset `_stkRec`, and the next `Save` has no `X|` line.
  - `BeginJob` on a new target clears `_stkRec`. `BeginJob` on the saved target keeps it (`MiningOps.cs` lines 481–484).
  - **AMSM copy `W|` test that proves the behavior:** register the worker row's mother connector (for example 777) on the grid double, so only the copy filter (`Program.cs` line 68) can drop the row. The copy drops it (0 workers). The same Storage with `I|<own id>` keeps it (1 worker). Fix or replace `Copy_keeps_D_O_G_and_skips_the_rest`.
  - Fixture defaults: a test shows AMSW `Save` writes `F|0|0|2` from a fresh fixture, and an AMSM new job started by `TryMine` gets id 2 (counter starts at 1).
  - `Culture_is_default_outside_WithCulture` (all three game assemblies) asserts `CultureInfo.CurrentCulture` and `CurrentUICulture` equal `CultureInfo.InvariantCulture` outside `WithCulture`, not just "same as at the start". Rename it if useful (for example `Culture_is_invariant_outside_WithCulture`). Add the same check to `GridSystems.LogicTests`.
  - **D-36 skip reason:** the AMSM `D_4_9_under_de_DE_is_rejected` skip (`tests/AMSM.LogicTests/StorageTests.cs` lines 140 and 274) changes from `bug: ...` to `test-time only: not reachable in game (PB scripts run under InvariantCulture, D-36); D|4.9 under de-DE parses as 49`. Add a passing test that `D|4.9` under the invariant culture is rejected (MaxDepth unchanged).
  - **Cache key**, only if small: add a short content hash of `tests/se-dll-subset.txt` to the key, for example `se-ds-dlls-298740-<buildid>-n19-<first 8 hex of its SHA-256 over normalized LF text>`, so renaming a DLL (same count) also starts a new cache. Dev logs a decision extending D-34. If it isn't small, leave it and say why.
- [ ] **Skips:** only `bug:` skips, plus the one `test-time only:` skip from D-36. Each new skip is listed in the dev report with expected vs actual.
- [ ] **CI:** on the **final PR head**, the workflow is green. The log shows `GridSystems.LogicTests` (both frameworks) and the three game projects with higher passed counts than phase 04. The dev report cites the final-head runs (links and counts).
- [ ] **Local check:** the tester runs the game-free tests and `tests/run-game-tests.ps1` (or the box equivalent) and gets the same counts as CI.
- [ ] No personal names, usernames or machine names in added files or commit messages.

## Not in this phase

- `GauExhaust` (not pure) and any Combat Drone, Dock Pilot or Dock Control behavior (D-12).
- Protocol format round trips (phase 06).
- The `skip_game_dlls` `workflow_dispatch` run and the D-30 "build id unavailable" path. They stay open in `status.md` and need someone with GitHub Actions write access.
- Fixing the phase 03 Custom Data bugs (a candidate separate project for the user to decide on).

## Rules to follow

- `universal/` in `Lunatricky/SE-Policies`: [safety-and-privacy.md](https://github.com/Lunatricky/SE-Policies/blob/main/universal/safety-and-privacy.md), [communication.md](https://github.com/Lunatricky/SE-Policies/blob/main/universal/communication.md) (honest reports, never claim unmeasured numbers), [work-style.md](https://github.com/Lunatricky/SE-Policies/blob/main/universal/work-style.md)
- Role: [roles/dev.md](https://github.com/Lunatricky/SE-Policies/blob/main/roles/dev.md)
- Coding: [categories/coding/testing.md](https://github.com/Lunatricky/SE-Policies/blob/main/categories/coding/testing.md), [git.md](https://github.com/Lunatricky/SE-Policies/blob/main/categories/coding/git.md), [definition-of-done.md](https://github.com/Lunatricky/SE-Policies/blob/main/categories/coding/definition-of-done.md)
- Space Engineers: [common-rules.md](https://github.com/Lunatricky/SE-Policies/blob/main/categories/coding/domains/space-engineers/common-rules.md), [knowledge/space-engineers.md](https://github.com/Lunatricky/SE-Policies/blob/main/knowledge/space-engineers.md) (PB scripts run under the invariant culture)
- This project: `docs/team/logic-tests/plan.md` and `decisions.md` (D-06, D-10, D-12 to D-14, D-26, D-32 to D-37)

## Report back

- Dev writes `docs/team/logic-tests/phase-05-dev-report.md` on the same branch and pastes it into the PR description. It covers:
  - what changed and the linked file list;
  - the guard's demonstration output;
  - the culture mechanism;
  - exact commands and outputs, and **CI run links on the final head**;
  - every skip with expected vs actual;
  - the phase 04 follow-up results;
  - anything unclear.
  Dev doesn't mark the phase done or fix script code.
- The tester writes `docs/team/logic-tests/phase-05-test-report.md` from `templates/test-report.md`: CI first, then each criterion, then the local run.
- The analyst turns each confirmed `bug:` into a fix proposal for the user. Script fixes go through their own brief with an in-game test, and aren't part of this project.
