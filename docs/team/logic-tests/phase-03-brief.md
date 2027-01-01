# Phase brief

Written by the analyst. Dev works only from this file.

## Phase

- Number: 03
- Name: Custom Data / `MyIni` safety against the real `MyIni` (AMSW, AMSM, rule-level `ScriptIni`)

## Goal

Pin how the proven scripts treat a programmable block's Custom Data, using the real script code and the real `MyIni` (D-15, D-16). The targets are AMSW `WorkerSettings.SyncCustomData`, AMSM `MotherSettings.SyncCustomData` and AMSM `MotherSettings.Store`, plus rule-level tests for `Shared/ScriptIni.cs`. Four rules are checked:

1. Player-changed values are kept.
2. Only the script's own sections are rewritten.
3. Other scripts' sections and unknown keys stay byte-for-byte.
4. Custom Data that fails `TryParse` is never rewritten.

Comments and blank lines are covered where the code allows it. Tests describe today's behavior. Where today's behavior breaks a rule, the test is skipped with `bug: <one line>` and reported, and the script is not fixed (D-10). Also fold in the cheap follow-ups from `phase-02-test-report.md`. No script code changes.

## Inputs

- Repo `Lunatricky/SE-script-GridSystems`. **Branch from `cursor/logic-tests-02-ce8c`** (PR #4) and open the PR against it. If PRs have merged when you start, use the lowest unmerged base: `cursor/logic-tests-02-ce8c` while PR #4 is open, otherwise `refactor/consolidate-system-scripts` (D-28).
- Phase 02 output: `tests/GridSystems.GameTests/`, `tests/AMSW.LogicTests/` (pattern, `SE_BIN` gating, NSubstitute, and the D-26 discovery wrappers), `tests/IdentifyGameTypes/`, `tests/run-game-tests.ps1`, `.github/workflows/logic-tests.yml`, and `phase-02-dev-report.md` / `phase-02-test-report.md` (its non-blocking notes).
- Decisions: `docs/team/logic-tests/decisions.md`, especially D-10, D-13, D-14, D-16, D-21, D-23 to D-28.
- Code under test (at `refactor/consolidate-system-scripts` `32eeff1`, same as `1a88cc2` for these files):
  - `AMSW/Domain/Settings.cs`: `WorkerSettings.SyncCustomData` (line 137), `MentionsOwnedSection` (184), `SnapshotIni` (358), `SetKept` (390), `IsOwnedSection` (405), `WriteForeign` (428).
  - `AMSM/Domain/Settings.cs`: `MotherSettings.SyncCustomData` (84), `MentionsOwnedSection` (131), `Store` (272), `SnapshotIni` (300), `SetKept` (332), `IsOwnedSection` (347), `WriteForeign` (370).
  - `Shared/ScriptIni.cs`: `Begin` (28), `Str` (40), `Num` (49), `Flag` (58), `End` (70).
  - Callers, for context only: `AMSW/Program.cs` line 32, `AMSW/Features/Commands.cs` line 77, `AMSM/Program.cs` line 24, `AMSM/Features/Dispatch.cs` line 13, and `AMSM/Features/Menu.cs` (`Store`).
- Policy the rules come from: `categories/coding/domains/space-engineers/scripts/data.md`, sections "10. Programmable Block Custom Data INI" and "Extra data rules", in `Lunatricky/SE-Policies`.

### What the code does today (analyst's reading, to be confirmed by the tests)

- **Flow (AMSW and AMSM are the same):**
  1. `ResetDefaults()`.
  2. If Custom Data isn't blank and `MyIni.TryParse` succeeds: snapshot every key as `section / key / value string`, keep `EndContent`, and read the values.
  3. If `TryParse` fails: when the raw text mentions an owned section (`MentionsOwnedSection`), set `BadCustomData = true` and **return without writing**. Otherwise treat the whole raw text as another script's non-INI text and keep it as `EndContent`.
  4. Then `_ini.Clear()`, `WriteOwned`, `WriteForeign`, set `EndContent`, and build `"[AMSW: <EntityId> ]\n\n" + body` (or `AMSM: `). Write only `if (raw != written)`.
- **Rule 1 (player values):** `SetKept` writes the **snapshot string back unchanged** for every known key, so the text keeps the player's value even when it's outside the clamp range (`IniR`). The runtime field then keeps its default. The key lookup is case-insensitive (`EqI`), but the key is written with the script's spelling. A player's comment on an owned key isn't carried over, and the script sets its own comments on some keys.
- **Rule 2 (own sections only):** owned sections are the topic sections listed in `IsOwnedSection`, the legacy section (`AMSW` / `AMSM`) and any section starting with the header prefix. They're rebuilt from the known keys, so **unknown keys inside owned sections are dropped** (data.md's canonical rewrite). During legacy migration the script's own tag keys are also removed from a shared `[Tags]` section, and other keys there are kept.
- **Rule 3 (foreign byte-for-byte): likely broken.** `WriteForeign` re-adds foreign data **key by key with `MyIni.Set`** from the snapshot. Expected results:
  - Section and key comments and blank lines in foreign sections are lost.
  - Foreign sections move after the owned ones.
  - **A foreign section with no keys disappears**, because the snapshot is per key. `ScriptIni.End` does keep empty sections (`AddSection`, line 82).
  - Keys and values survive.
  - data.md says foreign sections are preserved "verbatim", so any loss is a policy gap.
