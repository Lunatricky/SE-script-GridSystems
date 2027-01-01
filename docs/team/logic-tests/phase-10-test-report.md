# Phase 10 test report: complete test how-to and LF checkout for Instructions.readme

Written by the tester.

## Phase

- Number: 10, the last buildable phase. Phase 08 stays deferred until PR #1 lands (D-43).
- Brief: `docs/team/logic-tests/phase-10-brief.md` (base branch `cursor/logic-tests-09-9037`, commit `23673cc`)

## Result

**Re-test: CLEAN.** After Dev's fix, the existing-clone refresh is `tests/refresh-readme-eol.ps1`. On the Windows PC it rewrote the 21 unedited CRLF readmes to LF, skipped the one readme with a local edit and kept that edit, and left a staged unrelated file and every other path unchanged. A pack after the refresh gave AMSW 97,995, AMSM 95,544 and Flight Systems 99,347, with D-13 MATCH. CI is green on the code head `b15a4dc` with unchanged counts and the same 9 skips. The smaller fixes are in place. See "Re-test (b15a4dc / 0ededc1)" at the end. The original findings below are kept as written.

### Original result (head 0825b81)

**FAIL.** One documented instruction is wrong. `tests/README.md` and D-47 say that an existing Windows working copy can refresh its CRLF `Instructions.readme` files with:

```text
git checkout -- ":(glob)**/Instructions.readme"
```

On a real existing clone on the Windows PC, that command changed 0 of the 22 readmes. They stayed CRLF, and a pack from that copy still counted the old `\r` characters (AMSW 97,998, AMSM 95,570, with the old Windows raw hashes). The command does rewrite a readme that has a local edit, and it discards that edit. So it does nothing in the normal case and throws away work in the edited case.

Everything else holds. CI is green on the code head `13d9f20` with the phase 09 counts and the same 9 skips. A fresh Windows checkout gets all 22 readmes as LF. The packed AMSW, AMSM and Flight Systems files are byte-identical to `tests/size-baseline.txt` and to the deployed scripts. `git add --renormalize .` stages nothing. The diff stays in scope. The deployed scripts were not touched.

The fix is small and docs-only: replace the documented refresh with one that works (delete the readmes, then check them out; see Existing Windows clone), and say that it discards local readme edits. Then re-test that one point.

The PR head has not moved (`refs/pull/11/head` is `0825b81824219c5d0f0431856e2b26b4334636fc`).

## What was tested

- PR #11 in `SE-script-GridSystems`: `cursor/logic-tests-10-3f6b` into `cursor/logic-tests-09-9037`. Open, not merged. Head `0825b81`. Base `23673cc`, still the tip of the base branch. PRs #1 to #10 are still open.
- `git show --stat 0825b81`: only `docs/team/logic-tests/phase-10-dev-report.md` (311 added lines), with `[skip ci]`.
- CI on `13d9f20`: PR run https://github.com/Lunatricky/SE-script-GridSystems/actions/runs/53114975685 and push run https://github.com/Lunatricky/SE-script-GridSystems/actions/runs/53114970147.
- The PR run checked out merge commit `d803665` (`13d9f20` merged into `92d29e2`). `92d29e2` has the same tree as `23673cc`.
- Decision D-47: LF checkout for `Instructions.readme`.

## Deployed scripts untouched

Space Engineers was not running before or after the work (`tasklist`: no `SpaceEngineers.exe`).

Before anything else on the PC, every file under `%APPDATA%\SpaceEngineers\IngameScripts\local` was recorded: relative path, length, `LastWriteTimeUtc` and SHA-256. 53 files. The list matched the phase 09 before list line for line.

All local packs ran in temporary worktrees, in a process whose `APPDATA` and `LOCALAPPDATA` pointed at temporary folders. The size script also redirects `APPDATA` itself.

After all runs, the same 53 files were recorded again. After normalizing the leading path separator and line endings of the two lists, `diff` shows no difference, and both normalized lists have SHA-256 `aaa7e1bbc23f42a9b0b2241d81ea1ac27572c4ef4412731de7db09753a1d76bc`. Every path, size, timestamp and hash is identical.

