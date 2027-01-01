# Phase brief

Written by the analyst. Dev works only from this file.

## Phase

- Number: 10, the last buildable phase. Phase 08 stays deferred until PR #1 lands (D-43).
- Name: Wrap-up. A complete test how-to, plus stable size counts across line endings.

## Goal

Two small changes. Finish each one fully, or leave it out:

1. `tests/README.md` becomes the one complete how-to for the offline tests.
2. `Instructions.readme` files check out with LF on every machine, so the deployed-size counts are the same on Windows, CI and Linux. **Only if** the deployed output of AMSW, AMSM and Flight Systems is proven byte-identical. This is the one change allowed outside `tests/` and `docs/`, and it is logged as a decision.

Anything you can't finish goes in the dev report as a TODO, not as a half-done change.

## Inputs

- Repo `Lunatricky/SE-script-GridSystems`. **Branch from `cursor/logic-tests-09-9037`** (PR #10) and open the PR against it. If PRs have merged when you start, use the lowest unmerged base: `cursor/logic-tests-09-9037` while PR #10 is open, otherwise `refactor/consolidate-system-scripts` (D-46).
- Earlier output: `tests/README.md`, `tests/run-size-report.ps1`, `tests/size-baseline.txt`, `phase-09-dev-report.md` and `phase-09-test-report.md`.
- Decisions: D-10, D-13, D-17, D-26, D-36, D-40, D-43, D-45 and D-46.
- **What `tests/README.md` already covers:** running the game-free tests (net48, net8.0), the game-DLL tests and `run-game-tests.ps1`, invariant culture, `IdentifyGameTypes`, linking a source file, the size report and refreshing the baseline.
- **What it lacks:** the game-free guard, the skip conventions, how to add tests for a new script, and a short "what runs where" overview.
- **Skip facts on PR #10:** a full run skips 9 tests:
  - 8 are `bug:` skips: 7 Custom Data (AMSW, AMSM, `ScriptIni`) and 1 `TryParseObb`.
  - 1 is `test-time only:` (AMSM `D|` under `de-DE`, D-36).
  - The source has 17 skip attributes (15 `bug:`, 2 `test-time only:`). Each nested AMSW/AMSM test carries its skip twice: once on the nested test and once on its D-26 wrapper.
- **Current test counts** (PR #10 CI):

  | Assembly | Total | Passed | Skipped |
  |---|---:|---:|---:|
  | `GridSystems.LogicTests` (net48 and net8.0) | 82 | 82 | 0 |
  | `GridSystems.GameTests` | 48 | 47 | 1 |
  | `AMSW.LogicTests` | 97 | 93 | 4 |
  | `AMSM.LogicTests` | 75 | 71 | 4 |
- **Line endings today:**
  - The root `.gitattributes` is the Visual Studio default: `* text=auto` and no `eol` rule.
  - `actions/checkout` on `windows-latest`, and a Windows PC with `core.autocrlf=true`, check out text files with CRLF.
  - MDK2 copies the lines of `<Script>/Instructions.readme` into the deployed header as comments, and the `\r` stays. That adds 3 characters to AMSW and 26 to AMSM on Windows. Flight Systems' readme is empty.
  - 22 script folders have an `Instructions.readme`. The blobs in git have no CR. Flight Systems and GimbalCockpit have none.
  - The D-13 hash in `run-size-report.ps1` **normalizes line endings**, so it shows `MATCH` either way. It is not enough as proof for this change; raw hashes are.
  - The baseline hashes and `chars` in `tests/size-baseline.txt` come from an LF (Linux) pack. The phase 09 report confirms that the player's currently deployed AMSW is LF-only and equals the AMSW baseline hash.

### How it should work (analyst's design; Dev confirms each point)

**1. `tests/README.md`: add or complete these sections, short and command-first**

- **What runs where:**
  - the four test assemblies, and which need `SE_BIN`;
  - the two CI jobs (`test`, `game-tests`) and the size steps;
  - where the artifacts go.
- **Run locally:**
  - without `SE_BIN`: game-free only, with the game projects printing `SKIPPED` and exiting 0;
  - with `SE_BIN` (game `Bin64` or Dedicated Server);
  - on Linux, `-f net8.0`.

  This already exists; check it and tighten it.
- **Run the size report:** already there. Add:
  - the line-ending note, or its removal if step 2 lands;
  - that Windows counts decide `NEAR` / `OVER`.
- **Add tests for a new script:**
  - game-free code: link it into `GridSystems.LogicTests` and make sure the guard still passes;
  - a whole-script compile: copy the `AMSW.LogicTests` pattern, covering `net48`, x64, LangVersion 6, its own `RootNamespace`, `SE_BIN` gating, `ProgramFixture` with `GetUninitializedObject`, nested tests in `partial class Program` with public wrappers (D-26), the `InvariantCulture` attribute and no parallelization;
  - add the new project to the workflow.

  Also state the D-12 rule: behavior tests only for scripts proven in game; format tests only for the rest.
- **The guard:** what `GameFreeGuard` checks (the csproj links of `GridSystems.LogicTests` must not use a game namespace), what its failure message looks like, and what to do about it: move the file to a game-DLL project.
- **Skip conventions:**
  - Tests describe today's behavior.
  - A confirmed script bug gets `Skip = "bug: <what is wrong>"` and becomes the acceptance test of the fix (D-10).
  - A behavior the game can't reach gets `Skip = "test-time only: <why>"` (D-36).
  - No other skip reasons.
  - Nested tests need the skip on the wrapper as well.
  - List the 9 skips currently in the repo in a small table: test name, reason, and the related status item.
- **Culture (D-36, D-40):** already there. Keep it and link D-36.

Run every command you document, or mark it as Windows-only and leave it to the tester.

**2. `.gitattributes`: LF for `Instructions.readme`**

- Append one rule to the existing root `.gitattributes`, with a short comment: `Instructions.readme text eol=lf`. This is the narrowest pattern that covers all 22 files (the file name in any folder). Don't touch any other line. Use a wider pattern only if this one demonstrably doesn't work, and say why.
- Check that `git add --renormalize .` stages nothing, because the blobs are already LF. If it would change any blob, stop and report.
- **Byte-identity proof** on Windows (CI, or `run-size-report.ps1` from a clean worktree). For AMSW, AMSM and Flight Systems, record the **raw** SHA-256 of the deployed `script.cs`, with no line-ending normalization, plus `chars`:
  - Before (PR #10 code): expect 97,998 / 95,570 / 99,347.
  - After: the raw hashes equal the baseline hashes in `tests/size-baseline.txt`. `chars` equals 97,995 / 95,544 / 99,347. D-13 still shows `MATCH`. Flight Systems' raw hash is the same before and after.
  - So the Windows deployed output becomes byte-identical to the LF baseline, and to the AMSW the player already has deployed.
  - If an after hash differs in anything other than the removed `\r` characters, drop the change and report.
  - If printing raw hashes needs a small optional switch in `tests/run-size-report.ps1` (for example `-RawHash`), that's allowed. The default output stays the same.
- **Other scripts:** show the 24-script size table before and after. Only scripts with a non-empty readme may drop, each by its readme line count.
- **Existing working copies:**
  - On a Windows clone with `core.autocrlf=true`, checked out before the change, check whether `git status` shows the `Instructions.readme` files as modified after the change arrives.
  - Document the exact one-time fix in `tests/README.md`, or state that none is needed. For example: `git checkout -- "*/Instructions.readme"`, only for readmes with no local edits.
  - The fix must touch no other file, because a player's working copy can hold uncommitted work.
- **Decision:** log it with the next free decision number at the time you write it (D-47 unless another has been logged). Include the proof hashes and the working-copy note.

## Constraints

- **Diff scope:** `tests/README.md`, `.gitattributes` (one added rule plus a comment line), `docs/team/logic-tests/` (decisions, dev report), and `tests/run-size-report.ps1` only if the raw-hash switch is needed.
  - No workflow change is expected. If one is needed, explain why.
  - No change to any script folder, `Shared/`, any `csproj`, `*.mdk.ini`, `GridSystems.sln`, the root `README.md`, `.gitignore`, `AGENTS.md`, `nuget.config` or any root `Directory.Build.*`.
- **Tests unchanged:** same counts and the same 9 skips as the table above.
- No game files, DLLs or deployed `script.cs` in git or artifacts. `size-baseline.txt` doesn't change, unless the proof shows it must, which means stop and report.
- **Local runs:** clean detached worktree and a temp `APPDATA` (the script already does this). Never touch a player's real `%APPDATA%\SpaceEngineers\IngameScripts\local`.

## Acceptance criteria

- [ ] Branch and PR follow D-46 (base `cursor/logic-tests-09-9037`, or the lowest unmerged base).
- [ ] **Diff scope:** `git diff --stat <base>...<branch>` lists only the files in Constraints. The tester confirms this from the list.
- [ ] **README complete:** every section above is present. The skip table matches the repo (9 skipped tests, 17 attributes explained). A reader can run locally without `SE_BIN`, with `SE_BIN`, and the size report, and can add a test project for a new script, without reading the decisions log.
- [ ] **Commands checked:** the dev report lists each documented command and where it ran. The tester runs the Windows-only ones.
- [ ] **`.gitattributes` proof** (only if the change is kept):
  - the before and after raw SHA-256 and `chars` for AMSW, AMSM and Flight Systems, with the after hashes equal to `tests/size-baseline.txt`;
  - D-13 `MATCH` on CI on the final code head;
  - `git add --renormalize .` stages nothing;
  - the before/after table for all 24 scripts;
  - the working-copy result on an existing Windows clone;
  - the decision logged.

  If the change is dropped, the dev report says why, and the README keeps the CRLF note.
- [ ] **Tests:** CI is green on the final code head, with the counts and skips unchanged. The dev report cites the run links.
- [ ] **Nothing half-done:** leftover TODOs are listed in the dev report, each with an owner (user, tester or a later project).
- [ ] No personal names, usernames or machine names in added files, logs or commit messages.

## Not in this phase

- Phase 08 (Combat Systems intercept math): deferred until PR #1 lands (D-43).
- The `skip_game_dlls` dispatch run and the D-30 path. They stay carried forward.
- Fixing the AMS bugs, removing dead fields, or any Flight Systems size work (the user's call, as a separate project).
- Line-ending rules for any other file type, and renormalizing the repo.

## Rules to follow

- `universal/` in `Lunatricky/SE-Policies`: [safety-and-privacy.md](https://github.com/Lunatricky/SE-Policies/blob/main/universal/safety-and-privacy.md), [communication.md](https://github.com/Lunatricky/SE-Policies/blob/main/universal/communication.md), [work-style.md](https://github.com/Lunatricky/SE-Policies/blob/main/universal/work-style.md)
- Role: [roles/dev.md](https://github.com/Lunatricky/SE-Policies/blob/main/roles/dev.md)
- Coding: [categories/coding/testing.md](https://github.com/Lunatricky/SE-Policies/blob/main/categories/coding/testing.md), [git.md](https://github.com/Lunatricky/SE-Policies/blob/main/categories/coding/git.md), [definition-of-done.md](https://github.com/Lunatricky/SE-Policies/blob/main/categories/coding/definition-of-done.md)
- Space Engineers: [common-rules.md](https://github.com/Lunatricky/SE-Policies/blob/main/categories/coding/domains/space-engineers/common-rules.md)
- This project: `plan.md`, `decisions.md` and `wrap-up.md`

## Report back

- Dev writes `docs/team/logic-tests/phase-10-dev-report.md` on the same branch and pastes it into the PR description. It covers:
  - what changed;
  - the README sections;
  - the commands it ran;
  - the `.gitattributes` proof, or why the change was dropped;
  - **CI run links on the final code head**;
  - the leftover TODOs.

  Dev doesn't mark the phase done.
- The tester writes `docs/team/logic-tests/phase-10-test-report.md`: CI first, then each criterion, then the Windows checks (the raw hashes, and the working-copy status on an existing clone).
- The analyst then closes the project in `status.md` and `wrap-up.md`. Phase 08 stays listed as the one remaining phase while PR #1 is open.