- **Rule 4 (never rewrite text that fails `TryParse`): partly.** It holds when the broken text mentions an owned section name. Broken text that doesn't mention one is kept verbatim after `---` under a freshly written INI. That is data.md's rule for another script's non-INI text, so it's consistent with policy, but it's stricter wording than rule 4.
- **Possible gap in rule 4:** AMS `MentionsOwnedSection` checks the topic and legacy section names but **not the header** `[AMSW: <id> ]` / `[AMSM: <id> ]`. Broken text that holds only the header plus broken lines may be treated as foreign and wrapped after `---`. `ScriptIni.Begin` checks `"[" + name`, which also matches its header.
- **`ScriptIni`:** `Str` keeps the player's string. `Num` clamps and re-formats (`v.ToString()`), so an out-of-range or reformatted number is rewritten. `Flag` normalizes to `true`/`false` (`yes`, `1` and so on are accepted). `End` returns null when the text is unchanged or `Bad`.
- **AMSM `Store`:** returns false without writing when `BadCustomData` is set or the current text fails `TryParse`. Otherwise it `Set`s its edited keys on the parsed INI, writes it, and calls `SyncCustomData`.

## Constraints

- **Deployed output unchanged (D-13):** the diff touches only `tests/`, `.github/workflows/` and `docs/team/logic-tests/`. Don't touch any script folder, `Shared/`, any `*.csproj` or `*.mdk.ini` outside `tests/`, `GridSystems.sln`, the root `README.md`, `.gitignore`, `AGENTS.md`, `nuget.config` or any root `Directory.Build.*`.
- **No game files** in git or artifacts (D-27). Artifacts stay `TestResults` only.
- **New project `tests/AMSM.LogicTests/`**, a copy of the `tests/AMSW.LogicTests` pattern: `net48`, x64, LangVersion 6, ImplicitUsings and Nullable disabled, RootNamespace not `IngameScript`, and `SE_BIN` gating and hint paths as in D-21/D-24. It links every entry of `AMSM/AMSM.csproj`'s `<Compile>` list (paths must match exactly, **link, never copy**), plus NSubstitute 6.2.0. Add it to the game job in the workflow and to `run-game-tests.ps1`.
- **Where the tests go:**
  - AMSW: `tests/AMSW.LogicTests/CustomDataTests.cs`.
  - AMSM: `tests/AMSM.LogicTests/CustomDataTests.cs`.
  - Each has a nested test class in `partial class Program` (so it can reach the private `WorkerSettings` / `MotherSettings`) and public top-level D-26 discovery wrappers.
  - `ScriptIni`: `tests/GridSystems.GameTests/ScriptIniRuleTests.cs`, with `../../Shared/ScriptIni.cs` linked into that project. It only needs `MyIni`.
- **Test double:** an NSubstitute `Sandbox.ModAPI.Ingame.IMyProgrammableBlock` with a fixed `EntityId` and a `CustomData` property that remembers its value. Use `Received` / `DidNotReceive` to check whether `CustomData` was set. Create the settings object directly (`new WorkerSettings()` / `new MotherSettings()`). Don't create `Program` and don't call constructors, `Main` or `Save` of `Program`.
- **Byte-for-byte checks** compare exact strings (`Assert.Equal` on the full text or on an extracted block). **Semantic checks** parse the output with a fresh `MyIni` and compare sections, keys and values. Each rule-3 case has both: the semantic test must pass, and the byte-for-byte test is skipped with `bug:` if today's code loses formatting.
- **Cultures:** the value-preservation and number tests run under `en-US` and `de-DE`, with `CultureInfo.CurrentCulture` set inside the test in `try/finally` (no leak).
- **D-12 still applies to `ScriptIni`:** use generic names only (script name `Test`, topic `Main`), with no Combat Drone / Dock section names or keys.
- Synthetic data only. No personal names, usernames or machine names in files or commits. Small commits prefixed `test:`, `ci:` and `docs:`.

