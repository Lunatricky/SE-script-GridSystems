# Phase 04 Dev report

Phase: 04 — AMSW/AMSM Storage parsing, binding and ID filtering, through the real script code.
Branch: `cursor/logic-tests-04-ebdf`
Base: `cursor/logic-tests-03-d86b` at `c63233e` (PR #5 still open; PR #4 and PR #3 still open; D-31)
PR: https://github.com/Lunatricky/SE-script-GridSystems/pull/6

This phase is not marked done. Phase 05 was not started. No script code was changed.

The final commit changes only this report file and was pushed with `[skip ci]`, so the runs on X are the final-head runs for all code.

## What changed

Code and config:

- `tests/AMSW.LogicTests/ProgramFixture.cs`, `StorageTests.cs`, `BindingTests.cs`
- `tests/AMSW.LogicTests/CopiedStoreTests.cs` (trim, old `C|` cases)
- `tests/AMSM.LogicTests/ProgramFixture.cs`, `StorageTests.cs`, `ResumeTests.cs`, `IgcFilterTests.cs`
- Phase 03 notes: `CustomDataTests.cs` (AMSW and AMSM), `ScriptIniRuleTests.cs`, `xunit.runner.json` in the three game-test assemblies, matching csproj copy items, `tests/README.md`
- `tests/se-dll-subset.txt` and `.github/workflows/logic-tests.yml` (cache key suffix from that list)

Docs allowed by the brief's report-back:

- `docs/team/logic-tests/decisions.md` (D-32 to D-35)
- `docs/team/logic-tests/phase-04-dev-report.md` (this file)

No file under `tests/` has the same content hash as a script source file. No `.dll`, `.exe` or `.pdb` is in the diff. `upload-artifact` paths are still only `TestResults`.

D-13 holds by scope: the diff touches nothing compiled into AMSW, AMSM or Flight Systems.

## How Program is created

`FormatterServices.GetUninitializedObject`, as in phases 02–03. No constructor and no `Main`. Each path fills only the fields it uses (D-32). Readonly fields are set by reflection.

`IdentifyGameTypes` against the Dedicated Server `DedicatedServer64` folder:

```text
Sandbox.ModAPI.Ingame.MyIGCMessage -> Sandbox.Common.dll
Sandbox.ModAPI.Ingame.IMyBroadcastListener -> Sandbox.Common.dll
Sandbox.ModAPI.Ingame.IMyUnicastListener -> Sandbox.Common.dll
Sandbox.ModAPI.Ingame.IMyIntergridCommunicationSystem -> Sandbox.Common.dll
Sandbox.ModAPI.Ingame.IMyShipConnector -> Sandbox.Common.dll
Sandbox.ModAPI.IMyGridProgram -> Sandbox.Common.dll
Sandbox.ModAPI.Ingame.IMyGridTerminalSystem -> Sandbox.Common.dll
Sandbox.ModAPI.Ingame.IMyProgrammableBlock -> Sandbox.Common.dll
```

`MyIGCMessage` constructor: `(object data, string tag, long source)`. Both listener types implement `IMyMessageProvider` (`HasPendingMessage`, `AcceptMessage`).

### AMSW helper fields

| Field | Why |
|---|---|
| `Me`, `Storage`, `GridTerminalSystem`, `IGC_ContextGetter`, `Echo` | `CopiedStore`, `LoadStorage`, `Save`, `Listen`, IGC |
| `_cfg` | `ChannelTag` for `Listen`, `Bind`, unicast filter |
| `_blocks` | `SavedDockConnId` for `C|` / `Save`; `DockConnector` for `DockedOther` / `TakeBind`; empty lists so `SendRegistration` fill ratios return defaults |
| `_vein` | `Save` reads `HasPlan` |
| `_inv` | `SendRegistration` battery / H2 / drill ratios |
| `_tx` | reload `Listen` queues one `REG` broadcast |
| `_dedup` | `HandleIgcMessage` |
| `_flight`, `_avoid` | constructed so a later `Save`/`SetState` path would not see null; current tests do not call those paths |
| `_unicastListener`, `_bcastListener`, `_lsnTag` | `ProcessIncomingIgc` and reload `Listen` |
| `_motherPbId`, `_motherGridId`, `_bindTag`, `_stkRec` | binding and `X|` assertions |

### AMSM helper fields

| Field | Why |
|---|---|
| `Me`, `Storage`, `GridTerminalSystem`, `IGC_ContextGetter`, `Echo` | `CopiedStore`, `LoadStorage`, `Save`, `TryMine` (`Me.GetPosition`) |
| `_cfg` | `MaxDepth` for `D|`; `ChannelTag` for unicast |
| `_blocks` | `FindConstructConnector` during `REG` |
| `_lidar` | `T|` load; `TryMine` `HasTarget` / hit / dig dir; `Save` serialize |
| `_registry` | `W|` load and worker-row drop; unicast `REG` |
| `_plan` | `P|`/`F|`/`A|`/`U|` load; `TryMine` resume |
| `_tx`, `_dedup` | `HandleIgcMessage` |
| `_hold` | `LoadStorage` unknown lines; `Save` |
| `_veins` | `G|` catalog load and `Save` |
| `_blkX`, `_blkY`, `_blkW`, `_blkOwner`, `_shaftAllowed` | `TryMine` → `SeedSeparatedShafts` after a resume |
| `_unicastListener`, `_bcastListener` | `ProcessIncomingIgc` |
| `_jobClosing`, `_jobOreMask`, `_lastAction` | `K|`, `O|`, `TryMine` result text |

## How the tests were checked before skips

The new `bug:` skip was first run without `Skip`. The run failed. Then the skip was added. Local runs used the Dedicated Server DLLs under Mono. CI on `windows-latest` later showed the same pass/skip counts.

Unskipped failing run (local, before the skip):

- AMSM `D_4_9_under_de_DE_is_rejected`: `Assert.Equal` Expected 10, Actual 49

Phase 03 `bug:` skips are unchanged.

## Rule → test → holds / breaks

| Rule | Test | Result |
|---|---|---|
| Copy stamp, same `I|` id | AMSW `CopiedStore_returns_false_when_storage_id_matches_Me`; AMSM `CopiedStore_same_I_id_is_not_copy` | holds |
| Copy stamp, other `I|` id | AMSW `CopiedStore_returns_true_when_storage_id_differs_from_Me`; AMSM `CopiedStore_other_I_id_is_copy` | holds |
| `I|` surrounding spaces trimmed | `CopiedStore_trims_spaces_on_first_line` (both scripts) | holds |
| Old `C|<id>` block missing → copy | `CopiedStore_old_C_missing_block_is_copy` (both) | holds |
| Old `C|<id>` block present → not a copy | `CopiedStore_old_C_present_block_is_not_copy` (both) | holds |
| `C|0` → not a copy | `CopiedStore_C0_is_not_copy` (both) | holds |
| Unparsable `C|` → not a copy | `CopiedStore_unparsable_C_is_not_copy` (both) | holds |
| Empty Storage → `LoadStorage` does nothing | AMSW `Empty_storage_load_does_nothing`; AMSM same | holds |
| AMSW copy starts fresh | `Copy_starts_fresh_and_skips_saved_fields` | holds |
| AMSW own Storage restores `C|` `M|` `G|` `K|` `X|` | `Own_storage_restores_C_M_G_K_X` | holds |
| AMSW `Save` writes `I|` first; `K|` only when `_bindTag` set; round trip | `Save_writes_I_first_and_K_only_when_bind_tag_set`; `Save_load_round_trip_keeps_binding_and_tag` | holds |
| AMSM copy keeps `D|` `O|` `G|`, skips the rest | `Copy_keeps_D_O_G_and_skips_the_rest` | holds |
| AMSM old first line `D|` is not a copy | `CopiedStore_old_D_first_line_is_not_copy` | holds |
| `D|` accepts 5 and 500 under `en-US` and `de-DE` | `D_accepts_5_and_500` | holds |
| `D|` rejects 4.9 under `en-US`; rejects 500.1 and text under both cultures | `D_rejects_4_9_under_en_US`; `D_rejects_4_9_500_1_and_text` | holds |
| `D|` rejects 4.9 under `de-DE` | `D_4_9_under_de_DE_is_rejected` | breaks (skipped) |
| `O|` rejects 0 and negatives; masks extra bits | `O_rejects_0_and_negatives_and_masks_extra_bits` | holds |
| AMSM `K|1` sets closing; `K|0` and bare `K|` do not; `Save` writes `K|1` only when closing | `K1_sets_job_closing_K0_and_bare_K_do_not`; `Save_writes_K1_only_when_closing` | holds |
| Worker row dropped when mother connector missing; kept when present | `Worker_row_missing_mother_connector_is_dropped`; `Worker_row_present_mother_connector_is_kept` | holds |
| AMSW `Listen` same tag keeps binding, no save | `Listen_same_tag_keeps_binding_and_does_not_save` | holds |
| Saved `K|` with another tag while bound clears binding; first call does not re-register; reload sends one broadcast on the new tag | `Listen_other_tag_while_bound_clears_binding_on_first_call`; `Listen_reload_other_tag_sends_registration_on_new_tag` | holds |
| No `K|` while bound keeps binding and adopts the tag | `Listen_old_save_without_K_keeps_binding_and_adopts_tag` | holds |
| `Bind(0, x)` does nothing; grid id 0 does not overwrite; no change → no `Save` | `Bind_zero_pb_does_nothing`; `Bind_grid_id_zero_does_not_overwrite`; `Bind_no_change_does_not_save` | holds |
| `AcceptOrder` cases | one fact per brief case in `BindingTests` | holds |
| `TakeBind` cases | too few fields, not docked, id mismatch, connector match, grid match, sender 0 | holds |
| Unicast other tag consumed and not handled; `ChannelTag` handled | AMSW `Unicast_*`; AMSM `IgcFilterTests` | holds |
| `X|` round trip verbatim; `StkWhy`; empty writes no `X|`; copy does not restore | `X_record_round_trip_is_verbatim`; `StkWhy_returns_text_before_first_bar`; `Empty_X_record_writes_no_X_line`; `Copy_does_not_restore_X_record` | holds |
| `NearTarget` edges | dot, sideways, along-axis, no frame, short dig dir | holds |
| `TryMine` job-closing refusal; resume within 5,000 m of origin; no resume just over 5,000 m; no resume when not paused | `TryMine_job_closing_refuses`; `TryMine_resumes_when_mother_within_5000m`; `TryMine_does_not_resume_when_mother_just_over_5000m`; `TryMine_does_not_resume_when_not_paused` | holds |

## Bug skips

Every skip has a `bug:` reason. The seven phase 03 skips remain. One new skip.

### AMSM `D_4_9_under_de_DE_is_rejected`

Skip: `bug: D|4.9 under de-DE parses as 49 because '.' is the group separator`

Input: own Storage `I|111` then `D|4.9`, culture `de-DE`, `MaxDepth` starts at 10.
Expected: `D|` outside 5–500 is rejected, so `MaxDepth` stays 10.
Actual: `TryParseDouble` uses the current culture. Under `de-DE`, `.` is the group separator, so `4.9` parses as 49, which is inside 5–500, and `MaxDepth` becomes 49.

`D|4.9` under `en-US` is rejected. `D|500.1` and `D|text` are rejected under both cultures.

### Phase 03 skips still present

- `GridSystems.GameTests.ScriptIniRuleTests.R3_ForeignByteForByte` — `bug: foreign sections rebuilt key by key; comments, blank lines and position lost`
- AMSW and AMSM `R3_ForeignByteForByte` — same reason
- AMSW and AMSM `R3_EmptyForeignSectionKept` — `bug: empty foreign section dropped because the snapshot is per key`
- AMSW and AMSM `R4_BrokenHeaderOnlyText` — `bug: header not treated as own section in MentionsOwnedSection`

## Pinned only by reading

- `RaiseStuckAlarm` field count (9) and order. Calling it needs a live controller (`Lv` / `Av`), `SetState`, flight stop, antenna pulse, `Save` and `SendStatus`. That is not modest wiring (D-35). From `AMSW/Features/StuckAlarm.cs` lines 73–76 the record is `<state>: <note>|<rtb>|<live depth>|<saved depth>|<shaft>|<probe tries>|none/rock/ship|<speed>|<turn>`. Load/save/`StkWhy`/copy are tested.
- Clearing `_stkRec` by the `reset` command (`AMSW/Features/Commands.cs` line 90) and by `BeginJob` (`AMSW/Features/MiningOps.cs` line 484). Those methods need more of the state machine than this phase wires.
- Constructor order `LoadStorage` then `Listen` (`AMSW/Program.cs` lines 34 and 39). The constructor is not run.

`TryMine` line 215 is tested, not only read: resume uses `Me.Pos()` within 5,000 m of the job origin.

## Phase 03 notes folded in

1. Dev-report placeholder "head X": this report names X as the code head and states that the last commit is the report only.
2. `ScriptIni` `R1_NumClampsAndRewritesText` now asserts the written value is exactly `Speed=10`. CI passed both cultures.
3. `R3_EndContentKept` (AMSW, AMSM and `ScriptIni`) now asserts the end content appears exactly once and is the last thing in the text. CI passed all three.
4. Decimal comma/dot player values across cultures: not required by this brief; left as a later note.
5. Culture isolation: `xunit.runner.json` disables parallelization in the three game-test assemblies. Each assembly has `Culture_is_default_outside_WithCulture`. CI passed all three.
6. Cache re-save: `tests/se-dll-subset.txt` is the one needed-DLL list. The workflow derives the `-nNN` suffix from its line count (D-34). The list still has 19 names, so the key stayed `se-ds-dlls-298740-26815074-n19`.
7. Build-id-unavailable path: still never exercised on CI.
8. `run-game-tests.ps1` still prints six DLLs; CI still prints all 19.

`skip_game_dlls` `workflow_dispatch` was not run (carried forward; this phase was told not to try it).

## Local commands and results

Linux agent. Game projects are `net48`. They compiled against Dedicated Server DLLs and ran under Mono.

```text
dotnet test tests/GridSystems.LogicTests/GridSystems.LogicTests.csproj -c Release -f net8.0 --nologo
```

```text
Passed!  - Failed:     0, Passed:    24, Skipped:     0, Total:    24, Duration: 33 ms - GridSystems.LogicTests.dll (net8.0)
```

```text
SE_BIN=<DedicatedServer64> dotnet test tests/GridSystems.GameTests/GridSystems.GameTests.csproj -c Release --nologo
SE_BIN=<DedicatedServer64> dotnet test tests/AMSW.LogicTests/AMSW.LogicTests.csproj -c Release --nologo
SE_BIN=<DedicatedServer64> dotnet test tests/AMSM.LogicTests/AMSM.LogicTests.csproj -c Release --nologo
```

```text
Passed!  - Failed:     0, Passed:    15, Skipped:     1, Total:    16 - GridSystems.GameTests.dll (net48)
Passed!  - Failed:     0, Passed:    55, Skipped:     3, Total:    58 - AMSW.LogicTests.dll (net48)
Passed!  - Failed:     0, Passed:    51, Skipped:     4, Total:    55 - AMSM.LogicTests.dll (net48)
```

Without `SE_BIN`, each game project printed `SKIPPED: game DLLs unavailable (SE_BIN is not set).` and exited 0.

## CI on head X

X = `a7ac9a84fa2dc4f3d27dc4bc91ab5f3f589cca3b`

The final commit changes only this report file and was pushed with `[skip ci]`, so the runs on X are the final-head runs for all code.

- PR run: https://github.com/Lunatricky/SE-script-GridSystems/actions/runs/53091855392 — success, wall time 82 s (`created_at` 2027-01-01T05:01:58Z to `updated_at` 2027-01-01T05:03:20Z)
- Push run: https://github.com/Lunatricky/SE-script-GridSystems/actions/runs/53091846078 — success, wall time 162 s (`created_at` 2027-01-01T05:01:52Z to `updated_at` 2027-01-01T05:04:34Z)

Push game job was cold (`Cache not found for input keys: se-ds-dlls-298740-26815074-n19`). It copied 19 DLLs, `se-bin` size 26821304 bytes, build id `26815074`, and saved cache key `se-ds-dlls-298740-26815074-n19`. PR game job hit that key (`Cache hit for: se-ds-dlls-298740-26815074-n19`).

PR run counts:

- Game-free `net48`: `Passed!  - Failed:     0, Passed:    24, Skipped:     0, Total:    24, Duration: 155 ms - GridSystems.LogicTests.dll (net48)`
- Game-free `net8.0`: `Passed!  - Failed:     0, Passed:    24, Skipped:     0, Total:    24, Duration: 34 ms - GridSystems.LogicTests.dll (net8.0)`
- `GridSystems.GameTests`: Total tests: 16, Passed: 15, Skipped: 1
- `AMSW.LogicTests`: Total tests: 58, Passed: 55, Skipped: 3 (`IGC setup: yes`)
- `AMSM.LogicTests`: Total tests: 55, Passed: 51, Skipped: 4

Push run counts: same. Game-free `net48` 24/24 in 179 ms, `net8.0` 24/24 in 43 ms.

AMSW and AMSM passed counts are higher than phase 03 (17 and 16).

Skip list on X (PR and push, same):

- `GridSystems.GameTests.ScriptIniRuleTests.R3_ForeignByteForByte` — `bug: foreign sections rebuilt key by key; comments, blank lines and position lost`
- `IngameScript.CustomDataDiscoveryTests.R3_ForeignByteForByte` (AMSW and AMSM) — same reason
- `IngameScript.CustomDataDiscoveryTests.R3_EmptyForeignSectionKept` (AMSW and AMSM) — `bug: empty foreign section dropped because the snapshot is per key`
- `IngameScript.CustomDataDiscoveryTests.R4_BrokenHeaderOnlyText` (AMSW and AMSM) — `bug: header not treated as own section in MentionsOwnedSection`
- `IngameScript.StorageDiscoveryTests.D_4_9_under_de_DE_is_rejected` — `bug: D|4.9 under de-DE parses as 49 because '.' is the group separator`

CI DLL identity (PR run) matches phase 03: build id `26815074`, `se-bin` 26821304 bytes, same 19 SHA-256 values.

## Diff stat

Before this report file:

```text
git diff --stat cursor/logic-tests-03-d86b...HEAD
 .github/workflows/logic-tests.yml                  |  47 +---
 docs/team/logic-tests/decisions.md                 |  24 ++
 tests/AMSM.LogicTests/AMSM.LogicTests.csproj       |   5 +
 tests/AMSM.LogicTests/CustomDataTests.cs           |  19 ++
 tests/AMSM.LogicTests/IgcFilterTests.cs            |  56 ++++
 tests/AMSM.LogicTests/ProgramFixture.cs            | 145 ++++++++++
 tests/AMSM.LogicTests/ResumeTests.cs               | 169 ++++++++++++
 tests/AMSM.LogicTests/StorageTests.cs              | 283 +++++++++++++++++++
 tests/AMSM.LogicTests/xunit.runner.json            |   4 +
 tests/AMSW.LogicTests/AMSW.LogicTests.csproj       |   5 +
 tests/AMSW.LogicTests/BindingTests.cs              | 302 +++++++++++++++++++++
 tests/AMSW.LogicTests/CopiedStoreTests.cs          |  69 +++++
 tests/AMSW.LogicTests/CustomDataTests.cs           |  19 ++
 tests/AMSW.LogicTests/ProgramFixture.cs            | 136 ++++++++++
 tests/AMSW.LogicTests/StorageTests.cs              | 206 ++++++++++++++
 tests/AMSW.LogicTests/xunit.runner.json            |   4 +
 .../GridSystems.GameTests.csproj                   |   5 +
 tests/GridSystems.GameTests/ScriptIniRuleTests.cs  |  16 +-
 tests/GridSystems.GameTests/xunit.runner.json      |   4 +
 tests/README.md                                    |   2 +-
 tests/se-dll-subset.txt                            |  19 ++
 21 files changed, 1494 insertions(+), 45 deletions(-)
```

## Unclear, skipped, or partly done

- `workflow_dispatch` with `skip_game_dlls` was not run. It stays carried forward.
- The tester still needs to run `tests/run-game-tests.ps1` on a PC with the game and write `phase-04-test-report.md`.
- Phase 04 is not marked done. Phase 05 was not started.

## Open questions

- Whether `D|4.9` under `de-DE` should be treated as a Storage bug to fix later. Today's `TryParseDouble` is culture-sensitive; `Save` writes `D|` with `FmtD`, which is also culture-sensitive.
