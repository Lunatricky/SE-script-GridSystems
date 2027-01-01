# Phase 03 test report: Custom Data / MyIni safety

Written by the tester.

## Phase

- Number: 03
- Brief: `docs/team/logic-tests/phase-03-brief.md` (base branch `cursor/logic-tests-02-ce8c`, commit `7a6affe`)

## Result

**CLEAN, with one criterion carried forward.** Every acceptance criterion that could be checked holds, and CI is green on the code head `b8b7b40`. The final commit `838a424` only adds the dev report and carries `[skip ci]`. The one open item is the `skip_game_dlls` `workflow_dispatch` run: it has still not been run, because `gh` on the user's Windows PC is not logged in. The analyst decides whether that run must happen before the next phase. All seven `bug:` skips were confirmed: each test fails when its skip is removed, and each reason matches the script code.

## What was tested

- PR #5 in `SE-script-GridSystems`: `cursor/logic-tests-03-d86b` into `cursor/logic-tests-02-ce8c`. Open, not merged. Head `838a42451a45d41da5900d50dfe09c9e9b3f5ff2`, as expected; it has not moved. Base `7a6affe`, still the tip of the base branch and the merge base.
- `git show --stat 838a424`: only `docs/team/logic-tests/phase-03-dev-report.md` (252 added lines). `git diff --stat b8b7b40 838a424` shows the same single file. So `b8b7b40` is the last commit that changes code or CI, and its runs count for the final head.
- CI on `b8b7b40`: PR run https://github.com/Lunatricky/SE-script-GridSystems/actions/runs/53088556241 and push run https://github.com/Lunatricky/SE-script-GridSystems/actions/runs/53088552836.
- Decisions D-29 and D-30 in `docs/team/logic-tests/decisions.md`.
- Policies read for this project in earlier phases: `universal/`, `roles/tester.md`, `teams.md`, `templates/test-report.md`, `categories/coding/testing.md`, `categories/coding/definition-of-done.md`, and the Space Engineers domain files.

## Checks run

