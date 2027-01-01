# Plan

Project: SE offline logic tests (Grid Systems). Lives at `docs/team/logic-tests/plan.md` in `Lunatricky/SE-script-GridSystems` (D-02). Locked 2027-01-01 after the liaison's vision check.

## Vision

Plain C# tests that check the scripts' pure logic without starting Space Engineers. They run automatically on GitHub for every push and pull request, so a broken label map, a lost Custom Data value, a wrong binding or a bad lead solution is caught in minutes instead of in a slow in-game test. Adding tests never changes what AMSW, AMSM or Flight Systems deploy. Tests lock in behavior only for scripts that have already been proven in game. Scripts that are still changing get format checks only, until the user's in-game pass.

## Scope

- In:
  - `tests/GridSystems.LogicTests/` for game-free code and code that needs only game types (no whole script). From phase 03, also `tests/AMSW.LogicTests/` and `tests/AMSM.LogicTests/`, which compile a whole script against the real game DLLs (D-14). Script files are linked, never copied.
  - `.github/workflows/logic-tests.yml`, run on every push and pull request (D-08).
  - A trial of getting the real game DLLs on CI (phase 02), with a local check and a written fallback (D-11).
  - Logic areas, in phase order: label maps. `MyIni` Custom Data safety (`Shared/ScriptIni.cs`, AMS settings). AMSW/AMSM Storage parsing, binding and ID filtering (`I|` copy stamp, AMSW `K|` channel binding, AMSW `X|` pre-alarm record, unicast tag checks, AMSM job resume). Remaining game-free code plus a guard test. Protocol format round trips. Honeycomb layouts. Combat Systems intercept math.
  - Optional: a deployed-size report per script (phase 09, only if phase 02 works).
- Out:
  - In-game tests and the planned test-harness plugin.
  - **Behavior tests for Combat Drone, Dock Pilot and Dock Control and for their shared files** (`FleetMsg`, `DockProtocol`, `EscortProtocol`, `Mini`, `DockAxes`, `CappedLidar`, `GridGeom`, `CopyStamp`) until the user's in-game test pass. Examples are Fibonacci slot assignment, hull box math and lane geometry, recorded as "Later" (D-12). Only message format round trips and version tags are tested for them.
  - Committing Space Engineers DLLs to the repo.
  - Any change to the deployed output of AMSW, AMSM or Flight Systems (D-13). Refactors for testability in those three are effectively ruled out unless a before/after comparison proves byte-identical output.
  - Other repos (the standalone Flight Systems repo, Missiles, Railgun-GAU).
  - Script behavior changes. Bugs found by tests are reported, not fixed (D-10).

## Phases

Each phase is a new branch from `refactor/consolidate-system-scripts` with a PR back into it (D-03), sized for one short Dev session.
**Every phase's acceptance criteria include D-13:** the deployed `script.cs` of AMSW, AMSM and Flight Systems doesn't change. Prove it either (a) with a diff that touches no file compiled into them (their folders, their csproj, `.mdk.ini`, the linked `Shared/AmsProtocol.cs`, `FlightMath.cs`, `RepeatIgcSender.cs` and `SeatHold.cs`, and any root `Directory.Build.*`), or (b) with before/after MDK Release builds whose `script.cs` SHA-256 hashes match after the `GS:` version-stamp line is normalized.

