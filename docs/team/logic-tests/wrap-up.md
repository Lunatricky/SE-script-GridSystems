# Wrap-up: offline logic tests

Written by the analyst after phase 09, the last phase with test code. Phase 10 (README and line endings, `phase-10-brief.md`) passed on re-test; see the last line. Plan: `plan.md`. Decisions: `decisions.md`. Status: `status.md`.

## Summary

The project did what the plan set out to do, except the Combat Systems intercept math (phase 08), which waits for PR #1 (D-43):

- Plain C# tests now run on every push and pull request.
- Part of them run against the real game DLLs, downloaded on CI.
- The deployed output of AMSW, AMSM and Flight Systems never changed, and that is now checked automatically.
- The tests found four real script bugs, one test-time-only culture effect, and four dead fields.
- The deployed size of all 24 scripts is reported on every run.

Eight stacked PRs (#3 to #10) wait for the user's merge, in order.

## Goals vs result

| Plan goal | Result |
|---|---|
| Tests run automatically on GitHub for every push and PR (D-08) | Done. `logic-tests.yml` on `windows-latest`: `test` job (net48 and net8.0) and `game-tests` job. |
| Real game DLLs on CI, with a fallback (phase 02, D-11) | Works. SteamCMD downloads the Dedicated Server anonymously, and a 19-DLL subset is kept in the Actions cache (D-27, D-30, D-34, D-39). The fallback was never needed. |
| Label maps, `FleetMsg` format (01) | Done (PR #3). |
| Custom Data / `MyIni` safety against the real `MyIni` (03) | Done (PR #5). Three bugs found, pinned as 7 `bug:` skips. |
| AMSW/AMSM Storage, copy stamp, binding, ID filtering, job resume (04) | Done (PR #6). Found the `de-DE` `D|` effect, which turned out to be test-time only (D-36). |
| Remaining game-free code plus a guard (05) | Done (PR #7). `GameFreeGuard` fails if a game namespace gets linked into the game-free project. |
| Protocol format round trips (06) | Done (PR #8). Found the `TryParseObb` bug and two dead fields. |
| Honeycomb layouts (07) | Done (PR #9). Two more dead fields. |
| Combat Systems intercept math (08) | **Deferred** until PR #1 is tested in game and merged (D-43). |
| Deployed-size report, optional (09) | Done (PR #10). Informational (D-17), packs all 24 scripts on CI (D-45), automatic D-13 hash check. |
| Never change AMSW, AMSM or Flight Systems deployed output (D-13) | Held in every phase. Proof (a) by diff scope for phases 01–08, then proof (b) by hashes from phase 09 on. |
| Behavior tests only for scripts proven in game (D-12) | Held. Combat Drone, Dock Pilot and Dock Control have format tests only. |
| Bugs reported, not fixed (D-10) | Held. Every bug is a `bug:` skip that becomes the acceptance test of a fix. |

## Final counts (PR #10 CI)

Tests: 302 per run (`GridSystems.LogicTests` counted once, run on both frameworks). 293 pass, 9 are skipped, none fail.

| Assembly | Total | Passed | Skipped |
|---|---:|---:|---:|
| `GridSystems.LogicTests` (net48 and net8.0) | 82 | 82 | 0 |
| `GridSystems.GameTests` | 48 | 47 | 1 |
| `AMSW.LogicTests` | 97 | 93 | 4 |
| `AMSM.LogicTests` | 75 | 71 | 4 |

The 9 skips are 8 `bug:` and 1 `test-time only:`. In the source there are 17 skip attributes, because each nested AMSW/AMSM test carries its skip on both the nested test and its D-26 wrapper.

Deployed sizes (MDK2 Release pack on CI, after the newline strip; limit 100,000):

| Script | Chars (CI) | Spare | LF count | Note |
|---|---:|---:|---:|---|
| Flight Systems | 99,347 | 653 | 99,347 | `NEAR`. About 617 spare once the PR #2 `GS:` stamp (+36) lands. |
| AMSW | 97,998 | 2,002 | 97,995 | The Dec 30 figure (about 99,687 unstamped) came from older source. |
| AMSM | 95,570 | 4,430 | 95,544 | |
| All other 21 scripts | 1,469 to 71,363 | at least 28,637 | | Largest: TargetControl 71,363, Railgun GAU 62,070, MissileGuidance 59,507. |

The Windows counts are higher than the LF counts because a Windows checkout turns `Instructions.readme` into CRLF, and MDK2 copies those header lines with the `\r` (+3 for AMSW, +26 for AMSM). Phase 10 proposes `Instructions.readme text eol=lf` if it proves byte-identical. The player's deployed AMSW is already LF-only and equals the baseline hash.

## Bugs found and their real-world status

None are fixed (D-10). All are pinned by `bug:` skips and listed as the candidate AMS fix project in `status.md`.

| # | Bug | Where | Real-world status |
|---|---|---|---|
| 1 | Custom Data R3: foreign sections rebuilt key by key, so comments, blank lines and position are lost | AMSW/AMSM `WriteForeign`, `ScriptIni.End` | Real. Hits players who keep another script's section, or notes, in the same programmable block's Custom Data. Data values survive; formatting and comments don't. |
| 2 | Custom Data R3: a foreign section with no keys is dropped | AMSW/AMSM `SnapshotIni` | Real, but narrow: only empty sections of other scripts. |
| 3 | Custom Data R4: broken text holding only the script's own header isn't recognized, so it's rewritten under a fresh INI | `MentionsOwnedSection` | Real, but narrow: only already broken Custom Data. |
| 4 | `TryParseObb` returns false on a magnitude rejection without restoring the defaults, and callers store the vectors anyway | `Shared/AmsProtocol.cs`, AMSW `Comms` | Real on one narrow in-game path: `DockingOps.TickHoldHover` builds the hover-slot goal from the stored `f`/`u` without checking `hasObb` (the `TickHoldHover` leftover). Not yet seen in game. |
| — | `D|4.9` parses as 49 under `de-DE` | AMSM Storage | **Test-time only.** Programmable block scripts run under the invariant culture (D-36). An optional 2-minute in-game check would close the plugin caveat. |

## Dead fields (size cleanup candidates)

Written but never read. They're also listed in `status.md` and `docs/team/ams/status.md`:

1. JOB index 50 `slow`: message format, both scripts.
2. SHF index 10 `slow`: message format, both scripts.
3. AMSW `VeinPlanner.HexPacking`, Storage `S|` index 9.
4. AMSM `ShaftPlan` `P|` index 11 `hex`.

Caveat for 3 and 4: the field is still parsed, so a non-integer value there rejects the whole line today. A removal must keep old saves loading.

The savings are small (a few dozen characters). The AMS scripts now have 2,002 and 4,430 spare, so this is cleanup, not urgent. Flight Systems is the script that is close to the limit.

## Deferred and open

- **Phase 08** (Combat Systems `PredictIntercept`): the project's one remaining phase. To resume it once PR #1 is tested in game and merged: brief it from the plan's phase 08 row against the merged code, stacked on the lowest unmerged base (D-43).
- **`skip_game_dlls`**: one `workflow_dispatch` run with `skip_game_dlls`, by someone with Actions write access, to show the game job skips cleanly.
- **D-30**: the "build id unavailable" path of the cache key has never run on CI (owner: the user).
- **In-game culture check**: optional, about 2 minutes, described in `phase-04-test-report.md`.
- Not verified in phase 09: the downloaded artifact zip contents, a broken pack on CI (checked locally only), and how the game counts CRLF in the 100,000 limit (owner: tester, optional).
- Later, after the user's in-game pass (D-12): behavior tests for Combat Drone, Dock Pilot and Dock Control, and `RepeatIgcSender` / `IgcDedup`.

## How the workflow trial went

The analyst briefs one phase, Dev builds it, the tester checks it, and the next phase starts only after a clean report. Over one day this took the project from a locked plan to eight clean phases.

- **Pace:** a phase took about 15–25 minutes from brief to clean report. Stacking each phase on the previous PR (D-20 and later) kept Dev busy while the merges waited. The cost is a deep stack: eight PRs to merge in order.
- **The tester caught real issues.** Examples:
  - The phase 07 storage round trip checked `F|`/`U|` by count only. Phase 09 added content checks, and mutation runs proved the new tests catch a wrong serializer.
  - Phase 09 explained the AMSW size gap: older source plus CRLF readme headers.
  - The tester verified that the player's deployed scripts stayed untouched, with before/after hashes of all 53 files.
  - Confirmations of dead fields and `bug:` candidates came with exact file and line references.
- **Recurring friction:**
  1. **The tester couldn't push.** Reports came as patches, and the analyst committed them, which added a step and a relay every phase.
  2. **Decision numbers collided.** Dev and the analyst both took the next number on different branches (D-32/D-33 had to become D-36/D-37). It was fixed by checking the last number on the branch at the time of writing.
  3. **Worktree cleanup:** removing the temporary worktree on Windows failed every time with a locked folder and needed a wait, a delete and a prune.
  4. **Docs-only `[skip ci]` heads:** each PR's head is a report commit with no checks, so CI has to be read from the code head. Easy to misread as "no CI".

## Recommendations

1. **Merge PR #3 to #10 in order**, then phase 10's PR. Check each PR's code-head CI before merging, and retarget the next PR if GitHub doesn't.
2. **AMS fix project** (the user's call): the four bugs plus, optionally, the four dead fields, with its own brief and an in-game test. Unskipping the `bug:` tests is the acceptance test. Format changes need AMSW and AMSM deployed together.
3. **Flight Systems size:** 653 spare (about 617 after PR #2). Plan size savings before any new Flight Systems feature. Keep the size report informational, but read its `NEAR` flag before each Flight Systems change.
4. **Phase 08** after PR #1's in-game test and merge, as a short follow-up on the same pattern.
5. **Close the small open items** when convenient: the `skip_game_dlls` dispatch run, and the optional in-game culture check.
6. **Workflow:**
   - Give the tester push access to PR branches (or a tester branch), so reports land without a relay.
   - Check the next free decision number in `decisions.md` on the target branch at write time, and have one writer per branch.
   - Keep citing the code-head CI run in reports while docs-only heads carry `[skip ci]`.
   - Script the worktree removal retries.

**Phase 10 passed on re-test** (`phase-10-test-report.md`, PR #11, code head `b15a4dc`): `tests/README.md` is the complete how-to, `Instructions.readme` checks out as LF (D-47), and Windows packs of AMSW, AMSM and Flight Systems are byte-identical to `tests/size-baseline.txt`. All buildable phases are clean; the project waits for the user to merge PR #3 to #11 in order, and phase 08 waits for PR #1 (D-43).
