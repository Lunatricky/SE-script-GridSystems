# Status

Project: offline logic tests. Plan: `plan.md`. Decisions: `decisions.md`. Last brief: `phase-10-brief.md`. Big-picture check: `wrap-up.md`.

## Current state

**Waiting.** All buildable phases (01 to 07, 09 and 10) are clean, and the project is waiting for the user to merge PR #3 to #11 in order. Phase 08 is deferred (see below).

- Phase 01: `phase-01-test-report.md`, PR #3, head `2eee39e`.
- Phase 02: `phase-02-test-report.md`, PR #4, head `174600a`, stacked on PR #3. Game DLLs are cached on CI (D-27).
- Phase 03: `phase-03-test-report.md`, PR #5, head `838a424` (code head `b8b7b40`), stacked on PR #4. Custom Data safety is pinned for AMSW, AMSM and `ScriptIni`, with seven confirmed `bug:` skips.
- Phase 04: `phase-04-test-report.md`, PR #6, head `23d565d` (code head `a7ac9a8`), stacked on PR #5. AMSW/AMSM Storage, copy stamp, binding, order filtering, unicast tag and job resume are pinned. Programmable block scripts run under the invariant culture, so the `de-DE` `D|` result is test-time only (D-36).
- Phase 05: `phase-05-test-report.md`, PR #7, head `c711ac5` (code head `51ad89e`), stacked on PR #6. The remaining game-free code is pinned, the game-free guard reads the csproj links and fails on a game namespace, and all four test assemblies run under the invariant culture (D-40).
- Phase 06: `phase-06-test-report.md`, PR #8, head `655654e` (code head `5a2ae24`), stacked on PR #7. `FleetMsg`, `EscMsg`, `DockMsg` and the AMS encoders have format round-trip tests. One new confirmed bug (`TryParseObb`), and two dead AMS fields were found.
- Phase 07: `phase-07-test-report.md`, PR #9, head `b25303b` (code head `9ae2cae`), stacked on PR #8. The AMSM `ShaftPlan` and AMSW `VeinPlanner` brick lattice, seeding, neighbours, assignment and lattice Storage are pinned. Two more dead fields were confirmed (`HexPacking`, `P|` index 11).
- Phase 09: `phase-09-test-report.md`, PR #10, head `6ca9e5b` (code head `2211653`), stacked on PR #9. CI packs all 24 scripts with MDK2 and reports deployed sizes (informational, D-17, D-45), and checks D-13 against hashes in `tests/size-baseline.txt` (`MATCH` for AMSW, AMSM and Flight Systems). Flight Systems is `NEAR`: 99,347 characters, 653 spare (about 617 once the PR #2 stamp lands). AMSW 97,998 and AMSM 95,570 on CI; a Windows checkout adds 3 and 26 characters there from CRLF in `Instructions.readme`. The user's deployed scripts were verified untouched by the local run.
- Phase 10: `phase-10-test-report.md` (clean on re-test), PR #11, head `0ededc1` (code head `b15a4dc`), stacked on PR #10. `tests/README.md` is the complete how-to. `.gitattributes` checks out `Instructions.readme` as LF (D-47), so Windows packs are byte-identical to `tests/size-baseline.txt`: AMSW 97,995, AMSM 95,544, Flight Systems 99,347, D-13 `MATCH`. Existing Windows clones refresh their readmes with `tests/refresh-readme-eol.ps1`.