| Deployed file | Bytes | LastWriteTimeUtc | SHA-256 |
|---|---:|---|---|
| `%APPDATA%\SpaceEngineers\IngameScripts\local\AMSW\script.cs` | 116720 | 2026-12-31T22:50:18Z | `387A9C01...CDAAFE` |
| `%APPDATA%\SpaceEngineers\IngameScripts\local\AMSM\script.cs` | 109782 | 2026-12-31T22:50:15Z | `C7BAF5FF...D128` |
| `%APPDATA%\SpaceEngineers\IngameScripts\local\Flight Systems\script.cs` | 113622 | 2026-12-31T22:50:12Z | `4A013A55...6D21` |

## Process incident in the main working copy

The main working copy is on branch `refactor/consolidate-system-scripts` at `32eeff1`. It must not get checkout, add, reset or renormalize commands.

While creating the existing-clone worktree, a wrong full hash was given for `6ca9e5b`. The worktree was not created, the following `cd` into it failed, and the next commands ran in the main working copy. `git checkout --detach 0825b81` detached the main working copy at `0825b81` (reflog 2027-01-01 08:58:43 UTC+0). Its porcelain status was identical to the before snapshot. `git checkout refactor/consolidate-system-scripts` put it back at 08:58:57 UTC+0.

Afterwards, and at the end, the main working copy is on `refactor/consolidate-system-scripts` at `32eeff1`, and its status is identical to the before snapshot: 3 unstaged script files, 7 staged files (Combat Systems and `README.md`), 8 untracked json files. No file content changed. The two checkout entries stay in its reflog. This broke the rule for this check, even though the end state is the same.

## Checks run

CI first, then the diff, then each criterion, the Windows clone checks, the README commands, and judgment.

### CI

| Check | Result | How you know |
|---|---|---|
| Runs on `13d9f20` | Pass | Both runs `success`, jobs `test` and `game-tests` `success`. `0825b81` has no runs, as expected with `[skip ci]`. |
| PR run 53114975685 | Pass | `pull_request`, head `13d9f20`. 08:45:54 to 08:50:23 (UTC). |
| Push run 53114970147 | Pass | `push`, head `13d9f20`. 08:45:51 to 08:50:19 (UTC). |
| Game-free | Pass | Both runs: `net48` 82/82 and `net8.0` 82/82. |
| `GridSystems.GameTests` | Pass | Both runs: 47 passed, 1 skipped, 48 total. |
| `AMSW.LogicTests` | Pass | Both runs: 93 passed, 4 skipped, 97 total. |
| `AMSM.LogicTests` | Pass | Both runs: 71 passed, 4 skipped, 75 total. |
| Skips | Pass | The same 9 skips as phase 09: 8 `bug:` and 1 `test-time only:`. |
| Size step | Pass | Both runs: AMSW 97995 OK (2,005 spare), AMSM 95544 OK (4,456 spare), Flight Systems 99347 NEAR (653 spare), nothing OVER, D-13 MATCH for all three. Mutation lines: changed character DIFFERENT, added GS line MATCH. These are the LF counts, not the phase 09 Windows counts (97,998 and 95,570). |

The CI size step does not pass `-RawHash`, so CI prints no raw hashes on `13d9f20`. The raw-hash proof on Windows comes from the PC run below. The dev report's raw hashes come from earlier CI runs on `463b5a2`.

### Diff scope

`git diff --name-status 23673cc 0825b81`:

```text
M  .gitattributes
M  docs/team/logic-tests/decisions.md
A  docs/team/logic-tests/phase-10-dev-report.md
M  tests/README.md
M  tests/run-size-report.ps1
```

- `.gitattributes` only gains a blank line, a three-line comment and `Instructions.readme text eol=lf`. No other line changed.
- `tests/run-size-report.ps1` adds the optional `-RawHash` switch and its two helpers. The default path is unchanged.
- No script folder, `Shared/`, `csproj`, `*.mdk.ini`, workflow, root `README.md` or `.gitignore` change.
- No binary, no DLL and no deployed `script.cs`. No tracked `*.mdk.local.ini`.
- No personal names, usernames or machine names in the added lines or commit messages.

### Acceptance criteria

