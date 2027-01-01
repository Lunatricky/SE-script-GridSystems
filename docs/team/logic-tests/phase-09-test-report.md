# Phase 09 test report: deployed-size report and D-13 byte-identity check

Written by the tester.

## Phase

- Number: 09
- Brief: `docs/team/logic-tests/phase-09-brief.md` (base branch `cursor/logic-tests-07-e552`, commit `9301864`)

## Result

**CLEAN.** Every acceptance criterion holds, and CI is green on the code head `2211653`. The final commit `6ca9e5b` only adds the dev report and carries `[skip ci]`. The PR head has not moved (`refs/pull/10/head` is `6ca9e5b49127f05232989dcf2013e04ec30df1cb`).

The deployed scripts on the user's Windows PC were not touched. All 53 files under `%APPDATA%\SpaceEngineers\IngameScripts\local` have the same size, timestamp and SHA-256 before and after the local runs.

The AMSW gap is explained. CI counts 97,998 and the deployed AMSW is 97,995. The difference is exactly 3: the three header comment lines that MDK2 copies from `AMSW/Instructions.readme` keep CRLF when the sources are checked out on Windows, and LF on Linux. The Dec 30 figure of about 99,687 is an older AMSW, from commit `2dd6f29`, before later size reductions.

Nothing blocks the next phase. The `skip_game_dlls` dispatch run, the D-30 path and the `TickHoldHover` OBB leftover stay carried forward.

## What was tested

- PR #10 in `SE-script-GridSystems`: `cursor/logic-tests-09-9037` into `cursor/logic-tests-07-e552`. Open, not merged. Head `6ca9e5b`. Base `9301864`, still the tip of the base branch.
- `git show --stat 6ca9e5b`: only `docs/team/logic-tests/phase-09-dev-report.md` (218 added lines). `2211653` itself only logs D-45 in `docs/team/logic-tests/decisions.md`.
- CI on `2211653`: PR run https://github.com/Lunatricky/SE-script-GridSystems/actions/runs/53107669278 and push run https://github.com/Lunatricky/SE-script-GridSystems/actions/runs/53107664821.
- Decision D-45: MDK2 packs on `windows-latest` with the cached DLL subset.

## Deployed scripts untouched

Space Engineers was not running before the work (`tasklist`: no `SpaceEngineers.exe` or `SpaceEngineersDedicated.exe`).

Before anything else on the PC, every file under `%APPDATA%\SpaceEngineers\IngameScripts\local` was recorded: relative path, length, `LastWriteTimeUtc` and SHA-256. 53 files, including `AMSW\script.cs`, `AMSM\script.cs` and `Flight Systems\script.cs`. The list is saved on the box as `deployed-before.txt`.

Safety review before running, from `tests/run-size-report.ps1`, the script `csproj` files, the committed `*.mdk.ini` files, and the MDK2 2.3.3 packager source:

- The script sets `$env:APPDATA` itself to `%TEMP%\gs-size-<id>\appdata` before building, and restores it afterwards.
- It writes an untracked `<Name>.mdk.local.ini` per project with `output=` set to that temp folder's `SpaceEngineers\IngameScripts\local`, then deletes those ini files.
- MDK2 reads `output` from the project-local ini. Only when output is `auto` does it use `%APPDATA%\SpaceEngineers\IngameScripts\local`, or a custom auto path from `%APPDATA%\MDK2\settings.json`. Both of those are under `APPDATA`, which is redirected. There is no `%APPDATA%\MDK2\settings.json` on the PC anyway.
- The `StripDeployedNewlines` target writes `$(APPDATA)\SpaceEngineers\IngameScripts\local\<Name>\script.cs`, which is the temp folder while the script runs.
- The ini finder prefers a project `mdk.local.ini` over `<Name>.mdk.local.ini`. A fresh worktree has neither, so the script's own file is the one MDK2 reads. The worktree had 0 such files before the run.
- No hard-coded user path and no `%USERPROFILE%` path was found.

The run was therefore judged safe, and was done in a child process whose `APPDATA` and `LOCALAPPDATA` were also set to new temp folders.

After the size run, the game tests and the extra packing check, the same 53 files were recorded again. The SHA-256 of the whole before list and of the whole after list is the same: `EC3B2304B3E4AF9A2C3308891D330AF603DD8EC3EE5B0106941D4D23AACD97BB`. So every path, size, timestamp and hash is identical.