All nine PRs (#3 to #11) are waiting for the user's merge, in order.

Phase 08 (Combat Systems intercept math) is **deferred** until PR #1 is tested in game and merged, because it tests PR #1's code (D-43). It is the project's one remaining phase.

- **How to resume phase 08:** once PR #1 is merged, brief it from the plan's phase 08 row against the merged Combat Systems code, stacked on the lowest unmerged base at that time (`refactor/consolidate-system-scripts` if #3 to #11 have merged), with the next free decision number.

## Next step

The user merges PR #3, #4, #5, #6, #7, #8, #9, #10, then #11 into `refactor/consolidate-system-scripts`, in order (about 10 minutes). For each: open it, check CI is green on its code head (docs-only heads carry `[skip ci]`), merge. After each merge, retarget the next PR to `refactor/consolidate-system-scripts` if GitHub doesn't do it automatically.

After the merges, an existing Windows working copy (checked out before the LF rule) can run `tests/refresh-readme-eol.ps1` once to make its `Instructions.readme` files LF. It skips any readme with local changes and touches no other file. It only works once the working copy is on a commit that has both the `.gitattributes` rule and the script. A second run reports the same readmes again instead of 0; that is cosmetic.

## Open decisions

- **Candidate fix project: AMS bugs (user decides).** Confirmed AMS behaviors that look wrong:
  1. Custom Data R3 (phase 03): foreign sections are rebuilt key by key, so comments, blank lines and position are lost (AMSW and AMSM `WriteForeign`; also `ScriptIni.End`).
  2. Custom Data R3 (phase 03): a foreign section with no keys is dropped (AMSW and AMSM `SnapshotIni`).
  3. Custom Data R4 (phase 03): broken text that holds only the script's header (`[AMSW: <id> ]` / `[AMSM: <id> ]`) isn't recognized as the script's own, so it's rewritten under a fresh INI instead of being left alone (`MentionsOwnedSection`).
  4. `TryParseObb` hover goal (phase 06): `Shared/AmsProtocol.cs` lines 540–549 return false on a magnitude rejection (`f` or `u` too short, or `h.X <= 0.1`) without restoring the defaults. The callers (AMSW `Features/Comms.cs` lines 311 and 534) store those vectors anyway (`Features/MiningOps.cs` lines 48–51, `Features/DockingOps.cs` lines 227–230). In game it matters on one narrow path: `DockingOps.cs` `TickHoldHover` lines 151–165 builds the hover-slot goal from the stored `f`/`u` without checking `hasObb`. So when only `h.X <= 0.1` caused the rejection, the hover goal uses a rejected, un-normalized orientation. Test: `TryParseObb_weak_axes_leave_defaults` (skipped with `bug:`).
  - Recommendation: fix them in a small separate project after this test project, with its own brief and an in-game test. Keep the deployed-size limits in mind (phase 09 CI counts): AMSW has 2,002 characters spare and AMSM 4,430; Flight Systems is the tight one at 653 spare. The `bug:` skips become the acceptance tests (unskip them).
  - The AMSM `D|` culture case is not part of this (D-36).
- **Size-saving cleanup (user decides, as part of the fix project):** four dead fields are written but never read:
  1. JOB index 50 `slow` (`Shared/AmsProtocol.cs` line 443, always 0 from AMSM `Features/MiningCoord.cs` line 692). Its reader was removed in `4f96685`.
  2. SHF index 10 `slow` (`AmsProtocol.cs` line 449). Its reader was removed in `4f96685`.
  3. AMSW `VeinPlanner.HexPacking`, Storage `S|` index 9 (`AMSW/Domain/VeinPlanner.cs` lines 19, 106, 148, 190; set in `Features/MiningOps.cs` line 495). No placement path reads it (phase 07).
  4. AMSM `ShaftPlan` `P|` index 11 `hex` (`AMSM/Domain/ShaftPlan.cs`: written as a constant `0` at line 393, parsed at line 469, never used).
  - Caveat for 3 and 4: the value is unused, but the field is still parsed, so a non-integer value there rejects the whole `S|` / `P|` line today. Removing a field must keep old saves loading, for example by parsing it leniently or skipping it, not by shifting the later indexes.
  - Removing them would save a few characters in AMSM and AMSW, which helps any AMS fix stay under the limit (AMSW 2,002 spare, AMSM 4,430, phase 09). Items 1–2 change the message format on both sides (the phase 06 encoder tests pin them), so AMSM and AMSW must be updated and deployed together. Items 3–4 change the Storage format (the phase 07 Storage tests pin them). Also recorded in `docs/team/ams/status.md`.
- PR #1's fate (user). Phase 08 (Combat Systems intercept math) waits for it (D-43).

## Waiting on

- The user: merging PR #3 to #11, in order.
- PR #1 landing (user's call, after an in-game test): needed before phase 08 (D-43).
- Someone with GitHub Actions write access on the repo: one `skip_game_dlls` `workflow_dispatch` run, to show the game job skips cleanly (carried forward from phases 02–10). Not a blocker.

## Later (not scheduled)

- **Optional in-game culture check (user, about 2 minutes):** on a PC whose Windows regional format uses a comma decimal, run the tiny PB script from `phase-04-test-report.md` ("Script culture research") and read the block's detail info. Invariant predicts an empty culture name, `4.9` parsed as 4.9, and `4.9` printed with a dot. This settles the plugin caveat in D-36.
- The D-30 "build id unavailable" path has never run on CI (owner: the user).
- Not verified in phase 09 (owner: tester, optional): the contents of the downloaded `TestResults-size` artifact zip, a broken pack on CI (checked locally only), and how the game counts CRLF toward the 100,000 limit.
- Flight Systems deployed size: 653 spare (about 617 after the PR #2 stamp). Any Flight Systems feature needs size savings first; the size report flags it `NEAR`.
- The `TickHoldHover` OBB leftover (the in-game side of the `TryParseObb` bug) is part of the AMS fix candidate above.
- After the user's in-game test pass of Combat Drone, Dock Pilot and Dock Control (D-12): Fibonacci slot assignment, hull box math (`GridGeom`), lane or corridor geometry, `CopyStamp`, `CappedLidar` and `DockAxes` behavior tests. These stay out of scope for this project's remaining phases.
- `RepeatIgcSender` / `IgcDedup` behavior (resend count, dedup ring): transport, not message format; proven through AMS, so it can be tested in a later phase if wanted.

## How to resume

Read `wrap-up.md` for the big picture, then plan.md and decisions.md (D-11 to D-17 supersede parts of D-06 and D-07; D-30 supersedes D-25's weekly fallback; D-36 and D-40 set the test culture; D-43 defers phase 08; D-45 records MDK2 packing on CI; D-47 sets LF checkout for `Instructions.readme` and is the latest). The only remaining phase is 08, once PR #1 is merged (see Current state).

## Last updated

2027-01-01