| # | Criterion | Result | Reason / evidence |
|---|---|---|---|
| 1 | Branch and PR follow D-46 | Pass | PR #11 is open, base `cursor/logic-tests-09-9037` at `23673cc`. PR #10 is still open, so this is the lowest unmerged base. |
| 2 | Diff scope | Pass | See Diff scope. |
| 3 | README complete | Pass, with the refresh defect | Every section the brief lists is present: what runs where (four assemblies, `SE_BIN`, jobs `test` and `game-tests`, artifacts `TestResults`, `TestResults-game`, `TestResults-size`), local runs without `SE_BIN`, with `SE_BIN` and on Linux, the size report with Windows `NEAR` / `OVER`, adding tests for a new script (D-26, D-12), the guard, skip conventions, and culture (D-36, D-40). The skip table lists the 9 skips and explains the 17 attributes (15 `bug:`, 2 `test-time only:`), which matches the source: 17 `Skip = "..."` attributes in the test `.cs` files. The existing-clone refresh it documents does not work (criterion 5). |
| 4 | Commands checked | Pass, with one note | The dev report lists each command and where it ran, and leaves the Windows-only ones to the tester. Spot runs below all behaved as documented, except the refresh command. Note: the README says plain `dotnet test` on Linux exits 1 because `net48` cannot run. On the Linux box used here, which has Mono, plain `dotnet test` ran both targets and exited 0. The claim depends on the machine. |
| 5 | `.gitattributes` proof | Fail | Raw hashes, counts, D-13, renormalize, the 24-script table and D-47 all hold (sections below). The working-copy part fails: the documented one-time fix does not rewrite the CRLF readmes. |
| 6 | Tests | Pass | CI green on `13d9f20`, counts and skips unchanged. The dev report cites the runs. |
| 7 | Nothing half-done | Pass | Every leftover TODO in the dev report has an owner (see Leftover TODOs). |
| 8 | Privacy | Pass | No personal names, usernames or machine names in added files or commit messages. |

### Fresh Windows checkout

Temporary detached worktree on the PC at `0825b81`, `core.autocrlf=true`.

- `git ls-files --eol`: all 22 `Instructions.readme` files are `w/lf`. None has CR.
- `powershell -NoProfile -File tests/run-size-report.ps1 -SeBin "<install>\Bin64" -MutationCheck -RawHash`, with temporary `APPDATA` and `LOCALAPPDATA`, exit 0:

```text
AMSM                    95544       4456 OK       MATCH
AMSW                    97995       2005 OK       MATCH
Flight Systems          99347        653 NEAR     MATCH
MUTATION changed-character: DIFFERENT
MUTATION added-GS-line: MATCH
RAW AMSW chars=97995 bytes=116720 cr=0 sha256=387a9c019f63c13e8a74f9d835caf5876a8a443ee670c436e41e276054cdaafe
RAW AMSM chars=95544 bytes=109782 cr=0 sha256=c7baf5ff8e6c64900b64432344070b4bf6bebf6b45447ab0852acc4fd553d128
RAW Flight Systems chars=99347 bytes=113622 cr=0 sha256=4a013a55351259105785303ccbf5a174cb1009701484ea51c1aec779a1dc6d21
```

- The three raw hashes equal `tests/size-baseline.txt`, and they equal the SHA-256 of the deployed `script.cs` files on the PC (read-only). The deployed AMSW, AMSM and Flight Systems are byte-identical to a fresh Windows pack of this head.
- `git add --renormalize .` then `git status --porcelain`: nothing staged. `git reset` inside the temporary worktree left it clean.
- Readme count: `git ls-files` lists **22** `Instructions.readme` files. There are 24 MDK2 script projects. Flight Systems and GimbalCockpit have no `Instructions.readme`. Dev's 22 is right; the brief's 23 is wrong.
- The dev report's 24-script before/after table matches the CI table on `13d9f20`. Only scripts with a non-empty readme dropped, each by its readme line count. Flight Systems and GimbalCockpit did not drop.

### Existing Windows clone

A separate temporary worktree on the PC, freshly created at the phase 09 head `6ca9e5b`, `core.autocrlf=true`. All 22 readmes were `w/crlf`. A dummy uncommitted edit went into `AMSW/Program.cs`, and a dummy line was staged in `tests/size-baseline.txt`.