## Acceptance criteria

- [ ] The branch and PR follow D-28 (base `cursor/logic-tests-02-ce8c`, or the lowest unmerged base).
- [ ] **Deployed output unchanged:** `git diff --stat <base>...<branch>` lists only files under `tests/`, `.github/workflows/` and `docs/team/logic-tests/`. None of them is compiled into AMSW, AMSM or Flight Systems (D-13, proof (a)). The tester confirms this from the diff list.
- [ ] No `.dll`, `.exe` or `.pdb` in the diff. `upload-artifact` paths are still only `TestResults`.
- [ ] `tests/AMSM.LogicTests` links the whole AMSM compile list (count equals the `<Compile>` entries in `AMSM/AMSM.csproj`, currently 20, including its linked Shared files). There are no copied `.cs` files from script folders anywhere under `tests/`. Check: no file under `tests/` has the same content hash as a script source file.
- [ ] **AMSW and AMSM each have these tests** (one fact per line; names start with `R1_`–`R4_` or `Fmt_`):
  - `Fmt_Empty`: blank Custom Data is written with the header and all owned sections at their defaults. Running again on that output doesn't set `CustomData` (idempotent).
  - `R1_PlayerValueKept`: an edited in-range value (AMSW `CruiseSpeed=35`, AMSM `MaxDepth=40`) keeps its text and the runtime field equals it. Tested under `en-US` and `de-DE`, including a decimal value (for example `2.5`).
  - `R1_OutOfRangeKeptAsText`: a value outside the clamp range stays in the text unchanged and the runtime field keeps its default. This pins today's behavior.
  - `R1_KeyCaseNormalized`: a lower-case owned key keeps its value and is written with the script's spelling.
  - `R1_PlayerCommentOnOwnKey`: records what happens to a player's comment on an owned key (expected: lost or replaced). The assertion matches the actual result, and the report states it.
  - `R2_UnknownKeyInOwnedSectionDropped`: matches data.md's canonical rewrite.
  - `R2_HeaderReplaced`: a header with another PB id is replaced by this `EntityId`, with no second header.
  - `R2_LegacyMigration`: the legacy `[AMSW]` / `[AMSM]` section's values move into the topic sections, the legacy section is removed, the script's own tag keys leave `[Tags]` and other `[Tags]` keys stay.
  - `R3_ForeignKeysKept` (semantic): every foreign section with keys keeps all its keys and values.
  - `R3_ForeignByteForByte`: a foreign section with a section comment, a key comment, a blank line and keys appears in the output exactly as written. Expected to fail today, so skip with `bug: foreign sections rebuilt key by key; comments, blank lines and position lost`.
  - `R3_EmptyForeignSectionKept`: expected to fail in AMSW/AMSM today, so skip with `bug:`.
  - `R3_EndContentKept`: text after `---` is kept exactly.
  - `R4_BrokenOwnTextNotRewritten`: broken text that mentions an owned topic section gives `BadCustomData == true` and `CustomData` is never set.
  - `R4_BrokenForeignTextKeptAfterSeparator`: broken text with no owned section is kept verbatim after `---`, below a fresh INI. A second sync doesn't change it again (no nested `---`).
  - `R4_BrokenHeaderOnlyText`: broken text that holds only this script's header plus a broken line. If it gets rewritten, skip with `bug: header not treated as own section in MentionsOwnedSection`.
  - AMSM only: `R4_StoreRefusesBrokenText` (`Store` returns false and doesn't set `CustomData`) and `R3_StoreKeepsForeign` (semantic: foreign keys survive `Store`).
- [ ] **`ScriptIni`** in `tests/GridSystems.GameTests`: `R1` (`Str` keeps the player's string; `Num` clamps an out-of-range value and the test records that the text is rewritten), `R2` (only `Test ...` and `Test:` sections are rewritten), `R3` (semantic keys kept, empty foreign section kept, byte-for-byte with comments skipped with `bug:` if lost), `R4` (`Bad` and `End == null` for broken text containing `[Test`, foreign broken text kept after `---`), and `Fmt` (`End` returns null when nothing changed).
- [ ] **Every skipped test** has a `bug:` reason, and `phase-03-dev-report.md` lists each one with the exact expected vs actual text (short excerpt). No other skips. The dev report also has a table: rule × script → holds / breaks / partly, with the test name.
- [ ] **Follow-ups from the phase 02 test report:**
  - The IGC test in `tests/AMSW.LogicTests` **fails** when IGC setup fails (no catch-and-pass). It's renamed accordingly.
  - `IdentifyGameTypes` defaults to `Sandbox.ModAPI.IMyGridProgram` (the real type).
  - `run-game-tests.ps1` and the CI game job print **size in bytes and SHA-256** next to `FileVersion` for each referenced DLL, and CI also prints the Dedicated Server build id.
  - Stale fallback cache: remove the weekly `restore-keys` fallback so a new build id never restores old DLLs. If the build id can't be read, download fresh and print `WARNING: build id unavailable, cache not used`. Dev logs this as a new decision that supersedes D-25's fallback.
  - Exercise `skip_game_dlls` once with `workflow_dispatch` on the branch. The run is green and shows `SKIPPED: game DLLs unavailable`, and the link goes in the dev report.
- [ ] **CI:** on the **final PR head**, the workflow is green. The log shows the game-free project, `GridSystems.GameTests`, `AMSW.LogicTests` and `AMSM.LogicTests` with non-zero passed counts and skips only with `bug:` reasons. The dev report cites these final-head runs (links and counts), not earlier commits.
- [ ] **Local check:** the analyst or tester runs `tests/run-game-tests.ps1` on a PC with the game. The same tests pass or skip as on CI, and the output (counts, DLL sizes and hashes) goes into `phase-03-test-report.md`.
- [ ] `decisions.md` gets Dev's entries: the AMSM project and NSubstitute there (extends D-23), and the cache-fallback change (supersedes D-25's weekly fallback).
- [ ] No personal names, usernames or machine names in added files or commit messages.

## Rules to follow

- `universal/` in `Lunatricky/SE-Policies`: [safety-and-privacy.md](https://github.com/Lunatricky/SE-Policies/blob/main/universal/safety-and-privacy.md), [communication.md](https://github.com/Lunatricky/SE-Policies/blob/main/universal/communication.md) (honest reports, never claim unmeasured numbers), [work-style.md](https://github.com/Lunatricky/SE-Policies/blob/main/universal/work-style.md)
- Role: [roles/dev.md](https://github.com/Lunatricky/SE-Policies/blob/main/roles/dev.md)
- Coding: [categories/coding/testing.md](https://github.com/Lunatricky/SE-Policies/blob/main/categories/coding/testing.md), [git.md](https://github.com/Lunatricky/SE-Policies/blob/main/categories/coding/git.md), [definition-of-done.md](https://github.com/Lunatricky/SE-Policies/blob/main/categories/coding/definition-of-done.md)
- Space Engineers: [common-rules.md](https://github.com/Lunatricky/SE-Policies/blob/main/categories/coding/domains/space-engineers/common-rules.md), [scripts/data.md](https://github.com/Lunatricky/SE-Policies/blob/main/categories/coding/domains/space-engineers/scripts/data.md) (the source of the four rules)
- Project: [projects/grid-systems/logic/amsw.md](https://github.com/Lunatricky/SE-Policies/blob/main/projects/grid-systems/logic/amsw.md), [amsm.md](https://github.com/Lunatricky/SE-Policies/blob/main/projects/grid-systems/logic/amsm.md)
- This project: `docs/team/logic-tests/plan.md` and `decisions.md` (D-10, D-13, D-14, D-16, D-21, D-23 to D-28)

## Report back

- Dev writes `docs/team/logic-tests/phase-03-dev-report.md` on the same branch and pastes it into the PR description. It covers what changed, exact commands and outputs, **CI run links on the final head**, the rule × script table, every `bug:` skip with expected vs actual, the follow-up results, and anything unclear. Dev doesn't mark the phase done or fix script code.
- The tester writes `docs/team/logic-tests/phase-03-test-report.md` from `templates/test-report.md`: CI first, then each criterion, then the local `run-game-tests.ps1` run.
- The analyst turns each confirmed `bug:` into a fix proposal for the script owner. Fixes to AMSW/AMSM go through their own brief with an in-game test, and aren't part of this project.
