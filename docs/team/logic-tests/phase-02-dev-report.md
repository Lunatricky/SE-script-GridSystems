# Phase 02 Dev report

Phase: 02 — Game DLL trial on CI (with a local check, a proof of concept on real script code, and a written fallback).
Branch: `cursor/logic-tests-02-ce8c`
Base: `cursor/logic-tests-01-ffc7` at `42a33b4` (PR #3, still open, D-20)
PR: https://github.com/Lunatricky/SE-script-GridSystems/pull/4

This phase is not marked done. Phase 03 was not started.

## What changed

Code and config:

- `tests/GridSystems.LogicTests/EnumLabelsTests.cs` (phase 01 follow-ups)
- `tests/GridSystems.GameTests/` (`MyIni` and `Vector3D` against real DLLs)
- `tests/AMSW.LogicTests/` (whole AMSW compile list, `CopiedStore`, IGC attempt)
- `tests/IdentifyGameTypes/` (metadata helper that names the assembly for a type)
- `tests/run-game-tests.ps1`
- `tests/README.md`
- `.github/workflows/logic-tests.yml`

Docs allowed by the brief's report-back:

- `docs/team/logic-tests/decisions.md` (D-22 to D-26)
- `docs/team/logic-tests/phase-02-dev-report.md` (this file)

No script folder, `Shared/`, `GridSystems.sln`, root `README.md`, `.gitignore`, `AGENTS.md`, `nuget.config` or `*.mdk.ini` was edited. No `.dll`, `.exe` or `.pdb` is in the diff.

## Follow-ups from the phase 01 test report

Handled in `tests/GridSystems.LogicTests`:

- `TryState(null, ...)`, `TryLand(null, ...)` and `TryStep(null, ...)` return false, with `Idle` / `Idle` / `Toggle`, and do not throw.
- `MainState`, `AutoLandState` and `Step` are asserted contiguous from first to last value.
- `Task` has no `Try*` method, so no null or contiguous-scan test was added for it.

Also handled:

- Note 1: action majors moved off Node 20 (see Action versions).
- Note 3 / Linux `-f`: `tests/README.md` tells Linux users to run `dotnet test ... -f net8.0`. This report's local run uses `-f net8.0`.

## DLL identification

Helper: `tests/IdentifyGameTypes` reads assembly metadata with `System.Reflection.Metadata`. Types were not guessed from file names.

Local Dedicated Server download (Steam app 298740, public branch) on this agent:

```text
dotnet run --project tests/IdentifyGameTypes/IdentifyGameTypes.csproj -c Release -- /tmp/se-ds/DedicatedServer64
```

```text
VRage.Game.ModAPI.Ingame.Utilities.MyIni -> VRage.Game.dll (assembly VRage.Game)
VRageMath.Vector3D -> VRage.Math.dll (assembly VRage.Math)
Sandbox.ModAPI.Ingame.MyGridProgram -> Sandbox.Common.dll (assembly Sandbox.Common)
Sandbox.ModAPI.Ingame.IMyProgrammableBlock -> Sandbox.Common.dll (assembly Sandbox.Common)
Sandbox.ModAPI.Ingame.IMyIntergridCommunicationSystem -> Sandbox.Common.dll (assembly Sandbox.Common)
```

`IMyGridProgram` lives in `Sandbox.Common.dll` as `Sandbox.ModAPI.IMyGridProgram` (not `Sandbox.ModAPI.Ingame`). That was confirmed with a metadata scan for the type name.

Compile references, smallest set that built:

- `GridSystems.GameTests`: `VRage.Game.dll`, `VRage.Math.dll`. Removing either failed the compile.
- `AMSW.LogicTests`: `Sandbox.Common.dll`, `Sandbox.Game.dll`, `VRage.Game.dll`, `VRage.Library.dll`, `VRage.Math.dll`. Removing any of those five failed the compile. `SpaceEngineers.Game`, `SpaceEngineers.ObjectBuilders`, `VRage` and `VRage.Input` were not required to compile.

Runtime copies from `SE_BIN` after build (D-24): `VRage.dll`, `VRage.Network.dll`, `VRage.Input.dll`, `VRage.NativeWrapper.dll`, `VRage.Render.dll`, `HavokWrapper.dll`, `ProtoBuf.Net.Core.dll`, `System.Memory.dll`, `System.ComponentModel.Annotations.dll`, plus AMSW extras `System.Collections.Immutable.dll`, `SpaceEngineers.ObjectBuilders.dll`, `Sandbox.Graphics.dll`, `VRage.UserInterface.dll`.

CI Dedicated Server build id: `26815074`.

CI `FileVersion` values from the game-tests job:

```text
HavokWrapper.dll FileVersion=0.1.1
ProtoBuf.Net.Core.dll FileVersion=1.0.0.0
Sandbox.Common.dll FileVersion=1.0.0.0
Sandbox.Game.dll FileVersion=0.1.1
Sandbox.Graphics.dll FileVersion=0.1.1
SpaceEngineers.ObjectBuilders.dll FileVersion=1.0.0.0
System.Collections.Immutable.dll FileVersion=4.6.26515.06
System.ComponentModel.Annotations.dll FileVersion=4.6.26515.06
System.Memory.dll FileVersion=4.6.31308.01
VRage.dll FileVersion=1.0.0.0
VRage.Game.dll FileVersion=1.0.0.0
VRage.Input.dll FileVersion=1.0.0.0
VRage.Library.dll FileVersion=1.0.0.0
VRage.Math.dll FileVersion=1.0.0.0
VRage.NativeWrapper.dll FileVersion=0.1.1
VRage.Network.dll FileVersion=1.0.53.0
VRage.Render.dll FileVersion=1.0.0.0
VRage.UserInterface.dll FileVersion=1.0.0.0
```

`VRage.Game.dll` holds `MyIni`. `VRage.Math.dll` holds `Vector3D`.

## Action versions

Checked each action's official releases page and `action.yml` `runs.using`:

- `actions/checkout@v7` — https://github.com/actions/checkout/releases (v7.0.1; `node24`)
- `actions/setup-dotnet@v6` — https://github.com/actions/setup-dotnet/releases (v6.1.0; `node24`)
- `actions/upload-artifact@v7` — https://github.com/actions/upload-artifact/releases (v7.0.2; `node24`)
- `actions/cache@v6` — https://github.com/actions/cache/releases (v6.1.0; `node24`)

Logged as D-22. The Node.js 20 deprecation warning was not present on the phase 02 CI logs that were read.

## Local commands and results

Linux agent, .NET SDK 8.0.428. Game-DLL tests are `net48` x64 and need Windows plus the real DLLs. This agent compiled those projects against a local Dedicated Server `DedicatedServer64` folder, but `dotnet test` of the `net48` assemblies under Mono aborted (`Failed to negotiate protocol, waiting for response timed out after 90 seconds`). Pass counts for the game projects come from Windows CI.

```text
dotnet test tests/GridSystems.LogicTests/GridSystems.LogicTests.csproj -c Release -f net8.0 --nologo
```

```text
Passed!  - Failed:     0, Passed:    24, Skipped:     0, Total:    24, Duration: 28 ms - GridSystems.LogicTests.dll (net8.0)
```

Skip path without `SE_BIN`:

```text
dotnet test tests/GridSystems.GameTests/GridSystems.GameTests.csproj -c Release --nologo
```

```text
SKIPPED: game DLLs unavailable (SE_BIN is not set).
```

Exit code 0.

```text
dotnet test tests/AMSW.LogicTests/AMSW.LogicTests.csproj -c Release --nologo
```

```text
SKIPPED: game DLLs unavailable (SE_BIN is not set).
```

Exit code 0.

The game-free project still ran 24 tests. `dotnet test` of the game projects without `SE_BIN` stayed green.

Compile against local Dedicated Server DLLs:

```text
SE_BIN=/tmp/se-ds/DedicatedServer64 dotnet build tests/GridSystems.GameTests/GridSystems.GameTests.csproj -c Release --nologo
SE_BIN=/tmp/se-ds/DedicatedServer64 dotnet build tests/AMSW.LogicTests/AMSW.LogicTests.csproj -c Release --nologo
```

Both builds succeeded with 0 warnings and 0 errors.

## AMSW proof of concept and IGC

`Program` is created with `FormatterServices.GetUninitializedObject`. `Me` and `Storage` are set through `Sandbox.ModAPI.IMyGridProgram`. `Me` is an NSubstitute `IMyProgrammableBlock` with `EntityId` 111. The constructor, `Main` and `Save` are not called.

CI log:

```text
Passed IngameScript.CopiedStoreDiscoveryTests.CopiedStore_returns_true_when_storage_id_differs_from_Me
Passed IngameScript.CopiedStoreDiscoveryTests.CopiedStore_returns_false_when_storage_id_matches_Me
IGC setup: yes
Passed IngameScript.CopiedStoreDiscoveryTests.Igc_setup_is_attempted_and_does_not_fail_the_suite
```

IGC could be set up: **yes**. `IMyGridProgram.IGC_ContextGetter` accepted a substitute `IMyIntergridCommunicationSystem`, and `program.IGC` returned that substitute.

xUnit v2 does not discover a public nested class inside internal `Program`. Nested `CopiedStoreTests` is kept as the brief requires. Public `CopiedStoreDiscoveryTests` calls those nested methods so `dotnet test` runs them (D-26).

## CI

The report is the last commit. Final-head run links are confirmed after that commit and written into the PR description without a further commit.

Evidence already collected on this branch:

Cold cache, first game-tests download, head `511b557`:

- PR run: https://github.com/Lunatricky/SE-script-GridSystems/actions/runs/53082591640
- Wall time: 151 s (`created_at` 2027-01-01T03:31:15Z to `updated_at` 2027-01-01T03:33:46Z)
- Cache: `Cache not found for input keys: se-ds-dlls-298740-26815074, se-ds-dlls-week-2027-53`
- Download step ran. `se-bin` size: 23836856 bytes. Cache saved with key `se-ds-dlls-298740-26815074` (compressed upload 7261873 bytes).
- Game-free: `net48` 24/24, `net8.0` 24/24
- `GridSystems.GameTests`: 3/3
- `AMSW.LogicTests`: 0 discovered on that first head (fixed later by D-26)

Warm cache, head `a37a642` (before this report):

- PR run: https://github.com/Lunatricky/SE-script-GridSystems/actions/runs/53083610520
- Push run: https://github.com/Lunatricky/SE-script-GridSystems/actions/runs/53083607058
- PR wall time: 73 s (`created_at` 2027-01-01T03:40:57Z to `updated_at` 2027-01-01T03:42:10Z)
- `Cache hit for: se-ds-dlls-298740-26815074`
- Download step skipped
- Game-free: `Passed! ... Passed: 24 ... (net48)` and `Passed! ... Passed: 24 ... (net8.0)`
- `GridSystems.GameTests`: `Passed!  - Failed:     0, Passed:     3, Skipped:     0, Total:     3, Duration: 158 ms - GridSystems.GameTests.dll (net48)`
- `AMSW.LogicTests`: `Passed!  - Failed:     0, Passed:     3, Skipped:     0, Total:     3, Duration: 770 ms - AMSW.LogicTests.dll (net48)`
- TRX artifacts uploaded (`TestResults` and `TestResults-game`). Upload paths are only `TestResults`.

Skip path: local `dotnet test` without `SE_BIN` printed `SKIPPED: game DLLs unavailable` and exited 0, while the game-free project passed 24/24. `workflow_dispatch` with `skip_game_dlls` is wired in the workflow; this agent could not trigger `workflow_dispatch` (read-only GitHub CLI). The brief accepts the local skip run as evidence.

## Diff stat

Before this report file:

```text
git diff --stat origin/cursor/logic-tests-01-ffc7...HEAD
 .github/workflows/logic-tests.yml                  | 200 ++++++++++++++++++++-
 docs/team/logic-tests/decisions.md                 |  30 ++++
 tests/AMSW.LogicTests/AMSW.LogicTests.csproj       |  90 ++++++++++
 tests/AMSW.LogicTests/CopiedStoreTests.cs          |  86 +++++++++
 .../GridSystems.GameTests.csproj                   |  55 ++++++
 tests/GridSystems.GameTests/MyIniTests.cs          |  44 +++++
 tests/GridSystems.GameTests/Vector3DTests.cs       |  26 +++
 tests/GridSystems.LogicTests/EnumLabelsTests.cs    |  55 ++++++
 tests/IdentifyGameTypes/IdentifyGameTypes.csproj   |  11 ++
 tests/IdentifyGameTypes/Program.cs                 | 102 +++++++++++
 tests/README.md                                    |  46 ++++-
 tests/run-game-tests.ps1                           |  69 +++++++
 12 files changed, 806 insertions(+), 8 deletions(-)
```

D-13 holds by scope: the diff touches nothing compiled into AMSW, AMSM or Flight Systems.

## How to run the local game tests

On a PC with the game:

```text
powershell -NoProfile -File tests/run-game-tests.ps1
powershell -NoProfile -File tests/run-game-tests.ps1 -SeBin "C:\Program Files (x86)\Steam\steamapps\common\SpaceEngineers\Bin64"
```

If `-SeBin` is omitted, the script uses `SE_BIN`, then that Steam `Bin64` default. It prints each referenced DLL `FileVersion` and runs both game projects. SE Tester should add the local pass counts and whether the DLL versions match CI to `phase-02-test-report.md`.

## What this agent verified, and what only a local game install can verify

Verified here:

- Game-free tests on `net8.0` (24/24) and `net48` compile.
- Game projects compile against Dedicated Server DLLs and skip cleanly without `SE_BIN`.
- Type-to-assembly mapping by metadata.
- CI download, cache, game-test execution, IGC setup, action runtimes, and skip-without-`SE_BIN`.

Only SE Tester on a PC with the game can verify:

- `tests/run-game-tests.ps1` against the game's `Bin64`.
- Whether those `FileVersion` values match CI's Dedicated Server DLLs.
- `net48` execution of the game projects on a machine with the real game install.

## Unclear, skipped, or partly done

- Local `net48` execution of the game projects failed under Mono on this Linux agent. CI on `windows-latest` ran them.
- `workflow_dispatch` skip was not triggered from this agent. Local skip without `SE_BIN` is the skip evidence.
- The committed report cannot cite the final-head run that starts after this file is committed. Those links go in the PR description after CI finishes.
- Phase 02 is not marked done. Phase 03 was not started.

## Result

DLL trial: WORKS

Evidence: CI downloaded the Dedicated Server anonymously, cached the referenced DLL subset, set `SE_BIN`, and ran the real `MyIni` test, the real `Vector3D` test, and the AMSW `CopiedStore` proof of concept with a non-zero passed count. IGC setup succeeded. Without the DLLs, the game projects skip and the game-free tests stay green.
