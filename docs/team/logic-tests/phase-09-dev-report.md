# Phase 09 Dev report

Phase: 09 — Deployed-size report and automatic D-13 byte-identity check (informational), plus the cheap phase 07 follow-ups.
Branch: `cursor/logic-tests-09-9037`
Base: `cursor/logic-tests-07-e552` at `9301864` (PR #9 still open; PR #8, PR #7, PR #6, PR #5, PR #4 and PR #3 still open; D-44)
PR: https://github.com/Lunatricky/SE-script-GridSystems/pull/10

This phase is not marked done. Phase 08 was not started. Phase 10 was not started. No script code was changed.

The final commit changes only this report file and was pushed with `[skip ci]`, so the runs on X are the final-head runs for all code.

## What changed

Code and config:

- `tests/AMSM.LogicTests/ShaftPlanLayoutTests.cs`: the lattice Storage round trip now checks the exact `F|` and `U|` contents and order. A new fact serializes two live assignments and checks the exact `A|` owner and index, then `TryGetOwner` after load.
- `tests/run-size-report.ps1`: packs the 24 MDK2 script projects with a temp `APPDATA`, writes untracked `<Name>.mdk.local.ini` files at run time, counts each deployed `script.cs`, and checks D-13 hashes for AMSW, AMSM and Flight Systems.
- `tests/size-baseline.txt`: hashes and counts only. No script text.
- `tests/README.md`: size report, baseline refresh, and the local script.
- `.github/workflows/logic-tests.yml`: informational size steps at the end of `game-tests`, with `continue-on-error`. Artifact `TestResults-size` holds only `size-report.csv`.

Docs:

- `docs/team/logic-tests/decisions.md` (D-45)
- `docs/team/logic-tests/phase-09-dev-report.md` (this file)

No file under a script folder, `Shared/`, any script `csproj` or `*.mdk.ini` was edited. `.gitignore` was not changed. No `*.mdk.local.ini` is in the diff. No `.dll`, `.exe`, `.pdb` or deployed `script.cs` is in the diff.

D-13 holds by scope: the diff touches nothing compiled into AMSW, AMSM or Flight Systems. Proof (b) also ran on CI and showed `MATCH` for all three.

## MDK2 on windows-latest

MDK2 packs on `windows-latest` with the cached 19-DLL subset. Logged as D-45.

CI command, after the game tests, with `SE_BIN` set:

```text
pwsh -NoProfile -File tests/run-size-report.ps1 -SeBin $env:SE_BIN -OutDir size-report-out -MutationCheck
```

The script writes each untracked `<Name>.mdk.local.ini` with `binarypath` pointing at `SE_BIN` and `output` pointing at the temp deploy folder, sets `APPDATA` to that temp tree, then runs `dotnet build <Name>.csproj -c Release` for each of the 24 scripts. Test projects are not built in this step. Local ini files are deleted afterwards.

`Mal.Mdk2.References` 2.2.9 also names `VRage.Audio.dll`, `VRage.Render11.dll` and `VRage.Scripting.dll`. Those three are not in the 19-file subset. A local pack of AMSW against the subset and against the full Dedicated Server folder produced the same stripped hash, so the subset was left unchanged.

The local fallback script is still in the tree for the tester. CI did not need to skip the size step.

When `SE_BIN` is unset, the script prints `SKIPPED: deployed-size report needs the game DLLs` and exits 0. A local pack against an empty DLL folder reported `FAILED` for every script and still exited 0.

## Size table

From the PR run on X. The push run printed the same counts, headroom and flags. No script is `OVER`. Flight Systems is `NEAR` (headroom 653).

| Script | Chars | Headroom | Status | D-13 |
| --- | ---: | ---: | --- | --- |
| AMSM | 95570 | 4430 | OK | MATCH |
| AMSW | 97998 | 2002 | OK | MATCH |
| Auto CTC Setup | 3837 | 96163 | OK | |
| BB receiver | 2495 | 97505 | OK | |
| BB sender | 1845 | 98155 | OK | |
| BurstBroadcast | 3974 | 96026 | OK | |
| Combat Drone | 27033 | 72967 | OK | |
| Combat Systems | 12749 | 87251 | OK | |
| Dock Control | 23703 | 76297 | OK | |
| Dock Pilot | 42363 | 57637 | OK | |
| Flight Systems | 99347 | 653 | NEAR | MATCH |
| GimbalCockpit | 7582 | 92418 | OK | |
| IGC Radar Relay | 7103 | 92897 | OK | |
| IGCRelay | 4419 | 95581 | OK | |
| MissileGuidance | 59507 | 40493 | OK | |
| MotherShip | 54407 | 45593 | OK | |
| Railgun GAU | 62070 | 37930 | OK | |
| Raycast Test | 7378 | 92622 | OK | |
| RotorSkid | 9724 | 90276 | OK | |
| Sensor Detection | 1664 | 98336 | OK | |
| Ship manager | 9061 | 90939 | OK | |
| SmartGridAI | 15038 | 84962 | OK | |
| TargetControl | 71363 | 28637 | OK | |
| Where's Waldo | 1469 | 98531 | OK | |

The 2026-12-30 values were from a local PR #2 build: AMSW about 99,723 (277 spare) and Flight Systems about 99,383 (617 spare). This base has no `GS:` stamp. PR #2 recorded the stamp as +36 characters, so the same builds without the stamp would be about 99,687 and 99,347.

- Flight Systems on this head is 99,347, which matches that unstamped 2026-12-30 figure. Headroom is 653, so the script is `NEAR`.
- AMSW on this head is 97,998 (2,002 spare). That is 1,689 below the unstamped 2026-12-30 figure of about 99,687. The stamp does not explain the gap. This phase changed no AMSW source. The current count is the MDK2 Release pack on `windows-latest` against Dedicated Server build `26815074`, after the newline strip.
- AMSM on this head is 95,570. The 2026-12-29 cleanup note was 94,930.

A Linux pack of the same sources counted AMSW 97,995 and AMSM 95,544. The D-13 hashes still matched, because the hash normalizes line endings. The `chars` field is `[IO.File]::ReadAllText(...).Length` of the deployed file, so Windows CRLF adds a few characters. CI counts are the ones that decide `NEAR` / `OVER`.

## Baseline and D-13

`tests/size-baseline.txt` was created from commit `93018648e6f3253ce13acda3961fbe2e8b19d12f`. Script sources on this head are the same as that commit.

```text
AMSW 387a9c019f63c13e8a74f9d835caf5876a8a443ee670c436e41e276054cdaafe 97995
AMSM c7baf5ff8e6c64900b64432344070b4bf6bebf6b45447ab0852acc4fd553d128 95544
Flight Systems 4a013a55351259105785303ccbf5a174cb1009701484ea51c1aec779a1dc6d21 99347
```

The stored `chars` values are from the Linux pack that created the file. CI compares hashes, not those stored counts. Both CI runs on X printed `MATCH` for AMSW, AMSM and Flight Systems.

Mutation checks on CI, scratch copies, not committed. PR run on X:

```text
MUTATION changed-character: DIFFERENT
  baseline 387a9c019f63c13e8a74f9d835caf5876a8a443ee670c436e41e276054cdaafe
  mutated  aac17445d3c63b46918b0a4fe935aa0e9124e4b04e96109920c19026855eafd2
MUTATION added-GS-line: MATCH
  baseline 387a9c019f63c13e8a74f9d835caf5876a8a443ee670c436e41e276054cdaafe
  with GS  387a9c019f63c13e8a74f9d835caf5876a8a443ee670c436e41e276054cdaafe
MUTATION reverted: deployed AMSW script unchanged
```

The push run on X printed the same mutation lines.

## Phase 07 notes

- `Storage_round_trip_exact_P_old_headers_and_P_after_F` now asserts `F|-1,0;1,0`, `A|` and `U|0,0` before and after load. Those are the exact `q,r` lists and order after Begin, OpenRing(1), assign `(0,0)`, and finish `(0,0)` on the brick lattice used by that test.
- `Storage_round_trip_populated_A_keeps_owner_and_index` assigns two cells, asserts `A|0,0,42,1;-1,0,43,2`, `F|0,-1;0,1;1,0` and `U|`, reloads with `DeserializeLine`, and checks `TryGetOwner` for workers 42 and 43.

AMSM rose from 70 passed / 74 total to 71 passed / 75 total.

## Extra CI time

The size step is the added work.

- PR game-tests size step on X: 07:36:09Z to 07:39:26Z (197 s).
- Push game-tests size step on X: 07:36:36Z to 07:40:53Z (257 s).

Both size steps stayed under about 5 minutes. Phase 07 PR wall time was 84 s. This phase's PR wall time is 268 s, mostly the size step.

## CI on head X

X = `2211653099418a11684e3b85736d820ab8e1ef33`

The final commit changes only this report file and was pushed with `[skip ci]`, so the runs on X are the final-head runs for all code.

- PR run: https://github.com/Lunatricky/SE-script-GridSystems/actions/runs/53107669278 — success, wall time 268 s (`created_at` 2027-01-01T07:35:04Z to `updated_at` 2027-01-01T07:39:32Z)
- Push run: https://github.com/Lunatricky/SE-script-GridSystems/actions/runs/53107664821 — success, wall time 359 s (`created_at` 2027-01-01T07:35:02Z to `updated_at` 2027-01-01T07:41:01Z)

Both game jobs: `Cache hit for: se-ds-dlls-298740-26815074-n19-eb1cec52`. `se-bin` size 26821304 bytes, build id `26815074`.

PR run counts:

- Game-free `net48`: `Passed!  - Failed:     0, Passed:    82, Skipped:     0, Total:    82, Duration: 312 ms - GridSystems.LogicTests.dll (net48)`
- Game-free `net8.0`: `Passed!  - Failed:     0, Passed:    82, Skipped:     0, Total:    82, Duration: 72 ms - GridSystems.LogicTests.dll (net8.0)`
- `GridSystems.GameTests`: Total tests: 48, Passed: 47, Skipped: 1
- `AMSW.LogicTests`: Total tests: 97, Passed: 93, Skipped: 4 (`IGC setup: yes`)
- `AMSM.LogicTests`: Total tests: 75, Passed: 71, Skipped: 4

Push run counts: same. Game-free `net48` 82/82 in 333 ms, `net8.0` 82/82 in 71 ms.

Skip list on X (PR and push, same): the nine skips from phase 07. No new skip.

- `GridSystems.GameTests.ScriptIniRuleTests.R3_ForeignByteForByte` — `bug: foreign sections rebuilt key by key; comments, blank lines and position lost`
- AMSW and AMSM `R3_ForeignByteForByte` — same reason
- AMSW and AMSM `R3_EmptyForeignSectionKept` — `bug: empty foreign section dropped because the snapshot is per key`
- AMSW and AMSM `R4_BrokenHeaderOnlyText` — `bug: header not treated as own section in MentionsOwnedSection`
- AMSM `D_4_9_under_de_DE_is_rejected` — `test-time only: not reachable in game (PB scripts run under InvariantCulture, D-36); D|4.9 under de-DE parses as 49`
- AMSW `TryParseObb_weak_axes_leave_defaults` — `bug: TryParseObb magnitude rejection leaves parsed f/u/h instead of Forward/Up/Zero`

Game-free artifact upload: 2 files. Game artifact upload: 3 files. Size artifact upload: 1 file (`size-report.csv`).

## Local commands and results

Linux agent. Game projects ran under Mono against Dedicated Server DLLs.

```text
dotnet test tests/GridSystems.LogicTests/GridSystems.LogicTests.csproj -c Release -f net8.0 --nologo
```

```text
Passed!  - Failed:     0, Passed:    82, Skipped:     0, Total:    82, Duration: 99 ms - GridSystems.LogicTests.dll (net8.0)
```

```text
SE_BIN=<DedicatedServer64> dotnet test tests/GridSystems.GameTests/GridSystems.GameTests.csproj -c Release --nologo
SE_BIN=<DedicatedServer64> dotnet test tests/AMSW.LogicTests/AMSW.LogicTests.csproj -c Release --nologo
SE_BIN=<DedicatedServer64> dotnet test tests/AMSM.LogicTests/AMSM.LogicTests.csproj -c Release --nologo
```

```text
Passed!  - Failed:     0, Passed:    47, Skipped:     1, Total:    48, Duration: 331 ms - GridSystems.GameTests.dll (net48)
Passed!  - Failed:     0, Passed:    93, Skipped:     4, Total:    97, Duration: 797 ms - AMSW.LogicTests.dll (net48)
Passed!  - Failed:     0, Passed:    71, Skipped:     4, Total:    75, Duration: 8 s - AMSM.LogicTests.dll (net48)
```

```text
pwsh -NoProfile -File tests/run-size-report.ps1 -SeBin <19-DLL subset> -MutationCheck
```

That local run packed all 24 scripts, printed `MATCH` after the baseline was written, and printed the same two mutation results as CI. Counts on Linux were a few characters lower for some scripts, as noted above.

## Diff stat

Before this report file:

```text
git diff --stat cursor/logic-tests-07-e552...HEAD
 .github/workflows/logic-tests.yml             |  28 ++
 docs/team/logic-tests/decisions.md            |   6 +
 tests/AMSM.LogicTests/ShaftPlanLayoutTests.cs |  70 +++++
 tests/README.md                               |  26 ++
 tests/run-size-report.ps1                     | 410 ++++++++++++++++++++++++++
 tests/size-baseline.txt                       |   8 +
 6 files changed, 548 insertions(+)
```

## Unclear, skipped, or partly done

- `workflow_dispatch` with `skip_game_dlls` was not run. It stays carried forward.
- The tester still needs to run `tests/run-size-report.ps1` on the user's Windows PC from a clean worktree with a temp `APPDATA`, compare counts with CI, and confirm the real `%APPDATA%\SpaceEngineers\IngameScripts\local` timestamps are unchanged.
- The tester still needs to write `phase-09-test-report.md`.
- Phase 09 is not marked done. Phase 08 and phase 10 were not started.

## Open questions

- Flight Systems is `NEAR` at 99,347 characters (653 spare) on this unstamped base. After PR #2 the stamp adds about 36 characters.
- AMSW is 97,998 on CI, not the 2026-12-30 figure of about 99,723. The stamp accounts for only about 36 of that gap.
- `skip_game_dlls` and the D-30 "build id unavailable" path stay open in `status.md`.
