# Phase 06 test report: protocol format round trips

Written by the tester.

## Phase

- Number: 06
- Brief: `docs/team/logic-tests/phase-06-brief.md` (base branch `cursor/logic-tests-05-65bc`, commit `02b38df`)

## Result

**CLEAN.** Every acceptance criterion holds, and CI is green on the code head `5a2ae24`. The final commit `655654e` only adds the dev report and carries `[skip ci]`. The new AMSW skip `TryParseObb_weak_axes_leave_defaults` is real: unskipped, it fails, and the reason matches `Shared/AmsProtocol.cs` lines 545–548.

Dev's two open questions:

1. **`TryParseObb` leftovers.** The stored vectors are read while the OBB flag is false on one path: `TickHoldHover` (`AMSW/Features/DockingOps.cs` lines 151–165) uses `_jobObbF` / `_jobObbU` to place the hover-slot goal without checking `hasObb`. That only changes the goal when the rejection was `h.X <= 0.1` and `f` and `u` are usable. Weak `f` or weak `u` fall back to `VFw` / `VUp`. Every other reader is gated on the flag. So it can matter in game, but only on that narrow path, and only with a malformed or degenerate OBB from the mother.
2. **JOB index 50 (`slow`).** Dead data, not a bug. No receiver in the repo reads it today. It was read by AMSW when it was added (`570de26`), and that reader was removed later (`4f96685`). The mother now always writes `0` (`AMSM/Features/MiningCoord.cs` line 692). The SHF `slow` field at index 10 is the same case.

Nothing blocks the next phase. The `skip_game_dlls` dispatch run and the D-30 "build id unavailable" path stay carried forward.

## What was tested

- PR #8 in `SE-script-GridSystems`: `cursor/logic-tests-06-896f` into `cursor/logic-tests-05-65bc`. Open, not merged. Head `655654ee09cdb22c5df1ebb2a80a35993b0fda98`, as expected; it has not moved (`git ls-remote`). Base `02b38df`, still the tip of the base branch and the merge base.
- `git show --stat 655654e`: only `docs/team/logic-tests/phase-06-dev-report.md` (216 added lines). So `5a2ae24` is the last commit that changes code, and its runs count for the final head.
- CI on `5a2ae24`: PR run https://github.com/Lunatricky/SE-script-GridSystems/actions/runs/53098622378 and push run https://github.com/Lunatricky/SE-script-GridSystems/actions/runs/53098614278.
- Decision D-41 in `docs/team/logic-tests/decisions.md`. No new decision was logged in this phase.
- Policies read for this project in earlier phases: `universal/`, `roles/tester.md`, `teams.md`, `templates/test-report.md`, `categories/coding/testing.md`, `categories/coding/definition-of-done.md`, and the Space Engineers domain files.

## Checks run

