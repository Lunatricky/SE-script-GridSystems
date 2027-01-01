# Phase brief

Written by the analyst. Dev works only from this file.

## Phase

- Number: 04
- Name: AMSW/AMSM Storage parsing, binding and ID filtering, through the real script code

## Goal

Pin how the proven mining scripts load their Storage, detect a pasted copy, bind a worker to a mother, and filter incoming orders and messages (D-14, D-15). Use the real AMSW and AMSM code in the `SE_BIN`-gated per-script test assemblies from phases 02–03, against the real game DLLs. Tests describe today's behavior. Where today's behavior looks wrong, the test is skipped with `bug: <one line>` and reported, and the script is not fixed (D-10). Also fold in the cheap notes from `phase-03-test-report.md`. No script code changes and no refactor (D-13).

## Inputs

- Repo `Lunatricky/SE-script-GridSystems`. **Branch from `cursor/logic-tests-03-d86b`** (PR #5) and open the PR against it. If PRs have merged when you start, use the lowest unmerged base: `cursor/logic-tests-03-d86b` while PR #5 is open, otherwise `refactor/consolidate-system-scripts` (D-31).
- Phase 03 output: `tests/AMSW.LogicTests/` (`CopiedStoreTests.cs`, `CustomDataTests.cs`, the `CreateProgram` pattern, NSubstitute, D-26 discovery wrappers), `tests/AMSM.LogicTests/` (D-29), `tests/GridSystems.GameTests/ScriptIniRuleTests.cs`, `.github/workflows/logic-tests.yml` (D-30), `tests/run-game-tests.ps1`, and `phase-03-dev-report.md` / `phase-03-test-report.md` (its notes for later).
- Decisions: `docs/team/logic-tests/decisions.md`, especially D-10, D-12, D-13, D-14, D-15, D-21, D-23, D-26, D-29 to D-31.
- Code under test (line numbers at `838a424`; the script files are the same as on `refactor/consolidate-system-scripts` `32eeff1`):
  - `Shared/AmsProtocol.cs`: `CopiedStore` (lines 19–25); message kind constants (lines 29–43).
  - `AMSW/Program.cs`: constructor order (`LoadStorage` line 34, then `Listen` line 39), `LoadStorage` (150; copy check 153, `C|` 159, `M|` 165, `K|` 171, `G|` 172, `X|` 227), `Save` (281; `I|` 284, `C|` 285, `K|` only when set 288, `SaveStuck` 319).
  - `AMSW/Features/Comms.cs`: `DockedOther` (50), `Listen` (62), `Bind` (82), `AcceptOrder` (94), `TakeBind` (112), `ProcessIncomingIgc` (219; unicast tag check 229), `HandleIgcMessage` (234; `AcceptOrder` call 251).
  - `AMSW/Features/StuckAlarm.cs`: `_stkRec` (21), `StkWhy` (23), `RaiseStuckAlarm` (71), `SaveStuck` (273). Cleared in `AMSW/Features/Commands.cs` line 90 and `AMSW/Features/MiningOps.cs` line 484.
  - `AMSM/Program.cs`: `LoadStorage` (58; copy filter 68, `D|` 69–74, `K|` 81–82, `O|` 83–88, `G|` 89–90, worker rows with a missing mother connector dropped 99–102), `Save` (105; `I|` 108, `K|1` 113).
  - `AMSM/Features/DockBeacon.cs`: `Listen` (11), `ProcessIncomingIgc` (21; unicast tag check 31).
  - `AMSM/Domain/ShaftPlan.cs`: `HasFrame` (49), `Pause` (106), `NearTarget` (123–130).
  - `AMSM/Features/MiningCoord.cs`: `TryMine` (191; job-closing refusal 198, resume condition 215).
- Rule source: `docs/team/logic-tests/plan.md` (phase 04 row) and `projects/grid-systems/logic/amsw.md` / `amsm.md` in `Lunatricky/SE-Policies`.

### What the code does today (analyst's reading, to be confirmed by the tests)

- **Copy stamp (`CopiedStore`, both scripts):** `Save` writes `I|<Me.EntityId>` as the first Storage line. On load, if line 1 (trimmed) starts with `I|`, it's a copy when it isn't exactly `"I|" + Me.EntityId`.
  - Older Storage with no `I|` line: it's a copy only when line 1 is `C|<id>`, the id parses, isn't 0, and `GridTerminalSystem.GetBlockWithId(id) == null`. `C|0`, a `C|` id that this grid has, or any other first line means not a copy.
  - So old AMSM Storage (first line `D|...`) is never treated as a copy.
- **Pasted AMSW starts fresh:** `LoadStorage` returns before reading any line, so the copy is unbound (`_motherPbId` 0), has no job and no `K|`.
- **Pasted AMSM keeps player settings:** only `D|`, `O|` and `G|` are read. Everything else (`T|`, `W|`, `P|`/`F|`/`A|`/`U|`, `K|`, `N|`, `Z|`, seat holds) is skipped.
  - `D|` is accepted only in 5–500 (inclusive). Outside that range, or unparsable, `MaxDepth` keeps its value.
  - `O|` is accepted only when it's an integer > 0, and it's masked to the known ore bits.
  - After loading (copy or not), worker rows whose `MotherConnId` is non-zero and not found on the grid are removed.
- **AMSW `K|` is the channel binding:** `K|<tag>` is the channel the binding was made on (`_bindTag`). `Save` writes it only when it isn't null.
  - On load, `Listen` registers the broadcast listener on the current `ChannelTag`. If `_bindTag` equals the tag, nothing else happens.
  - If `_bindTag` is set, differs from the tag, and the worker is bound (`_motherPbId != 0`): the binding is cleared (`_motherPbId = _motherGridId = 0`). If a listener was already live (a reload, not the constructor's first call), the worker re-sends its registration (`SendRegistration`). Then `_bindTag = tag` and `Save()`.
  - **Old saves with no `K|`** (`_bindTag == null`) keep their binding and just adopt the current tag, then save.
  - `Bind(pbId, gridId)` ignores `pbId == 0`, sets `_bindTag` to the current tag, updates the ids (a grid id of 0 doesn't overwrite), and saves only when something changed.
- **AMSM `K|` is the job-closing flag:** `K|1` sets `_jobClosing`; any other `K|` clears it. `Save` writes `K|1` only when closing. While closing, `TryMine` refuses with "Job finishing. dock or stop first." It has nothing to do with channels.
- **AMSW `X|` pre-alarm record:** `RaiseStuckAlarm` builds `<state>: <note>|<rtb>|<live depth>|<saved depth>|<shaft>|<probe tries>|none/rock/ship|<speed>|<turn>`. `SaveStuck` writes `X|<record>` when it isn't empty, and `LoadStorage` restores it verbatim. `StkWhy()` is the part before the first `|`. The record is cleared by a reset command and by `BeginJob`.
- **Unicast tag drop:** in both scripts, broadcast messages are handled as received (the listener is already filtered by the tag it registered). Unicast messages are handled only when `msg.Tag == _cfg.ChannelTag` (AMSW `continue`s on a mismatch, AMSM skips it).
- **`AcceptOrder` (AMSW):**
  - Order kinds are `JOB`, `SHF`, `END`, `HVR`, `DBCN`, `RCL`, `STP`, `SKP`, `LIM`. Anything else is accepted.
  - A bound worker accepts orders only when `sender == _motherPbId`.
  - An unbound worker: `RCL` is accepted only when not docked to another connector (`DockedOther() == null`). `STP`, `SKP` and `LIM` are refused. `JOB`, `HVR` and `DBCN` bind to the sender (`Bind(sender, 0)`) and are accepted. `SHF` and `END` are accepted without binding.
  - `BND` doesn't go through `AcceptOrder`: `TakeBind` needs at least 5 fields, the worker must be docked to another connector, and the message's connector id or grid id must match that connector (non-zero). It binds to the sender (or the payload PB id when the sender is 0), then re-registers.
- **AMSM job resume (`TryMine` line 215 plus `ShaftPlan.NearTarget`):** a paused job resumes only when all of these hold:
  - the plan is `Paused` and not `Active`;
  - the plan has a frame, the new dig direction has a squared length ≥ 0.01, and `Dot(DigDir, Nrm(digDir)) >= 0.99` (about 8.1°);
  - the hit's sideways distance from the job origin (perpendicular to the dig axis) is ≤ 3 × max(SpacingX, SpacingY);
  - the along-axis offset is ≤ MaxDepth + 10 m in either direction (`Abs(a)`);
  - the mother PB's own position (`Me`) is within 5,000 m of the job origin (`DistanceSquared <= 25e6`), not the lidar hit.
  - Otherwise a new job starts. The worker side has a separate "same cell" shaft resume (`AMSW/Features/MiningOps.cs` near line 506), which isn't in scope.

## Constraints

- **Deployed output unchanged (D-13):** the diff touches only `tests/`, `.github/workflows/` and `docs/team/logic-tests/`. Don't touch any script folder, `Shared/`, any `*.csproj` or `*.mdk.ini` outside `tests/`, `GridSystems.sln`, the root `README.md`, `.gitignore`, `AGENTS.md`, `nuget.config` or any root `Directory.Build.*`.
- **No game files** in git or artifacts (D-27). Artifacts stay `TestResults` only.
- **No new projects.** Reuse `tests/AMSW.LogicTests` and `tests/AMSM.LogicTests` (D-14). New files:
  - AMSW: `StorageTests.cs` (copy stamp, load, `K|`, `X|`), `BindingTests.cs` (`Listen`, `Bind`, `AcceptOrder`, `TakeBind`, unicast tag).
  - AMSM: `StorageTests.cs` (copy rule, `D|`/`O|`/`G|`, `K|`, worker-row drop), `ResumeTests.cs` (`NearTarget`, resume conditions), `IgcFilterTests.cs` (unicast tag).
  - Each is a nested class in `partial class Program` with public top-level D-26 discovery wrappers. Extend the existing `CopiedStoreTests.cs` rather than duplicating it.
- **Creating `Program`:** `FormatterServices.GetUninitializedObject`, as in phase 02–03. No constructor and no `Main`. Because the constructor and field initializers don't run, fields such as `_cfg`, `_blocks`, `_dedup`, `_tx`, `_vein`, `_plan`, `_registry` and the listeners are null.
  - Set the fields each path needs through a small per-project test helper (reflection on private fields, with real instances of the nested classes where their constructors are simple, and NSubstitute doubles for game interfaces). `Me`, `Storage`, `GridTerminalSystem` and `IGC` go through `IMyGridProgram`.
  - `Listen` and `Bind` call `Save()`, which reads `_blocks`, `_vein` and the stuck fields. Wire enough for `Save()` to run, and assert on the resulting `Storage` where useful.
  - The dev report lists every field the helper sets and why.
  - If a rule can't be reached without changing script code, test the smallest real method that holds it (for example `ShaftPlan.NearTarget` directly), and say in the dev report which part is pinned only by reading. Never change script code to make it reachable.
- **Doubles:** NSubstitute for `IMyProgrammableBlock` (`EntityId`, `GetPosition`), `IMyGridTerminalSystem` (`GetBlockWithId`), `IMyIntergridCommunicationSystem`, `IMyBroadcastListener` / `IMyUnicastListener` (`HasPendingMessage`, `AcceptMessage`) and `IMyShipConnector` (for `DockedOther` / `TakeBind`). Build `MyIGCMessage` values with the game's constructor. Confirm the constructor and the listener types with `tests/IdentifyGameTypes` and note them in the dev report.
- **Storage strings** are synthetic, built in the test from the formats above. Use small fake entity ids (111, 222, and so on).
- **Numbers** in Storage (`D|`) are tested under `en-US` and `de-DE`.
- D-12 still applies: no Combat Drone, Dock Pilot or Dock Control behavior.
- Synthetic data only. No personal names, usernames or machine names in files or commits. Small commits prefixed `test:`, `ci:` and `docs:`.

## Acceptance criteria

- [ ] The branch and PR follow D-31 (base `cursor/logic-tests-03-d86b`, or the lowest unmerged base).
- [ ] **Deployed output unchanged:** `git diff --stat <base>...<branch>` lists only files under `tests/`, `.github/workflows/` and `docs/team/logic-tests/`. None of them is compiled into AMSW, AMSM or Flight Systems (D-13, proof (a)). The tester confirms this from the diff list.
- [ ] No `.dll`, `.exe` or `.pdb` in the diff. No copied script sources under `tests/` (same content-hash check as phase 03). `upload-artifact` paths are still only `TestResults`.
- [ ] **Copy stamp (`CopiedStore`), each script:** same `I|` id → not a copy; other `I|` id → copy; `I|` with surrounding spaces on line 1 behaves as trimmed; old `C|<id>` with the block missing → copy; `C|<id>` with the block present → not a copy; `C|0` → not a copy; an unparsable `C|` → not a copy; empty Storage → `LoadStorage` does nothing.
- [ ] **AMSW load:**
  - A copy starts fresh: after `LoadStorage` on copied Storage containing `C|`, `M|`, `G|`, `K|` and `X|`, none of those fields are set.
  - Own Storage restores `C|`, `M|`, `G|`, `K|` and `X|`.
  - `Save` writes `I|<EntityId>` as the first line, and writes `K|` only when `_bindTag` isn't null. A save/load round trip keeps the binding and the tag.
- [ ] **AMSM load:**
  - A copy keeps `D|`, `O|` and `G|` and skips `K|`, `W|`, `P|` and the rest.
  - `D|` accepts 5 and 500, and rejects 4.9, 500.1 and text. Tested under `en-US` and `de-DE`.
  - `O|` rejects 0 and negatives and masks extra bits.
  - `K|1` sets job closing, and `K|0` or a bare `K|` doesn't. `Save` writes `K|1` only when closing.
  - A worker row whose mother connector isn't on the grid is dropped, and one whose connector exists is kept.
- [ ] **AMSW channel binding (`Listen` / `Bind`):**
  - Same tag → binding kept, no save.
  - Saved `K|` with another tag while bound → binding cleared and tag updated. On a reload (listener already live), the registration is sent, checked as one broadcast on the new tag. On the first call it isn't sent.
  - No `K|` (old save) while bound → binding kept and the tag adopted.
  - `Bind(0, x)` does nothing. A grid id of 0 doesn't overwrite. No change → no `Save`.
- [ ] **`AcceptOrder` (AMSW):** one fact per case in the reading above: a non-order kind; bound with the right and wrong sender; unbound `RCL` undocked vs docked elsewhere; unbound `STP`/`SKP`/`LIM`; unbound `JOB`/`HVR`/`DBCN` binding to the sender; unbound `SHF`/`END` accepted without binding. `TakeBind`: too few fields, not docked, id mismatch, connector match, grid match, sender 0 using the payload id.
- [ ] **Unicast tag drop:** in AMSW and AMSM, a unicast message with another tag is consumed and not handled, and the same message with `ChannelTag` is handled. Prove "handled" with an observable effect (for example, an unbound AMSW worker binding on a `JOB`, or the dedup entry being recorded).
- [ ] **`X|` pre-alarm record:** load/save round trip verbatim (including `|` characters), `StkWhy()` returns the text before the first `|`, an empty record writes no `X|` line, and a copy doesn't restore it. If `RaiseStuckAlarm` can be called with modest wiring, also pin the field count (9) and order. Otherwise say so in the dev report.
- [ ] **AMSM job resume:** `NearTarget` at the edges: dot just above vs just below 0.99; sideways exactly at vs just over 3 × max(SpacingX, SpacingY), with SpacingX ≠ SpacingY; along-axis at ±(MaxDepth + 10) vs just over; no frame; short dig direction. The `TryMine` condition (paused and not active, mother within 5,000 m of the origin, not the hit) is tested through `TryMine` if the wiring is reasonable. Otherwise pin `NearTarget` plus the job-closing refusal, and record line 215 as pinned by reading only.
- [ ] **Bugs:** any behavior that looks wrong against `logic/amsw.md` / `amsm.md` is a `[Fact(Skip = "bug: ...")]` with the expected and actual behavior in the dev report. No other skips.
- [ ] **Phase 03 notes folded in:**
  - `ScriptIni` `R1_NumClampsAndRewritesText` asserts the written value is exactly the clamped one (`Speed=10`).
  - `R3_EndContentKept` (AMSW, AMSM and `ScriptIni`) asserts the end content appears exactly once and is the last thing in the text.
  - Culture isolation: tests that change the culture can't run in parallel with other tests in the same assembly. Put them in one xUnit collection with parallelization disabled (or disable parallelization for these three test assemblies), and add one test that checks the culture is the default outside `WithCulture`.
  - Cache re-save, only if it's a few lines: GitHub cache keys are immutable, so an incomplete entry can't be re-saved under the same key. Make a DLL-list change always produce a new key (for example, derive the `-nNN` suffix from the needed-DLL list in one place). If that isn't small, leave it and explain why in the dev report.
- [ ] **CI:** on the **final PR head**, the workflow is green. The log shows `AMSW.LogicTests` and `AMSM.LogicTests` with higher passed counts than phase 03, and skips only with `bug:` reasons. The dev report cites these final-head runs (links and counts).
- [ ] **Local check:** the tester runs `tests/run-game-tests.ps1` (or the box equivalent from phase 03) and gets the same pass and skip counts as CI.
- [ ] No personal names, usernames or machine names in added files or commit messages.

## Not in this phase

- The `skip_game_dlls` `workflow_dispatch` run and the D-30 "build id unavailable" path stay open in `status.md`. They need someone with GitHub Actions write access.
- Fixing the phase 03 Custom Data bugs (a candidate separate project for the user to decide on).

## Rules to follow

- `universal/` in `Lunatricky/SE-Policies`: [safety-and-privacy.md](https://github.com/Lunatricky/SE-Policies/blob/main/universal/safety-and-privacy.md), [communication.md](https://github.com/Lunatricky/SE-Policies/blob/main/universal/communication.md) (honest reports, never claim unmeasured numbers), [work-style.md](https://github.com/Lunatricky/SE-Policies/blob/main/universal/work-style.md)
- Role: [roles/dev.md](https://github.com/Lunatricky/SE-Policies/blob/main/roles/dev.md)
- Coding: [categories/coding/testing.md](https://github.com/Lunatricky/SE-Policies/blob/main/categories/coding/testing.md), [git.md](https://github.com/Lunatricky/SE-Policies/blob/main/categories/coding/git.md), [definition-of-done.md](https://github.com/Lunatricky/SE-Policies/blob/main/categories/coding/definition-of-done.md)
- Space Engineers: [common-rules.md](https://github.com/Lunatricky/SE-Policies/blob/main/categories/coding/domains/space-engineers/common-rules.md), [scripts/data.md](https://github.com/Lunatricky/SE-Policies/blob/main/categories/coding/domains/space-engineers/scripts/data.md)
- Project: [projects/grid-systems/logic/amsw.md](https://github.com/Lunatricky/SE-Policies/blob/main/projects/grid-systems/logic/amsw.md), [amsm.md](https://github.com/Lunatricky/SE-Policies/blob/main/projects/grid-systems/logic/amsm.md)
- This project: `docs/team/logic-tests/plan.md` and `decisions.md` (D-10, D-12 to D-15, D-21, D-23, D-26, D-29 to D-31)

## Report back

- Dev writes `docs/team/logic-tests/phase-04-dev-report.md` on the same branch and pastes it into the PR description. It covers what changed, the helper's field list, exact commands and outputs, **CI run links on the final head**, a rule → test → holds / breaks table, every `bug:` skip with expected vs actual, the phase 03 note results, and anything pinned by reading only. Dev doesn't mark the phase done or fix script code.
- The tester writes `docs/team/logic-tests/phase-04-test-report.md` from `templates/test-report.md`: CI first, then each criterion, then the local run.
- The analyst turns each confirmed `bug:` into a fix proposal for the user. Script fixes go through their own brief with an in-game test, and aren't part of this project.