CI first, then the diff, then each criterion, then the bug skips, D-30, the IGC test, the DLL hash output, local runs (Linux box and the user's Windows PC), the `workflow_dispatch` check, and judgment.

### CI

| Check | Result | How you know |
|---|---|---|
| Check runs on `b8b7b40` | Pass | Four check runs, all `completed` / `success`: `test` and `game-tests` in each of the two runs. The final commit `838a424` has no check runs, as expected with `[skip ci]`. |
| PR run 53088556241 | Pass | `pull_request`, head `b8b7b40`, `success`. Both jobs on `windows-latest` (image `windows-2025-vs2026`). Run 04:29:00 to 04:31:53 (UTC), wall time 173 s. The log checked out the merge of `b8b7b40` into `7a6affe` ("HEAD is now at 5f44dc3 Merge b8b7b40... into 7a6affe..."). |
| Push run 53088552836 | Pass | `push`, head `b8b7b40`, `success`. Run 04:28:58 to 04:31:31 (UTC), wall time 153 s. |
| Game-free `net48` | Pass | PR run: `Passed!  - Failed:     0, Passed:    24, Skipped:     0, Total:    24, Duration: 165 ms - GridSystems.LogicTests.dll (net48)`. Push run: 24/24, 129 ms. |
| Game-free `net8.0` | Pass | PR run: `Passed!  - Failed:     0, Passed:    24, Skipped:     0, Total:    24, Duration: 43 ms - GridSystems.LogicTests.dll (net8.0)`. Push run: 24/24, 29 ms. |
| `GridSystems.GameTests` | Pass | PR and push: `Total tests: 15  Passed: 14  Skipped: 1`. The skipped test is `ScriptIniRuleTests.R3_ForeignByteForByte`, reason `bug: foreign sections rebuilt key by key; comments, blank lines and position lost`. |
| `AMSW.LogicTests` | Pass | PR and push: `Total tests: 20  Passed: 17  Skipped: 3`, `IGC setup: yes`. Skipped: `R3_EmptyForeignSectionKept`, `R4_BrokenHeaderOnlyText`, `R3_ForeignByteForByte`, each with its `bug:` reason in the log. |
| `AMSM.LogicTests` | Pass | PR and push: `Total tests: 19  Passed: 16  Skipped: 3`. The same three skips and reasons as AMSW. |
| Culture cases | Pass | PR and push logs show `Passed` for `en-US` and `de-DE` of `R1_PlayerValueKept` and `R1_OutOfRangeKeptAsText` (AMSW and AMSM), and of `R1_StrKeepsPlayerString` and `R1_NumClampsAndRewritesText` (`ScriptIni`). |
| Cache | Info | Both game jobs: `Dedicated Server build id: 26815074`, `Cache not found for input keys: se-ds-dlls-298740-26815074-n19`, `Copied 19 DLLs into se-bin`, `se-bin size bytes: 26821304`, `Cache saved with key: se-ds-dlls-298740-26815074-n19`. Cold for the new key, as the dev report says. |
| Artifacts | Pass | Game job: "With the provided path, there will be 3 files uploaded", `TestResults-game` (PR run id 18381850646, 11435 bytes). Game-free job: 2 files, `TestResults`. Both `upload-artifact` steps still use `path: TestResults` (workflow lines 36 and 251). |

### Diff scope

`git diff --name-status 7a6affe 838a424`:

```text
M  .github/workflows/logic-tests.yml
M  docs/team/logic-tests/decisions.md
A  docs/team/logic-tests/phase-03-dev-report.md
A  tests/AMSM.LogicTests/AMSM.LogicTests.csproj
A  tests/AMSM.LogicTests/CustomDataTests.cs
M  tests/AMSW.LogicTests/CopiedStoreTests.cs
A  tests/AMSW.LogicTests/CustomDataTests.cs
M  tests/GridSystems.GameTests/GridSystems.GameTests.csproj
A  tests/GridSystems.GameTests/ScriptIniRuleTests.cs
M  tests/IdentifyGameTypes/Program.cs
M  tests/README.md
M  tests/run-game-tests.ps1
12 files changed, 1661 insertions(+), 51 deletions(-)
```

Every path is under `tests/`, `.github/workflows/` or `docs/team/logic-tests/`. The union of files touched by the 12 branch commits is the same list. `decisions.md` only gains lines (12 added, 0 removed): D-29 and D-30.

### Acceptance criteria

| # | Criterion | Result | Reason / evidence |
|---|---|---|---|
| 1 | Branch and PR follow D-28 | Pass | PR #5 is open, base `cursor/logic-tests-02-ce8c` at `7a6affe`. PR #3 and PR #4 are still open, so this is the right base. The first branch commit `edecdec` has parent `7a6affe`. |
| 2 | Deployed output unchanged | Pass | See Diff scope. No file under `AMSW/`, `AMSM/`, `Flight Systems/` or `Shared/` is in any branch commit. No script `.csproj`, `.mdk.ini`, `GridSystems.sln` or other root file is in the diff. |
| 3 | No `.dll`, `.exe` or `.pdb` in the diff; artifact paths only `TestResults` | Pass | `git ls-tree -r 838a424` has no such file. Both upload steps use `path: TestResults`. |
| 4 | `AMSM.LogicTests` links the whole AMSM compile list (20), no copied script sources under `tests/` | Pass | `dotnet msbuild -getItem:Compile` on `AMSM/AMSM.csproj` lists 20 files: `Shared/AmsProtocol.cs`, `Shared/RepeatIgcSender.cs`, `Shared/SeatHold.cs`, `AMSM/Program.cs`, `Enums/Kinds.cs`, `Domain/Settings.cs`, `Domain/Blocks.cs`, `Domain/Minify.cs`, `Domain/WorkerRegistry.cs`, `Domain/ShaftPlan.cs`, `Features/Lidar.cs`, `Features/Dispatch.cs`, `Features/MiningCoord.cs`, `Features/DockBeacon.cs`, `Features/CollisionWarning.cs`, `Features/Display.cs`, `Features/NeighborStagger.cs`, `Features/Quotas.cs`, `Features/AutoUnload.cs`, `Features/Menu.cs`. The same query on `tests/AMSM.LogicTests` lists exactly those 20 plus `CustomDataTests.cs`, in the same order. The csproj has 20 `Link=` items (lines 48–67). A SHA-256 comparison of all 16 files under `tests/` against every other tracked file found 0 copies. |
| 5 | AMSW and AMSM each have the listed tests | Pass | `tests/AMSW.LogicTests/CustomDataTests.cs` has a nested `Program.CustomDataTests` and public `CustomDataDiscoveryTests` wrappers. Present: `Fmt_Empty` (lines 18–40, checks header, all six owned sections, a default value, one header, and no second write), `R1_PlayerValueKept` (45–64, `CruiseSpeed=35` and decimal `MineSpeed=2.5`, `en-US` and `de-DE`), `R1_OutOfRangeKeptAsText` (69–83, `CruiseSpeed=999` stays, field stays 20), `R1_KeyCaseNormalized` (86–98), `R1_PlayerCommentOnOwnKey` (101–115, asserts the comment is gone and the value kept), `R2_UnknownKeyInOwnedSectionDropped` (118–130), `R2_HeaderReplaced` (134–147), `R2_LegacyMigration` (150–175), `R3_ForeignKeysKept` (178–192), `R3_ForeignByteForByte` (197–214, skipped), `R3_EmptyForeignSectionKept` (218–229, skipped), `R3_EndContentKept` (232–247), `R4_BrokenOwnTextNotRewritten` (251–259), `R4_BrokenForeignTextKeptAfterSeparator` (266–286, second sync and one `---`), `R4_BrokenHeaderOnlyText` (291–298, skipped). `tests/AMSM.LogicTests/CustomDataTests.cs` has the same tests with AMSM names (`MaxDepth=40`, decimal `GapHorizontal=2.5`), plus `R4_StoreRefusesBrokenText` (lines 301–315) and `R3_StoreKeepsForeign` (318–335). The CI logs list every one of these as Passed or Skipped. |
| 6 | `ScriptIni` tests | Pass | `tests/GridSystems.GameTests/ScriptIniRuleTests.cs`, with `Shared/ScriptIni.cs` linked by the csproj. `Fmt_UnchangedReturnsNull` (lines 14–32), `R1_StrKeepsPlayerString` (37–53, both cultures), `R1_NumClampsAndRewritesText` (58–76, both cultures, asserts the value is clamped to 10 and `Speed=99` is gone), `R2_OnlyOwnedSectionsRewritten` (79–96), `R3_ForeignKeysKept` (102–112), `R3_EmptyForeignSectionKept` (122–127, passes), `R3_ForeignByteForByte` (138–149, skipped), `R3_EndContentKept` (161–165), `R4_BrokenOwnTextNotRewritten` (181–188, `Bad` and `End == null`), `R4_BrokenForeignTextKeptAfterSeparator` (191–205). Names are generic (`Test`, `Main`), as D-12 asks. |
| 7 | Every skip has a `bug:` reason; dev report lists each with expected vs actual; rule × script table | Pass | The only `Skip` attributes are the seven listed in "Bug skips" below (plus the same three on the undiscovered nested AMSW/AMSM classes). Each log skip line shows a `bug:` reason. The dev report lists each skip with expected and actual excerpts, which match the outputs the tester dumped, and has the rule × script table. |
| 8a | Follow-up: IGC test fails when setup fails, renamed | Pass | `CopiedStoreTests.cs`: the test is now `Igc_setup_succeeds`, with no `try/catch`. See "IGC test". |
| 8b | Follow-up: `IdentifyGameTypes` defaults to `Sandbox.ModAPI.IMyGridProgram` | Pass | Diff changes that one string. Box run against the Dedicated Server DLLs: `Sandbox.ModAPI.IMyGridProgram -> Sandbox.Common.dll`, exit code 0. |
| 8c | Follow-up: size and SHA-256 next to `FileVersion`; CI prints the build id | Pass | See "DLL identity output". |
| 8d | Follow-up: weekly `restore-keys` fallback removed; warning when the build id can't be read; decision logged | Pass | See "D-30". D-30 supersedes D-25's fallback. |
| 8e | Follow-up: `skip_game_dlls` `workflow_dispatch` run once, green, shows `SKIPPED`, link in dev report | Carried forward | Not run by Dev (dev report: `gh workflow run` returned HTTP 403) and not run by the tester: `gh auth status` on the user's Windows PC says "You are not logged into any GitHub hosts." No other route was tried. No `workflow_dispatch` run exists on the branch. The local skip without `SE_BIN` still works for all three game projects (see local runs). |
| 9 | CI green on the final PR head, non-zero passed counts, skips only with `bug:`; dev report cites final-head runs | Pass | See CI. The dev report cites runs 53088556241 and 53088552836 on `b8b7b40` with the counts above. It writes the placeholder "head X" in two headings and defines X as `b8b7b40` under "CI on head X". See note 1. |
| 10 | Local check on a PC with the game | Pass | See "Local run on the user's Windows PC". Same counts and skips as CI. |
| 11 | `decisions.md` entries for the AMSM project and the cache change | Pass | D-29 (AMSM.LogicTests, NSubstitute 6.2.0, `SpaceEngineers.Game.dll`) and D-30 (build-id-only cache key) appended. |
| 12 | No personal names, usernames or machine names | Pass | Searched the diff and the 12 commit messages: none. The only account-like string is the `Co-authored-by` trailer with the repository owner's GitHub noreply address. |

### Analyst's extra checks

| # | Check | Result | Reason / evidence |
|---|---|---|---|
| E1 | AMSM.LogicTests settings | Pass | csproj lines 3–8: `net48`, `x64`, LangVersion 6, ImplicitUsings and Nullable disabled, `<RootNamespace>AMSM.LogicTests</RootNamespace>`. `SE_BIN` gating on lines 11 and 69–75. NSubstitute 6.2.0 on line 24. References by `HintPath` from `SE_BIN`, including `SpaceEngineers.Game.dll` (lines 33–35). No `Mal.Mdk2.*`. |
| E2 | No script project references `tests` | Pass | No script `.csproj`, `.mdk.ini` or `GridSystems.sln` mentions `tests`. |
| E3 | Final `[skip ci]` commit is docs-only | Pass | `838a424` changes only `docs/team/logic-tests/phase-03-dev-report.md`. |
| E4 | No game files published | Pass | Cache path is the runner temp `se-bin`; artifacts are `TestResults` only; no `git push`, `git commit` or `secrets.` in the workflow. |

### Bug skips

Method: a copy of the PR head on the Linux box (Mono 6.12 now installed there, so `net48` runs), `SE_BIN` pointing at the Dedicated Server `DedicatedServer64` downloaded in phase 02 (build 26815074, same as CI). Every `[Fact(Skip = "bug: ...")]` was changed to `[Fact]`, and the three game projects were run.

| Skip | Unskipped result | Actual output (dumped by the tester) | Reason matches code |
|---|---|---|---|
| AMSW `R3_ForeignByteForByte` | Fails: `Assert.Contains() Failure: Sub-string not found` | Foreign block written as `[Other Script]`, `Keep=yes`, `Also=2`, after the owned sections. Comments and blank line gone. | Yes. `SnapshotIni` (`AMSW/Domain/Settings.cs` lines 358–377) records only section, key and value. `WriteForeign` (lines 428–440) re-adds each foreign key with `_ini.Set`, after `WriteOwned` (line 174). Comments, blank lines and order are never stored. |
| AMSM `R3_ForeignByteForByte` | Fails, same message | Same foreign block, after the owned sections. | Yes. `AMSM/Domain/Settings.cs`: `SnapshotIni` lines 300–319, `WriteForeign` lines 370–382, `WriteOwned` line 121. |
| `ScriptIni` `R3_ForeignByteForByte` (the one skipped GameTests test) | Fails, same message | `[Test: 111 ]`, `[Test Main]`, `Name=player-name`, `[Other Script]`, `Keep=yes`, `Also=2`. | Yes. `Shared/ScriptIni.cs` `End` lines 77–84 copies foreign sections key by key with `_new.Set`. |
| AMSW `R3_EmptyForeignSectionKept` | Fails: `Not found: "[EmptyForeign]"` | Output ends at the `[AMSW Tags]` keys; no `[EmptyForeign]`. | Yes. The per-key snapshot (lines 365–376) never records a section with no keys, so `WriteForeign` cannot write it. |
| AMSM `R3_EmptyForeignSectionKept` | Fails, same message | No `[EmptyForeign]` in the output. | Yes. `AMSM/Domain/Settings.cs` lines 307–317 and 370–382. |
| AMSW `R4_BrokenHeaderOnlyText` | Fails: `Assert.True() Failure`, `BadCustomData` Expected True, Actual False | `BadCustomData=False`. A fresh INI is written, then `---`, then the original `[AMSW: 111 ]` and `[broken`. | Yes. `MentionsOwnedSection` (`AMSW/Domain/Settings.cs` lines 184–193) checks `[AMSW]` and the six topic sections, but not the header `[AMSW: `. `HeaderPrefix` is `"AMSW: "` (line 12), and `IsOwnedSection` does treat header sections as owned (line 414), but that check only runs on parsed text. So the broken text goes to line 169 (`endContent = raw`) and is written after `---`. |
| AMSM `R4_BrokenHeaderOnlyText` | Fails, same message | `BadCustomData=False`; broken header text kept after `---`. | Yes. `AMSM/Domain/Settings.cs` `MentionsOwnedSection` lines 131–141 checks `[AMSM]` and seven topic sections, not `[AMSM: ` (`HeaderPrefix` line 12). |

The skipped GameTests test is `ScriptIniRuleTests.R3_ForeignByteForByte`. It is skipped because `ScriptIni.End` rebuilds foreign sections key by key, so comments and blank lines are lost. `ScriptIni` keeps an empty foreign section (`AddSection`, line 82), and its `R3_EmptyForeignSectionKept` passes.

All seven skips are real failures with accurate reasons.

### D-30: cache key

Before (phase 02 workflow, `7a6affe`):

```yaml
      - name: Restore Dedicated Server DLL cache
        id: cache
        if: ${{ steps.buildid.outcome == 'success' || steps.cachekey.outcome == 'success' }}
        uses: actions/cache@v6
        with:
          path: ${{ runner.temp }}\se-bin
          key: ${{ steps.buildid.outputs.key || steps.cachekey.outputs.key }}
          restore-keys: |
            ${{ steps.buildid.outputs.week_key || steps.cachekey.outputs.week_key }}
```

There was also a step "Use weekly cache key when build id is unavailable".

After (`838a424`, lines 99–105):

```yaml
      - name: Restore Dedicated Server DLL cache
        id: cache
        if: ${{ steps.buildid.outputs.use_cache == 'true' }}
        uses: actions/cache@v6
        with:
          path: ${{ runner.temp }}\se-bin
          key: ${{ steps.buildid.outputs.key }}
```

`grep -c week` and `grep restore-keys` find nothing in the workflow. The key is `se-ds-dlls-298740-<buildid>-n19` (line 92). When the build id is empty, `use_cache=false` and the step prints `WARNING: build id unavailable, cache not used` (lines 85–89); the download step prints it again (lines 151–153). A new step checks that a restored cache has all 19 DLLs and downloads again if not (lines 107–147). The path where the build id can't be read was not exercised on CI, because the build id was read on both runs.

### IGC test

`tests/AMSW.LogicTests/CopiedStoreTests.cs`: `Igc_setup_succeeds` sets `IGC_ContextGetter` to return the substitute, asserts `Assert.Same(igc, program.IGC)`, and prints `IGC setup: yes`. There is no `try/catch`.

Forced failures, each in a separate copy on the box with the Dedicated Server DLLs:

- Getter replaced by one that throws: `Failed IngameScript.CopiedStoreDiscoveryTests.Igc_setup_succeeds`, `System.InvalidOperationException : forced IGC setup failure`, exit code 1.
- `Assert.Same` pointed at a different substitute: `Failed ... Igc_setup_succeeds`, `Assert.Same() Failure: Values are not the same instance`, exit code 1.

### DLL identity output

- `tests/run-game-tests.ps1` lines 46–51 print `FileVersion`, `Size` and `SHA256` for each of the six required DLLs. Output on the user's Windows PC:

```text
  VRage.Game.dll  FileVersion=1.0.0.0 Size=4431000 SHA256=B8D8FDDFAF62BC246A60C81C60135F46DBA8FE226BDCB2DB233A4C27FCE3E559
  VRage.Math.dll  FileVersion=1.0.0.0 Size=593560 SHA256=FE9422FB16B10EC4294EDBED1B7F4CFD3DA3D39D5C2505E0DD3847ACEB10382E
  VRage.Library.dll  FileVersion=1.0.0.0 Size=562840 SHA256=153BD86852D63D7D4C8B9CC76E50A64DD5E7443BA7362A674793B4B1C4733C07
  Sandbox.Common.dll  FileVersion=1.0.0.0 Size=120472 SHA256=95324BEF086C3793DA6574D2CCE2B3E8CCBA07504D5DC85067B7FFCF47FB7A94
  Sandbox.Game.dll  FileVersion=0.1.1 Size=11013784 SHA256=FD7D520416CB58EF6AC19D34FC7A08F4E6B382807B06898E1D250D4321254000
  SpaceEngineers.Game.dll  FileVersion=1.0.0.0 Size=2994328 SHA256=343330E55BA3C5F81394E668D8DB43877490D5C43677F4C69037108E1DF6657E
```

- CI (PR run, game job) prints all 19 cached DLLs with `FileVersion`, `Size` and `SHA256`, then `Dedicated Server build id: 26815074`. The dev report's list matches the log.

### Local run on the Linux box (.NET SDK 8.0.428, Mono 6.12)

- Game-free: 24/24 on `net8.0` and 24/24 on `net48` (Mono), exit code 0.
- With `SE_BIN` unset, `GridSystems.GameTests`, `AMSW.LogicTests` and `AMSM.LogicTests` each print `SKIPPED: game DLLs unavailable (SE_BIN is not set).` and exit 0.
- With the Dedicated Server DLLs: GameTests 14 passed + 1 skipped, AMSW 17 + 3 skipped, AMSM 16 + 3 skipped, exit code 0. Same as CI.

### Local run on the user's Windows PC

- Space Engineers was not running before or after.
- Main working copy before: branch `refactor/consolidate-system-scripts`, HEAD `32eeff1`, with staged Combat Systems files, unstaged AMSM/AMSW changes and untracked recipe files.
- `git fetch origin cursor/logic-tests-03-d86b` gave `FETCH_HEAD` `838a424`. The detached worktree `%TEMP%\gs-phase03` was at `838a42451a45d41da5900d50dfe09c9e9b3f5ff2`.
- Game install: Steam `appmanifest_244850.acf` build id `26815036`.
- `powershell -NoProfile -File tests/run-game-tests.ps1 -SeBin "C:\Program Files (x86)\Steam\steamapps\common\SpaceEngineers\Bin64"`:
  - `GridSystems.GameTests`: `Passed!  - Failed:     0, Passed:    14, Skipped:     1, Total:    15` (net48)
  - `AMSW.LogicTests`: `Passed!  - Failed:     0, Passed:    17, Skipped:     3, Total:    20` (net48)
  - `AMSM.LogicTests`: `Passed!  - Failed:     0, Passed:    16, Skipped:     3, Total:    19` (net48)
  - Exit code 0. The six DLL lines are quoted above.
- Detailed reruns show the same skip reasons as CI, `IGC setup: yes`, and all `en-US` and `de-DE` cases passing.
- Game-free: 24/24 on `net8.0` and `net48`, exit code 0. Without `SE_BIN`, all three game projects print the skip line and exit 0.
- Hashes against CI: the client DLLs differ from CI's Dedicated Server DLLs, as expected. Of the 19, the three `System.*` DLLs are identical; the other 16 differ in size and SHA-256. Examples: `VRage.Game.dll` 4431000 bytes locally vs 4421120 on CI; `SpaceEngineers.Game.dll` 2994328 vs 2984448; `Sandbox.Game.dll` 11013784 vs 11003904. The `FileVersion` values are equal for all 19, so only the size and hash show the difference. The tests give the same results on both sets.
- Cleanup: `git worktree remove --force` and `git worktree prune` removed the worktree and its folder (`Test-Path` false). `git worktree list` shows only the main copy and the older worktree that was already there. The main working copy's `git status --porcelain=v1 -uall` after cleanup is identical to the one captured before, and HEAD is still `32eeff1`. The fetch added the remote-tracking ref `origin/cursor/logic-tests-03-d86b` only.

### skip_game_dlls workflow_dispatch

Carried forward. `gh` 2.106.1 is installed on the user's Windows PC, but `gh auth status` reports it is not logged into any GitHub host. The dispatch was not run, and no other route was tried. Nothing was pushed, commented on or merged.

## Issues

None in the code or tests that block the next phase. One brief item is still open: the `skip_game_dlls` `workflow_dispatch` run (criterion 8e), carried forward.

## Notes for later

1. The dev report says "runs on X" and "CI on head X", with X defined as `b8b7b40` later in the file. Harmless, but a leftover placeholder.
2. `ScriptIni` `R1_NumClampsAndRewritesText` checks that `Speed=99` is gone and `Speed=` is present, but not that the written value is `10`. It would still pass if `Num` wrote some other number. Weak but not wrong.
3. `R3_EndContentKept` checks `Assert.Contains(end, ...)` and the parsed `EndContent`. It does not check that the end content appears only once or that nothing is added after it. Minor.
4. `ScriptIni.Num` parses with `double.TryParse` under the current culture. The tests use `99` and `2.5`, which parse differently across cultures only in some cases; a decimal written with a comma or a dot by a player on another culture is not covered. Not required by the brief.
5. The culture is set on the test thread. xUnit runs tests in parallel by default, so another test in the same assembly could in theory see `de-DE` while a culture test runs. No failure was seen in CI, on the box or locally, and the tests restore the culture in `finally`.
6. If a restored cache hits the primary key but is incomplete, the download step refills `se-bin`, but the cache post step does not save over an existing key. The next run would download again. Harmless, only slower.
7. The warning path for an unreadable build id was not exercised on CI.
8. `run-game-tests.ps1` prints six DLLs, CI prints all 19 in `se-bin`. Enough to identify the set.

## In-game testing

Not needed for this phase. The PR adds only tests, CI config and docs, and changes no script code. The confirmed `bug:` skips describe script behavior; any fix belongs to the script owner and would need its own in-game test.

## Recommendation

Next phase, once the analyst decides whether the `skip_game_dlls` `workflow_dispatch` run must happen first. Merging PR #5 is the user's call.
