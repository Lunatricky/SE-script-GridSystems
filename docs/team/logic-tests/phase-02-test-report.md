# Phase 02 test report: Game DLL trial on CI

Written by the tester.

## Phase

- Number: 02
- Brief: `docs/team/logic-tests/phase-02-brief.md` (base branch `cursor/logic-tests-01-ffc7`, commit `42a33b4`)

## Result

**CLEAN.** Every acceptance criterion in the brief and every extra check from the analyst holds. CI on the PR head is green for both jobs. The local run on the user's Windows PC, against the installed game's `Bin64`, passed `GridSystems.GameTests` 3/3 and `AMSW.LogicTests` 3/3 on `net48` (exit code 0). There are non-blocking notes for later phases, the main one being that `FileVersion` cannot tell the client DLLs from the Dedicated Server DLLs.

## What was tested

- PR #4 in `SE-script-GridSystems`: `cursor/logic-tests-02-ce8c` into `cursor/logic-tests-01-ffc7`. Open, not merged. Head `174600ab5e058ab4d1c2f1301b097ebfd7821bc0` (same as the head named in the request). Base `42a33b4`, which is still the tip of the base branch and the merge base.
- CI on head `174600a`: PR run https://github.com/Lunatricky/SE-script-GridSystems/actions/runs/53083918771 and push run https://github.com/Lunatricky/SE-script-GridSystems/actions/runs/53083911550. For the cold-cache evidence, the earlier PR run 53082591640 and push run 53082581882 on head `511b557`.
- Decisions D-20 to D-26 in `docs/team/logic-tests/decisions.md`, and `plan.md`.
- Analyst rulings applied: caching the Dedicated Server DLLs in the GitHub Actions cache is acceptable. The facts behind that ruling are checked below.
- Policies read: `universal/`, `roles/tester.md`, `teams.md`, `templates/test-report.md`, `categories/coding/testing.md`, `categories/coding/definition-of-done.md`, and the Space Engineers domain files (`README.md`, `common-rules.md`, `scripts/`).

## Checks run

