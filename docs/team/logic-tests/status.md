# Status

Project: offline logic tests. Plan: `plan.md`. Decisions: `decisions.md`. Current brief: `phase-04-brief.md`.

## Current state

Active. Phases 01, 02 and 03 are clean:

- Phase 01: `phase-01-test-report.md`, PR #3, head `2eee39e`.
- Phase 02: `phase-02-test-report.md`, PR #4, head `174600a`, stacked on PR #3. Game DLLs are cached on CI (D-27).
- Phase 03: `phase-03-test-report.md`, PR #5, head `838a424` (code head `b8b7b40`), stacked on PR #4. Custom Data safety is pinned for AMSW, AMSM and `ScriptIni`, with seven confirmed `bug:` skips.

All three PRs are waiting for the user's merge, in order. Phase 04 (AMSW/AMSM Storage, binding and ID filtering) is next.

## Next step

Shared Dev builds phase 04 from `phase-04-brief.md`, stacked on PR #5 (D-31). In parallel, the user merges PR #3, then PR #4, then PR #5 into `refactor/consolidate-system-scripts`. For each: open it, check CI is green, merge. After each merge, retarget the next PR to `refactor/consolidate-system-scripts` if GitHub doesn't do it automatically.

## Open decisions

- **Candidate fix project: Custom Data bugs (user decides).** Phase 03 confirmed three AMS behaviors that break `scripts/data.md`:
  1. R3: foreign sections are rebuilt key by key, so comments, blank lines and position are lost (AMSW and AMSM `WriteForeign`; also `ScriptIni.End`).
  2. R3: a foreign section with no keys is dropped (AMSW and AMSM `SnapshotIni`).
  3. R4: broken text that holds only the script's header (`[AMSW: <id> ]` / `[AMSM: <id> ]`) isn't recognized as the script's own, so it's rewritten under a fresh INI instead of being left alone (`MentionsOwnedSection`).
  - Recommendation: fix them in a small separate project after this test project, with its own brief and an in-game test. Keep the deployed-size limits in mind: AMSW has only about 277 characters spare under the 100,000 limit. The phase 03 `bug:` skips become the acceptance tests (unskip them).
- PR #1's fate, needed before phase 08 (user).

## Waiting on

- The user: merging PR #3, then #4, then #5. This doesn't block phase 04, which stacks on PR #5.
- Someone with GitHub Actions write access on the repo: one `skip_game_dlls` `workflow_dispatch` run, to show the game job skips cleanly (carried forward from phases 02 and 03; `gh` isn't logged in on the user's PC). Not a blocker for phase 04.

## Later (not scheduled)

- After the user's in-game test pass of Combat Drone, Dock Pilot and Dock Control (D-12): Fibonacci slot assignment, hull box math (`GridGeom`), lane or corridor geometry, `CopyStamp`, `CappedLidar` and `DockAxes` behavior tests.
- The D-30 "build id unavailable" path has never run on CI.

## How to resume

Read plan.md and decisions.md (D-11 to D-17 supersede parts of D-06 and D-07; D-30 supersedes D-25's weekly fallback; D-31 is the latest), then hand out the next phase brief.

## Last updated

2027-01-01