| # | Goal | Done when |
|---|---|---|
| 01 | Test project and CI, kept tiny: Flight Systems `Enums/EnumLabels.cs` (every label unique, `Try*` round trips) and `Shared/FleetMsg.cs` limited to the format round trip (`Head`, split, `Is`, `Seq`) and the version tag (a wrong version is rejected). | The PR's `logic-tests` run is green on `windows-latest` for `net48` and `net8.0`. A deliberately broken label failed a test locally. The diff is only `tests/` and `.github/`, and D-13 holds by (a). All criteria in `phase-01-brief.md` hold. |
| 02 | Game DLL trial on CI: download the Space Engineers Dedicated Server anonymously with SteamCMD in the workflow, cache it, and reference `VRage.Math` and the assembly that holds `MyIni` from `SE_BIN`. Tests that need them are skipped with a visible reason when `SE_BIN` isn't set. Local check: the same tests run on a PC with the game, pointing `SE_BIN` at the game's `Bin64`. Also check whether `MyGridProgram`'s `Me`, `Storage`, `GridTerminalSystem` and IGC can be set from a test, and whether a whole AMSW compile links against the DLLs, since phases 03–04 need that. | One `Vector3D` test and one `MyIni` round-trip test are green on CI against the real DLLs and pass locally against the game's DLLs. Cold and cached run times and the cache size are measured. The DLL version on CI and the game's version are recorded. The result (works / fallback) is logged in decisions.md. If it fails, the fallback in D-11 is logged, with how phase 03 proceeds. |
| 03 | Custom Data / `MyIni` safety against the real `MyIni`, tested on the proven scripts first. Target the AMSW `WorkerSettings.SyncCustomData` and AMSM `MotherSettings.SyncCustomData` (`Domain/Settings.cs`), compiled in new per-script test assemblies `tests/AMSW.LogicTests` and `tests/AMSM.LogicTests` (D-14), with a minimal test double for `IMyProgrammableBlock` (`CustomData`, `EntityId`). Cover: player-changed values are kept; only the script's own sections are rewritten; other scripts' sections and `---` end content are left untouched; Custom Data that fails `TryParse` is never rewritten (`BadCustomData`). `Shared/ScriptIni.cs` (used only by the not-yet-proven new scripts) gets the same four rule-level tests only, with no section-name or key specifics (D-16). Numbers are tested under a dot-decimal and a comma-decimal culture. | CI is green (or, under the D-11 fallback, green locally with a visible skip count on CI). Each of the four rules has a test per script, named after the `scripts/data.md` rule. D-13 holds by (a). |
| 04 | AMSW/AMSM Storage parsing, binding and ID filtering, against the code as it is (no refactor): the `I|` copy stamp (`CopiedStore`, `Shared/AmsProtocol.cs`); AMSW `K|` channel binding and the channel tag after a reload (`AMSW/Features/Comms.cs` `Listen`/`Bind`); AMSW `X|` pre-alarm record (`AMSW/Features/StuckAlarm.cs`); unicast tag checks (`ProcessIncomingIgc` in both scripts); AMSW `AcceptOrder`; AMSM job resume (`ShaftPlan.NearTarget` plus the 5 km check in `TryMine`). Exact rules are in risks.md, "Code vs the liaison's description". | CI is green. Tests reuse the phase 03 per-script assemblies (D-14). Each rule in risks.md has a test, including AMSM's copy keeping `D|`/`O|`/`G|` and AMSM `K|` meaning job closing. D-13 holds by (a). |
| 05 | The rest of the game-free code: AMSM/AMSW `Enums/Kinds.cs` label maps, Flight Systems `SystemBools`, `SpeedTime*` and the other enums, Railgun GAU enums and `GauExhaust` if pure. Add a guard test that fails when a file linked as game-free starts using a game namespace. | CI is green. Adding `using VRageMath;` to a linked game-free file makes the guard fail (shown locally). D-13 holds. |
| 06 | Protocol format round trips only: `DockMsg` builders and readers (`Shared/DockProtocol.cs`), `EscMsg` field counts against built messages (`Shared/EscortProtocol.cs`), and `FleetMsg` versioning across kinds. No behavior tests for Combat Drone, Dock Pilot or Dock Control (D-12). | CI is green. Tests check only build, then parse, then the same values, plus version rejection. Fibonacci slots, hull box and lane geometry are listed under "Later" in status.md. |
| 07 | Honeycomb layouts: AMSM `ShaftPlan` (brick lattice: row pitch, every other row shifted) and AMSW `VeinPlanner` (hex vs square packing, spacing, index to cell), tested in the phase 04 per-script assemblies. | CI is green. Hand-computed small lattices match, including row offsets and index round trips. D-13 holds by (a). |
| 08 | Combat Systems intercept math (`PredictIntercept`), after PR #1 is merged. Combat Systems isn't under D-13, so a pure helper may be extracted (its own commit). | CI is green. Tests cover a stationary target, a constant-velocity target, one with acceleration, gravity for ballistic weapons, and projectile speed below closing speed (no NaN or infinity). The Combat Systems deployed size is noted before and after. |
| 09 | Optional, only if phase 02 works: a deployed-size report. A CI job runs the MDK Release pack for each script against the DLLs and prints each `script.cs` character count against the 100,000 limit. The same job can automate the D-13 hash check. | The job prints a table of all scripts. Numbers match a local MDK build within the stamp difference. The report is informational (doesn't fail the build) unless a later decision says otherwise. |
| 10 | Wrap-up: `tests/README.md`. Policy note in SE-Policies (`domains/space-engineers/testing.md`, `scripts/workflow.md`). Fix the stale paths in the Grid Systems `AGENTS.md`. Decide whether the check becomes required. Big-picture check, a `knowledge/` entry, and the liaison confirms the result. | Docs are merged, the decision is logged, `status.md` is set to Done and the liaison has confirmed. |

**Later (not scheduled, after the user's in-game test of Combat Drone, Dock Pilot and Dock Control):** Fibonacci slot assignment, hull box math (`GridGeom` `ConstructBox`/`HalfAlong`/`ClearAlong`), lane or corridor geometry, `CopyStamp` for the new scripts, `CappedLidar` charge math, `DockAxes` snapping.

## Risks

- Game DLLs on CI (phase 02). If the trial fails, `MyIni`-based phases 03, 04 and 07 run locally only, and CI shows them as skipped (D-11).
- Phases 03, 04 and 07 need whole-script compilation and test doubles for `Me`, `Storage`, `GridTerminalSystem` and IGC, with no refactor allowed in AMSW/AMSM (D-13). Phase 02 checks whether that's possible before phase 03 is briefed.
- AMSW and AMSM both define `IngameScript.Program`, so they need separate test assemblies (D-14).
- The byte-identical check needs MDK and the game DLLs. Until phase 02 or 09 provides them on CI, proof (b) is a local build. Proof (a), scope only, covers every phase that adds only tests.
- `net48` vs `net8.0` formatting differences. `net48` decides pass or fail.
- Open PRs #1 and #2, and Combat Drone churn on the same base branch. Phases 01–07 and 09 add files only under `tests/` and `.github/`.
- Tests can pin bugs. D-10: skip with `bug:` and report.

## Open questions

- PR #1 (Combat Systems aim fix, open since 2026-12-28) blocks phase 08. I recommend testing it in game and merging it, or telling us to drop it. OK?
- (Resolved 2027-01-01) Active-project limit: the Blueprint Organizer recipe work is logged as Waiting, so the active SE projects are Combat Drone and these tests.