| Step | Readmes | `git status` shows readmes? | Dummy edit | Staged file |
|---|---|---|---|---|
| At `6ca9e5b` | 22 CRLF | no | present | staged |
| After `git checkout --detach 0825b81` | 22 CRLF, 0 changed | no | unchanged | unchanged |
| After `git checkout -- ":(glob)**/Instructions.readme"` | 22 CRLF, **0 changed** | no | unchanged | unchanged |
| After `git restore --source=HEAD --worktree` on the readmes | 22 CRLF, 0 changed | no | unchanged | unchanged |
| Pack after that | AMSW 97998 (cr 3, raw `abfe7a11...d895`), AMSM 95570 (cr 26, raw `53ee57ff...f238`), Flight Systems 99347 (cr 0) | no | unchanged | unchanged |
| Local edit added to `AMSM/Instructions.readme` | that one file shows modified | yes, that file | unchanged | unchanged |
| Documented command again | the edited readme rewritten to LF, **edit discarded**; the other 21 stay CRLF | no | unchanged | unchanged |
| Delete all 22 readmes, then `git checkout -- ":(glob)**/Instructions.readme"` | 22 LF | no | unchanged | unchanged |

- `git status` stays clean after the rule arrives, as the dev report says. Git treats the CRLF files as equal to the LF blobs, and a plain checkout of the path does not rewrite a file it considers up to date.
- The documented refresh is therefore not a fix for an unchanged CRLF readme. It only acts on a readme that differs from the index, and then it overwrites the local edit.
- A refresh that works: delete the `Instructions.readme` files, then `git checkout -- ":(glob)**/Instructions.readme"`. That rewrote all 22 to LF and touched no other file. It also discards any local readme edit, so check `git status` for readme edits first. After it, a pack gives the LF counts.
- Real working copy, read-only: no staged or unstaged change touches an `Instructions.readme`. Of its 22 readmes, `AMSW/Instructions.readme` and `AMSM/Instructions.readme` are already LF on disk, and the other 20 are CRLF. Its `.gitattributes` has no rule yet. The documented command would not fix those 20, and it would discard a readme edit if one existed. The delete-then-checkout refresh would rewrite them, and today no readme there has a local edit. Nothing was run in the real working copy for this check, apart from the incident above.

### README commands

| Command | Where | Exit | Output |
|---|---|---:|---|
| `dotnet test tests/GridSystems.LogicTests/GridSystems.LogicTests.csproj` | Linux box | 0 | `net48` 82/82 and `net8.0` 82/82 |
| same | Windows PC, fresh worktree | 0 | `net48` 82/82 and `net8.0` 82/82 |
| `dotnet test tests/GridSystems.LogicTests/GridSystems.LogicTests.csproj -f net8.0` | Linux box | 0 | 82/82 |
| `dotnet test tests/GridSystems.GameTests/GridSystems.GameTests.csproj -c Release` without `SE_BIN` | Linux box | 0 | `SKIPPED: game DLLs unavailable (SE_BIN is not set).` |
| `dotnet test tests/AMSW.LogicTests/AMSW.LogicTests.csproj -c Release` without `SE_BIN` | Windows PC | 0 | same SKIPPED line |
| `pwsh -NoProfile -File tests/run-size-report.ps1` without `SE_BIN` | Linux box | 0 | `SKIPPED: deployed-size report needs the game DLLs` |
| `powershell -NoProfile -File tests/run-game-tests.ps1 -SeBin "<install>\Bin64"` (Windows-only) | Windows PC | 0 | GameTests 47 + 1, AMSW 93 + 4, AMSM 71 + 4 |
| `powershell -NoProfile -File tests/run-size-report.ps1 -SeBin "<install>\Bin64" -MutationCheck -RawHash` (Windows-only) | Windows PC, fresh worktree | 0 | LF counts, D-13 MATCH, raw hashes equal to the baseline |
| `git checkout -- ":(glob)**/Instructions.readme"` | Windows PC, existing clone | 0 | **Does not do what the README says.** 0 of 22 CRLF readmes rewritten. |

`IdentifyGameTypes` was not re-run in this phase.

### Leftover TODOs

No `TODO` or `FIXME` marker is left in `tests/`, `tests/README.md` or `.gitattributes`. The dev report lists:

