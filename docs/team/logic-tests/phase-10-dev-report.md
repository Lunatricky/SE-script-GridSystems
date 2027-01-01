# Phase 10 Dev report

Phase: 10 — Wrap-up. A complete test how-to, plus stable size counts across line endings.
Branch: `cursor/logic-tests-10-3f6b`
Base: `cursor/logic-tests-09-9037` at `23673cc` (PR #10 still open; PR #9, PR #8, PR #7, PR #6, PR #5, PR #4 and PR #3 still open; D-46)
PR: https://github.com/Lunatricky/SE-script-GridSystems/pull/11

This phase is not marked done. Phase 08 was not started. No script code was changed.

The final commit changes only this report file and was pushed with `[skip ci]`, so the runs on X are the final-head runs for all code.

## What changed

Code and config:

- `tests/README.md`: complete how-to. What runs where, local runs with and without `SE_BIN`, the guard, skip conventions and the 9-skip table, adding tests for a new script (D-26, D-12), culture (D-36), and the size report.
- `.gitattributes`: appended a comment and `Instructions.readme text eol=lf`. No other line changed.
- `tests/run-size-report.ps1`: optional `-RawHash` switch. Default output is unchanged.

Docs:

- `docs/team/logic-tests/decisions.md` (D-47)
- `docs/team/logic-tests/phase-10-dev-report.md` (this file)

No file under a script folder, `Shared/`, any script `csproj` or `*.mdk.ini` was edited. The workflow file is unchanged against the base. `.gitignore` was not changed. No `*.mdk.local.ini` is in the diff. No `.dll`, `.exe`, `.pdb` or deployed `script.cs` is in the diff.

Temporary CI proof steps ran on `5769dbd` and `463b5a2` and were removed before X. The brief allowed a workflow change if needed; the Linux agent needed `windows-latest` for the raw hashes and the existing-clone check.

D-13 holds by proof (b) on CI: `MATCH` for AMSW, AMSM and Flight Systems. After the LF rule, the Windows raw hashes of those three deployed files equal `tests/size-baseline.txt`.

## README sections

`tests/README.md` now has:

- What runs where: four assemblies, `SE_BIN`, the `test` and `game-tests` jobs, artifacts `TestResults`, `TestResults-game` and `TestResults-size`.
- Run locally without `SE_BIN`, with `SE_BIN`, and on Linux with `-f net8.0`.
- Culture (D-36, D-40).
- The guard: what `GameFreeGuard` checks, the failure text, and moving the file to a game-DLL project.
- Skip conventions and the 9 current skips, with the 17 skip attributes explained.
- Add tests for a new script, including D-26 wrappers and D-12.
- Add a linked source file.
- Size report, Windows `NEAR` / `OVER`, the LF rule, the existing-clone refresh, `-RawHash`, and baseline refresh.

## `.gitattributes` proof

The rule was kept. All keep conditions held.

There are 22 `Instructions.readme` files, not 23. Flight Systems and GimbalCockpit have none. The blobs in git have no CR. `git add --renormalize .` staged nothing after the rule landed.

### Raw hashes and chars

Windows `windows-latest`, `core.autocrlf=true`. Raw SHA-256 is the file bytes, with no line-ending normalization.

Before, PR #10 code plus the `-RawHash` switch, CI 53113050016 on `5769dbd`:

```text
RAW AMSW chars=97998 bytes=116723 cr=3 sha256=abfe7a11e6d23dabe9e66f4a7a5ffc4af299b66530843a7523713c2b517ed895
RAW AMSM chars=95570 bytes=109808 cr=26 sha256=53ee57ff07c200b54124468102b4ffd791c5c58037868561d87e483112dbf238
RAW Flight Systems chars=99347 bytes=113622 cr=0 sha256=4a013a55351259105785303ccbf5a174cb1009701484ea51c1aec779a1dc6d21
```

After the rule, CI 53114239572 and 53114232787 on `463b5a2`:

```text
RAW AMSW chars=97995 bytes=116720 cr=0 sha256=387a9c019f63c13e8a74f9d835caf5876a8a443ee670c436e41e276054cdaafe
RAW AMSM chars=95544 bytes=109782 cr=0 sha256=c7baf5ff8e6c64900b64432344070b4bf6bebf6b45447ab0852acc4fd553d128
RAW Flight Systems chars=99347 bytes=113622 cr=0 sha256=4a013a55351259105785303ccbf5a174cb1009701484ea51c1aec779a1dc6d21
```

The after hashes equal `tests/size-baseline.txt`. AMSW dropped 3 characters, AMSM dropped 26, Flight Systems was unchanged. D-13 printed `MATCH` for all three, before and after.

A Linux pack on this agent, before and after, already had those after hashes and 0 CR.

### Size table, all 24 scripts

Windows counts. Before is CI 53113050016. After is CI 53114975685 on X. Drop equals the readme line count. Flight Systems and GimbalCockpit have no readme and did not drop.

| Script | Before | After | Drop | Readme lines |
| --- | ---: | ---: | ---: | ---: |
| AMSM | 95570 | 95544 | 26 | 26 |
| AMSW | 97998 | 97995 | 3 | 3 |
| Auto CTC Setup | 3837 | 3832 | 5 | 5 |
| BB receiver | 2495 | 2490 | 5 | 5 |
| BB sender | 1845 | 1840 | 5 | 5 |
| BurstBroadcast | 3974 | 3969 | 5 | 5 |
| Combat Drone | 27033 | 27031 | 2 | 2 |
| Combat Systems | 12749 | 12744 | 5 | 5 |
| Dock Control | 23703 | 23701 | 2 | 2 |
| Dock Pilot | 42363 | 42361 | 2 | 2 |
| Flight Systems | 99347 | 99347 | 0 | 0 |
| GimbalCockpit | 7582 | 7582 | 0 | 0 |
| IGC Radar Relay | 7103 | 7098 | 5 | 5 |
| IGCRelay | 4419 | 4414 | 5 | 5 |
| MissileGuidance | 59507 | 59498 | 9 | 9 |
| MotherShip | 54407 | 54391 | 16 | 16 |
| Railgun GAU | 62070 | 62065 | 5 | 5 |
| Raycast Test | 7378 | 7376 | 2 | 2 |
| RotorSkid | 9724 | 9719 | 5 | 5 |
| Sensor Detection | 1664 | 1659 | 5 | 5 |
| Ship manager | 9061 | 9056 | 5 | 5 |
| SmartGridAI | 15038 | 15033 | 5 | 5 |
| TargetControl | 71363 | 71344 | 19 | 19 |
| Where's Waldo | 1469 | 1464 | 5 | 5 |

On X, Flight Systems is `NEAR` (653 spare). AMSW is 97,995 (2,005 spare). AMSM is 95,544 (4,456 spare). Nothing is `OVER`. D-13 is `MATCH` for AMSW, AMSM and Flight Systems.

### Existing Windows clone

Simulated on `windows-latest` CI 53114239572: clone with `core.autocrlf=true`, checkout `23673cc`, then checkout `463b5a2`.

```text
CLONE pre HEAD=23673ccfeb6b10bc3300425078bebf14025f052e autocrlf=true
CLONE pre AMSW readme bytes=158 cr=3
CLONE pre status:
CLONE post HEAD=463b5a2d74f94485f185b67e72ce87570a33a2ba
CLONE post AMSW readme bytes=158 cr=3
CLONE post status:
CLONE post status clean
```

`git status` did not show the readmes as modified. Git did not rewrite the unchanged blobs, so the working-tree AMSW readme stayed CRLF. A pack from that working copy can still count the old `\r` until the files are rewritten.

`git status` needs no fix. If the readmes have no local edits, refresh only those files:

```text
git checkout -- ":(glob)**/Instructions.readme"
```

Do not reset, stash, or renormalize the rest of the working copy. That refresh is documented in `tests/README.md`. The tester still needs to repeat the existing-clone check on a Windows PC.

Logged as D-47.

## Commands and outputs

Linux agent, unless marked Windows-only.

```text
dotnet test tests/GridSystems.LogicTests/GridSystems.LogicTests.csproj -c Release -f net8.0 --nologo
```

```text
Passed!  - Failed:     0, Passed:    82, Skipped:     0, Total:    82, Duration: 80 ms - GridSystems.LogicTests.dll (net8.0)
```

```text
dotnet test tests/GridSystems.LogicTests/GridSystems.LogicTests.csproj -c Release --nologo
```

On this agent, Mono ran `net48` as well:

```text
Passed!  - Failed:     0, Passed:    82, Skipped:     0, Total:    82, Duration: 505 ms - GridSystems.LogicTests.dll (net48)
Passed!  - Failed:     0, Passed:    82, Skipped:     0, Total:    82, Duration: 60 ms - GridSystems.LogicTests.dll (net8.0)
```

Without `SE_BIN`:

```text
dotnet test tests/GridSystems.GameTests/GridSystems.GameTests.csproj -c Release --nologo
dotnet test tests/AMSW.LogicTests/AMSW.LogicTests.csproj -c Release --nologo
dotnet test tests/AMSM.LogicTests/AMSM.LogicTests.csproj -c Release --nologo
```

```text
SKIPPED: game DLLs unavailable (SE_BIN is not set).
```

Each exited 0.

```text
pwsh -NoProfile -File tests/run-size-report.ps1
```

```text
SKIPPED: deployed-size report needs the game DLLs
```

Exit 0.

```text
git add --renormalize .
```

Staged nothing on a clean tree, before and after the rule.

With Dedicated Server DLLs on this Linux agent:

```text
dotnet run --project tests/IdentifyGameTypes/IdentifyGameTypes.csproj -c Release -- <DedicatedServer64>
```

```text
VRage.Game.ModAPI.Ingame.Utilities.MyIni -> VRage.Game.dll (assembly VRage.Game)
VRageMath.Vector3D -> VRage.Math.dll (assembly VRage.Math)
Sandbox.ModAPI.Ingame.MyGridProgram -> Sandbox.Common.dll (assembly Sandbox.Common)
Sandbox.ModAPI.IMyGridProgram -> Sandbox.Common.dll (assembly Sandbox.Common)
Sandbox.ModAPI.Ingame.IMyProgrammableBlock -> Sandbox.Common.dll (assembly Sandbox.Common)
Sandbox.ModAPI.Ingame.IMyIntergridCommunicationSystem -> Sandbox.Common.dll (assembly Sandbox.Common)
```

```text
SE_BIN=<DedicatedServer64> dotnet test tests/GridSystems.GameTests/GridSystems.GameTests.csproj -c Release --nologo
SE_BIN=<DedicatedServer64> dotnet test tests/AMSW.LogicTests/AMSW.LogicTests.csproj -c Release --nologo
SE_BIN=<DedicatedServer64> dotnet test tests/AMSM.LogicTests/AMSM.LogicTests.csproj -c Release --nologo
```

```text
Passed!  - Failed:     0, Passed:    47, Skipped:     1, Total:    48, Duration: 320 ms - GridSystems.GameTests.dll (net48)
Passed!  - Failed:     0, Passed:    93, Skipped:     4, Total:    97, Duration: 724 ms - AMSW.LogicTests.dll (net48)
Passed!  - Failed:     0, Passed:    71, Skipped:     4, Total:    75, Duration: 8 s - AMSM.LogicTests.dll (net48)
```

```text
pwsh -NoProfile -File tests/run-game-tests.ps1 -SeBin <DedicatedServer64>
```

Same counts, exit 0.

```text
pwsh -NoProfile -File tests/run-size-report.ps1 -SeBin <19-DLL subset> -MutationCheck -RawHash
```

Linux after the rule: AMSW 97995, AMSM 95544, Flight Systems 99347, D-13 `MATCH`, raw hashes equal the baseline.

Windows-only, left to the tester:

```text
dotnet test tests/GridSystems.LogicTests/GridSystems.LogicTests.csproj
dotnet test tests/GridSystems.GameTests/GridSystems.GameTests.csproj -c Release
dotnet test tests/AMSW.LogicTests/AMSW.LogicTests.csproj -c Release
dotnet test tests/AMSM.LogicTests/AMSM.LogicTests.csproj -c Release
powershell -NoProfile -File tests/run-game-tests.ps1
powershell -NoProfile -File tests/run-game-tests.ps1 -SeBin "C:\Program Files (x86)\Steam\steamapps\common\SpaceEngineers\Bin64"
powershell -NoProfile -File tests/run-size-report.ps1 -SeBin "C:\Program Files (x86)\Steam\steamapps\common\SpaceEngineers\Bin64"
powershell -NoProfile -File tests/run-size-report.ps1 -SeBin "C:\Program Files (x86)\Steam\steamapps\common\SpaceEngineers\Bin64" -RawHash
git checkout -- ":(glob)**/Instructions.readme"
```

CI on `windows-latest` already ran the `dotnet test` lines, the size report, and `-RawHash` on the proof heads.

## CI on head X

X = `13d9f208113bb8a527a5d4f9e27f69a99dba5c85`

The final commit changes only this report file and was pushed with `[skip ci]`, so the runs on X are the final-head runs for all code.

- PR run: https://github.com/Lunatricky/SE-script-GridSystems/actions/runs/53114975685 — success, wall time 269 s (`created_at` 2027-01-01T08:45:54Z to `updated_at` 2027-01-01T08:50:23Z)
- Push run: https://github.com/Lunatricky/SE-script-GridSystems/actions/runs/53114970147 — success, wall time 268 s (`created_at` 2027-01-01T08:45:51Z to `updated_at` 2027-01-01T08:50:19Z)

Both game jobs: `Cache hit for: se-ds-dlls-298740-26815074-n19-eb1cec52`. `se-bin` size 26821304 bytes, build id `26815074`.

PR run counts:

- Game-free `net48`: `Passed!  - Failed:     0, Passed:    82, Skipped:     0, Total:    82, Duration: 447 ms - GridSystems.LogicTests.dll (net48)`
- Game-free `net8.0`: `Passed!  - Failed:     0, Passed:    82, Skipped:     0, Total:    82, Duration: 105 ms - GridSystems.LogicTests.dll (net8.0)`
- `GridSystems.GameTests`: Total tests: 48, Passed: 47, Skipped: 1
- `AMSW.LogicTests`: Total tests: 97, Passed: 93, Skipped: 4 (`IGC setup: yes`)
- `AMSM.LogicTests`: Total tests: 75, Passed: 71, Skipped: 4

Push run counts: same. Game-free `net48` 82/82 in 258 ms, `net8.0` 82/82 in 55 ms.

Skip list on X (PR and push, same): the nine skips from phase 09. No new skip.

- `GridSystems.GameTests.ScriptIniRuleTests.R3_ForeignByteForByte` — `bug: foreign sections rebuilt key by key; comments, blank lines and position lost`
- AMSW and AMSM `R3_ForeignByteForByte` — same reason
- AMSW and AMSM `R3_EmptyForeignSectionKept` — `bug: empty foreign section dropped because the snapshot is per key`
- AMSW and AMSM `R4_BrokenHeaderOnlyText` — `bug: header not treated as own section in MentionsOwnedSection`
- AMSM `D_4_9_under_de_DE_is_rejected` — `test-time only: not reachable in game (PB scripts run under InvariantCulture, D-36); D|4.9 under de-DE parses as 49`
- AMSW `TryParseObb_weak_axes_leave_defaults` — `bug: TryParseObb magnitude rejection leaves parsed f/u/h instead of Forward/Up/Zero`

Game-free artifact upload: 2 files. Game artifact upload: 3 files. Size artifact upload: 1 file (`size-report.csv`).

Proof runs used for the before/after hashes, not the final code head:

- Before: https://github.com/Lunatricky/SE-script-GridSystems/actions/runs/53113050016 (`5769dbd`)
- After: https://github.com/Lunatricky/SE-script-GridSystems/actions/runs/53114239572 and https://github.com/Lunatricky/SE-script-GridSystems/actions/runs/53114232787 (`463b5a2`)

## Diff stat

Before this report file:

```text
git diff --stat cursor/logic-tests-09-9037...HEAD
 .gitattributes                     |   6 ++
 docs/team/logic-tests/decisions.md |   7 ++
 tests/README.md                    | 146 +++++++++++++++++++++++++++++++++----
 tests/run-size-report.ps1          |  41 ++++++++++-
 4 files changed, 183 insertions(+), 17 deletions(-)
```

## Leftover TODOs

- Tester: write `phase-10-test-report.md`. Repeat the Windows checks: raw hashes with `-RawHash`, D-13 `MATCH`, and `git status` on an existing clone after the rule arrives. Run the Windows-only commands listed above.
- Tester: confirm whether a pack from an existing Windows working copy still counts the old `\r` until the readme refresh, and that the refresh touches only `Instructions.readme` files.
- User: merge PR #3 to #11 in order. Check CI on each code head. Phase 08 stays deferred until PR #1 lands (D-43).
- User: the `skip_game_dlls` `workflow_dispatch` run, and the D-30 "build id unavailable" path, stay carried forward.
- Analyst: after a clean test report, close the project in `status.md` and `wrap-up.md`. If PR #1 is still open, record phase 08 as the one remaining phase.
- Later project: AMS bug fixes and dead-field cleanup stay the user's call (D-10). Flight Systems stays `NEAR` at 99,347.

## Unclear, skipped, or partly done

- The brief said 23 script folders have an `Instructions.readme`. This tree has 22. Flight Systems and GimbalCockpit have none.
- `workflow_dispatch` with `skip_game_dlls` was not run.
- The tester still needs to write `phase-10-test-report.md`.
- Phase 10 is not marked done. Phase 08 was not started.

## Open questions

- An existing Windows working copy can keep CRLF readmes after the rule arrives, while `git status` stays clean. Is the documented readme-only checkout enough for the owner's working copy?
- Flight Systems is `NEAR` at 99,347 characters (653 spare) on this unstamped base. After PR #2 the stamp adds about 36 characters.
- `skip_game_dlls` and the D-30 "build id unavailable" path stay open in `status.md`.