| Deployed file | Bytes | LastWriteTimeUtc | SHA-256 |
|---|---:|---|---|
| `%APPDATA%\SpaceEngineers\IngameScripts\local\AMSW\script.cs` | 116720 | 2026-12-31T22:50:18Z | `387A9C01...CDAAFE` |
| `%APPDATA%\SpaceEngineers\IngameScripts\local\AMSM\script.cs` | 109782 | 2026-12-31T22:50:15Z | `C7BAF5FF...D128` |
| `%APPDATA%\SpaceEngineers\IngameScripts\local\Flight Systems\script.cs` | 113622 | 2026-12-31T22:50:12Z | `4A013A55...6D21` |

These three hashes are the D-13 baseline hashes. The deployed files are LF only, with no BOM and no `GS:` stamp.

## Checks run

CI first, then the diff, then each criterion, the AMSW gap, mutations, local runs, and judgment.

### CI

| Check | Result | How you know |
|---|---|---|
| Runs on `2211653` | Pass | Two runs, both `completed` / `success`, jobs `test` and `game-tests` `success`. `6ca9e5b` has no runs, as expected with `[skip ci]`. |
| PR run 53107669278 | Pass | `pull_request`, head `2211653`. 07:35:04 to 07:39:32 (UTC). The log checked out the merge of `2211653` into `9301864`. |
| Push run 53107664821 | Pass | `push`, head `2211653`. 07:35:02 to 07:41:01 (UTC). |
| Game-free | Pass | Both runs: `net48` 82/82 and `net8.0` 82/82. |
| `GridSystems.GameTests` | Pass | Both runs: 47 passed, 1 skipped, 48 total. |
| `AMSW.LogicTests` | Pass | Both runs: 93 passed, 4 skipped, 97 total. |
| `AMSM.LogicTests` | Pass | Both runs: 71 passed, 4 skipped, 75 total. Phase 07: 70 passed of 74. The new test is `Storage_round_trip_populated_A_keeps_owner_and_index`. |
| Skips | Pass | Same nine skips as phase 07. No new skips. |
| Size step | Pass | Both runs printed the table: Flight Systems 99347 NEAR (653 spare), AMSW 97998 OK, AMSM 95570 OK, nothing OVER, D-13 MATCH for all three. Mutation lines: changed character DIFFERENT, added GS line MATCH. |

The counts match the dev report.

### Diff scope

`git diff --name-status 9301864 HEAD`:

```text
M  .github/workflows/logic-tests.yml
M  docs/team/logic-tests/decisions.md
A  docs/team/logic-tests/phase-09-dev-report.md
M  tests/AMSM.LogicTests/ShaftPlanLayoutTests.cs
M  tests/README.md
A  tests/run-size-report.ps1
A  tests/size-baseline.txt
```

Every path is under `tests/`, `.github/workflows/` or `docs/team/logic-tests/`.

### Acceptance criteria

