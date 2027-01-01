# Phase brief

Written by the analyst. Dev works only from this file.

## Phase

- Number: 09 (phase 08 is deferred until PR #1 lands, D-43)
- Name: Deployed-size report and automatic D-13 byte-identity check (informational), plus the cheap phase 07 follow-ups

## Goal

For every script project, build the deployed `script.cs` exactly as the real build does: MDK2 full minify and pack, then the newline strip step for AMSW, AMSM and Flight Systems. Report each script's character count against the 100,000 limit, with headroom.

In the same run, check D-13 proof (b): the AMSW, AMSM and Flight Systems deployed output must be byte-identical to a stored baseline, ignoring the `GS:` stamp line. The baseline is stored as hashes, never as script copies.

The report is **informational** (D-17). It never fails the build, and it runs only when the game DLLs are available. If MDK2 can't pack on `windows-latest` with the cached DLLs, the fallback is a local script the tester runs on a PC with the game, and CI shows the report as skipped.

Also fold in the cheap notes from `phase-07-test-report.md`. No script or script-`csproj` changes.

## Inputs

- Repo `Lunatricky/SE-script-GridSystems`. **Branch from `cursor/logic-tests-07-e552`** (PR #9) and open the PR against it. If PRs have merged when you start, use the lowest unmerged base: `cursor/logic-tests-07-e552` while PR #9 is open, otherwise `refactor/consolidate-system-scripts` (D-44).
- Earlier output:
  - `.github/workflows/logic-tests.yml`: the `game-tests` job downloads the Dedicated Server with SteamCMD, caches the `tests/se-dll-subset.txt` DLLs under `${{ runner.temp }}\se-bin`, and exports `SE_BIN`. Cache key per D-30, D-34 and D-39.
  - `tests/run-game-tests.ps1`, and the phase 07 test files in `tests/AMSM.LogicTests/` and `tests/AMSW.LogicTests/`.
  - `phase-07-dev-report.md` and `phase-07-test-report.md`.
- Decisions: D-11, D-13, D-17, D-21, D-24, D-27, D-30, D-34, D-39, D-43 and D-44.
- Build setup, verified at `b25303b`:
  - **24 script projects reference `Mal.Mdk2.PbPackager`** (2.3.3, with `Mal.Mdk2.PbAnalyzers` 2.2.1 and `Mal.Mdk2.References` 2.2.9): `AMSM`, `AMSW`, `Auto CTC Setup`, `BB receiver`, `BB sender`, `BurstBroadcast`, `Combat Drone`, `Combat Systems`, `Dock Control`, `Dock Pilot`, `Flight Systems`, `GimbalCockpit`, `IGC Radar Relay`, `IGCRelay`, `MissileGuidance`, `MotherShip`, `Railgun GAU`, `Raycast Test`, `RotorSkid`, `Sensor Detection`, `Ship manager`, `SmartGridAI`, `TargetControl`, `Where's Waldo`. They are all in `GridSystems.sln`.
  - Each has `<Name>.mdk.ini` with `type=programmableblock`, `minify=full` and `interactive=DoNothing` (for example `AMSW/AMSW.mdk.ini`).
  - `*.mdk.local.ini` is in `.gitignore`. That's where MDK2 reads machine settings such as the game binary path and the output folder. Confirm the exact key names (for example `binarypath`, `output`) from the Mal.Mdk2 package docs before relying on them.
  - MDK2 deploys to `%APPDATA%\SpaceEngineers\IngameScripts\local\<Name>\script.cs` (`AGENTS.md`, "Build gate").
  - AMSW, AMSM and Flight Systems have a `StripDeployedNewlines` target (`AfterTargets="MdkPack"`, Release only). It runs `Shared/strip-deploy-newlines.ps1` on `$(APPDATA)\SpaceEngineers\IngameScripts\local\<Name>\script.cs`: `AMSW/AMSW.csproj`, `AMSM/AMSM.csproj` lines 50–52, `Flight Systems/Flight Systems.csproj` lines 71–73. The deployed output is the file **after** that step.
  - **`GS:` stamp:** there is no `GS:` stamp code on this base (a repo search outside `tests/` and `docs/` finds none; it comes with PR #2). The normalization must still be in place, so it's a no-op today and works once PR #2 merges.
- Last known sizes (2026-12-30, a local PR #2 build): AMSW about 99,723 (277 spare) and Flight Systems about 99,383 (617 spare). AMSM was 94,930 after the 2026-12-29 cleanup (`docs/team/ams/status.md`). The report must show **current** counts.

### How it should work (analyst's design; Dev confirms each point)

- **Where it runs:** steps appended to the existing `game-tests` job, after the tests, so they reuse the cached `SE_BIN`.
  - Each size step has `continue-on-error: true` and runs only when `SE_BIN` is set.
  - When it isn't (`skip_game_dlls` or a failed download), print `SKIPPED: deployed-size report needs the game DLLs`.
  - A separate job is fine only if it reuses the same cache key and steps without duplicating the download logic.
- **Game path for MDK2:** before packing, write an untracked `<Name>.mdk.local.ini` next to each script `csproj` (gitignored, never committed), pointing MDK2's binary path at `SE_BIN`.
  - If MDK2 needs DLLs that aren't in the 19-file subset, add them to `tests/se-dll-subset.txt`. D-39 changes the cache key automatically. Log the new list in a decision.
  - If MDK2 can't be pointed at `SE_BIN` at all, use the fallback below.
- **Output folder:** run the build with the `APPDATA` environment variable pointed at a temp folder, for example `${{ runner.temp }}\appdata`. Then MDK2's deploy and the `StripDeployedNewlines` target (which uses `$(APPDATA)`) both write there, and no script `csproj` changes.
  - The same trick is **required** for the local script: building on a player's PC must never overwrite the scripts deployed in their real `%APPDATA%\SpaceEngineers\IngameScripts\local`.
- **Build:** `dotnet build GridSystems.sln -c Release`, or each script `csproj` with `-c Release`. Use the same SDK the repo uses today, and don't build the test projects in this step.
  - A script that fails to pack is reported as `FAILED` with the first error line, and the other scripts continue.
- **Count:** the character count of the final deployed `script.cs` as text (`[IO.File]::ReadAllText(...).Length`, UTF-8, BOM not counted). Headroom = 100,000 − count. Mark a script `OVER` when the count is above 100,000, and `NEAR` when headroom is below 1,000.
- **D-13 check:**
  - For AMSW, AMSM and Flight Systems, read the deployed bytes, drop any line whose trimmed text starts with `// GS:` or matches the PR #2 stamp pattern, and hash the rest (SHA-256, lower-case hex).
  - Compare with `tests/size-baseline.txt`: one line per script with `<Name> <sha256> <chars>` and a header comment saying how and from which commit it was made.
  - The baseline is created in this phase from the PR head. Since the stack changes no script code, that's the same as `refactor/consolidate-system-scripts`. The dev report states the commit.
  - Output `MATCH` / `DIFFERENT` / `MISSING` per script. `DIFFERENT` is a warning, not a failure (D-17).
  - `tests/README.md` explains how to refresh the baseline after an intentional script change.
- **Outputs:**
  1. A Markdown table in `$GITHUB_STEP_SUMMARY` with script, chars, headroom, status and, for the three D-13 scripts, the hash check.
  2. An artifact `TestResults-size` holding only `size-report.csv` (or `.md`) with names, counts, headroom, statuses and hash results. No `script.cs`, no DLLs, no other build output.
- **Local fallback and local check:** `tests/run-size-report.ps1 -SeBin <path>` does the same build, count and hash on a PC with the game.
  - Run it from a clean detached worktree, because the player's working copy may hold uncommitted script edits.
  - Use a temp `APPDATA`, as above.
  - Print the same table.
  - The tester runs it on the user's Windows PC and compares the result with CI.

## Constraints

- **Deployed output unchanged (D-13):** the diff touches only `tests/`, `.github/workflows/` and `docs/team/logic-tests/`. **No changes to any script folder, `Shared/`, any script `csproj` or `*.mdk.ini`**, `GridSystems.sln`, the root `README.md`, `.gitignore`, `AGENTS.md`, `nuget.config` or any root `Directory.Build.*`. Generated `*.mdk.local.ini` files are untracked and never committed.
- **Workflow changes are expected.** Keep `permissions: contents: read`. Keep the existing `test` and `game-tests` results unchanged. The size steps must not make the game job fail.
- **No game files or scripts** in git or artifacts (D-27). Artifacts: `TestResults`, `TestResults-game` and the new counts-only `TestResults-size`.
- **Time:** record the extra CI time. If the size steps add more than about 5 minutes, say so in the dev report. Packing only the 24 scripts, without tests, is expected.
- Synthetic data only. No personal names, usernames or machine names in files, logs or commits. Print paths as `%APPDATA%` / `%TEMP%`, never a real user folder. Small commits prefixed `test:`, `ci:` and `docs:`.

## Acceptance criteria

- [ ] The branch and PR follow D-44 (base `cursor/logic-tests-07-e552`, or the lowest unmerged base).
- [ ] **Deployed output unchanged:** `git diff --stat <base>...<branch>` lists only files under `tests/`, `.github/workflows/` and `docs/team/logic-tests/`. No script, `Shared/`, script-`csproj` or `*.mdk.ini` change (D-13, proof (a)). The tester confirms this from the diff list.
- [ ] No `.dll`, `.exe`, `.pdb` or deployed `script.cs` in the diff or in any artifact. No `*.mdk.local.ini` committed.
- [ ] **MDK2 on CI, decided and logged:** either the size steps pack on `windows-latest` with the cached DLLs, or the reason they can't (exact error) is recorded and the local fallback is used. Dev logs the outcome as a decision.
- [ ] **Size table** (CI job summary, or the local output under the fallback): all 24 scripts with current character counts, headroom and status. The dev report quotes the AMSW and Flight Systems counts next to the 2026-12-30 values (about 99,723 and 99,383) and explains any difference.
- [ ] **D-13 check:** `tests/size-baseline.txt` has hashes and counts for AMSW, AMSM and Flight Systems (no script text). The run shows `MATCH` for all three on the PR head. Locally, changing one character in a scratch copy of a deployed script (not committed) shows `DIFFERENT`, and adding a `// GS:<hash>` line shows `MATCH`.
- [ ] **Informational:** with a deliberately broken pack step (local or a throwaway CI run), the workflow stays green and the summary shows `FAILED` for that script. With `SE_BIN` unset, the summary shows `SKIPPED: deployed-size report needs the game DLLs`.
- [ ] **Artifact:** `TestResults-size` contains only the counts file.
- [ ] **Local check:** the tester runs `tests/run-size-report.ps1` on the user's Windows PC from a clean worktree with a temp `APPDATA`. The counts match CI within the stamp difference (none today), and the player's real `%APPDATA%\SpaceEngineers\IngameScripts\local` is untouched (timestamps before and after).
- [ ] **Phase 07 notes, folded in:**
  - The AMSM lattice Storage round trip checks the `F|` and `U|` **contents** (the exact `q,r` lists and order), not only the counts.
  - A populated `A|` case: two assigned cells with owner and index survive `Serialize` / `DeserializeLine` exactly, and `TryGetOwner` finds them after loading.
- [ ] **Tests:** the existing tests still pass with the same skips (`bug:` plus the one `test-time only:`). The dev report cites the final-head CI runs (links, counts and the size summary).
- [ ] `tests/README.md` documents the size report, the baseline refresh, and the local script.
- [ ] No personal names, usernames or machine names in added files, logs or commit messages.

## Not in this phase

- Phase 08 (Combat Systems intercept math): deferred until PR #1 lands (D-43).
- A hard size gate (D-17: informational only).
- Fixing the AMS bugs or removing the dead fields (the user's call, as a separate fix project).
- The `skip_game_dlls` `workflow_dispatch` run and the D-30 "build id unavailable" path. They stay open in `status.md`, although a throwaway run in this phase may cover the skip path.

## Rules to follow

- `universal/` in `Lunatricky/SE-Policies`: [safety-and-privacy.md](https://github.com/Lunatricky/SE-Policies/blob/main/universal/safety-and-privacy.md), [communication.md](https://github.com/Lunatricky/SE-Policies/blob/main/universal/communication.md) (honest reports, never claim unmeasured numbers), [work-style.md](https://github.com/Lunatricky/SE-Policies/blob/main/universal/work-style.md)
- Role: [roles/dev.md](https://github.com/Lunatricky/SE-Policies/blob/main/roles/dev.md)
- Coding: [categories/coding/testing.md](https://github.com/Lunatricky/SE-Policies/blob/main/categories/coding/testing.md), [git.md](https://github.com/Lunatricky/SE-Policies/blob/main/categories/coding/git.md), [definition-of-done.md](https://github.com/Lunatricky/SE-Policies/blob/main/categories/coding/definition-of-done.md)
- Space Engineers: [common-rules.md](https://github.com/Lunatricky/SE-Policies/blob/main/categories/coding/domains/space-engineers/common-rules.md) (100,000-character limit, build gate)
- This project: `docs/team/logic-tests/plan.md` and `decisions.md` (D-11, D-13, D-17, D-21, D-24, D-27, D-30, D-34, D-39, D-43, D-44)

## Report back

- Dev writes `docs/team/logic-tests/phase-09-dev-report.md` on the same branch and pastes it into the PR description. It covers:
  - what changed;
  - the MDK2-on-CI outcome, with exact commands;
  - the full size table;
  - the baseline commit and hashes;
  - the D-13 mutation results;
  - extra CI time;
  - **CI run links on the final head**;
  - the phase 07 note results;
  - anything unclear.
  Dev doesn't mark the phase done or change script code.
- The tester writes `docs/team/logic-tests/phase-09-test-report.md` from `templates/test-report.md`: CI first, then each criterion, then the local `run-size-report.ps1` run.
- The analyst flags any script that is `OVER` or `NEAR` to the user, and then briefs phase 10 (wrap-up).