CI first, then the diff, then each criterion, then the extra checks, then the DLL cache facts, the skip path, local runs (Linux box and the user's Windows PC), and judgment.

### CI

| Check | Result | How you know |
|---|---|---|
| Check runs on head `174600a` | Pass | Four check runs, all `completed` / `success`: `test` and `game-tests` for the PR run, and `test` and `game-tests` for the push run. |
| PR run 53083918771 | Pass | `pull_request`, head `174600a`, `success`. Both jobs on `windows-latest` (image `windows-2025-vs2026`), every step success or skipped by its condition. Run 03:43:54 to 03:45:08 (UTC), wall time 74 s. The log checked out `refs/remotes/pull/4/merge`: "HEAD is now at 1655b70 Merge 174600a... into 42a33b4...". |
| Push run 53083911550 | Pass | `push`, head `174600a`, `success`. Run 03:43:50 to 03:45:02 (UTC), wall time 72 s. |
| Game-free `net48` | Pass | PR run: `Passed!  - Failed:     0, Passed:    24, Skipped:     0, Total:    24, Duration: 191 ms - GridSystems.LogicTests.dll (net48)`. Push run: 24/24, 210 ms. |
| Game-free `net8.0` | Pass | PR run: `Passed!  - Failed:     0, Passed:    24, Skipped:     0, Total:    24, Duration: 32 ms - GridSystems.LogicTests.dll (net8.0)`. Push run: 24/24, 27 ms. |
| `GridSystems.GameTests` | Pass | PR run: `Test run for ...GridSystems.GameTests.dll (.NETFramework,Version=v4.8)`, three `Passed` lines, `Test Run Successful. Total tests: 3  Passed: 3`. Push run: same, 3/3. |
| `AMSW.LogicTests` | Pass | PR run: three `Passed IngameScript.CopiedStoreDiscoveryTests...` lines, `IGC setup: yes`, `Test Run Successful. Total tests: 3  Passed: 3`. Push run: same, 3/3, `IGC setup: yes`. |
| Cache on the final head | Info | Both final-head game jobs: `Dedicated Server build id: 26815074`, `Cache hit for: se-ds-dlls-298740-26815074`, `Cache Size: ~7 MB (7261873 B)` (push run 7261822 B), `se-bin size bytes: 23836856`. The download step was skipped. |
| Cold cache (earlier head) | Info | PR run 53082591640 on `511b557`: `Cache not found for input keys: se-ds-dlls-298740-26815074, se-ds-dlls-week-2027-53`, `Success! App '298740' fully installed.`, `Copied 18 DLLs into se-bin`, `se-bin size bytes: 23836856`, `Cache saved with key: se-ds-dlls-298740-26815074`. Wall time 151 s. On that head `AMSW.LogicTests` found no tests (`No test is available`), which D-26 fixed later. |
| TRX artifacts | Pass | PR run: `TestResults` (id 18378983719, 8078 bytes) and `TestResults-game` (id 18379611236, 3466 bytes). Push run: `TestResults` (id 18379356115, 8098 bytes) and `TestResults-game` (id 18379058322, 3452 bytes). All on head `174600a`, none expired. Each upload step says "With the provided path, there will be 2 files uploaded". |
| Node 20 warning | Pass | No `Node.js 20` or deprecation text in any of the four final-head job logs. The actions used are `checkout@v7`, `setup-dotnet@v6`, `upload-artifact@v7` and `cache@v6`. |

CI `FileVersion` list (PR run 53083918771, game-tests job, identical in the push run):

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
Dedicated Server build id: 26815074
```

### Diff scope

`git diff --name-status 42a33b4 174600a` (three-dot gives the same list):

```text
M  .github/workflows/logic-tests.yml
M  docs/team/logic-tests/decisions.md
A  docs/team/logic-tests/phase-02-dev-report.md
A  tests/AMSW.LogicTests/AMSW.LogicTests.csproj
A  tests/AMSW.LogicTests/CopiedStoreTests.cs
A  tests/GridSystems.GameTests/GridSystems.GameTests.csproj
A  tests/GridSystems.GameTests/MyIniTests.cs
A  tests/GridSystems.GameTests/Vector3DTests.cs
M  tests/GridSystems.LogicTests/EnumLabelsTests.cs
A  tests/IdentifyGameTypes/IdentifyGameTypes.csproj
A  tests/IdentifyGameTypes/Program.cs
M  tests/README.md
A  tests/run-game-tests.ps1
13 files changed, 1065 insertions(+), 8 deletions(-)
```

Every path is under `tests/`, `.github/workflows/` or `docs/team/logic-tests/`. The union of files touched by the 13 branch commits is the same list. `decisions.md` only gains lines (30 added, 0 removed): D-22 to D-26.

### Acceptance criteria

| # | Criterion | Result | Reason / evidence |
|---|---|---|---|
| 1 | New branch from `cursor/logic-tests-01-ffc7`, PR open against it (D-20) | Pass | PR #4 is open, base `cursor/logic-tests-01-ffc7` at `42a33b4`. The first branch commit `b8e1570` has parent `42a33b4`. PR #3 is still open, so stacking on it is correct. |
| 2 | Deployed output unchanged: diff lists only `tests/`, `.github/workflows/`, `docs/team/logic-tests/`; nothing compiled into AMSW, AMSM or Flight Systems | Pass | See Diff scope. No file under `AMSW/`, `AMSM/`, `Flight Systems/` or `Shared/` changed in any branch commit (`git log 42a33b4..HEAD -- AMSW AMSM "Flight Systems" Shared` is empty). No script `.csproj`, `.mdk.ini`, `GridSystems.sln`, `nuget.config`, `.gitignore`, root `README.md` or `AGENTS.md` is in the diff. No root `Directory.Build.*` exists. |
| 3 | No `.dll`, `.exe` or `.pdb` in the diff; no workflow step uploads `se-bin` or server files; `upload-artifact` paths are only `TestResults` | Pass | `git ls-tree -r 174600a` has no `.dll`, `.exe` or `.pdb`. The workflow has two `upload-artifact@v7` steps, lines 33–36 (`TestResults`) and 219–223 (`TestResults-game`), both with `path: TestResults`. See "DLL cache facts". |
| 4 | DLL identification in the dev report: assembly for `MyIni` and for `Vector3D`, referenced DLL list and how confirmed, DS build id, `FileVersion`s on CI | Pass | Dev report "DLL identification" names `VRage.Game.dll` for `MyIni` and `VRage.Math.dll` for `Vector3D`, lists the compile references and runtime copies, and gives build id `26815074` and the 18 `FileVersion` values. The tester reran `tests/IdentifyGameTypes` on the user's Windows PC against the game's `Bin64`: `MyIni -> VRage.Game.dll`, `Vector3D -> VRage.Math.dll`, `MyGridProgram`, `Sandbox.ModAPI.IMyGridProgram`, `IMyProgrammableBlock` and `IMyIntergridCommunicationSystem` all `-> Sandbox.Common.dll`. The CI log prints the same build id and the same 18 `FileVersion` values as the report. |
| 5 | Real `MyIni` test | Pass | `tests/GridSystems.GameTests/MyIniTests.cs`: lines 12–20 build a text with a `;` comment, `[First]`, `[Second]`, `---` and end content. Line 24 asserts `TryParse` true, line 25 `Get("First", "Key")` is `one`, line 27 `Set` to `two`, line 28 `ToString()`. Lines 30–33 assert the output contains `[Second]`, `Keep=yes`, `end content` and `Key=two`. Lines 36–42: `TryParse("[section", ...)` is false. CI and the local run both passed both tests. |
| 6 | Real `VRageMath` test | Pass | `tests/GridSystems.GameTests/Vector3DTests.cs` lines 12–23: `Dot((3,4,0),(1,0,0))` = 3, `Length` = 5, `Normalize` gives 0.6, 0.8, 0 and length 1, all with precision 9. Passed on CI and locally. |
| 7 | AMSW proof of concept: whole compile list builds; `CopiedStore()` true for `"I\|222\n..."`, false for `"I\|111\n..."` with `Me.EntityId = 111`; IGC result stated | Pass | `dotnet msbuild -getItem:Compile` on `tests/AMSW.LogicTests` lists the test file plus exactly the 19 source files that `AMSW/AMSW.csproj` compiles (3 `Shared` files and 16 `AMSW` files), same order. `CopiedStoreTests.cs` lines 10–12: `partial class Program` in namespace `IngameScript` with nested public `CopiedStoreTests`. Lines 17–18: `CreateProgram(111, "I\|222\nrest")`, asserts true. Lines 24–25: `"I\|111\nrest"`, asserts false. Lines 47–57: `FormatterServices.GetUninitializedObject`, `Me` is an NSubstitute `IMyProgrammableBlock` with the given `EntityId`, `Me` and `Storage` set through `IMyGridProgram`. No constructor, `Main` or `Save` call. CI built the project against the DS DLLs and passed 3/3; the local run did the same against the game DLLs. IGC: `IGC setup: yes` on CI and locally; the dev report says yes. |
| 8 | CI green on the PR head; game-free 18 or more per framework plus follow-ups; game projects non-zero passed; cold and warm wall times and cache size reported | Pass | Final head green (see CI): game-free 24/24 on `net48` and `net8.0`, GameTests 3/3, AMSW.LogicTests 3/3. Dev report: cold 151 s (run 53082591640), warm 73 s (run 53083610520), `se-bin` 23836856 bytes, compressed cache 7261873 bytes. The PR description adds the final-head runs: 74 s and 72 s, both warm. The tester confirmed all of these from the run metadata and logs. |
| 9 | Skip path: without the DLLs, game-free tests pass and `SKIPPED: game DLLs unavailable` is printed, green | Pass | See "Skip path". Locally, without `SE_BIN`, both game projects print `SKIPPED: game DLLs unavailable (SE_BIN is not set).` and exit 0, on the Linux box and on the user's Windows PC, and the game-free project passes 24/24. The `workflow_dispatch` skip input was not run by anyone (it needs a manual trigger); the brief accepts the local run as evidence. |
| 10 | Local check script `tests/run-game-tests.ps1 -SeBin <path>` | Pass | Script lines 16–22: default is `SE_BIN`, then `C:\Program Files (x86)\Steam\steamapps\common\SpaceEngineers\Bin64`. Lines 43–49 print `FileVersion` of the five referenced DLLs. Lines 51, 64 and 68 set `SE_BIN` and run both game projects. Run by the tester on the user's Windows PC: see "Local run on the user's Windows PC". |
| 11 | Follow-ups from the phase 01 test report | Pass | `tests/GridSystems.LogicTests/EnumLabelsTests.cs` adds `TryState_rejects_null`, `TryLand_rejects_null`, `TryStep_rejects_null` (out value preset to a non-default, asserts false and `Idle` / `Idle` / `Toggle`) and three `*_values_are_contiguous_from_first_to_last` tests using `AssertContiguous`. 18 + 6 = 24 tests, matching CI. `Task` has no `Try*`, and the dev report says so. Mutation by the tester: `MainState.Cruise = 10` failed only `MainState_values_are_contiguous_from_first_to_last` (23/24). Note: phase 01 note 4 guessed that `null` would throw, but `text == State(state)` is a string comparison and returns false for `null`, so the new tests pass without a source change. |
| 12 | Node 20: actions updated or reason given; warning gone or cause named | Pass | Workflow diff removes `checkout@v4`, `setup-dotnet@v4`, `upload-artifact@v4` and adds `@v7`, `@v6`, `@v7`, `cache@v6`. The official releases pages list `checkout` v7.0.1, `setup-dotnet` v6.1.0, `upload-artifact` v7.0.2 and `cache` v6.1.0 as the newest, matching D-22. No deprecation warning in the final-head logs. |
| 13 | Linux: `tests/README.md` says `-f net8.0`, explains `SE_BIN` and `run-game-tests.ps1`; dev report local run uses `-f net8.0` | Pass | `tests/README.md` lines 13–17 (Linux, `-f net8.0`, plain `dotnet test` exits 1), line 21 (skip without `SE_BIN`), lines 23–47 (`SE_BIN`, the script, x64), lines 49–53 (`IdentifyGameTypes`). Dev report local command uses `-f net8.0`. |
| 14 | `decisions.md` gets Dev's entries for pinned versions, DLL list and cache key | Pass | Appended D-22 (actions), D-23 (NSubstitute 6.2.0), D-24 (DLL reference set), D-25 (cache key), D-26 (discovery wrapper). |
| 15 | Result line "DLL trial: WORKS" or "FALLBACK" | Pass | Dev report ends with `DLL trial: WORKS`. The tester's CI and local evidence supports WORKS. |
| 16 | Dev report cites CI runs on the final PR head | Pass | The committed `phase-02-dev-report.md` says the final-head links go in the PR description. The PR description has a section "Final-head CI" naming head `174600a` and runs 53083918771 and 53083911550. See note 1. |
| 17 | No personal names, usernames or machine names in added files or commit messages | Pass | Searched the diff and the 13 commit messages for personal names, `C:\Users\` paths and machine names: none. The only account-like strings are the repository owner in GitHub URLs and the `Co-authored-by` trailer with the repository owner's GitHub noreply address. |

### Analyst's extra checks

| # | Check | Result | Reason / evidence |
|---|---|---|---|
| E1 | RootNamespace is not `IngameScript` | Pass | Evaluated with `dotnet msbuild -getProperty:RootNamespace`: `GridSystems.GameTests`, `AMSW.LogicTests`, `GridSystems.LogicTests`. The AMSW test file declares namespace `IngameScript` for its nested class, as the brief requires, but the project's RootNamespace is `AMSW.LogicTests`. |
| E2 | No game or MDK references in the game-free project; no `Mal.Mdk2.*` in the new projects | Pass | `grep -rn 'Mal.Mdk2' tests/` finds nothing. `GridSystems.LogicTests.csproj` is unchanged from phase 01 and references only Test.Sdk, xunit, the runner and the net48 reference assemblies. The game projects reference game DLLs by `HintPath` only when `SE_BIN` is set, which is the point of this phase. |
| E3 | No `Version.cs` under `tests/` | Pass | None in the tree; `find tests -name Version.cs` after the Linux builds finds none; 0 on the user's Windows PC after the worktree runs. |
| E4 | `tests/README.md` exists | Pass | Present, 65 lines. |
| E5 | AMSW, AMSM and Flight Systems deployed output unchanged; AMSW test project only links the sources | Pass | The three script projects and `Shared/` are untouched (criterion 2). `tests/` contains no copies of script sources: only csproj files, test files, the helper, the README and the script. All AMSW sources in the test project are `<Compile Include="..\..\..." Link="...">` items (csproj lines 45–63). The script projects set `EnableDefaultCompileItems` false, and no script project, `.mdk.ini` or `GridSystems.sln` mentions `tests`. |

### DLL cache facts (analyst ruling)

| Fact | Result | Evidence |
|---|---|---|
| (a) No workflow step uploads the DLLs as artifacts | Holds | Two `upload-artifact` steps, both `path: TestResults`. No wildcard or directory path that could include `se-bin`. `se-bin` is `${{ runner.temp }}\se-bin`, outside the checkout, and `TestResults` is written by `--results-directory TestResults` in the checkout. |
| (b) The `TestResults` artifacts contain no DLLs | Holds, by inference | The artifact zips could not be downloaded (HTTP 401, authentication required), so their contents were not listed. Each upload says "2 files uploaded", which matches the two TRX files (one per game project, or one per framework). The artifact sizes are 3.4–8.1 KB, while the 18 DLLs are 23.8 MB uncompressed (about 7.3 MB compressed in the cache). DLLs are copied only to the test `bin\Release` folders. |
| (c) No step prints DLL contents, pushes, commits or sends them elsewhere | Holds | The workflow has no `git push`, `git commit`, `curl`, `Invoke-RestMethod` or upload command other than the two artifact steps. `Invoke-WebRequest` is used once, to download `steamcmd.zip` from `https://steamcdn-a.akamaihd.net/client/installer/steamcmd.zip`. The DLL folder is only read for file sizes and `FileVersion`. The cache step saves `${{ runner.temp }}\se-bin` under key `se-ds-dlls-298740-<buildid>` (log: `Cache saved with key: se-ds-dlls-298740-26815074`). |
| Download source | Confirmed | SteamCMD, `+login anonymous`, app `298740`. The CI log shows `Connecting anonymously to Steam Public...OK` and the app info `"freetodownload" "1"`, `"parent" "244850"`. |
| No credentials or secrets | Confirmed | `grep 'secrets.'` finds nothing in the workflow. `permissions: contents: read`. The SteamCMD output printed in the log is public app metadata only. |

### Skip path

- Code: both game projects set `IsTestProject` false, remove all `Compile` and `Reference` items when `SE_BIN` is empty, and run `RequireSeBin` before `CoreCompile` and `VSTest`, which prints the message (GameTests csproj lines 11, 33–39; AMSW csproj lines 11, 65–71). In the workflow, the "Check cached or downloaded DLLs" and "Report skip when DLLs are unavailable" steps print `SKIPPED: game DLLs unavailable` exactly, and the download steps use `continue-on-error`, so a SteamCMD failure does not turn the job red.
- Linux box, `SE_BIN` unset, `dotnet test ... -c Release --nologo`:
  - `tests/GridSystems.GameTests`: `SKIPPED: game DLLs unavailable (SE_BIN is not set).`, exit code 0.
  - `tests/AMSW.LogicTests`: same line, exit code 0.
  - `SE_BIN=` (empty) behaves the same, exit code 0.
- User's Windows PC, `SE_BIN` unset: same line and exit code 0 for both projects; game-free project 24/24 on `net8.0` and on `net48`, exit code 0.
- The printed line is not exactly `SKIPPED: game DLLs unavailable`; it adds ` (SE_BIN is not set).`. It contains the required text, so this is not a fail. See note 3.
- `SE_BIN` set to a folder that does not exist: the build fails with `CS0246` (game namespaces not found) and `dotnet test` exits 1. That is correct: a wrong path is an error, not a skip.

### Local run on the Linux box (.NET SDK 8.0.428)

- `dotnet test tests/GridSystems.LogicTests/GridSystems.LogicTests.csproj -c Release -f net8.0`: `Passed!  - Failed:     0, Passed:    24, Skipped:     0, Total:    24, Duration: 32 ms - GridSystems.LogicTests.dll (net8.0)`.
- `net48` execution is not possible on this Linux box (no mono). The game projects are `net48` x64 and need Windows.
- The Dedicated Server (app 298740, Linux SteamCMD, Windows platform) was downloaded anonymously to the box to compare files. Its `appmanifest_298740.acf` says `buildid` `26815074`, the same as CI. The 18 DLLs total 23836856 bytes, exactly the `se-bin size bytes` CI prints, so the CI cache holds this DLL subset.

### Local run on the user's Windows PC

- Space Engineers was not running before, during or after the run (`Get-Process SpaceEngineers` returned nothing).
- The local clone is `%USERPROFILE%\source\repos\Grid Systems`. Before: branch `refactor/consolidate-system-scripts` at `32eeff1`, with staged PR #1 files, unstaged AMSM/AMSW changes and untracked recipe files.
- `git fetch origin cursor/logic-tests-02-ce8c` gave `FETCH_HEAD` `174600a`. `git worktree add %TEMP%\gs-phase02 FETCH_HEAD --detach` created the worktree at `174600ab5e058ab4d1c2f1301b097ebfd7821bc0`.
- Game install: Steam library `C:\Program Files (x86)\Steam`, `appmanifest_244850.acf` build id `26815036`, `Bin64` present. SDK 9.0.305 and the .NET Framework 4.8 targeting pack are installed; nothing was installed.
- `powershell -NoProfile -File tests/run-game-tests.ps1 -SeBin "C:\Program Files (x86)\Steam\steamapps\common\SpaceEngineers\Bin64"`:

```text
SE_BIN=C:\Program Files (x86)\Steam\steamapps\common\SpaceEngineers\Bin64
Referenced DLL FileVersion values:
  VRage.Game.dll  FileVersion=1.0.0.0
  VRage.Math.dll  FileVersion=1.0.0.0
  VRage.Library.dll  FileVersion=1.0.0.0
  Sandbox.Common.dll  FileVersion=1.0.0.0
  Sandbox.Game.dll  FileVersion=0.1.1
Running GridSystems.GameTests
Passed!  - Failed:     0, Passed:     3, Skipped:     0, Total:     3, Duration: 954 ms - GridSystems.GameTests.dll (net48)
Running AMSW.LogicTests
Passed!  - Failed:     0, Passed:     3, Skipped:     0, Total:     3, Duration: 1 s - AMSW.LogicTests.dll (net48)
SCRIPT EXIT CODE: 0
```

- Without `-SeBin`, the script used the default Steam `Bin64` path and gave the same results, exit code 0. With a missing path it printed `SE_BIN path not found` and exited 1.
- Detailed AMSW run: `IGC setup: yes`, `Total tests: 3`, `Passed: 3`.
- Game-free project on this PC: 24/24 on `net8.0` and 24/24 on `net48`, exit code 0.
- `net48` execution of the game projects on a local Windows PC, which Dev never verified, works.
- FileVersions against CI: all five printed values match CI (`1.0.0.0`, `1.0.0.0`, `1.0.0.0`, `1.0.0.0`, `0.1.1`). The tester also read all 18 cached DLLs in the local `Bin64`: every `FileVersion` equals the CI list.
- But the files are not the same. The client build id is `26815036`, the Dedicated Server build id is `26815074`. Comparing the local client `Bin64` with the Dedicated Server `DedicatedServer64` downloaded on the box: the three `System.*` DLLs are identical (same size and SHA-256 prefix), and the other 15 differ in size and hash. For example `VRage.Game.dll` is 4431000 bytes locally and 4421120 bytes on the server; `Sandbox.Game.dll` is 11013784 and 11003904. The 18 client DLLs total 23985056 bytes, the server set 23836856 bytes. So equal `FileVersion` values do not show that the local DLLs match CI's. The tests pass on both sets.
- Cleanup: `git worktree remove --force` removed the worktree registration but left an empty folder that was briefly "in use"; a retry 20 seconds later removed it (`Test-Path` false). `git worktree list` shows only the main copy and one older worktree that was already there. `git status --porcelain=v1 -uall` of the main working copy after cleanup is identical to the status captured before, and HEAD is still `32eeff1`. The fetch added the remote-tracking ref `origin/cursor/logic-tests-02-ce8c`; no working-tree file, index entry or branch was changed.

## Issues

None that block the next phase.

## Notes for later

1. The committed `phase-02-dev-report.md` does not itself name the final-head runs; it says they are in the PR description, and they are. Fine, but a later dev report could cite the final head directly if the report is committed after CI, or the analyst can accept the PR description as part of the report.
2. `FileVersion` is not a useful identity for these DLLs: client and Dedicated Server builds differ in content while every `FileVersion` is equal. If a later phase needs to know which DLL set ran, print file size and a hash (or the Steam build id) as well.
3. Without `SE_BIN`, `dotnet test` prints `SKIPPED: game DLLs unavailable (SE_BIN is not set).`, while the workflow prints `SKIPPED: game DLLs unavailable`. Both contain the required text. A log search for the exact line should allow the suffix.
4. `tests/IdentifyGameTypes` looks for `Sandbox.ModAPI.Ingame.IMyGridProgram` by default, prints `NOT FOUND`, and exits 2, although the interface exists as `Sandbox.ModAPI.IMyGridProgram` in `Sandbox.Common.dll` (confirmed locally with the correct name). The dev report explains this, but the helper's default list is misleading. Minor.
5. The workflow skip path for a SteamCMD failure and the `workflow_dispatch` input `skip_game_dlls` were not exercised on CI. The code reads correctly: download steps have `continue-on-error`, and the ready check prints the skip line when `VRage.Game.dll` is missing. Worth one manual `workflow_dispatch` run with `skip_game_dlls` when someone can trigger it.
6. Cache behavior after a game update depends on the build id read by `app_info_print`. If that read fails, the weekly key is used, and `restore-keys` falls back to the weekly key, so within one ISO week a stale DLL set could be restored after a Dedicated Server update. The weekly key is a fallback only, and the build id was read on every run seen. Low risk.
7. The AMSW proof of concept runs through public wrapper facts (`CopiedStoreDiscoveryTests`) because xUnit v2 does not discover nested classes inside internal `Program` (D-26). The nested tests exist as the brief requires. Later phases that add nested AMSW or AMSM tests will need the same wrapper, or the tests will silently not run; the workflow now throws on `No test is available`, which guards CI.
8. The IGC test catches any exception and still passes, printing `IGC setup: no: ...`. That matches the brief (IGC is not required), but a later phase that depends on IGC must assert `IGC setup: yes` rather than rely on this test.
9. `run-game-tests.ps1` prints only the five compile-reference DLLs, not the runtime copies. Enough for the brief.
10. Tests are deterministic and use literal synthetic data. The `MyIni` test checks that the other section and end content survive, but not that the comment survives; not required.

## In-game testing

Not needed for this phase. The PR adds only tests, CI config and docs, and changes no script code or deployed output. The local run against the installed game's DLLs already covers the "PC with the game" check the brief asks for.

## Recommendation

Next phase. The DLL trial result is WORKS, which the analyst decides on. Merging PR #4 is the user's call.