CI first, then the diff, then each criterion, then the new bug skip, the two open questions, the encoder cross-check, FleetMsg / EscMsg / DockMsg mutations, the guard and enum mutations, local runs (Linux box and the user's Windows PC), and judgment.

### CI

| Check | Result | How you know |
|---|---|---|
| Runs on `5a2ae24` | Pass | Two runs, both `completed` / `success`, each with jobs `test` and `game-tests` `success`. `655654e` has no runs, as expected with `[skip ci]`. |
| PR run 53098622378 | Pass | `pull_request`, head `5a2ae24`, `success`. 06:08:49 to 06:09:57 (UTC), wall time 68 s. The log checked out the merge of `5a2ae24` into `02b38df` ("HEAD is now at e39a611 Merge 5a2ae24... into 02b38df..."). |
| Push run 53098614278 | Pass | `push`, head `5a2ae24`, `success`. 06:08:44 to 06:11:26 (UTC), wall time 162 s. |
| Game-free `net48` | Pass | PR run: `Passed!  - Failed:     0, Passed:    82, Skipped:     0, Total:    82, Duration: 305 ms - GridSystems.LogicTests.dll (net48)`. Push run: 82/82, 366 ms. |
| Game-free `net8.0` | Pass | PR run: `Passed!  - Failed:     0, Passed:    82, Skipped:     0, Total:    82, Duration: 65 ms - GridSystems.LogicTests.dll (net8.0)`. Push run: 82/82, 86 ms. |
| `GridSystems.GameTests` | Pass | PR and push: `Total tests: 48  Passed: 47  Skipped: 1`. Skipped: `ScriptIniRuleTests.R3_ForeignByteForByte` (`bug:`). Phase 05: 16 passed of 17. |
| `AMSW.LogicTests` | Pass | PR and push: `Total tests: 89  Passed: 85  Skipped: 4`, `IGC setup: yes`. Skipped: the three `bug:` Custom Data skips, plus `AmsProtocolFormatDiscoveryTests.TryParseObb_weak_axes_leave_defaults`, reason `bug: TryParseObb magnitude rejection leaves parsed f/u/h instead of Forward/Up/Zero`. Phase 05: 63 passed of 66. |
| `AMSM.LogicTests` | Pass (unchanged) | PR and push: `Total tests: 57  Passed: 53  Skipped: 4`. Same as phase 05. This phase adds no AMSM tests; the brief allows `AMSM.LogicTests` to be used only where an AMSM reader is checked, and the AMSM reader indexes are checked from the encoder output in AMSW.LogicTests. See note under criterion 11. |
| Culture checks | Pass | Both game logs show `Passed` for `Culture_is_invariant_outside_WithCulture` in GameTests, AMSW and AMSM. New test classes carry `[InvariantCulture]`. |
| Cache | Info | PR game job: `Cache hit for: se-ds-dlls-298740-26815074-n19-eb1cec52`. Push game job: `Cache not found for input keys: se-ds-dlls-298740-26815074-n19-eb1cec52`, then a fresh download. Build id `26815074`, `se-bin` 26821304 bytes. |
| Artifacts | Pass | Game job: 3 files (`TestResults-game`). Game-free job: 2 files (`TestResults`). Both `upload-artifact` steps use `path: TestResults`. The workflow is unchanged from the base. |

The counts match the dev report (LogicTests 82/82 both targets, GameTests 47+1, AMSW 85+4, AMSM 53+4).

### Diff scope

`git diff --stat 02b38df HEAD`: 11 files, 1421 insertions, 26 deletions. `git diff --name-status 02b38df HEAD`:

```text
A  docs/team/logic-tests/phase-06-dev-report.md
A  tests/AMSW.LogicTests/AmsProtocolFormatTests.cs
A  tests/GridSystems.GameTests/DockMsgFormatTests.cs
A  tests/GridSystems.GameTests/EscMsgFormatTests.cs
M  tests/GridSystems.GameTests/GridSystems.GameTests.csproj
A  tests/GridSystems.LogicTests/EscMsgTests.cs
M  tests/GridSystems.LogicTests/FleetMsgTests.cs
M  tests/GridSystems.LogicTests/GameFreeGuard.cs
M  tests/GridSystems.LogicTests/GameFreeGuardTests.cs
M  tests/GridSystems.LogicTests/GridSystems.LogicTests.csproj
M  tests/GridSystems.LogicTests/RemainingEnumTests.cs
```

Every path is under `tests/` or `docs/team/logic-tests/`.

### Acceptance criteria

| # | Criterion | Result | Reason / evidence |
|---|---|---|---|
| 1 | Branch and PR follow D-41 | Pass | PR #8 is open, base `cursor/logic-tests-05-65bc` at `02b38df`. PRs #3 to #7 are all still open, so this is the lowest unmerged base. |
| 2 | Deployed output unchanged | Pass | See Diff scope. `git diff --quiet 02b38df HEAD -- AMSW AMSM Shared "Flight Systems" "Railgun GAU" "Combat Drone" "Dock Pilot" "Dock Control"` reports no change. Nothing under `tests/` is compiled into a script. |
| 3 | No binaries, no copied sources, artifacts only `TestResults` | Pass | No `.dll`, `.exe` or `.pdb` in the diff. Content hashes of every `.cs` file under `tests/` compared with every script `.cs` file: 0 matches. Every `Compile Include` that points outside a test project has `Link=`. `GridSystems.LogicTests` has 19 links. `GridSystems.GameTests` adds links to `Shared/FleetMsg.cs`, `Shared/EscortProtocol.cs` and `Shared/DockProtocol.cs`. |
| 4 | `FleetMsg` | Pass | `FleetMsgTests.cs`: `Head_for_every_DockMsg_and_EscMsg_kind_starts_kind_version_seq` (10 kinds), `Is_rejects_fewer_than_3_parts`, `Is_rejects_fewer_than_min`, `Is_rejects_wrong_kind`, `Is_rejects_other_version_strings` (`"0"`, `"2"`, `"01"`, `""`), `Is_rejects_wrong_version_tag`, `Is_accepts_exactly_at_min`, and `Seq` value, missing → 0, non-integer → 0, negative → -3. Removing the version check or the `min` check in a scratch copy makes these tests fail (see mutations). |
| 5 | `EscMsg` constants | Pass | `EscMsgTests.cs`: kinds ECAL, ESTA, MSTA, EENY; `StatusFields` 15, `MotherFields` 17, `EnemyFields` 10. Changing `StatusFields` to 14 fails `Field_count_constants_are_15_17_and_10`. |
| 6 | `DockMsg` | Pass | `DockMsgFormatTests.cs`: DREQ 12, DGNT 8, DBCN 33, DSTA 25, DREL 4, DPHB 4 fields, each with distinct values read back by `D` / `L` / `V` / raw string, and `FleetMsg.Is` accepted at the receiver minimum (6, 8, 33, 13, 4, 4; the cited lines match `Dock Control/Features/Comms.cs` 43, 57, 72, `Dock Pilot/Features/Comms.cs` 26–27 and `Combat Drone/Features/Comms.cs` 60). Doubles round-trip with `"R"` for negatives, ±1.797e308 and ±4.94e-324. One below the minimum is rejected for all six kinds, and version `2` is rejected for all six. `Add(string)` pipe → slash and null → empty; `D` / `L` return 0 past the end and for text; `State` 0–6, -1 and 7; second `Start` discards the first builder. |
| 7 | `EscMsg` built messages | Pass | `EscMsgFormatTests.cs`: ECAL 4, ESTA 15, MSTA 17, EENY 10 parts, values read back, and one field fewer rejected by `Is` for each. Removing the `min` check fails all four. |
| 8 | AMS encoders | Pass | `AmsProtocolFormatTests.cs` covers every encoder in the brief, with receiver-line comments. See "AMS encoder cross-check". Also `FmtD` (`"1.235"`, `"2"`, `"0"`), `FmtObb` / `TryVec` / `TryParseObb` round trip, `TryParseObb` rejections, `SanitizeName` cases, `OreName` / `OreIndex` 0–9 and unknowns, and the older-receiver tails. |
| 9 | Phase 05 notes | Pass | `RemainingEnumTests.AssertEnumOrder` now takes (name, value) pairs and checks `Enum.GetName(enumType, expectedValues[i])`. `Enum.GetValues` is used only for the count. Mutations of an enum value and of member order fail the test (see guard section). The guard accepts `Include='...'`, with `Detector_reads_single_quoted_Compile_Include`, and a single-quoted link in the csproj is counted and scanned. |
| 10 | Skips | Pass | Skips: GameTests 1 `bug:`; AMSW 3 `bug:` Custom Data plus the new `bug:` `TryParseObb_weak_axes_leave_defaults`; AMSM 3 `bug:` plus the `test-time only:` D\|4.9 skip. The new skip is listed in the dev report with expected vs actual, and confirmed below. |
| 11 | CI on the final PR head | Pass | Green on `5a2ae24`; `655654e` is docs-only. Game-free, GameTests and AMSW passed counts are higher than phase 05. AMSM is equal (53), because no AMSM tests were added; the brief makes AMSM tests optional, so this is not a failure. |
| 12 | Local check | Pass | Linux box and the user's Windows PC give the same counts as CI. |
| 13 | No personal names, usernames or machine names | Pass | Searched the diff and commit messages of `02b38df..HEAD`: no match. |

### New bug skip: AMSW `TryParseObb_weak_axes_leave_defaults`

In a scratch copy, the `Skip` was removed from both the nested test and its wrapper, and the test was run: exit 1, `Failed IngameScript.AmsProtocolFormatDiscoveryTests.TryParseObb_weak_axes_leave_defaults`, `Assert.Equal() Failure: Values differ`, `Expected: X:0 Y:0 Z:-1`, `Actual: X:0.1 Y:0 Z:0`.

Reason from the code, `Shared/AmsProtocol.cs`:

- Line 540 sets the defaults `f = Vector3D.Forward; u = VUp; h = Zero;`.
- Lines 541 and 544 return false before any assignment when the array is short or a field is not a number, so those cases keep the defaults.
- Lines 545–547 assign the parsed `f`, `u` and `h`.
- Line 548 `if (f.Lsq() < 0.25 || u.Lsq() < 0.25 || h.X <= 0.1) return No;` returns false without restoring the defaults.

So the skip reason is correct. The passing test `TryParseObb_weak_axes_return_false_and_leave_parsed_outs` pins today's leftover values for all three magnitude cases.

### Open question 1: are the leftover `TryParseObb` vectors read when `hasObb` is false?

Call sites of `TryParseObb` outside tests: only two, both in AMSW.

- `AMSW/Features/Comms.cs` line 311: `var hasObb = hasBounds && TryParseObb(p, 19, out oF, out oU, out oH);`, then line 312 `SetJobMotherBounds(hasBounds, mCenter, mRadius, mClear, hasObb, oF, oU, oH);`.
- `AMSW/Features/Comms.cs` line 534: `var bObb = hasBounds && TryParseObb(p, 22, out bF, out bU, out bH);`, passed to `OnDockBeaconReceived` at lines 538–549.

`SetJobMotherBounds` (`AMSW/Features/MiningOps.cs` lines 46–56) stores `_hasJobObb = hasObb` and always stores `_jobObbF/U/H = f/u/h`, even when `hasObb` is false. `OnDockBeaconReceived` (`AMSW/Features/DockingOps.cs` lines 227–230) does the same for `_bcnHasObb` and `_bcnObbF/U/H`. The third caller of `SetJobMotherBounds`, `Comms.cs` line 206, passes `Yes` with the hover frame, not `TryParseObb` output.

Every read of those stored vectors:

| Read | Gated on the flag? |
|---|---|
| `DockingOps.cs` 129, 138–141: beacon vectors copied only when `fresh`, which requires `_bcnHasObb` | Yes |
| `DockingOps.cs` 151–157: else branch copies `_jobObbF/U/H` and sets `hasObb = _hasJobObb` | Copied always |
| `DockingOps.cs` 161–165: `if (_hasHover)` builds `goal = FromGridLocal(center, gf, gu, _hovR, _hovU, _hovB)` with `gf = f.Lsq() > 0.25 ? f : VFw` and `gu = u.Lsq() > 0.25 ? u : VUp` | **No.** Uses `f` and `u` even when `hasObb` is false |
| `DockingOps.cs` 296–299, 379–382, 415–423, 557–558, 936: beacon vectors | Yes, each inside `if (_bcnHasObb)` |
| `DockingOps.cs` 530, 602, 607, 681, 716, 867: beacon vectors passed with `_bcnHasObb` | Yes. `ComputeHoverDist` (279), `IsInsideMotherObb` (264) and `RouteAroundMother` (452) ignore the vectors when `hasObb` is false; line 299 passes `No` explicitly |
| `MiningOps.cs` 702–705: transforms `_jobObbF/U` | Yes, inside `if (_hasJobObb)` |
| `MiningOps.cs` 736: `ComputeHoverDist(..., _hasJobObb, _jobObbF, _jobObbU, _jobObbH)` | Yes, ignored when false |
| `MiningOps.cs` 971: `IsInsideMotherObb(..., _hasJobObb, ...)` | Yes |
| `MiningOps.cs` 1075–1084: `mHasObb = liveBcn ? _bcnHasObb : _hasJobObb`, passed to `ComputeTransitSpeed` and `RouteAroundMother` | Yes |
| `MiningOps.cs` 1953–1958: `if (!fresh && !_hasJobObb) return No;` before reading | Yes |

No shared code calls `TryParseObb` or reads these fields.

**Verdict: can matter in game, on one narrow path.** When a JOB (or a hover command that falls back to the job bounds) left `_hasJobObb` false, there is no fresh beacon OBB and no hover frame, and the worker is holding a hover slot (`_hasHover`), `TickHoldHover` places the slot goal with the stored `_jobObbF` / `_jobObbU`. If the OBB was rejected because `h.X <= 0.1` while `f` and `u` were usable (`Lsq() > 0.25`), the goal uses the rejected orientation, and it is not normalized because line 549 is skipped. If the OBB was rejected because `f` or `u` was weak, that axis falls back to `VFw` / `VUp`, so the leftover does not change the goal. `hasBounds` false also gives `hasObb` false, but then `center` is `_jobMotherCenter`, which `SetJobMotherBounds` sets to `Zero` only if bounds were absent; the axes still feed `FromGridLocal`. This is behavior, outside this format phase, and it needs the analyst's decision on whether to fix it. It does not block the phase.

### Open question 2: JOB index 50 (`slow`)

- Written: `Shared/AmsProtocol.cs` line 443, `EncodeJobTail` ends `+ Bar + FmtD(rowShift) + Bar + FmtD(colShift) + Bar + slow;`, so `slow` is index 50 of a 51-field JOB. The only sender is `AMSM/Features/MiningCoord.cs` lines 688–692, which passes `0`.
- AMSW receiver: `AMSW/Features/Comms.cs` line 353 is the last JOB read: `if (p.Length >= 50 && TryParseDouble(p[48], out rs) && TryParseDouble(p[49], out cs))`. It reads indexes 48 and 49 only.
- Repo-wide search outside `tests/` for `[50]`, `Length >= 50`, `Length > 50`, `Length >= 51`: the only hit is that line 353, which does not read index 50. `MsgJob` / `"JOB"` appear only in AMSW `Comms.cs` (96, 104, 107, 254), AMSW `StuckAlarm.cs` 262, `Shared/AmsProtocol.cs` 29 and 480, and the AMSM sender label. No loop reads a JOB to `p.Length`. Other `Split('|')` sites are Storage or unrelated protocols (for example `BB receiver` reads `POS|`).
- History: commit `570de26` added the field and the reader `_slowNearMiner = p.Length >= 51 && ... TryParseInt(p[50], ...)` (and SHF `p[10]`). Commit `4f96685` removed the slow-passing feature, including those readers and `SlowNear`, but left the trailing field in the encoder. No `SlowNear` or `_slowNearMiner` remains.

**Verdict: dead data, not a bug.** The field is written (always `0` today) and ignored by every receiver. The same holds for the SHF `slow` at index 10 (`AmsProtocol.cs` line 449; the AMSW SHF handler at `Comms.cs` lines 366–381 reads indexes 2–9 only). The encoder test pins `p[50]` as `"1"`, which documents the written field without claiming a reader.

### AMS encoder cross-check

All 16 encoders named in the brief were checked against the receiver lines, not only five.

| Encoder | Encoder line | Fields | Receiver and indexes | Match |
|---|---|---|---|---|
| `EncodeReg` + `EncodeRegCut` | `AmsProtocol.cs` 413, 425 | 34 | AMSM `DockBeacon.cs` 69–80 (2–9), 98–107 (10–14), 82–84 (15–16), 109–113 (17–18), 115–122 (19–24), 124–135 (25–33) | Yes |
| `EncodeLim` | 431 | 4 | AMSW `NeighborStagger.cs` 23 (2–3) | Yes |
| `EncodeJob` + `EncodeJobTail` | 475, 437 | 51 | AMSW `Comms.cs` 254–269 (2–12), 291–307 (13–18), 311 (OBB at 19), 316 (28–30), 331–351 (31–47), 353 (48–49). Index 50 written, not read | Yes |
| `EncodeShaft` | 446 | 11 | AMSW `Comms.cs` 366–381 (2–9). Index 10 `slow` written, not read | Yes |
| `EncodeResult` | 452 | 11 | AMSM `DockBeacon.cs` 283–296 (2–9, bound at 10) | Yes |
| `EncodeEnd` | 458 | 4 | AMSW `Comms.cs` 430–434 (2–3) | Yes |
| `EncodeHover` | 465 | 22 | AMSW `Comms.cs` 447–458 (2–8, hold at 9), 467–479 (10–21) | Yes |
| `EncodeAck` | 490 | 7 | AMSM `DockBeacon.cs` 154–164 (2–4, bound at 5, shadow at 6) | Yes |
| `EncodeStat` | 495 | 23 | AMSM `DockBeacon.cs` 182–194 (2–9), 220–229 (10–16), 238–239 (17), 250–253 (18), 197–199 (19–20), 208 (21), 213 (22) | Yes |
| `EncodeDockReq` | 505 | 6 | AMSM `DockBeacon.cs` 313–322 (2–3, bound at 4, docked at 5) | Yes |
| `EncodeBind` | 510 | 5 | AMSW `Comms.cs` 114–118 (2–4) | Yes |
| `EncodeDockBcn` | 515 | 31 | AMSW `Comms.cs` 491–508 (2–15), 514–530 (16–21), 534 (OBB at 22) | Yes |
| `EncodeCmd` (RCL, SKP, STP) | 553 | 3 | AMSW `Comms.cs` 553, 567, 578 (target at 2) | Yes |
| `FmtObb` | 530 | 9 with leading `\|` | JOB OBB at 19 (`Comms.cs` 311), DBCN OBB at 22 (`Comms.cs` 534) | Yes |

The tests use distinct values per field, so a swapped index would fail. The JOB OBB check asserts `p[19]`, `p[22]`, `p[25]`, `p[26]`, `p[27]` and that `TryParseObb` succeeds; the DBCN OBB check asserts `p[22]` and `p[30]`. The identity world matrix makes the other OBB components 0 or ±1, so those checks are partial but the offsets they check are the right ones.

### FleetMsg, EscMsg and DockMsg

- Format only: the new tests build strings with `FleetMsg` / `DockMsg`, split them, and read fields back. They do not compile or call Combat Drone, Dock Pilot or Dock Control `Program` code, and they do not test slots, hull boxes, lanes or escort behavior (D-12). The receiver minimums appear only as constants with citations.
- Version 2: `FleetMsgTests.Is_rejects_wrong_version_tag` and `Is_rejects_other_version_strings("2")`; `DockMsgFormatTests.Version_2_is_rejected` for all six Dock kinds. EscMsg has no separate version-2 case; the brief does not ask for one, and EscMsg uses the same `FleetMsg.Is`.
- One below the minimum: `FleetMsgTests.Is_rejects_fewer_than_min`; `DockMsgFormatTests.Message_cut_to_one_below_receiver_minimum_is_rejected` for all six kinds; each EscMsg built-message test cuts to one fewer.

Mutations in a scratch copy (`/workspace/st6/mut`):

| Mutation | Result |
|---|---|
| `FleetMsg.Is`: drop `&& p[1] == Version` | LogicTests: 5 failed (`Is_rejects_wrong_version_tag`, and `Is_rejects_other_version_strings` for `""`, `"0"`, `"01"`, `"2"`). GameTests: 6 failed, `Version_2_is_rejected` for all six Dock kinds |
| `FleetMsg.Is`: drop `&& p.Length >= min` | LogicTests: `Is_rejects_fewer_than_min` failed. GameTests: 10 failed, the six Dock one-below cases and all four EscMsg built-message tests |
| `EscMsg.StatusFields` 15 → 14 | `EscMsgTests.Field_count_constants_are_15_17_and_10` failed, and `ESTA_built_with_DockMsg_has_StatusFields_parts_and_reads_back` failed |
| `DockMsg.Add(string)`: stop replacing `\|` | `Add_string_turns_pipe_into_slash_and_null_into_empty` failed |

All reverted.

### Guard and enum mutations

| Mutation | Expected | Result |
|---|---|---|
| Change the `EscortProtocol.cs` link to single quotes | counted, pass | Build ok. 82/82 on both targets. If the single-quoted link were not counted, the count would be 18 and the minimum of 19 would fail |
| Same single-quoted link, plus `using VRageMath;` in `Shared/EscortProtocol.cs`, `--no-build` | fail | Fail. `...Shared/EscortProtocol.cs line 1: using VRageMath`, 81 passed, 1 failed |
| Remove the `EscortProtocol.cs` link (18 links) | fail | Fail. `Expected at least 19 linked files, found 18` (checked with `--no-build`; a rebuild also fails because `EscMsg` is missing) |
| Remove the `InGameValues.cs` link (18 links) | fail | Fail. `Expected at least 19 linked files, found 18` |
| `FireStages`: `FIRST = 5` | fail | `FireStages_values_are_unique_and_in_current_order` failed |
| `FireStages`: swap `FIRST` and `ALL` | fail | Same test failed |
| `ShipType`: `Atmo = 1`, `Space = 0` (declaration order kept, values swapped) | fail | `ShipType_values_are_unique_and_in_current_order` failed |
| After reverting all | pass | 82/82. Every tracked file in the scratch copy matches `HEAD` (0 mismatches) |

### Local run on the Linux box (.NET SDK 8, Mono, Dedicated Server DLLs)

- Game-free, `SE_BIN` unset: `net48` 82/82 and `net8.0` 82/82.
- With `SE_BIN` unset, the three game projects print `SKIPPED: game DLLs unavailable (SE_BIN is not set).`.
- With `SE_BIN` set to the Dedicated Server folder: GameTests 47 passed, 1 skipped, 48 total; AMSW 85 passed, 4 skipped, 89 total, `IGC setup: yes`; AMSM 53 passed, 4 skipped, 57 total. All exit 0. Same as CI.

### Local run on the user's Windows PC

- Space Engineers was not running.
- Main working copy before: branch `refactor/consolidate-system-scripts`, HEAD `32eeff1`, with staged Combat Systems files, unstaged AMSM/AMSW changes and untracked recipe and blueprint files.
- `git fetch origin cursor/logic-tests-06-896f` gave `FETCH_HEAD` `655654e`. The detached worktree `%TEMP%\gs-phase06` was at `655654ee09cdb22c5df1ebb2a80a35993b0fda98`.
- `powershell -NoProfile -File tests/run-game-tests.ps1 -SeBin "<install>\Bin64"`, exit 0:

```text
  VRage.Game.dll  FileVersion=1.0.0.0 Size=4431000 SHA256=B8D8FDDFAF62BC246A60C81C60135F46DBA8FE226BDCB2DB233A4C27FCE3E559
  VRage.Math.dll  FileVersion=1.0.0.0 Size=593560 SHA256=FE9422FB16B10EC4294EDBED1B7F4CFD3DA3D39D5C2505E0DD3847ACEB10382E
  VRage.Library.dll  FileVersion=1.0.0.0 Size=562840 SHA256=153BD86852D63D7D4C8B9CC76E50A64DD5E7443BA7362A674793B4B1C4733C07
  Sandbox.Common.dll  FileVersion=1.0.0.0 Size=120472 SHA256=95324BEF086C3793DA6574D2CCE2B3E8CCBA07504D5DC85067B7FFCF47FB7A94
  Sandbox.Game.dll  FileVersion=0.1.1 Size=11013784 SHA256=FD7D520416CB58EF6AC19D34FC7A08F4E6B382807B06898E1D250D4321254000
  SpaceEngineers.Game.dll  FileVersion=1.0.0.0 Size=2994328 SHA256=343330E55BA3C5F81394E668D8DB43877490D5C43677F4C69037108E1DF6657E

Passed!  - Failed:     0, Passed:    47, Skipped:     1, Total:    48, Duration: 1 s - GridSystems.GameTests.dll (net48)
Passed!  - Failed:     0, Passed:    85, Skipped:     4, Total:    89, Duration: 1 s - AMSW.LogicTests.dll (net48)
Passed!  - Failed:     0, Passed:    53, Skipped:     4, Total:    57, Duration: 2 s - AMSM.LogicTests.dll (net48)
```

- Game-free tests on the same worktree: `net8.0` 82/82 and `net48` 82/82, exit 0.
- The DLL hashes are the installed game DLLs, the same as in earlier phases. CI uses the Dedicated Server DLLs; the counts agree anyway.
- Cleanup: `git worktree remove --force` unregistered the worktree but left the folder ("Permission denied"). A retry right after a 5 s wait and another after 10 s did not remove it; a later retry after 15 s deleted it (`Test-Path` false). `git worktree prune` was run. `git worktree list` shows only the main copy and the older `ams-size/base` worktree. The main working copy's status after cleanup is identical to the one captured before, and HEAD is still `32eeff1` on `refactor/consolidate-system-scripts`. The temporary status file was deleted. Nothing was installed.

### Judgment

- `Older_receiver_tails_still_pass_minimums` is weak: it cuts JOB to 13, REG to 10 and STAT to 10 and asserts the cut length is at least that minimum, which is true by construction. It shows the encoded messages are long enough to cut, but it does not call a receiver. Not blocking, because the brief only asks that the cut messages still meet the minimum.
- The `FmtObb` round trip checks `h` but not the `f` and `u` values. `TryParseObb_normalizes_forward_and_up` covers normalization separately.
- The OBB index checks in the JOB and DBCN tests cover only some of the nine OBB components, as noted above.
- The encoder tests compare encoder output with expected strings; they do not run the receivers. The index mapping was checked by reading the receiver lines (table above).
- Determinism: repeated runs on the box, CI and Windows gave the same counts.
- In-game testing: none needed for this phase. If the analyst proposes a fix for the `TryParseObb` leftover path, that fix would need its own in-game test.

## Issues

None blocking.

## Notes for later

- Open question 1: `TickHoldHover` (`AMSW/Features/DockingOps.cs` lines 161–165) can use a rejected JOB OBB orientation for the hover-slot goal when the rejection was `h.X <= 0.1`. Candidate for the analyst's bug review.
- Open question 2: JOB index 50 and SHF index 10 (`slow`) are dead trailing fields left after the slow-passing feature was removed. Not a bug.
- `Older_receiver_tails_still_pass_minimums` could be strengthened by checking the cut message header.
- Carried forward, not blocking: the `skip_game_dlls` `workflow_dispatch` run and the D-30 "build id unavailable" path.

## In-game testing

Not needed for this phase.

## Recommendation

Phase 06 is clean. The next phase can start.