| # | Criterion | Result | Reason / evidence |
|---|---|---|---|
| 1 | Branch and PR follow D-44 | Pass | PR #10 is open, base `cursor/logic-tests-07-e552` at `9301864`. PRs #3 to #9 are still open, so this is the lowest unmerged base. |
| 2 | Deployed output unchanged | Pass | See Diff scope. No script, `Shared/`, script `csproj` or `*.mdk.ini` change. `git diff --quiet 9301864 HEAD -- AMSW AMSM Shared "Flight Systems"` reports no change. |
| 3 | No binaries, no deployed `script.cs`, no committed `*.mdk.local.ini` | Pass | None in the diff. `git ls-files` has no `mdk.local.ini`. Content hashes of test `.cs` files against script `.cs` files: 0 matches. Outside `Compile Include` items all have `Link=`. |
| 4 | MDK2 on CI, decided and logged | Pass | D-45 is logged. Both CI runs packed all 24 scripts and printed the table. |
| 5 | Size table | Pass | All 24 scripts with chars, headroom and status, in both CI logs. The dev report quotes AMSW 97,998 and Flight Systems 99,347 next to the 2026-12-30 values. Its AMSW explanation says the stamp does not explain the gap, but does not name the CRLF cause. See the AMSW gap section. |
| 6 | D-13 check | Pass | `tests/size-baseline.txt` has comments plus three `<name> <sha256> <chars>` lines, no script text. CI and the PC run show MATCH for AMSW, AMSM and Flight Systems. Mutations reproduced: see Mutations. |
| 7 | Informational | Pass | Both size steps have `continue-on-error: true`. With `SE_BIN` unset the script prints `SKIPPED: deployed-size report needs the game DLLs` and exits 0. With a broken `BB sender` project in a scratch copy, the script printed `FAILED BB sender` and exited 0. The step also exits with the script's exit code, but the script exits 0 for pack failures. A step failure would still be ignored by `continue-on-error`. No job-level setting forces failure. |
| 8 | Artifact | Pass, with a note | The upload step uses `path: size-report-out/size-report.csv`. The API lists `TestResults-size` at 757 bytes in both runs, consistent with one small counts file. The zip itself could not be downloaded (HTTP 401 without credentials), so the file list inside was not read. The CSV writer writes only script, chars, headroom, status, hash check and sha256. |
| 9 | Local check on the Windows PC | Pass | Counts match CI exactly. Deployed scripts untouched. See the sections below. |
| 10 | Phase 07 storage notes | Pass | `Storage_round_trip_exact_P_old_headers_and_P_after_F` now asserts `F\|-1,0;1,0`, `A\|` and `U\|0,0`, before and after reload. `Storage_round_trip_populated_A_keeps_owner_and_index` checks `A\|0,0,42,1;-1,0,43,2`, reload, and `TryGetOwner` for both workers. |
| 11 | Tests | Pass | Same skips. The dev report cites both runs on `2211653`. |
| 12 | `tests/README.md` | Pass | Documents the size report, the local script and the baseline refresh. |
| 13 | Privacy | Pass | No personal names, usernames or machine names in added files or commit messages. |

### Local size run on the user's Windows PC

- Main working copy before: branch `refactor/consolidate-system-scripts`, HEAD `32eeff1`, with the user's existing staged, unstaged and untracked files.
- `git fetch origin cursor/logic-tests-09-9037` gave `FETCH_HEAD` `6ca9e5b`. Detached worktree `%TEMP%\st9-wt` at `6ca9e5b`, clean, no local ini files.
- Child process with `APPDATA` = `%TEMP%\st9-appdata` and `LOCALAPPDATA` = `%TEMP%\st9-localappdata`: `powershell -NoProfile -File tests/run-size-report.ps1 -SeBin "<install>\Bin64" -MutationCheck`, exit 0.
- Result identical to both CI runs: Flight Systems 99347 NEAR, AMSW 97998 OK, AMSM 95570 OK, all other scripts OK, D-13 MATCH for the three. Mutation checks: changed character DIFFERENT, added GS line MATCH, deployed AMSW script unchanged.
- `run-game-tests.ps1`, exit 0: GameTests 47 + 1, AMSW 93 + 4, AMSM 71 + 4. Game-free: `net8.0` 82/82 and `net48` 82/82, exit 0.
- Nothing was installed. MDK2 came from the NuGet packages the projects already reference.

### Local run on the Linux box

- Game-free 82/82 on `net48` and `net8.0`. GameTests 47 + 1, AMSW 93 + 4, AMSM 71 + 4. Exit 0.
- `run-size-report.ps1` with the Dedicated Server DLLs, exit 0: AMSW 97995, AMSM 95544, Flight Systems 99347, D-13 MATCH for all three. Same as the dev report's Linux pack.

### AMSW gap

| Build | AMSW chars | AMSM chars | Flight Systems chars | Header line endings |
|---|---:|---:|---:|---|
| CI, both runs (windows-latest) | 97998 | 95570 | 99347 | CRLF |
| Windows PC temp worktree | 97998 | 95570 | 99347 | CRLF |
| Linux box | 97995 | 95544 | 99347 | LF |
| Deployed on the PC | 97995 | 95544 | 99347 | LF |

Evidence:

