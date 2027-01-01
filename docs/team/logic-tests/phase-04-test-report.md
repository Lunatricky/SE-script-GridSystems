# Phase 04 test report: AMSW/AMSM Storage parsing, binding and ID filtering

Written by the tester.

## Phase

- Number: 04
- Brief: `docs/team/logic-tests/phase-04-brief.md` (base branch `cursor/logic-tests-03-d86b`, commit `c63233e`)

## Result

**CLEAN.** Every acceptance criterion holds, and CI is green on the code head `a7ac9a8`. The final commit `23d565d` only adds the dev report and carries `[skip ci]`. The new `bug:` skip `D_4_9_under_de_DE_is_rejected` is real: unskipped, it fails with Expected 10, Actual 49, and the reason matches the parsing code. The game DLLs show that a Programmable Block script runs under the invariant culture (see "Script culture research"), so in game `D|4.9` is read as 4.9 on any OS language. The de-DE result is real for the code, but it does not happen in a normal game session.

Nothing blocks the next phase. There are notes for later: three items that the dev report says are pinned only by reading can be tested cheaply (shown with probe tests), one AMSM copy test cannot tell "skipped" from "dropped", and the cache-key suffix only follows the number of DLLs, not which DLLs.

## What was tested

- PR #6 in `SE-script-GridSystems`: `cursor/logic-tests-04-ebdf` into `cursor/logic-tests-03-d86b`. Open, not merged. Head `23d565da05600750ba7f788c27786146bf585370`, as expected; it has not moved. Base `c63233e`, still the tip of the base branch and the merge base.
- `git show --stat 23d565d`: only `docs/team/logic-tests/phase-04-dev-report.md` (265 added lines). So `a7ac9a8` is the last commit that changes code or CI, and its runs count for the final head.
- CI on `a7ac9a8`: PR run https://github.com/Lunatricky/SE-script-GridSystems/actions/runs/53091855392 and push run https://github.com/Lunatricky/SE-script-GridSystems/actions/runs/53091846078.
- Decisions D-31 to D-35 in `docs/team/logic-tests/decisions.md`.
- Policies read for this project in earlier phases: `universal/`, `roles/tester.md`, `teams.md`, `templates/test-report.md`, `categories/coding/testing.md`, `categories/coding/definition-of-done.md`, and the Space Engineers domain files.

## Checks run

