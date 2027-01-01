# Status

Project: offline logic tests. Plan: `plan.md`. Decisions: `decisions.md`. Current brief: `phase-03-brief.md`.

## Current state

Active. Phase 01 is clean (`phase-01-test-report.md`, PR #3, head `2eee39e`). Phase 02 is clean (`phase-02-test-report.md`, PR #4, head `174600a`, stacked on PR #3). The game DLL trial works: CI downloads and caches the Dedicated Server DLLs (D-27), `MyIni` is in `VRage.Game.dll` and `Vector3D` in `VRage.Math.dll`, and the local run against the game client passed as well. Both PRs are waiting for the user's merge. Phase 03 (Custom Data / `MyIni` safety) is next.

## Next step

Shared Dev builds phase 03 from phase-03-brief.md, stacked on PR #4 (D-28). In parallel, the user merges PR #3 first and then PR #4 into `refactor/consolidate-system-scripts` (about 5 minutes: open each PR, check CI is green, merge; after #3 merges, retarget #4 to `refactor/consolidate-system-scripts` if GitHub doesn't do it automatically).

## Open decisions

- PR #1's fate, needed before phase 08 (user).

## Waiting on

The user: merging PR #3, then PR #4. This doesn't block phase 03, which stacks on PR #4.

## Later (not scheduled)

After the user's in-game test pass of Combat Drone, Dock Pilot and Dock Control (D-12): Fibonacci slot assignment, hull box math (`GridGeom`), lane or corridor geometry, `CopyStamp`, `CappedLidar` and `DockAxes` behavior tests.

## How to resume

Read plan.md and decisions.md (D-11 to D-17 supersede parts of D-06 and D-07; D-27 and D-28 are the latest), then hand out the next phase brief.

## Last updated

2027-01-01