- The deployed AMSW `script.cs` is 97,995 characters, 116,720 bytes, LF only (86 LF, 0 CRLF), no BOM, no `GS:`. Its SHA-256 equals the baseline hash. Last write 2026-12-31 22:50 UTC (UTC), not Dec 30.
- A Windows pack of AMSW in the temp worktree, with output redirected to a temp folder, gave 98,722 chars before the strip, with exactly 3 CRLF, all on header comment lines 1–3. After the strip: 97,998 chars, still 3 CRLF on those three lines. AMSM had 26 CRLF, all on header comment lines 1–26, and 96,253 → 95,570. Flight Systems had 0 CRLF.
- The Linux pack of AMSW, stripped, is 97,995 chars, 0 CRLF, SHA-256 equal to the deployed file.
- Cause: `Instructions.readme` is stored as LF in git. The PC has `core.autocrlf=true`, and the fresh worktree checked the readme out as CRLF (AMSW 3 CRLF, AMSM 26 CRLF). MDK2 writes the readme header by splitting on `\n` and joining with `\n` (`Producer.cs` line 38), so a CRLF readme leaves the `\r`. The script body is normalized to `\n` (line 40). The newline strip keeps comment newlines. Flight Systems has no `Instructions.readme`, so it has no header CRLF and the same count everywhere.
- Minifier settings: committed `AMSW.mdk.ini` and `AMSM.mdk.ini` say `minify=full`. The PC's untracked local ini files only set `output=auto`, `binarypath=auto` and `interactive=DoNothing`, so they do not change minify. Builds are Release. MDK2 packager is 2.3.3 in all 24 projects.
- Source: `git diff 9301864 origin/refactor/consolidate-system-scripts -- AMSW Shared AMSM "Flight Systems"` is empty. The deployed hashes match the baseline made from `9301864`.
- Dec 30 figure: commit `2dd6f29` (2026-12-30 00:41 UTC) records AMSW at 99,687. Later on Dec 30, `365752c` removed the AMSW LCD output and records AMSW 99,931 → 96,198. Later commits brought it to 97,995 at `6ab4e45` (2026-12-31 04:23 UTC). So 99,687 − 97,998 = 1,689 is the difference between that older source and today's source, minus the 3 CRLF characters. It is not a packing or stamp difference. This base has no `GS:` stamp, and the deployed files contain no `GS:`.

Verdict: the CI number can be trusted as the packed size of a Windows checkout, and it is 3 characters above the file that is deployed now. Whether the in-game count equals the file's character count, and whether the game treats CRLF as one or two characters, was not verified; no evidence was found either way. The difference is 3 characters, and AMSW has 2,002 spare on CI, so it does not change the OK status. Normalizing the header line endings, or counting with LF, would make CI match the deployed file.

### Mutations

| Mutation | Where | Result |
|---|---|---|
| One changed character in a scratch copy of packed AMSW | PC run, CI | DIFFERENT |
| Added `// GS:deadbeef` line | PC run, CI | MATCH |
| Same two checks | Linux box | DIFFERENT and MATCH |
| `F\|` serializer writes the visited list instead of the frontier | Box scratch copy | Fail: `Storage_round_trip_exact_P_old_headers_and_P_after_F`, `Storage_round_trip_populated_A_keeps_owner_and_index` |
| `A\|` serializer writes owner 0 | Box scratch copy | Fail: `Storage_round_trip_populated_A_keeps_owner_and_index` only |
| Broken `BB sender` project | Box scratch copy | `FAILED BB sender`, exit 0 |

### Judgment

- The size counts depend on checkout line endings for the readme header. CI and a Windows PC agree, but a Linux pack is lower by the number of header lines. The report labels NEAR/OVER from the counted length, so a Windows count is the conservative one.
- The baseline `chars` values are the Linux counts (97995, 95544, 99347). The script compares hashes only, so this does not affect MATCH.
- The artifact zip was not downloaded, so its contents were checked only through the upload path, the CSV writer and the artifact size.
- The broken-pack case was checked locally, not with a throwaway CI run.
- In-game testing: none needed. This phase changes tests, CI and docs only.

## Issues

None blocking.

## Notes for later

- AMSW and AMSM CI counts are 3 and 26 above the deployed LF files because of CRLF in the readme header on Windows checkouts.
- The Dec 30 AMSW figure of about 99,687 belongs to an older source (`2dd6f29`).
- Carried forward, not blocking: the `skip_game_dlls` `workflow_dispatch` run, the D-30 "build id unavailable" path, and the `TickHoldHover` OBB leftover.

## In-game testing

Not needed for this phase.

## Recommendation

Phase 09 is clean. The next phase can start.