CI first, then the diff, then each criterion, then the new bug skip, the script culture research, the edge coverage, the items pinned by reading, the constructor-less helper, the phase 03 notes, local runs (Linux box and the user's Windows PC), and judgment.

### CI

| Check | Result | How you know |
|---|---|---|
| Check runs on `a7ac9a8` | Pass | Four check runs, all `completed` / `success`: `test` and `game-tests` in each of the two runs. The final commit `23d565d` has no check runs, as expected with `[skip ci]`. |
| PR run 53091855392 | Pass | `pull_request`, head `a7ac9a8`, `success`. Run 05:01:58 to 05:03:20 (UTC), wall time 82 s. The log checked out the merge of `a7ac9a8` into `c63233e` ("HEAD is now at b7443d5 Merge a7ac9a8... into c63233e..."). |
| Push run 53091846078 | Pass | `push`, head `a7ac9a8`, `success`. Run 05:01:52 to 05:04:34 (UTC), wall time 162 s. |
| Game-free `net48` | Pass | PR run: `Passed!  - Failed:     0, Passed:    24, Skipped:     0, Total:    24, Duration: 155 ms - GridSystems.LogicTests.dll (net48)`. Push run: 24/24, 179 ms. |
| Game-free `net8.0` | Pass | PR run: `Passed!  - Failed:     0, Passed:    24, Skipped:     0, Total:    24, Duration: 34 ms - GridSystems.LogicTests.dll (net8.0)`. Push run: 24/24, 43 ms. |
| `GridSystems.GameTests` | Pass | PR and push: `Total tests: 16  Passed: 15  Skipped: 1`. Skipped: `ScriptIniRuleTests.R3_ForeignByteForByte`, reason `bug: foreign sections rebuilt key by key; comments, blank lines and position lost`. |
| `AMSW.LogicTests` | Pass | PR and push: `Total tests: 58  Passed: 55  Skipped: 3`, `IGC setup: yes`. Skipped: `R3_EmptyForeignSectionKept`, `R4_BrokenHeaderOnlyText`, `R3_ForeignByteForByte`, each with its `bug:` reason. Higher than phase 03 (17 passed). |
| `AMSM.LogicTests` | Pass | PR and push: `Total tests: 55  Passed: 51  Skipped: 4`. The three phase 03 skips plus `StorageDiscoveryTests.D_4_9_under_de_DE_is_rejected`, reason `bug: D\|4.9 under de-DE parses as 49 because '.' is the group separator`. Higher than phase 03 (16 passed). |
| Culture cases | Pass | PR and push logs show `Passed` for `en-US` and `de-DE` of `D_accepts_5_and_500` and `D_rejects_4_9_500_1_and_text` (AMSM), `R1_PlayerValueKept` and `R1_OutOfRangeKeptAsText` (AMSW and AMSM), and `R1_StrKeepsPlayerString` and `R1_NumClampsAndRewritesText` (`ScriptIni`). `Culture_is_default_outside_WithCulture` passed in all three assemblies. |
| Cache | Info | Push game job: `Cache not found for input keys: se-ds-dlls-298740-26815074-n19`, `Copied 19 DLLs into se-bin`, `se-bin size bytes: 26821304`, `Cache saved with key: se-ds-dlls-298740-26815074-n19`. PR game job: `Cache hit for: se-ds-dlls-298740-26815074-n19`. The derived suffix is still `n19`, as the dev report says. |
| Artifacts | Pass | Game job: "With the provided path, there will be 3 files uploaded". Game-free job: 2 files. Both `upload-artifact` steps still use `path: TestResults`. |

The counts match the dev report.

### Diff scope

`git diff --stat c63233e 23d565d`: 22 files, 1759 insertions, 45 deletions. `git diff --name-status c63233e a7ac9a8`:

```text
M  .github/workflows/logic-tests.yml
M  docs/team/logic-tests/decisions.md
M  tests/AMSM.LogicTests/AMSM.LogicTests.csproj
M  tests/AMSM.LogicTests/CustomDataTests.cs
A  tests/AMSM.LogicTests/IgcFilterTests.cs
A  tests/AMSM.LogicTests/ProgramFixture.cs
A  tests/AMSM.LogicTests/ResumeTests.cs
A  tests/AMSM.LogicTests/StorageTests.cs
A  tests/AMSM.LogicTests/xunit.runner.json
M  tests/AMSW.LogicTests/AMSW.LogicTests.csproj
A  tests/AMSW.LogicTests/BindingTests.cs
M  tests/AMSW.LogicTests/CopiedStoreTests.cs
M  tests/AMSW.LogicTests/CustomDataTests.cs
A  tests/AMSW.LogicTests/ProgramFixture.cs
A  tests/AMSW.LogicTests/StorageTests.cs
A  tests/AMSW.LogicTests/xunit.runner.json
M  tests/GridSystems.GameTests/GridSystems.GameTests.csproj
M  tests/GridSystems.GameTests/ScriptIniRuleTests.cs
A  tests/GridSystems.GameTests/xunit.runner.json
M  tests/README.md
A  tests/se-dll-subset.txt
```

Every path is under `tests/`, `.github/workflows/` or `docs/team/logic-tests/`. `decisions.md` only gains lines (D-32 to D-35).

### Acceptance criteria

| # | Criterion | Result | Reason / evidence |
|---|---|---|---|
| 1 | Branch and PR follow D-31 | Pass | PR #6 is open, base `cursor/logic-tests-03-d86b` at `c63233e`. PR #3, #4 and #5 are all still open, so this is the lowest unmerged base. |
| 2 | Deployed output unchanged | Pass | See Diff scope. `git diff --quiet c63233e HEAD -- AMSW AMSM Shared` reports no change, and no script folder, script `.csproj`, `.mdk.ini`, `GridSystems.sln` or root file is in the diff. |
| 3 | No binaries, no copied sources, artifacts only `TestResults` | Pass | No `.dll`, `.exe` or `.pdb` in the diff. Content hashes of all `.cs` files under `tests/` compared with all script `.cs` files: 0 matches. Every `Compile Include` in the three game test projects has `Link=`. AMSW.LogicTests links the same 19 compile entries as `AMSW/AMSW.csproj`, AMSM.LogicTests the same 20 as `AMSM/AMSM.csproj`. |
| 4 | Copy stamp, each script | Pass | AMSW `CopiedStoreTests.cs`: `CopiedStore_returns_false_when_storage_id_matches_Me`, `CopiedStore_returns_true_when_storage_id_differs_from_Me`, `CopiedStore_trims_spaces_on_first_line` (same id and other id, both with spaces), `CopiedStore_old_C_missing_block_is_copy`, `CopiedStore_old_C_present_block_is_not_copy`, `CopiedStore_C0_is_not_copy`, `CopiedStore_unparsable_C_is_not_copy`. AMSM `StorageTests.cs` has the same seven with AMSM names, plus `CopiedStore_old_D_first_line_is_not_copy`. Empty Storage: `Empty_storage_load_does_nothing` in both `StorageTests.cs`; the AMSW one presets `_motherPbId`, `_motherGridId`, `_bindTag`, `SavedDockConnId` and `_stkRec` and checks all five are unchanged. |
| 5 | AMSW load | Pass | `Copy_starts_fresh_and_skips_saved_fields` (copied Storage with `C|`, `M|`, `G|`, `K|`, `X|`; asserts `_motherPbId`, `_motherGridId`, `_bindTag`, `SavedDockConnId`, `_stkRec` all default). `Own_storage_restores_C_M_G_K_X`. `Save_writes_I_first_and_K_only_when_bind_tag_set` (first line `I\|111`, no `K\|` when `_bindTag` is null, `K\|AMS_V1` when set). `Save_load_round_trip_keeps_binding_and_tag`. |
| 6 | AMSM load | Pass, with one weak assertion | `Copy_keeps_D_O_G_and_skips_the_rest` (MaxDepth 40, ore mask 2, one vein; `_jobClosing` false, workers empty, plan not paused, JobId 0). `D_accepts_5_and_500` (`en-US`, `de-DE`). `D_rejects_4_9_under_en_US`, `D_rejects_4_9_500_1_and_text` (both cultures). `D_4_9_under_de_DE_is_rejected` skipped as a bug (see below). `O_rejects_0_and_negatives_and_masks_extra_bits` (`O\|1025` gives 1). `K1_sets_job_closing_K0_and_bare_K_do_not`, `Save_writes_K1_only_when_closing` (also first line `I\|111`). `Worker_row_missing_mother_connector_is_dropped`, `Worker_row_present_mother_connector_is_kept`. Weak assertion: see note 2 about the `W\|` row in the copy test. |
| 7 | AMSW channel binding | Pass | `Listen_same_tag_keeps_binding_and_does_not_save`, `Listen_other_tag_while_bound_clears_binding_on_first_call` (binding cleared, `K\|NEW` saved, no broadcast after `_tx.Tick`), `Listen_reload_other_tag_sends_registration_on_new_tag` (`Received(1).SendBroadcastMessage("NEW", ...)`), `Listen_old_save_without_K_keeps_binding_and_adopts_tag`, `Bind_zero_pb_does_nothing`, `Bind_grid_id_zero_does_not_overwrite`, `Bind_no_change_does_not_save`. The `SendBroadcastMessage` overload takes an optional `TransmissionDistance`, so the three-argument matcher does match the two-argument call in `RepeatIgcSender.Tick`. |
| 8 | `AcceptOrder` and `TakeBind` | Pass | `AcceptOrder_non_order_kind_is_accepted`, `AcceptOrder_bound_accepts_mother_sender`, `AcceptOrder_bound_rejects_other_sender`, `AcceptOrder_unbound_RCL_undocked_is_accepted`, `AcceptOrder_unbound_RCL_docked_elsewhere_is_refused`, `AcceptOrder_unbound_STP_SKP_LIM_are_refused`, `AcceptOrder_unbound_JOB_HVR_DBCN_bind_to_sender`, `AcceptOrder_unbound_SHF_END_accepted_without_binding`. `TakeBind_too_few_fields_does_nothing`, `TakeBind_not_docked_does_nothing`, `TakeBind_id_mismatch_does_nothing`, `TakeBind_connector_match_binds`, `TakeBind_grid_match_binds`, `TakeBind_sender_zero_uses_payload_pb_id`. |
| 9 | Unicast tag drop | Pass | AMSW `Unicast_other_tag_is_consumed_and_not_handled` (queue empty, `_motherPbId` still 0) and `Unicast_channel_tag_is_handled` (`_motherPbId` 222 after a `JOB`). AMSM `IgcFilterTests`: other tag consumed, registry empty; `AMS_V1` `REG` handled, one worker 222. |
| 10 | `X\|` pre-alarm record | Pass | `X_record_round_trip_is_verbatim` (record with `\|` characters, loaded and saved), `StkWhy_returns_text_before_first_bar`, `Empty_X_record_writes_no_X_line`, `Copy_does_not_restore_X_record`. `RaiseStuckAlarm` field order is pinned by reading (D-35); see "Items pinned only by reading". |
| 11 | AMSM job resume | Pass | `NearTarget_dot_just_above_0_99_is_accepted`, `NearTarget_dot_just_below_0_99_is_rejected`, `NearTarget_sideways_exactly_at_limit_is_accepted`, `NearTarget_sideways_just_over_limit_is_rejected` (SpacingX 4, SpacingY 5), `NearTarget_along_axis_at_limit_is_accepted` and `..._just_over_limit_is_rejected` (both + and - sides), `NearTarget_no_frame_is_rejected`, `NearTarget_short_dig_direction_is_rejected`. Through `TryMine`: `TryMine_job_closing_refuses` ("Job finishing. dock or stop first."), `TryMine_resumes_when_mother_within_5000m` (Me at 5000 m), `TryMine_does_not_resume_when_mother_just_over_5000m` (5000.1 m), `TryMine_does_not_resume_when_not_paused`. The hit stays at the origin while Me moves, so the 5,000 m check is shown to use the mother PB position, not the hit. |
| 12 | Bugs: skips only with `bug:` | Pass | Eight `bug:` skips in the sources (each nested test and its wrapper carry the same skip). No other skips. The new one is confirmed below. |
| 13 | Phase 03 notes folded in | Pass | See "Phase 03 notes folded in". |
| 14 | CI green on the final PR head, higher counts, skips only `bug:` | Pass | See CI. The dev report cites runs 53091855392 and 53091846078 on `a7ac9a8` with these counts. It writes "head X" and defines X as `a7ac9a8` (note 6). |
| 15 | Local check gives the same counts | Pass | Box and Windows PC runs below match CI. |
| 16 | No personal names, usernames or machine names | Pass | Searched the diff and commit messages of `c63233e..HEAD`: no match. |

### New bug skip: AMSM `D_4_9_under_de_DE_is_rejected`

Method: a copy of the PR head on the Linux box, `SE_BIN` pointing at the Dedicated Server `DedicatedServer64` (build 26815074). Both `[Fact(Skip = "bug: D|4.9...")]` lines in `tests/AMSM.LogicTests/StorageTests.cs` were changed to `[Fact]`, and AMSM.LogicTests was run.

- Result: `Failed IngameScript.StorageDiscoveryTests.D_4_9_under_de_DE_is_rejected`, `Expected: 10`, `Actual:   49`. Totals: 51 passed, 1 failed, 3 skipped. Exit code 1.
- Code: `AMSM/Program.cs` lines 69–73 call `TryParseDouble(line.Substring(2), out d)` and accept `d` only in 5–500. `TryParseDouble` (`Shared/AmsProtocol.cs` lines 51–56) calls `double.TryParse(s, out v)` with no culture argument, so it uses the current culture. Under `de-DE`, `.` is the thousands separator, so `4.9` reads as 49, which is inside 5–500.
- Verdict: the skip is real and its reason matches the code. `Save` writes `D|` with `FmtD` (`Shared/AmsProtocol.cs` lines 46–49, `v.ToString("0.###")`), which is also culture-sensitive.
- In game: see the next section. Under the invariant culture the game gives scripts, `D|4.9` is 4.9 and is rejected, so the bug is latent unless something changes the script culture.

### Script culture research

Question: does a Programmable Block script's thread culture follow the OS or game language, or is it forced to invariant?

Method: IL of every DLL in the Dedicated Server `DedicatedServer64` folder (ilspycmd `-il`), searched for `set_CurrentCulture`, `set_CurrentUICulture`, `set_DefaultThreadCurrentCulture`, `InvariantCulture` and `CultureInfo`. The client `Sandbox.Game.dll` and `SpaceEngineers.exe` were copied from the user's Windows PC (read-only copy) and checked the same way. Client `Sandbox.Game.dll` SHA-256 `FD7D5204...` differs from the Dedicated Server one (`BB2966FC...`), but their IL output is byte-identical.

Evidence:

1. Startup sets the main thread to invariant. `Sandbox.MyInitializer.InvokeBeforeRun` calls `InitExceptionHandling` (IL_0054). In `InitExceptionHandling`:
   ```text
   IL_00bd: call class Thread Thread::get_CurrentThread()
   IL_00c2: call class CultureInfo CultureInfo::get_InvariantCulture()
   IL_00c7: callvirt instance void Thread::set_CurrentCulture(class CultureInfo)
   IL_00cc: call class Thread Thread::get_CurrentThread()
   IL_00d1: call class CultureInfo CultureInfo::get_InvariantCulture()
   IL_00d6: callvirt instance void Thread::set_CurrentUICulture(class CultureInfo)
   ```
   The client `SpaceEngineers.exe` calls `Sandbox.MyInitializer::InvokeBeforeRun` (IL_00f6). The Dedicated Server calls it from `VRage.Dedicated.MyConfigurator` (IL_0090), and `VRage.Dedicated.WindowsService` also sets its main thread to `InvariantCulture` (IL_0037–IL_004c).
2. The update thread is that main thread. The `MySandboxGame` constructor stores `Thread::get_CurrentThread()` with `set_UpdateThread` (IL_00f7–IL_00fc).
3. Scripts run on the update thread. `MyProgrammableBlock.RunSandboxedProgramAction` compares `MySandboxGame.Static.UpdateThread` with `Thread.CurrentThread` and logs "PB invoked from parallel thread (logged only once)!" when they differ.
4. Each script run sets a saved culture. `MyProgrammableBlock.RunSandboxedProgramActionCore`:
   ```text
   IL_0000: call CultureInfo CultureInfo::get_CurrentCulture()      -> local 0
   IL_0006: call CultureInfo CultureInfo::get_CurrentUICulture()   -> local 1
   IL_000c: ldsfld CultureInfo MyProgrammableBlock::m_safeCulture
   IL_0011: call void CultureInfo::set_CurrentCulture(class CultureInfo)
   IL_0016: ldsfld CultureInfo MyProgrammableBlock::m_safeUICulture
   IL_001b: call void CultureInfo::set_CurrentUICulture(class CultureInfo)
   ...
   finally:
   IL_01f2: ldloc.0
   IL_01f3: call void CultureInfo::set_CurrentCulture(class CultureInfo)
   IL_01f8: ldloc.1
   IL_01f9: call void CultureInfo::set_CurrentUICulture(class CultureInfo)
   ```
   This wraps the constructor run (`CreateInstance`), `Save` (`UpdateStorage`) and `Main`.
5. The saved culture is captured, not hard-coded. The `MyProgrammableBlock` static constructor:
   ```text
   IL_0000: call CultureInfo CultureInfo::get_CurrentCulture()
   IL_0005: stsfld CultureInfo MyProgrammableBlock::m_safeCulture
   IL_000a: call CultureInfo CultureInfo::get_CurrentUICulture()
   IL_000f: stsfld CultureInfo MyProgrammableBlock::m_safeUICulture
   ```
   The type is first used when a world loads programmable blocks, long after step 1, on the update thread.
6. Nothing in the game assemblies sets the culture to anything but invariant. The only other `set_CurrentCulture` calls in `Sandbox.Game` are `MyNetworkMonitor.Init` and the `MyEntityCreationThread` constructor, both `InvariantCulture`. `VRage.Library` sets its worker threads to invariant. No `DefaultThreadCurrentCulture` setter was found.
7. Whitelist: `SpaceEngineers.Game.MySpaceGameDefaultIlChecker.AllowDefaultNamespaces` passes `typeof(System.Globalization.Calendar)` to `AllowNamespaceOfTypes`, which allows the whole namespace. The SE wiki "Whitelist Overview" lists `System.Globalization.*` under full namespaces. So `CultureInfo` is allowed in scripts.

Web search (Keen support forum, SE wiki, MDK wiki, GitHub) found no statement about the culture of PB scripts.

**Verdict: forced invariant.** Scripts run on the main/update thread, which startup sets to invariant, and each script run sets the culture to the value captured by the `MyProgrammableBlock` static constructor, which is that same invariant culture. It does not follow the OS or the game language. One limit: the capture happens at first use, so a plugin that changed the main thread's culture before the first programmable block loads could change it. Nothing in the game code does that.

Optional in-game confirmation, if wanted: put this in a programmable block on a PC whose Windows regional format uses a comma decimal (for example German), compile and run it, and open the block's detail info:

```csharp
public Program() { Runtime.UpdateFrequency = UpdateFrequency.Update10; }
public void Main(string argument, UpdateType updateSource)
{
    Echo("culture: " + System.Globalization.CultureInfo.CurrentCulture.Name);
    double d;
    Echo("4.9 parsed: " + double.TryParse("4.9", out d) + " = " + d);
    Echo("4,9 parsed: " + double.TryParse("4,9", out d) + " = " + d);
    Echo("format: " + (4.9).ToString());
}
```

Forced invariant predicts: culture `` (empty name), `4.9` parsed as 4.9, `4,9` not parsed as 4.9, and `4.9` printed with a dot.

### Edge coverage: both sides of each rule

| Rule / edge | One side | Other side | Both tested |
|---|---|---|---|
| Copy stamp: `I\|` id | same id, not copy: AMSW `CopiedStore_returns_false_when_storage_id_matches_Me`, AMSM `CopiedStore_same_I_id_is_not_copy` | other id, copy: AMSW `CopiedStore_returns_true_when_storage_id_differs_from_Me`, AMSM `CopiedStore_other_I_id_is_copy` | Yes |
| Copy stamp: spaces on line 1 | trimmed same id | trimmed other id (both in `CopiedStore_trims_spaces_on_first_line`) | Yes |
| Copy stamp: old `C\|id` | block missing, copy: `CopiedStore_old_C_missing_block_is_copy` | block present, not copy: `CopiedStore_old_C_present_block_is_not_copy` | Yes |
| Copy stamp: `C\|0`, unparsable `C\|` | `CopiedStore_C0_is_not_copy`, `CopiedStore_unparsable_C_is_not_copy` | old `C\|` copy case above | Yes |
| Copy stamp: old AMSM first line `D\|` | `CopiedStore_old_D_first_line_is_not_copy` | n/a | Yes |
| Empty Storage | `Empty_storage_load_does_nothing` (both) | own Storage loads: `Own_storage_restores_C_M_G_K_X` | Yes |
| AMSW copy vs own load | `Copy_starts_fresh_and_skips_saved_fields` | `Own_storage_restores_C_M_G_K_X` | Yes |
| AMSW `Save` writes `K\|` | `_bindTag` null: no `K\|` | set: `K\|AMS_V1` (both in `Save_writes_I_first_and_K_only_when_bind_tag_set`) | Yes |
| AMSW `K\|` channel: `Listen` | same tag keeps binding, no save: `Listen_same_tag_keeps_binding_and_does_not_save` | other tag while bound clears: `Listen_other_tag_while_bound_clears_binding_on_first_call` | Yes |
| AMSW other tag: first call vs reload | first call sends nothing: `Listen_other_tag_while_bound_clears_binding_on_first_call` | reload sends one broadcast on new tag: `Listen_reload_other_tag_sends_registration_on_new_tag` | Yes |
| AMSW old save without `K\|` | `Listen_old_save_without_K_keeps_binding_and_adopts_tag` | saved `K\|` with other tag clears (above) | Yes |
| AMSW `Bind` | `Bind_zero_pb_does_nothing`; grid id 0 keeps grid: `Bind_grid_id_zero_does_not_overwrite`; no change no save: `Bind_no_change_does_not_save` | a real bind saves and sets ids: `AcceptOrder_unbound_JOB_HVR_DBCN_bind_to_sender`, `TakeBind_grid_match_binds` | Yes |
| AMSM copy keeps `D\| O\| G\|` | kept: `Copy_keeps_D_O_G_and_skips_the_rest` | skipped `K\| W\| P\|`: same test | Yes for `K\|` and `P\|`; `W\|` not distinguished (note 2) |
| AMSM `D\|` range | 5 and 500 accepted: `D_accepts_5_and_500` | 4.9, 500.1, text rejected: `D_rejects_4_9_under_en_US`, `D_rejects_4_9_500_1_and_text`; de-DE 4.9 skipped bug | Yes |
| AMSM `O\|` | 0 and -1 rejected, extra bits masked: `O_rejects_0_and_negatives_and_masks_extra_bits` | valid `O\|2` kept: `Copy_keeps_D_O_G_and_skips_the_rest` | Yes |
| AMSM `K\|` job closing | `K\|1` sets | `K\|0` and bare `K\|` do not (`K1_sets_job_closing_K0_and_bare_K_do_not`) | Yes |
| AMSM `Save` writes `K\|1` | closing: written | not closing: not written (`Save_writes_K1_only_when_closing`) | Yes |
| AMSM worker row drop | mother connector missing: dropped | present: kept | Yes |
| AMSM job closing refusal | `TryMine_job_closing_refuses` | not closing resumes: `TryMine_resumes_when_mother_within_5000m` | Yes |
| Unicast tag | other tag consumed, not handled | `ChannelTag` handled (AMSW `BindingTests`, AMSM `IgcFilterTests`) | Yes |
| `AcceptOrder` bound | mother sender accepted | other sender refused | Yes |
| `AcceptOrder` unbound `RCL` | undocked accepted | docked elsewhere refused | Yes |
| `AcceptOrder` unbound `STP`/`SKP`/`LIM` | refused | bound mother sender accepted (`AcceptOrder_bound_accepts_mother_sender` uses `JOB`; bound `STP` not separately tested, minor) | Mostly |
| `AcceptOrder` unbound `JOB`/`HVR`/`DBCN` | bind to sender | `SHF`/`END` accepted without binding | Yes |
| `AcceptOrder` non-order kind | `AcceptOrder_non_order_kind_is_accepted` | order kinds above | Yes |
| `TakeBind` | too few fields, not docked, id mismatch: nothing | connector match, grid match, sender 0 uses payload id: binds | Yes |
| `X\|` record | round trip verbatim; `StkWhy` | empty record writes no `X\|`; copy does not restore | Yes |
| `NearTarget` dot | just above 0.99 accepted | just below rejected | Yes |
| `NearTarget` sideways | exactly at 3 x max accepted | just over rejected | Yes |
| `NearTarget` along axis | at +limit and -limit accepted | just over +limit and -limit rejected | Yes |
| `NearTarget` frame and direction | no frame rejected; short direction rejected | accepted cases above | Yes |
| `TryMine` resume | paused, mother within 5,000 m: resumed | just over 5,000 m: not resumed; not paused: not resumed | Yes |

No required edge is missing. The only weak spot is the AMSM copy test's `W\|` assertion (note 2).

### Items pinned only by reading

Probe tests were added to a scratch copy of the PR head on the box (Dedicated Server DLLs), using the existing `ProgramFixture`. Nothing was committed.

| Item | Dev's reason | Probe result | Verdict |
|---|---|---|---|
| `RaiseStuckAlarm` field count and order | Needs controller velocity, `SetState`, flight stop, antenna pulse, `Save`, `SendStatus` (D-35) | With one `IMyShipController` substitute on `_blocks.Controller` (`Closed` false, `GetShipVelocities()` linear (3, 4, 0), angular (0, 0, 0.5)), `RaiseStuckAlarm(new Vector3D(1, 2, 3))` ran without error. `_stkRec` = `Idle: \|None\|0.0\|0.0\|0\|0\|none\|5.0\|0.50`, and Storage contains `X\|Idle: \|None\|0.0\|0.0\|0\|0\|none\|5.0\|0.50`. Nine fields, in the order the brief gives; speed 5.0 and turn 0.50 come from the substitute. | Cheaply testable. Note 1. |
| `_stkRec` cleared by `reset` | Needs more of the state machine | `HandleCommand("reset")` with `_stkRec` preset ran without error; `_stkRec` became `""` and Storage had no `X\|` line. | Cheaply testable. Note 1. |
| `_stkRec` cleared by `BeginJob` | Same | `BeginJob(...)` with a new target and `_stkRec` preset ran without error; `_stkRec` became `""`. `BeginJob` clears it only when the target does not match the saved job (`AMSW/Features/MiningOps.cs` lines 481–484). | Cheaply testable. Note 1. |
| Constructor order `LoadStorage` then `Listen` (`AMSW/Program.cs` lines 34 and 39) | Constructor is not run | Not probed. The constructor reads Custom Data, scans the grid, sets up IGC listeners and sends a registration, so running it needs a fuller game double than the fixture has. The order matters for the first `Listen`: `LoadStorage` restores `_bindTag` before `Listen` compares it. The `Listen` tests set `_bindTag` directly, which gives the same state the constructor would have after `LoadStorage`. | Acceptable as pinned by reading. |

### The constructor-less helper

`ProgramFixture.Create` uses `FormatterServices.GetUninitializedObject`, so neither constructor nor field initializers run.

- AMSW constructor (`AMSW/Program.cs` lines 30–60): `SyncCustomData`, `LoadStorage`, `_blocks.Scan`, `RestoreAntenna`, `Listen`, unicast listener setup, docked/idle state choice, `SendRegistration`, update frequency, display. AMSM constructor (`AMSM/Program.cs` lines 21–56): creates `_hold`, `SyncCustomData`, scan, connector capture for saved workers, `Listen`, `LoadStorage`, menu snapshot restore, `_hold.Start`, `Save`.
- The tests call `LoadStorage`, `Listen`, `Save`, `Bind`, `AcceptOrder`, `TakeBind`, `ProcessIncomingIgc` and `TryMine` directly, so skipping the constructor does not skip the behavior under test. It does mean the constructor's own order is not tested (previous table).
- Field initializers that the fixture does not restore, checked against the paths under test:
  - AMSW `_stkRec = ""` (`StuckAlarm.cs` line 21): restored by the fixture.
  - AMSW `_workerDockUpAxis = 2` (`DockingOps.cs` line 35): not restored, so it is 0. `Save` writes `F\|0\|0\|0` instead of `F\|0\|0\|2` (seen in the probe Storage). No test asserts the `F\|` line, and `LoadStorage` only reads `F\|` when present, so no assertion is affected.
  - AMSW string notes `_dockNote`, `_shaftNote` (`""`): left null. `Note()` returns them, and string concatenation treats null as empty, so the probe record reads `Idle: \|` as it would in game.
  - AMSM `_shaftAllowed = new bool[0]`, `_lastAction = "Ready"`: restored by the fixture.
  - AMSM `_jobCounter = 1` (`Dispatch.cs` line 9): not restored, so it is 0. A new job started by `TryMine` would get id 1 instead of 2. No test asserts a new job id; the resume tests check the "Resumed job #" text and the plan flags.
  - Tick counters with negative defaults (`_lastRegTick = -9999` and similar) are 0 in the fixture. None of the tested paths depend on them.
- Verdict: acceptable. The skipped constructor and initializers do not hide behavior that the tests claim to cover. If later phases test `Save` output in full or new job ids, the fixture should restore `_workerDockUpAxis = 2` and `_jobCounter = 1`.

### Phase 03 notes folded in

| Note | Result | Evidence |
|---|---|---|
| `ScriptIni` `R1_NumClampsAndRewritesText` asserts `Speed=10` | Done | `tests/GridSystems.GameTests/ScriptIniRuleTests.cs`: `Assert.Contains("Speed=10", written)` and `Assert.Equal("10", Parse(written).Get("Test Main", "Speed").ToString())`. Passed for `en-US` and `de-DE` in CI. |
| `R3_EndContentKept` appears once and last | Done | AMSW and AMSM `CustomDataTests.cs` and `ScriptIniRuleTests.cs` add `Assert.Equal(1, CountToken(..., end))` and `Assert.EndsWith(end, ...)`. `CountToken` counts non-overlapping ordinal occurrences. All three passed in CI. |
| Culture isolation | Done | `xunit.runner.json` in `GridSystems.GameTests`, `AMSW.LogicTests` and `AMSM.LogicTests`: `"parallelizeAssembly": false, "parallelizeTestCollections": false`, copied to the output folder (present in `bin/Release` after the box run). Every `WithCulture` saves and restores `CurrentCulture` and `CurrentUICulture` in `finally` (AMSM `StorageTests.cs` lines 226–241 and `CustomDataTests.cs`, AMSW `CustomDataTests.cs`, `ScriptIniRuleTests.cs`). `Culture_is_default_outside_WithCulture` exists in all three assemblies and passed. Limit: the check compares with the culture at the start of that test, so it proves restore, not that the default is invariant. |
| `-nNN` cache key from the DLL list | Done, with a limit | Workflow lines 92–93: `$needed = @(Get-Content -LiteralPath "tests/se-dll-subset.txt" \| Where-Object { $_.Trim().Length -gt 0 })` and `"key=se-ds-dlls-298740-$buildId-n$($needed.Count)"`. The completeness check (line 114) and the copy list (line 144) read the same file. `tests/se-dll-subset.txt` has 19 non-empty lines. Simulated: adding a line gives `n20`, removing one gives `n18`, but renaming one entry (same count) keeps `n19`. See note 3. |

### Local run on the Linux box (.NET SDK 8.0.428, Mono)

- Game-free: 24/24 on `net48` (Mono) and 24/24 on `net8.0`, exit code 0.
- With `SE_BIN` unset, `GridSystems.GameTests`, `AMSW.LogicTests` and `AMSM.LogicTests` each print `SKIPPED: game DLLs unavailable (SE_BIN is not set).` and exit 0.
- With the Dedicated Server DLLs: GameTests `Passed: 15, Skipped: 1, Total: 16`; AMSW `Passed: 55, Skipped: 3, Total: 58`, `IGC setup: yes`; AMSM `Passed: 51, Skipped: 4, Total: 55`. Exit code 0. Same as CI, same skip reasons.

### Local run on the user's Windows PC

- Space Engineers was not running.
- Main working copy before: branch `refactor/consolidate-system-scripts`, HEAD `32eeff1`, with staged Combat Systems files, unstaged AMSM/AMSW changes and untracked recipe and blueprint files.
- `git fetch origin cursor/logic-tests-04-ebdf` gave `FETCH_HEAD` `23d565d`. The detached worktree `%TEMP%\gs-phase04` was at `23d565da05600750ba7f788c27786146bf585370`.
- `powershell -NoProfile -File tests/run-game-tests.ps1 -SeBin "C:\Program Files (x86)\Steam\steamapps\common\SpaceEngineers\Bin64"`:

```text
  VRage.Game.dll  FileVersion=1.0.0.0 Size=4431000 SHA256=B8D8FDDFAF62BC246A60C81C60135F46DBA8FE226BDCB2DB233A4C27FCE3E559
  VRage.Math.dll  FileVersion=1.0.0.0 Size=593560 SHA256=FE9422FB16B10EC4294EDBED1B7F4CFD3DA3D39D5C2505E0DD3847ACEB10382E
  VRage.Library.dll  FileVersion=1.0.0.0 Size=562840 SHA256=153BD86852D63D7D4C8B9CC76E50A64DD5E7443BA7362A674793B4B1C4733C07
  Sandbox.Common.dll  FileVersion=1.0.0.0 Size=120472 SHA256=95324BEF086C3793DA6574D2CCE2B3E8CCBA07504D5DC85067B7FFCF47FB7A94
  Sandbox.Game.dll  FileVersion=0.1.1 Size=11013784 SHA256=FD7D520416CB58EF6AC19D34FC7A08F4E6B382807B06898E1D250D4321254000
  SpaceEngineers.Game.dll  FileVersion=1.0.0.0 Size=2994328 SHA256=343330E55BA3C5F81394E668D8DB43877490D5C43677F4C69037108E1DF6657E

Passed!  - Failed:     0, Passed:    15, Skipped:     1, Total:    16, Duration: 1 s - GridSystems.GameTests.dll (net48)
Passed!  - Failed:     0, Passed:    55, Skipped:     3, Total:    58, Duration: 1 s - AMSW.LogicTests.dll (net48)
Passed!  - Failed:     0, Passed:    51, Skipped:     4, Total:    55, Duration: 2 s - AMSM.LogicTests.dll (net48)
EXIT=0
```

- Hashes against CI: the client DLLs differ from CI's Dedicated Server DLLs, as expected. CI: `VRage.Game.dll` 4421120 `1A05E5BB...`, `VRage.Math.dll` 583680 `D5BB21CF...`, `VRage.Library.dll` 552960 `74D11162...`, `Sandbox.Common.dll` 110592 `0195389A...`, `Sandbox.Game.dll` 11003904 `BB2966FC...`, `SpaceEngineers.Game.dll` 2984448 `18C60DDC...`. All six differ in size and SHA-256; the `FileVersion` values are equal. The counts are the same on both sets.
- For the culture question, the client `Sandbox.Game.dll` and `SpaceEngineers.exe` were copied to `%TEMP%` and then to the box for IL inspection. The `%TEMP%` copies were deleted afterwards.
- Cleanup: `git worktree remove --force` unregistered the worktree but left the folder ("Permission denied"). After a short wait, `Remove-Item -Recurse -Force` deleted it (`Test-Path` false). `git worktree prune` was run. `git worktree list` shows only the main copy and the older worktree that was already there. The main working copy's `git status --porcelain=v1 -uall` after cleanup is identical to the one captured before, and HEAD is still `32eeff1`. The fetch added the remote-tracking ref `origin/cursor/logic-tests-04-ebdf` only. Nothing was installed.

## Issues

None that block the next phase.

## Notes for later

1. Three items recorded as pinned only by reading are cheaply testable with the existing fixture: `RaiseStuckAlarm` field order (one controller substitute), `reset` clearing `_stkRec` (`HandleCommand("reset")`), and `BeginJob` clearing `_stkRec` on a new target. Probe runs are quoted above. Low severity; adding these tests would turn D-35's reading into checks.
2. AMSM `Copy_keeps_D_O_G_and_skips_the_rest` asserts `Assert.Empty(fx.Registry.Workers)` for the `W\|555\|666\|777\|Miner` row, but connector 777 is not on the grid, so the row would be dropped at `AMSM/Program.cs` lines 100–102 even if the copy filter did not skip `W\|`. Check: in a scratch copy, connector 777 was added to the grid and the copy test still passed with 0 workers; with the first line changed to `I\|111` (own Storage), the same test failed on `_jobClosing` and printed `COPYWORKERS=1`. So the behavior is right, but this assertion does not prove `W\|` is skipped. Fix for the test: register connector 777 in that test. Low severity.
3. The cache-key suffix is the line count of `tests/se-dll-subset.txt`. Adding or removing a DLL changes the key, but replacing one DLL name with another keeps the same count and key. If the old cache then lacks the new DLL, the completeness check re-downloads, but the result cannot be saved under the existing key, so later runs download again. Correct, only slower. A short content hash of the file would cover renames.
4. The constructor-less fixture leaves AMSW `_workerDockUpAxis` at 0 (real default 2) and AMSM `_jobCounter` at 0 (real default 1). Harmless for current assertions.
5. `Culture_is_default_outside_WithCulture` compares against the culture at the start of the test. It shows `WithCulture` restores the culture, not that the process default is invariant.
6. The dev report says "runs on X" and "CI on head X", with X defined as `a7ac9a8` later. Leftover placeholder, harmless.
7. Carried forward, not blocking: the `skip_game_dlls` `workflow_dispatch` run and the D-30 "build id unavailable" path.

## In-game testing

Not needed for this phase. The PR adds only tests, CI config and docs, and changes no script code. The optional culture check above would confirm the IL reading in game.

## Recommendation

Next phase. Merging PR #6 is the user's call.
