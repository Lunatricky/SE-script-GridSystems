# Status

Project: offline logic tests. Plan: `plan.md`. Decisions: `decisions.md`. Current brief: `phase-07-brief.md`.

## Current state

Active. Phases 01 to 06 are clean:

- Phase 01: `phase-01-test-report.md`, PR #3, head `2eee39e`.
- Phase 02: `phase-02-test-report.md`, PR #4, head `174600a`, stacked on PR #3. Game DLLs are cached on CI (D-27).
- Phase 03: `phase-03-test-report.md`, PR #5, head `838a424` (code head `b8b7b40`), stacked on PR #4. Custom Data safety is pinned for AMSW, AMSM and `ScriptIni`, with seven confirmed `bug:` skips.
- Phase 04: `phase-04-test-report.md`, PR #6, head `23d565d` (code head `a7ac9a8`), stacked on PR #5. AMSW/AMSM Storage, copy stamp, binding, order filtering, unicast tag and job resume are pinned. Programmable block scripts run under the invariant culture, so the `de-DE` `D|` result is test-time only (D-36).
- Phase 05: `phase-05-test-report.md`, PR #7, head `c711ac5` (code head `51ad89e`), stacked on PR #6. The remaining game-free code is pinned, the game-free guard reads the csproj links and fails on a game namespace, and all four test assemblies run under the invariant culture (D-40).
- Phase 06: `phase-06-test-report.md`, PR #8, head `655654e` (code head `5a2ae24`), stacked on PR #7. `FleetMsg`, `EscMsg`, `DockMsg` and the AMS encoders have format round-trip tests. One new confirmed bug (`TryParseObb`), and two dead AMS fields were found.

All six PRs are waiting for the user's merge, in order. Phase 07 (honeycomb layouts: AMSM `ShaftPlan` and AMSW `VeinPlanner`) is next.

## Next step

Shared Dev builds phase 07 from `phase-07-brief.md`, stacked on PR #8 (D-42). In parallel, the user merges PR #3, #4, #5, #6, #7, then #8 into `refactor/consolidate-system-scripts`. For each: open it, check CI is green, merge. After each merge, retarget the next PR to `refactor/consolidate-system-scripts` if GitHub doesn't do it automatically.

## Open decisions

- **Candidate fix project: AMS bugs (user decides).** Confirmed AMS behaviors that look wrong:
  1. Custom Data R3 (phase 03): foreign sections are rebuilt key by key, so comments, blank lines and position are lost (AMSW and AMSM `WriteForeign`; also `ScriptIni.End`).
  2. Custom Data R3 (phase 03): a foreign section with no keys is dropped (AMSW and AMSM `SnapshotIni`).
  3. Custom Data R4 (phase 03): broken text that holds only the script's header (`[AMSW: <id> ]` / `[AMSM: <id> ]`) isn't recognized as the script's own, so it's rewritten under a fresh INI instead of being left alone (`MentionsOwnedSection`).
  4. `TryParseObb` hover goal (phase 06): `Shared/AmsProtocol.cs` lines 540–549 return false on a magnitude rejection (`f` or `u` too short, or `h.X <= 0.1`) without restoring the defaults. The callers (AMSW `Features/Comms.cs` lines 311 and 534) store those vectors anyway (`Features/MiningOps.cs` lines 48–51, `Features/DockingOps.cs` lines 227–230). In game it matters on one narrow path: `DockingOps.cs` `TickHoldHover` lines 151–165 builds the hover-slot goal from the stored `f`/`u` without checking `hasObb`. So when only `h.X <= 0.1` caused the rejection, the hover goal uses a rejected, un-normalized orientation. Test: `TryParseObb_weak_axes_leave_defaults` (skipped with `bug:`).
  - Recommendation: fix them in a small separate project after this test project, with its own brief and an in-game test. Keep the deployed-size limits in mind: AMSW has only about 277 characters spare under the 100,000 limit. The `bug:` skips become the acceptance tests (unskip them).
  - The AMSM `D|` culture case is not part of this (D-36).
- **Size-saving cleanup (user decides, as part of the fix project):** JOB index 50 `slow` (`Shared/AmsProtocol.cs` line 443, always 0 from AMSM `Features/MiningCoord.cs` line 692) and SHF index 10 `slow` (`AmsProtocol.cs` line 449) are written but never read; their readers were removed in `4f96685`. Removing them would save a few characters in AMSM and AMSW, which matters with AMSW at about 277 spare. It changes the message format on both sides (the phase 06 encoder tests pin them today), so AMSM and AMSW must be updated and deployed together. Also recorded in `docs/team/ams/status.md`.
- PR #1's fate, needed before phase 08 (user).

## Waiting on

- The user: merging PR #3, #4, #5, #6, #7, then #8. This doesn't block phase 07, which stacks on PR #8.
- Someone with GitHub Actions write access on the repo: one `skip_game_dlls` `workflow_dispatch` run, to show the game job skips cleanly (carried forward from phases 02–06). Not a blocker for phase 07.

## Later (not scheduled)

- **Optional in-game culture check (user, about 2 minutes):** on a PC whose Windows regional format uses a comma decimal, run the tiny PB script from `phase-04-test-report.md` ("Script culture research") and read the block's detail info. Invariant predicts an empty culture name, `4.9` parsed as 4.9, and `4.9` printed with a dot. This settles the plugin caveat in D-36.
- The D-30 "build id unavailable" path has never run on CI.
- After the user's in-game test pass of Combat Drone, Dock Pilot and Dock Control (D-12): Fibonacci slot assignment, hull box math (`GridGeom`), lane or corridor geometry, `CopyStamp`, `CappedLidar` and `DockAxes` behavior tests. These stay out of scope for phase 07, which covers only the AMS lattices.
- `RepeatIgcSender` / `IgcDedup` behavior (resend count, dedup ring): transport, not message format; proven through AMS, so it can be tested in a later phase if wanted.

## How to resume

Read plan.md and decisions.md (D-11 to D-17 supersede parts of D-06 and D-07; D-30 supersedes D-25's weekly fallback; D-36 and D-40 set the test culture; D-42 is the latest), then hand out the next phase brief.

## Last updated

2027-01-01
