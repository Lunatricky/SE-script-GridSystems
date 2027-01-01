# Phase 06 Dev report

Phase: 06 — Protocol format round trips: `FleetMsg`, `DockMsg`, `EscMsg`, and the proven AMS message encoders.
Branch: `cursor/logic-tests-06-896f`
Base: `cursor/logic-tests-05-65bc` at `02b38df` (PR #7 still open; PR #6, PR #5, PR #4 and PR #3 still open; D-41)
PR: https://github.com/Lunatricky/SE-script-GridSystems/pull/8

This phase is not marked done. Phase 07 was not started. No script code was changed.

The final commit changes only this report file and was pushed with `[skip ci]`, so the runs on X are the final-head runs for all code.

## What changed

Code and config:

- `tests/GridSystems.LogicTests/` links `Shared/EscortProtocol.cs`, extends `FleetMsgTests.cs`, adds `EscMsgTests.cs`, raises the guard minimum to 19, accepts single-quoted `Compile Include`, and pins remaining enum order with explicit (name, value) pairs.
- `tests/GridSystems.GameTests/` links `Shared/FleetMsg.cs`, `Shared/EscortProtocol.cs` and `Shared/DockProtocol.cs`, and adds `DockMsgFormatTests.cs` and `EscMsgFormatTests.cs`.
- `tests/AMSW.LogicTests/AmsProtocolFormatTests.cs` pins every AMS encoder listed in the brief, plus `FmtObb`, `TryVec`, `TryParseObb`, `SanitizeName`, `OreName` and `OreIndex`. Nested class in `partial class Program` with D-26 wrappers, using `ProgramFixture`.
- `tests/AMSM.LogicTests/` is unchanged. AMSM reader indexes are checked from the encoder output in AMSW.LogicTests, so `AmsReaderFormatTests.cs` was not added.

Docs allowed by the brief's report-back:

- `docs/team/logic-tests/phase-06-dev-report.md` (this file)

No new decision was logged. D-42 was not needed.

No file under `tests/` has the same content hash as a script source file. No `.dll`, `.exe` or `.pdb` is in the diff. `upload-artifact` paths are still only `TestResults`.

D-13 holds by scope: the diff touches nothing compiled into AMSW, AMSM or Flight Systems.

## Linked files per project

Railgun GAU files stay in `GridSystems.LogicTests` only: `Railgun GAU/Enums/FireStages.cs`, `GAUActionEnum.cs`, `RailgunChargeStateEnum.cs`, `RailgunChargeStateEnumLG.cs`, `RailgunChargeStateEnumSG.cs`, and `Railgun GAU/Domain/InGameValues.cs`. No Railgun GAU file was added or moved in this phase.

`tests/GridSystems.LogicTests` now links 19 files, never copies:

- Already linked: `Shared/FleetMsg.cs`, Flight Systems enums and domain files, `AMSM/Enums/Kinds.cs`, and the six Railgun GAU files above.
- New: `Shared/EscortProtocol.cs` (`EscMsg`). Game-free, under the guard.

`tests/GridSystems.GameTests` now links:

- Already linked: `Shared/ScriptIni.cs`
- New: `Shared/FleetMsg.cs` (because `DockMsg` calls it), `Shared/EscortProtocol.cs` (built-message field counts), `Shared/DockProtocol.cs` (`DockMsg`, uses `VRageMath`)

Type-name clash check against `ScriptIni`: `FleetMsg`, `EscMsg` and `DockMsg` do not clash with `ScriptIni`.

`tests/AMSW.LogicTests` already links `Shared/AmsProtocol.cs`. No new AMSW link. The encoder tests live there.

`tests/AMSM.LogicTests` already links `Shared/AmsProtocol.cs`. No new AMSM link.

## Message × field-count × receiver-minimum

| Message | Documented fields | Receiver minimum | Source of the minimum |
|---|---|---|---|
| DREQ | 12 | 6 | Dock Control/Features/Comms.cs line 43 |
| DGNT | 8 | 8 | Dock Pilot/Features/Comms.cs line 26 |
| DBCN | 33 | 33 | Dock Pilot/Features/Comms.cs line 27 |
| DSTA | 25 | 13 | Dock Control/Features/Comms.cs line 57 |
| DREL | 4 | 4 | Dock Control/Features/Comms.cs line 72 |
| DPHB | 4 | 4 | Combat Drone/Features/Comms.cs line 60 |
| ECAL | 4 | 4 | Combat Drone/Features/Comms.cs line 85 |
| ESTA | 15 (`StatusFields`) | 15 | Dock Control/Features/Comms.cs line 42 |
| MSTA | 17 (`MotherFields`) | 17 | Combat Drone/Features/Comms.cs line 86 |
| EENY | 10 (`EnemyFields`) | 10 | Combat Drone/Features/Comms.cs line 101 |
| REG | 34 with cut | 10, 15, 16, 17, 19, 25, 34 | AMSM/Features/DockBeacon.cs lines 69–124 |
| JOB | 51 with tail | 13, 19, 31, 48, 50; OBB at 19 | AMSW/Features/Comms.cs lines 254–353 |
| SHF | 11 | 10 | AMSW/Features/Comms.cs line 366 |
| END | 4 | 4 | AMSW/Features/Comms.cs line 430 |
| HVR | 22 | 9, 10, 22 | AMSW/Features/Comms.cs lines 447–467 |
| DBCN (AMS) | 31 | 16, 22; OBB at 22 | AMSW/Features/Comms.cs lines 491–534 |
| RCL / SKP / STP | 3 | 3 | AMSW/Features/Comms.cs lines 553–578 |
| BND | 5 | 5 | AMSW/Features/Comms.cs line 114 |
| LIM | 4 | 4 | AMSW/Features/NeighborStagger.cs line 23 |
| ACK | 7 | 5, 6, 7 | AMSM/Features/DockBeacon.cs lines 154–164 |
| STAT | 23 | 10, 17, 18, 19, 20, 21, 22, 23 | AMSM/Features/DockBeacon.cs lines 182–250 |
| SRES | 11 | 10, 11 | AMSM/Features/DockBeacon.cs lines 283–296 |
| DREQ (AMS) | 6 | 4, 5, 6 | AMSM/Features/DockBeacon.cs lines 313–322 |

DREQ and DSTA keep legacy minimums below their full length. Older-receiver tails: a JOB cut to 13 fields, a REG cut to 10 and a STAT cut to 10 still meet those minimums.

## AMS encoders and receiver-line cross-checks

All 16 encoders are in `tests/AMSW.LogicTests/AmsProtocolFormatTests.cs`. Each test cites the receiver line for the index group it checks.

- `EncodeReg` + `EncodeRegCut`: AMSM DockBeacon.cs lines 69–80 (indexes 2–9), 98–107 (10–14), 82–84 (15–16), 109–113 (17–18), 115–122 (19–24), 124–135 (25–33). Full count 34.
- `EncodeLim`: AMSW NeighborStagger.cs line 23 (indexes 2–3). Count 4.
- `EncodeJob` + `EncodeJobTail`: AMSW Comms.cs lines 254–269 (2–12), 291–307 (13–18), 311 (OBB at 19), 316 (28–30), 331–351 (31–47), 353 (48–49). Full count 51, which covers the highest `p.Length` check of 50. Index 50 is the trailing `slow` field.
- `EncodeShaft`: AMSW Comms.cs lines 366–381 (indexes 2–9). Count 11.
- `EncodeResult`: AMSM DockBeacon.cs lines 283–296 (indexes 2–9, bound at 10). Count 11.
- `EncodeEnd`: AMSW Comms.cs lines 430–434 (indexes 2–3). Count 4.
- `EncodeHover`: AMSW Comms.cs lines 447–458 (2–9), 467–479 (10–21). Count 22.
- `EncodeAck`: AMSM DockBeacon.cs lines 154–164 (indexes 2–4, bound at 5, shadow at 6). Count 7.
- `EncodeStat`: AMSM DockBeacon.cs lines 182–194 (2–9), 220–229 (10–16), 238–239 (17), 250–253 (18), 197–199 (19–20), 208 (21), 213 (22). Count 23.
- `EncodeDockReq`: AMSM DockBeacon.cs lines 313–322 (indexes 2–5). Count 6.
- `EncodeBind`: AMSW Comms.cs lines 114–118 (indexes 2–4). Count 5.
- `EncodeDockBcn`: AMSW Comms.cs lines 491–508 (2–15), 514–530 (16–21), 534 (OBB at 22). Count 31.
- `EncodeCmd` for RCL, SKP and STP: AMSW Comms.cs lines 553, 567, 578 (target at 2). Count 3.
- `FmtObb`: 9 fields with a leading `|`. `TryVec` and `TryParseObb` round-trip that output.
- `FmtD`: `1.23456` → `"1.235"`, `2.0` → `"2"`, `-0.0004` → `"0"`.
- `SanitizeName`: empty/null → `"Miner"`; `|`, `\n`, `\r` → space; trimmed; cut to 24; blank after trim → `"Miner"`.
- `OreName` / `OreIndex`: indexes 0–9 round-trip; unknown index → `"Ore"`; unknown name → `-1`.

AMS headers are `<KIND>|<seq>` with no version field.

## Phase 05 notes

- `RemainingEnumTests.AssertEnumOrder` now takes expected (name, value) pairs and asserts each value with `Enum.GetName` and `Enum.ToObject`. It no longer assumes index = value. `EnumLabelsTests` still uses `Enum.GetValues` for label uniqueness and contiguous-value checks; those checks read the boxed value, not the declaration index.
- The guard now accepts `Include='...'`. `GameFreeGuard.ReadCompileIncludes` reads both quote styles. `Detector_reads_single_quoted_Compile_Include` covers the single-quoted form. The minimum linked-file count is 19.

## How the tests were checked before skips

`TryParseObb_weak_axes_leave_defaults` was run without `Skip` and failed:

- Expected: `false`, `f = Forward (0, 0, -1)`, `u = Up (0, 1, 0)`, `h = Zero`
- Actual for `|f|² < 0.25` (`f = (0.1, 0, 0)`): `false`, `f = (0.1, 0, 0)` (parsed value left in the out parameter)

`Shared/AmsProtocol.cs` lines 545–548 assign `f`, `u` and `h` before the magnitude check and return false without restoring the defaults. Short arrays and non-numbers still leave the defaults. A passing test pins today's leftover outs.

Then the skip was added.

## Skips

Only `bug:` skips, plus the existing `test-time only:` skip (D-36).

- `GridSystems.GameTests.ScriptIniRuleTests.R3_ForeignByteForByte` — `bug: foreign sections rebuilt key by key; comments, blank lines and position lost`
- AMSW and AMSM `R3_ForeignByteForByte` — same reason
- AMSW and AMSM `R3_EmptyForeignSectionKept` — `bug: empty foreign section dropped because the snapshot is per key`
- AMSW and AMSM `R4_BrokenHeaderOnlyText` — `bug: header not treated as own section in MentionsOwnedSection`
- AMSM `D_4_9_under_de_DE_is_rejected` — `test-time only: not reachable in game (PB scripts run under InvariantCulture, D-36); D|4.9 under de-DE parses as 49`
- AMSW `TryParseObb_weak_axes_leave_defaults` — `bug: TryParseObb magnitude rejection leaves parsed f/u/h instead of Forward/Up/Zero`. Expected: false and Forward / Up / Zero. Actual: false and the parsed vectors (first failing case `f = (0.1, 0, 0)`).

## Local commands and results

Linux agent. Game projects are `net48`. They compiled against Dedicated Server DLLs and ran under Mono.

```text
dotnet test tests/GridSystems.LogicTests/GridSystems.LogicTests.csproj -c Release -f net8.0 --nologo
dotnet test tests/GridSystems.LogicTests/GridSystems.LogicTests.csproj -c Release -f net48 --nologo
```

```text
Passed!  - Failed:     0, Passed:    82, Skipped:     0, Total:    82, Duration: 71 ms - GridSystems.LogicTests.dll (net8.0)
Passed!  - Failed:     0, Passed:    82, Skipped:     0, Total:    82, Duration: 521 ms - GridSystems.LogicTests.dll (net48)
```

```text
SE_BIN=<DedicatedServer64> dotnet test tests/GridSystems.GameTests/GridSystems.GameTests.csproj -c Release --nologo
SE_BIN=<DedicatedServer64> dotnet test tests/AMSW.LogicTests/AMSW.LogicTests.csproj -c Release --nologo
SE_BIN=<DedicatedServer64> dotnet test tests/AMSM.LogicTests/AMSM.LogicTests.csproj -c Release --nologo
```

```text
Passed!  - Failed:     0, Passed:    47, Skipped:     1, Total:    48 - GridSystems.GameTests.dll (net48)
Passed!  - Failed:     0, Passed:    85, Skipped:     4, Total:    89 - AMSW.LogicTests.dll (net48)
Passed!  - Failed:     0, Passed:    53, Skipped:     4, Total:    57 - AMSM.LogicTests.dll (net48)
```

## CI on head X

X = `5a2ae24bc2f52eebd3b865962878f36847d92b36`

The final commit changes only this report file and was pushed with `[skip ci]`, so the runs on X are the final-head runs for all code.

- PR run: https://github.com/Lunatricky/SE-script-GridSystems/actions/runs/53098622378 — success, wall time 68 s (`created_at` 2027-01-01T06:08:49Z to `updated_at` 2027-01-01T06:09:57Z)
- Push run: https://github.com/Lunatricky/SE-script-GridSystems/actions/runs/53098614278 — success, wall time 162 s (`created_at` 2027-01-01T06:08:44Z to `updated_at` 2027-01-01T06:11:26Z)

PR game job: `Cache hit for: se-ds-dlls-298740-26815074-n19-eb1cec52`. Push game job: `Cache not found for input keys: se-ds-dlls-298740-26815074-n19-eb1cec52`, then a fresh Dedicated Server download. Both jobs: `se-bin` size 26821304 bytes, build id `26815074`.

PR run counts:

- Game-free `net48`: `Passed!  - Failed:     0, Passed:    82, Skipped:     0, Total:    82, Duration: 305 ms - GridSystems.LogicTests.dll (net48)`
- Game-free `net8.0`: `Passed!  - Failed:     0, Passed:    82, Skipped:     0, Total:    82, Duration: 65 ms - GridSystems.LogicTests.dll (net8.0)`
- `GridSystems.GameTests`: Total tests: 48, Passed: 47, Skipped: 1
- `AMSW.LogicTests`: Total tests: 89, Passed: 85, Skipped: 4 (`IGC setup: yes`)
- `AMSM.LogicTests`: Total tests: 57, Passed: 53, Skipped: 4

Push run counts: same. Game-free `net48` 82/82 in 366 ms, `net8.0` 82/82 in 86 ms.

Passed counts are higher than phase 05 (game-free 57, GameTests 16, AMSW 63, AMSM 53). AMSM passed count is unchanged because this phase added no AMSM tests.

Skip list on X (PR and push, same): the nine skips listed above.

CI DLL identity matches phase 05: build id `26815074`, `se-bin` 26821304 bytes, same SHA-256 values for the printed subset (for example `VRage.Game.dll` 4421120 `1A05E5BB...`, `VRage.Math.dll` 583680 `D5BB21CF...`).

Game-free artifact upload: 2 files. Game artifact upload: 3 files. Both `path: TestResults`.

## Diff stat

Before this report file:

```text
git diff --stat cursor/logic-tests-05-65bc...HEAD
 tests/AMSW.LogicTests/AmsProtocolFormatTests.cs    | 625 +++++++++++++++++++++
 tests/GridSystems.GameTests/DockMsgFormatTests.cs  | 278 +++++++++
 tests/GridSystems.GameTests/EscMsgFormatTests.cs   | 121 ++++
 .../GridSystems.GameTests.csproj                   |   3 +
 tests/GridSystems.LogicTests/EscMsgTests.cs        |  27 +
 tests/GridSystems.LogicTests/FleetMsgTests.cs      |  92 +++
 tests/GridSystems.LogicTests/GameFreeGuard.cs      |  27 +
 tests/GridSystems.LogicTests/GameFreeGuardTests.cs |  25 +-
 .../GridSystems.LogicTests.csproj                  |   1 +
 tests/GridSystems.LogicTests/RemainingEnumTests.cs |  32 +-
 10 files changed, 1205 insertions(+), 26 deletions(-)
```

## Unclear, skipped, or partly done

- `workflow_dispatch` with `skip_game_dlls` was not run. It stays carried forward.
- The tester still needs to run the game-free tests and `tests/run-game-tests.ps1` (or the box equivalent) and write `phase-06-test-report.md`.
- Phase 06 is not marked done. Phase 07 was not started.
- JOB index 50 (`slow`) is written by `EncodeJobTail`. The AMSW JOB receiver reads through index 49 (`p.Length >= 50`) and does not read index 50. The encoder count is pinned at 51.

## Open questions

- `TryParseObb` magnitude rejection returns false and leaves the parsed `f`/`u`/`h`. Callers gate on the bool (`hasObb`), and `SetJobMotherBounds` still stores the outs. Whether a later reader uses those stored vectors when `hasObb` is false is behavior, outside this format phase.
- The optional in-game culture check in `status.md` is still open.