| Item | Owner |
|---|---|
| Write `phase-10-test-report.md`; repeat the Windows checks | Tester (this report) |
| Confirm the existing-copy pack and the readme refresh | Tester (this report: the pack keeps the old `\r`, and the documented refresh does not work) |
| Merge PR #3 to #11 in order; check CI on each code head; phase 08 deferred until PR #1 lands | User |
| `skip_game_dlls` dispatch run and D-30 path | User |
| Close the project in `status.md` and `wrap-up.md`; record phase 08 if PR #1 is still open | Analyst |
| AMS bug fixes and dead-field cleanup; Flight Systems NEAR | Later project (user's call) |

### Carried forward, final status

| Item | Recorded? | Owner |
|---|---|---|
| `skip_game_dlls` `workflow_dispatch` run | Yes: `status.md` ("Waiting on") and `wrap-up.md` ("Deferred and open") | Someone with Actions write access (`status.md`); the phase 10 dev report says User |
| D-30 "build id unavailable" path | Yes: `status.md` and `wrap-up.md`, never run on CI | No explicit owner in `status.md` or `wrap-up.md`; the dev report assigns it to the User |
| `TickHoldHover` OBB leftover | Yes: `status.md` and `wrap-up.md`, part of the AMS fix candidate | Later project, the user's call |
| Artifact zip contents (phase 09) | Yes: `wrap-up.md`, "Not verified in phase 09" | No owner |
| How the game counts CRLF | Yes: `wrap-up.md`, same line | No owner. Less important now: fresh Windows packs are LF, so the CRLF difference only remains in existing copies until their readmes are rewritten |
| Broken pack on CI (phase 09, checked locally only) | Yes: `wrap-up.md`, same line | No owner |

### Judgment

- The LF rule itself works for fresh checkouts, on CI and on the PC, and the byte-identity proof holds.
- The existing-copy problem is real: an existing Windows copy keeps CRLF readmes and packs the old counts, silently, with a clean `git status`. The documented remedy does not solve it. This is a documentation defect, not a code defect, but the brief asks for the exact one-time fix to be documented.
- In-game testing: none needed. This phase changes docs, one attributes rule and an optional report switch.

## Issues

1. **Blocking:** the refresh documented in `tests/README.md` and D-47, `git checkout -- ":(glob)**/Instructions.readme"`, does not rewrite unchanged CRLF readmes in an existing Windows clone (0 of 22). It does discard a local edit in a readme. Replace it with a working refresh, for example deleting the readmes and then checking them out, and warn that local readme edits are lost.
2. Process: the main working copy was detached at `0825b81` by mistake and restored 14 seconds later. Status and HEAD are unchanged; the reflog keeps both entries.
3. Minor: the README's claim that plain `dotnet test` exits 1 on Linux is not true on a Linux machine with Mono.
4. The brief says 23 `Instructions.readme` files; the repo has 22.

## Notes for later

- The real working copy has LF `AMSW` and `AMSM` readmes and CRLF in the other 20. Until they are rewritten, packs of those other scripts from that copy count their `\r` characters.
- Carried forward: `skip_game_dlls`, D-30, `TickHoldHover`, artifact zip contents, CRLF counting, broken pack on CI.

## In-game testing

Not needed for this phase.

## Recommendation

Phase 10 is not clean. Fix the documented existing-clone refresh in `tests/README.md` and D-47, then re-test that point. The LF rule, the size proof, CI and the README content otherwise pass.

## Re-test (b15a4dc / 0ededc1)

Written by the tester after Dev's fix.

### Result

**CLEAN.** The blocking issue from the first test is fixed. `tests/refresh-readme-eol.ps1` refreshes clean CRLF `Instructions.readme` files to LF, skips a readme that has staged or unstaged changes, and touches no other path. The Windows re-test confirms this. Nothing blocking remains.

PR #11 is still open. Head `0ededc165c13bb9775dad36a85f6724a300b2d79`. Code head `b15a4dcb20f83f47d74f33b29407a7bd895a22ba`. Base `cursor/logic-tests-09-9037` at `23673cc`.

### Heads and diff

- `git show --stat 0ededc1`: only `docs/team/logic-tests/phase-10-dev-report.md` (118 insertions, 28 deletions), `[skip ci]`.
- Commits after `0825b81`: `d4655ae` (fix), `03d1c84` (temporary CI proof step), `b15a4dc` (removes that step), `0ededc1` (dev report).
- `git diff --stat 0825b81 0ededc1`:

```text
 docs/team/logic-tests/decisions.md           |   2 +-
 docs/team/logic-tests/phase-10-brief.md      |   4 +-
 docs/team/logic-tests/phase-10-dev-report.md | 146 ++++++++++++++++++++++-----
 docs/team/logic-tests/status.md              |   2 +-
 docs/team/logic-tests/wrap-up.md             |   4 +-
 tests/README.md                              |  10 +-
 tests/refresh-readme-eol.ps1                 |  61 +++++++++++
```

- Overall `git diff --stat 23673cc 0ededc1`: `.gitattributes`, `decisions.md`, `phase-10-brief.md`, `phase-10-dev-report.md`, `status.md`, `wrap-up.md`, `tests/README.md`, `tests/refresh-readme-eol.ps1`, `tests/run-size-report.ps1`. All are in the allowed set. The brief, `status.md` and `wrap-up.md` are under `docs/team/logic-tests/`.
- The workflow is unchanged against `0825b81` and against the base: the temporary proof step was removed on `b15a4dc`.
- No script folder, `Shared/`, `csproj` or `*.mdk.ini` change. No binary. No personal names, usernames or machine names in the added lines or commit messages.

### CI on b15a4dc

| Check | Result | How you know |
|---|---|---|
| PR run 53119218272 | Pass | `pull_request`, head `b15a4dc`, `success`. 09:26:57 to 09:33:38 UTC. Jobs `test` and `game-tests` `success`. The log checked out merge `63c18d3` of `b15a4dc` into `92d29e2`, which has the same tree as `23673cc`. |
| Push run 53119212676 | Pass | `push`, head `b15a4dc`, `success`. 09:26:54 to 09:31:22 UTC. |
| Game-free | Pass | Both runs: `net48` 82/82 and `net8.0` 82/82. |
| Game projects | Pass | Both runs: GameTests 47 passed, 1 skipped, 48 total. AMSW 93 passed, 4 skipped, 97 total. AMSM 71 passed, 4 skipped, 75 total. |
| Skips | Pass | The same 9 skips: 8 `bug:` and 1 `test-time only:`. |
| Size step | Pass | Both runs: AMSW 97995 OK, AMSM 95544 OK, Flight Systems 99347 NEAR, D-13 MATCH for all three. Mutation checks: changed character DIFFERENT, added GS line MATCH. |

Dev's proof run 53117810331 (`03d1c84`) was read. It reports 22 of 22 CRLF readmes before the refresh, the old checkout leaving 21 CRLF and discarding the edit, then `Refreshed 21, skipped 1`, the edit kept, the staged dummy kept, and raw hashes equal to the baseline. That run was not trusted on its own; the same behavior was reproduced on the PC below.

### Script review: tests/refresh-readme-eol.ps1

Read in full (61 lines).

- Line 13: `$ErrorActionPreference = "Stop"`.
- Lines 15–18: finds the repo root with `git rev-parse --show-toplevel`. If that fails or is empty, `Write-Error "Not inside a git working copy."`. Outside a repo on the PC the script exited 1 and changed nothing. In Windows PowerShell 5.1 the visible error is git's `fatal: not a git repository`, because the native stderr becomes an error record under `Stop` before the script's own message. It still refuses safely.
- Line 20: `Set-Location -LiteralPath $repoRoot`, so running it from a subdirectory works. Confirmed on the PC from `AMSW/Domain`.
- Line 22: `$tracked = @(& git ls-files -- ":(glob)**/Instructions.readme")`. This lists tracked files only. Untracked files are not listed.
- Lines 33–35: a second guard, `if ($rel -notmatch '(^|/)Instructions\.readme$')`, stops with an error on any other path. In this tree `git ls-files` returns exactly the 22 `Instructions.readme` files and no other file with a similar name.
- Lines 37–47: `git diff --name-only -- $rel` and `git diff --cached --name-only -- $rel`. If either names the file, it prints `WARNING: SKIPPED ...` and continues. A readme with an unstaged or staged change is left alone, in the working tree and in the index.
- Lines 49–52: `$full = Join-Path $repoRoot ...` and `Remove-Item -LiteralPath $full -Force`, only when the file exists. `-LiteralPath` does not expand wildcards. There is no `-Recurse` and no glob in the delete.
- Line 53: `& git checkout HEAD -- $rel`. The path is passed as one argument, so names with spaces (`Auto CTC Setup`, `Where's Waldo`) are handled. It restores from `HEAD`, and the `eol=lf` attribute writes LF. Lines 54–56 stop on a checkout failure.
- Line 61: prints `Refreshed N, skipped M`. Exit code 0 on success.
- The script does not stage anything, and it does not run reset, stash or renormalize.
- Limit: a clean readme is deleted and checked out even when it is already LF, and it is counted as refreshed. A second run therefore reports the same refreshed count, although no content changes.
- Limit: the dirty check uses `git diff`, which compares content. A readme whose only change is line endings, or which has the assume-unchanged or skip-worktree bit, is treated as clean and rewritten from `HEAD`. For line endings that is the intended result.

Verdict: the script can only delete and rewrite tracked files named exactly `Instructions.readme`, and only those without staged or unstaged changes.

### Windows re-test

Safety: standalone `git clone` folders in `%TEMP%` (`st10r-clone`, `st10r-clone2`), not worktrees of the main copy. Every git call used `git -C <clone>`. Before each checkout, add, refresh and pack, the command checked that `git rev-parse --show-toplevel` equalled the clone path. Space Engineers was not running.

Clone 1, `core.autocrlf=true`:

- Checked out `6ca9e5b`, full hash verified as `6ca9e5b49127f05232989dcf2013e04ec30df1cb`. All 22 readmes `w/crlf`.
- Moved to `b15a4dc`. All 22 readmes still `w/crlf`, `git status` clean.
- Unstaged dummy edit `LOCAL EDIT` in `BB sender/Instructions.readme`. Dummy line appended to `tests/size-baseline.txt` and staged. Status: ` M "BB sender/Instructions.readme"` and `M  tests/size-baseline.txt`.
- Hashes of all 402 tracked and untracked files recorded, plus `git diff --cached`.
- First invocation was cut off by the tester's own PowerShell wrapper: it ran with `$ErrorActionPreference = 'Stop'` and treated git's stderr warning `CRLF will be replaced by LF` as a terminating error, which stopped the child after 4 readmes. Those 4 were already LF. The script itself did not fail. The run was repeated through `cmd`, exit 0:

```text
REFRESHED AMSM/Instructions.readme
...
warning: in the working copy of 'BB sender/Instructions.readme', CRLF will be replaced by LF the next time Git touches it
WARNING: SKIPPED BB sender/Instructions.readme: staged or unstaged changes; left unchanged
...
REFRESHED Where's Waldo/Instructions.readme
Refreshed 21, skipped 1
```

- Hash comparison before vs after, all 402 files: 21 changed, all of them `Instructions.readme`. `BB sender/Instructions.readme` unchanged, edit kept. No new paths. 0 non-readme files changed.
- After: 21 readmes `w/lf`, `BB sender/Instructions.readme` `w/crlf` with the edit. Status unchanged. `git diff --cached` identical.
- Second run: exit 0, `Refreshed 21, skipped 1` again. 0 files changed. Content is idempotent; the reported count is not 0, because clean readmes are rewritten and counted even when already LF.
- Pack: `run-size-report.ps1 -SeBin <Bin64> -MutationCheck -RawHash` with temporary `APPDATA` and `LOCALAPPDATA`, exit 0.

```text
AMSM                    95544       4456 OK       MATCH
AMSW                    97995       2005 OK       MATCH
BB sender                1860      98140 OK
Flight Systems          99347        653 NEAR     MATCH
RAW AMSW chars=97995 bytes=116720 cr=0 sha256=387a9c019f63c13e8a74f9d835caf5876a8a443ee670c436e41e276054cdaafe
RAW AMSM chars=95544 bytes=109782 cr=0 sha256=c7baf5ff8e6c64900b64432344070b4bf6bebf6b45447ab0852acc4fd553d128
RAW Flight Systems chars=99347 bytes=113622 cr=0 sha256=4a013a55351259105785303ccbf5a174cb1009701484ea51c1aec779a1dc6d21
```

The raw hashes equal `tests/size-baseline.txt`. BB sender is 1,860 instead of 1,840 because its skipped readme still holds the dummy edit and CRLF.

Clone 2, `core.autocrlf=true`: fresh clone at `6ca9e5b` (22 CRLF), moved to `b15a4dc` (still 22 CRLF, status clean).

- Staged edit: `STAGED EDIT` appended to `MotherShip/Instructions.readme` and staged (`M  MotherShip/Instructions.readme`).
- Run from the subdirectory `AMSW/Domain`, exit 0: `WARNING: SKIPPED MotherShip/Instructions.readme: staged or unstaged changes; left unchanged`, `Refreshed 21, skipped 1`.
- After: 21 LF, MotherShip CRLF. Working-tree hash and index blob of the staged readme unchanged, staged edit kept. Status still only `M  MotherShip/Instructions.readme`.
- Outside a repo (`%TEMP%\st10r-outside`): exit 1, nothing written.

### Real working copy, read-only

- Branch `refactor/consolidate-system-scripts`, HEAD `32eeff1`. No staged or unstaged change touches an `Instructions.readme`. No untracked readme. No assume-unchanged or skip-worktree bit on a readme.
- 20 readmes are CRLF. `AMSW/Instructions.readme` and `AMSM/Instructions.readme` are LF. None is edited.
- The checked-out commit has neither the `eol=lf` rule nor `tests/refresh-readme-eol.ps1`, so the script cannot be run there as things stand.
- Once that working copy is on a commit that contains the rule and the script, and no readme has a local edit, the script would be safe: it would rewrite only the 22 tracked readmes from `HEAD` as LF, skip none, and leave the staged PR #1 files, the unstaged script edits and the untracked json files alone. The 20 CRLF readmes would become LF; the two LF readmes would be rewritten with the same LF content.
- If the script were copied into the current checkout, which has no `eol=lf` rule, `git checkout HEAD` would write the readmes with the current `core.autocrlf=true` behavior, so it would not make them LF. Run it only after the rule is in the checked-out commit.

### Smaller fixes

| Item | Result | Evidence |
|---|---|---|
| Brief readme count | Pass | `phase-10-brief.md` now says 22 in both places, and notes that Flight Systems and GimbalCockpit have none. `git ls-files` lists 22. |
| README Linux `dotnet test` note | Pass | Now: "Plain `dotnet test` also builds `net48`, and that target exits 1 when Mono is not installed." |
| Owners for D-30 | Pass | `status.md` line 53 and `wrap-up.md` line 88: "(owner: the user)". |
| Owners for the unverified phase 09 items | Pass, with a note | `wrap-up.md` line 90 names "owner: tester, optional" for the artifact zip contents, a broken pack on CI, and how the game counts CRLF. `status.md` does not list those three items, so it names no owner for them. |
| D-47 and README point to the script, with the warning | Pass | D-47 now says the old checkout rewrites 0 clean CRLF readmes and discards a dirty readme's edit, and names `tests/refresh-readme-eol.ps1` and its skip rule. `tests/README.md` documents the script and warns against a bare `git checkout` or `git restore` of the readmes and against deleting them by hand. |

### Main working copy and deployed scripts

- Before: branch `refactor/consolidate-system-scripts`, HEAD `32eeff192cfba63e87f4faa578f79024ef19a1d1`, reflog tip `32eeff1 HEAD@{2027-01-01 08:58:57 +0000}` (the restore from the earlier incident). Status: the same 3 unstaged, 7 staged and 8 untracked files as before.
- After: same branch, same HEAD, same reflog tip, no new reflog entries. Status and full reflog identical to the before snapshots (diff count 0). No git write command, refresh or pack ran in the main working copy.
- Deployed scripts: 53 files under `%APPDATA%\SpaceEngineers\IngameScripts\local`. Before and after lists are identical (diff count 0, same list SHA-256 `7FD476CC...C47438`).

### Cleanup

Both standalone clones, the temporary `APPDATA` and `LOCALAPPDATA` folders, the outside-repo folder and the temporary listings were removed. No worktree was added, so no prune was needed. `git worktree list` shows only the main copy and an unrelated existing worktree.

### Issues

None blocking.

- Minor: a second run reports `Refreshed 21, skipped 1` rather than 0, because clean readmes are rewritten and counted even when already LF. Content does not change.
- Minor: outside a repo, Windows PowerShell 5.1 shows git's `fatal: not a git repository` instead of the script's own message. It exits 1 and changes nothing.
- Note: the unverified phase 09 items have an owner in `wrap-up.md` only.

### Recommendation

Phase 10 is clean after the fix.
