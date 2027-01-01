# Phase brief

Written by the analyst. Dev works only from this file.

## Phase

- Number: 07
- Name: Honeycomb (brick) layouts: AMSM `ShaftPlan` and AMSW `VeinPlanner`, plus the cheap phase 06 follow-ups

## Goal

Pin the shaft lattice the proven mining scripts share (plan row 07, D-15):

- **AMSM `ShaftPlan`:** the lattice, ring seeding, neighbour growth, nearest-shaft pick, assignment and the lattice Storage lines.
- **AMSW `VeinPlanner`:** the worker's copy of the same lattice, which turns `(q, r)` into a world position.

Use small exact cases computed by hand, plus properties: no duplicate cells, spacing respected, counts for a given ring, and the two scripts agreeing. Cover the edge cases (zero or negative spacing, huge counts) as the code handles them today. Tests describe today's behavior. Anything that looks wrong is skipped with `bug: <one line>` and reported, and no script is fixed (D-10). No script code changes (D-13). Tests run under the invariant culture (D-36, D-40). Also fold in the cheap notes from `phase-06-test-report.md`.

## Inputs

- Repo `Lunatricky/SE-script-GridSystems`. **Branch from `cursor/logic-tests-06-896f`** (PR #8) and open the PR against it. If PRs have merged when you start, use the lowest unmerged base: `cursor/logic-tests-06-896f` while PR #8 is open, otherwise `refactor/consolidate-system-scripts` (D-42).
- Earlier output:
  - `tests/AMSM.LogicTests/`: `ProgramFixture.cs`, and `ResumeTests.cs`, which already covers `ShaftPlan.NearTarget` and the `TryMine` resume.
  - `tests/AMSW.LogicTests/`: `ProgramFixture.cs` and `AmsProtocolFormatTests.cs` from phase 06.
  - `phase-06-dev-report.md` and `phase-06-test-report.md`.
- Decisions: `docs/team/logic-tests/decisions.md`, especially D-10, D-13, D-14, D-26, D-32, D-36, D-40 and D-42.
- **Game types and test project.** Both classes are private nested classes of `Program`, use `VRageMath.Vector3D`, and use helpers from the script's own partial `Program`: `Nrm`, `Crs`, `Dot`, `Lsq`, `V3`, `Zero`, `VUp`, `FmtD`, `TryParseDouble` and `TryParseInt`, from `Domain/Minify.cs` and `Shared/AmsProtocol.cs`. None of this is game-free.
  - `AMSM/Domain/ShaftPlan.cs` (`using VRageMath;` line 4) → `tests/AMSM.LogicTests/ShaftPlanLayoutTests.cs`.
  - `AMSW/Domain/VeinPlanner.cs` (`using VRageMath;` line 3) → `tests/AMSW.LogicTests/VeinPlannerLayoutTests.cs`.
  - Both are nested test classes in `partial class Program` with D-26 wrappers. Create the planners directly (`new ShaftPlan()`, `new VeinPlanner()`); no `ProgramFixture` is needed unless a helper needs it.
- Code under test (line numbers at `655654e`; the script files are the same as on `refactor/consolidate-system-scripts` `32eeff1`):
  - `AMSM/Domain/ShaftPlan.cs`:
    - fields and defaults (lines 26–45)
    - `CellWorld` (52–74), `Begin` (132–152), `CellOffset` (172–178), `OpenRing` (198–202), `TryPickFrontier` (206–222), `TryAssign` (224–250)
    - `SeedForWorkers` (255–264), `SeedRing` (268–275), `SeedCell` (277–281), `AcceptResult` (285–334, six neighbours at 324–333)
    - `NoteOre` / `NoteSafe` (336–346), `CellDist` (380–385)
    - `Serialize` (387–415), `DeserializeLine` / `ReadHeader` / `ParseQr` (426–520+)
  - Caller context: `AMSM/Features/MiningCoord.cs` lines 232–235 (`Begin`, then `GapX`/`GapY`, then `RowShiftX = SpacingX * 0.5`, `ColShiftY = 0`).
  - `AMSW/Domain/VeinPlanner.cs`:
    - fields and defaults (12–29), `MatchesTarget` (70–75), `SetMotherUp` (77–81), `ComputeAxes` (83–98)
    - `Reset` (100–119), `Assign` (121–128), `Serialize` / `DeserializeLine` (136–208)
    - `CurrentEntryPos` (210–218), `ExpandSafeStandoff` (220–229), `CurrentStandoffPos` (231–235)
  - Caller context: AMSW `Features/Comms.cs` line 353 (`RowShiftX` and `ColShiftY` from JOB indexes 48–49) and `Features/MiningOps.cs` lines 488–496.

### What the code does today (analyst's reading, to be confirmed by the tests)

- **Lattice (both scripts, same formula):** `x = SpacingX·q`, plus `RowShiftX` when `r` is odd; `y = SpacingY·r`, plus `ColShiftY` when `q` is odd (`ShaftPlan.CellOffset`, `VeinPlanner.CurrentEntryPos`). `(r & 1)` treats negative odd rows as odd too.
  - AMSM sets `RowShiftX = SpacingX/2` and `ColShiftY = 0` after `Begin`: brick rows, a honeycomb when `SpacingY = SpacingX·√3/2`. `Begin` itself doesn't touch `RowShiftX` / `ColShiftY`.
  - Old Storage without those fields loads them as 0, which gives a square lattice.
- **World axes (both):**
  - The up axis is the up hint (`ShaftPlan.UpHint` / `VeinPlanner.MotherUp`) projected off the dig direction. Right = `Crs(dig, up)`.
  - If the hint is missing or parallel to the dig direction: the reference is `VUp`, or `Vector3D.Right` when `|Dot(dig, VUp)| ≥ 0.9`. Then right = `Crs(dig, ref)` and up = `Crs(right, dig)`.
  - Example: dig `(0, 0, -1)` with hint `(0, 1, 0)` gives right `(1, 0, 0)`, so cell `(1, 0)` is at `Origin + (SpacingX, 0, 0)`.
  - `ShaftPlan.CellWorld` returns `Origin` when `DigDir.Lsq() < 0.25`.
- **Clamps (`Begin`, `Reset`, both `Deserialize` paths):**
  - Spacing ≤ 1.5, including 0, negatives and NaN, becomes 3.2.
  - Standoff ≤ 6 becomes 16.
  - `MaxDepth < 5` becomes 10.
  - `SafeStandoff` starts at the standoff. `NoteSafe` accepts only values above `SafeStandoff` and ≤ 150.
  - `VeinPlanner.ExpandSafeStandoff` clamps to [standoff, 150] and grows only by more than 0.25.
  - `NoteOre` ignores depths ≤ -9000.
- **Seeding (`ShaftPlan`):**
  - `Begin` queues `(0, 0)` only.
  - `SeedRing(n)` adds every cell with `CellDist ≤ (n·min(SpacingX, SpacingY) + 0.05)²`, skipping cells already queued, assigned or dug.
  - `SeedForWorkers(count)` does nothing for `count ≤ 1` or an inactive plan. Otherwise it adds rings from 1 upward until `OpenCount ≥ count` or the ring reaches 64 (at most 63 rings).
  - `OpenRing(ring)` ignores rings below 1 and inactive plans.
- **Neighbour growth (`AcceptResult`):**
  - The cell moves to the visited list. `expand == false` adds nothing.
  - `expand == true` queues the six brick neighbours: `(q ± 1, r)`, then `(q, r ± 1)` and `(q + o, r ± 1)`, where `o = +1` on odd rows and `-1` on even rows. Cells already queued, assigned or dug are skipped.
  - Hand-computed, with `SpacingX = SpacingY = 4` and `RowShiftX = 2`:
    - Neighbours of `(0, 0)` are `(1, 0)`, `(-1, 0)`, `(0, 1)`, `(-1, 1)`, `(0, -1)`, `(-1, -1)`, at offsets `(±4, 0)` and `(±2, ±4)`.
    - Neighbours of `(0, 1)` are `(1, 1)`, `(-1, 1)`, `(0, 2)`, `(1, 2)`, `(0, 0)`, `(1, 0)`, at offsets from `(2, 4)` of `(±4, 0)` and `(±2, ±4)`.
  - A repeat result for a dug cell only updates ore and safe standoff.
- **Pick and assign:**
  - `TryPickFrontier` takes the queued cell nearest `(0, 0)`. Ties keep the earlier queued cell. A cell is skipped when `allowed[i]` is false or `i` is past the array.
  - `TryAssign` returns a worker's existing cell first. Otherwise it moves the pick to the assigned list with `Index = NextIndex++`. It refuses worker 0, an inactive plan and an empty queue.
  - `Pause` puts assigned cells back in the queue.
- **Lattice Storage (`ShaftPlan`):**
  - Lines: `P|` header (25 fields), then `F|` queued, `A|` assigned (`q,r,owner,index`), `U|` dug.
  - `ReadHeader` needs at least 18 fields and a dig direction with `Lsq ≥ 0.01`. It **clears the three lists**, so `P|` must come before `F|` / `A|` / `U|`.
  - Index 11 (`hex`) is written as `0` and parsed, but its value isn't used.
  - The dig direction is written with 5 decimals (`"0.#####"`) and other numbers with `FmtD` (3 decimals).
- **`VeinPlanner`:**
  - `S|` line, 21 fields.
  - `HexPacking` is stored, written (index 9) and read, but `CurrentEntryPos` never uses it. Only `RowShiftX` / `ColShiftY` change the layout, and a repo search finds no other reader. Pin that `HexPacking` has no effect on positions. If the tests confirm it, it's another dead field for the size cleanup. Report it, don't call it a bug.
  - `MatchesTarget` needs the hit within 2 m of the origin and `Dot > 0.999`.
  - `Assign` turns an index ≤ 0 into 1.

## Constraints

- **Deployed output unchanged (D-13):** the diff touches only `tests/`, `.github/workflows/` and `docs/team/logic-tests/`. Don't touch any script folder, `Shared/`, any `*.csproj` or `*.mdk.ini` outside `tests/`, `GridSystems.sln`, the root `README.md`, `.gitignore`, `AGENTS.md`, `nuget.config` or any root `Directory.Build.*`.
- **No game files** in git or artifacts (D-27). Artifacts stay `TestResults` only.
- **Same cases in both projects:** AMSW and AMSM can't share an assembly (D-14). So the lattice cases (spacing, shifts, `(q, r)` → offset and world position) are one table of literal expected values, repeated in `ShaftPlanLayoutTests` and `VeinPlannerLayoutTests`. If they drift, one side fails.
- **Exact values:** compare doubles with a tolerance of 1e-9 for geometry, and exact strings for Storage lines.
- **Big cases:** if `SeedForWorkers` with a huge count (to reach the 63-ring cap) takes more than about 5 s, pin the cap with a wide-spacing case that reaches it cheaply, or pin it by reading and say so in the dev report. Don't make CI slow.
- Synthetic data only. No personal names, usernames or machine names in files or commits. Small commits prefixed `test:`, `ci:` and `docs:`.

## Acceptance criteria

- [ ] The branch and PR follow D-42 (base `cursor/logic-tests-06-896f`, or the lowest unmerged base).
- [ ] **Deployed output unchanged:** `git diff --stat <base>...<branch>` lists only files under `tests/`, `.github/workflows/` and `docs/team/logic-tests/`. None of them is compiled into any script (D-13, proof (a)). The tester confirms this from the diff list.
- [ ] No `.dll`, `.exe` or `.pdb` in the diff. No copied script sources under `tests/` (content-hash check). `upload-artifact` paths are still only `TestResults`.
- [ ] **Lattice offsets (both scripts, same table):**
  - Square (`RowShiftX = ColShiftY = 0`) and brick (`RowShiftX = SpacingX/2`) cases.
  - Negative `q` and `r`, including odd negative rows.
  - `SpacingX ≠ SpacingY`.
  - A nonzero `ColShiftY`, to pin what the formula does even though AMSM always sends 0.
- [ ] **World axes (both):** the hand-computed dig/hint example above; a missing hint; a hint parallel to the dig direction; a dig direction near `VUp` (uses `Vector3D.Right`). `ShaftPlan.CellWorld` returns `Origin` for a short dig direction.
- [ ] **Clamps:** spacing 0, -1, 1.5, 1.51 and NaN; standoff 6 and 6.01; max depth 4.99 and 5, through `Begin`, `Reset` and both `Deserialize` paths. Also the `NoteSafe` / `ExpandSafeStandoff` bounds and `NoteOre` ignoring -9000.
- [ ] **Seeding:**
  - Exact cell sets for rings 1 and 2 on a square and a brick lattice (hand-computed in the test comments).
  - Properties for rings 1–5: no duplicate cells; every cell within the ring radius; every cell of the lattice inside the radius present.
  - `SeedForWorkers`: no-op for count ≤ 1 and for an inactive plan; stops at the first ring with `OpenCount ≥ count`; never duplicates dug or assigned cells on a resume; the 63-ring cap, as allowed above.
- [ ] **Neighbours:**
  - The two hand-computed sets above.
  - With brick rows, all six neighbours are at the same pairwise spacing as their offsets say, and no neighbour repeats an existing cell.
  - `expand == false` adds none.
  - A repeat result only updates ore and safe standoff.
- [ ] **Spacing property:** for any two distinct cells seeded by rings 1–5, the centre distance is at least `min(SpacingX, √(RowShiftX² + SpacingY²))` for brick and `min(SpacingX, SpacingY)` for square.
- [ ] **Pick and assign:** nearest first; ties keep queue order; `allowed` false or short array skips; same worker gets the same cell; `NextIndex` increments; worker 0 / inactive / empty refused; `Pause` returns assigned cells to the queue.
- [ ] **Lattice Storage:**
  - `ShaftPlan` `P|`/`F|`/`A|`/`U|` round trip, with exact `P|` text for one case (including the 3- and 5-decimal rounding).
  - Old headers with 18, 21 and 23 fields load `UpHint`, the shifts and the gaps as 0.
  - `P|` after `F|` wipes the queue (pinned as today's order dependence).
  - `VeinPlanner` `S|` round trip, including the 19-, 20- and 21-field tails. `HexPacking` true vs false gives identical `CurrentEntryPos`.
- [ ] **Phase 06 notes, folded in** (`tests/AMSW.LogicTests/AmsProtocolFormatTests.cs`, and `tests/AMSM.LogicTests` if needed):
  - `Older_receiver_tails_still_pass_minimums` becomes real, or is removed. Real means feeding the cut JOB (13 fields) through the AMSW receiver (`HandleIgcMessage` / `ProcessIncomingIgc` with `ProgramFixture`, as in phase 04) and the cut REG and STAT (10 fields) through the AMSM receiver, then asserting the message was accepted and the missing tail took its default. If the wiring isn't reasonable, remove the test and say why in the dev report.
  - The `FmtObb` round trip asserts `f` and `u` as well as `h`.
  - The JOB and DBCN OBB index checks cover all 9 components (indexes 19–27 for JOB, 22–30 for DBCN).
- [ ] **Skips:** only `bug:` skips, plus the existing `test-time only:` skip (D-36). Each new skip is listed in the dev report with expected vs actual.
- [ ] **CI:** on the **final PR head**, the workflow is green. The log shows `AMSW.LogicTests` and `AMSM.LogicTests` with higher passed counts than phase 06, and the other projects unchanged or higher. The dev report cites the final-head runs (links and counts).
- [ ] **Local check:** the tester runs the game-free tests and `tests/run-game-tests.ps1` (or the box equivalent) and gets the same counts as CI.
- [ ] No personal names, usernames or machine names in added files or commit messages.

## Not in this phase

- Combat Drone Fibonacci slots, hull box math, lane geometry, `DockAxes` and `CappedLidar` (D-12, Later).
- Fixing the `TryParseObb` bug, the Custom Data bugs, or removing dead fields (the user's call, as a separate fix project).
- The `skip_game_dlls` `workflow_dispatch` run and the D-30 "build id unavailable" path. They stay open in `status.md`.

## Rules to follow

- `universal/` in `Lunatricky/SE-Policies`: [safety-and-privacy.md](https://github.com/Lunatricky/SE-Policies/blob/main/universal/safety-and-privacy.md), [communication.md](https://github.com/Lunatricky/SE-Policies/blob/main/universal/communication.md) (honest reports, never claim unmeasured numbers), [work-style.md](https://github.com/Lunatricky/SE-Policies/blob/main/universal/work-style.md)
- Role: [roles/dev.md](https://github.com/Lunatricky/SE-Policies/blob/main/roles/dev.md)
- Coding: [categories/coding/testing.md](https://github.com/Lunatricky/SE-Policies/blob/main/categories/coding/testing.md), [git.md](https://github.com/Lunatricky/SE-Policies/blob/main/categories/coding/git.md), [definition-of-done.md](https://github.com/Lunatricky/SE-Policies/blob/main/categories/coding/definition-of-done.md)
- Space Engineers: [common-rules.md](https://github.com/Lunatricky/SE-Policies/blob/main/categories/coding/domains/space-engineers/common-rules.md), [knowledge/space-engineers.md](https://github.com/Lunatricky/SE-Policies/blob/main/knowledge/space-engineers.md)
- Project: [projects/grid-systems/logic/amsw.md](https://github.com/Lunatricky/SE-Policies/blob/main/projects/grid-systems/logic/amsw.md), [amsm.md](https://github.com/Lunatricky/SE-Policies/blob/main/projects/grid-systems/logic/amsm.md)
- This project: `docs/team/logic-tests/plan.md` and `decisions.md` (D-10, D-13, D-14, D-26, D-32, D-36, D-40, D-42)

## Report back

- Dev writes `docs/team/logic-tests/phase-07-dev-report.md` on the same branch and pastes it into the PR description. It covers:
  - what changed;
  - the shared lattice table;
  - hand computations for the exact cases;
  - the `HexPacking` finding;
  - exact commands and outputs, and **CI run links on the final head**;
  - every skip with expected vs actual;
  - the phase 06 note results;
  - anything pinned by reading only.
  Dev doesn't mark the phase done or fix script code.
- The tester writes `docs/team/logic-tests/phase-07-test-report.md` from `templates/test-report.md`: CI first, then each criterion, then the local run.
- The analyst turns each confirmed `bug:` or dead field into a fix proposal for the user. Script fixes go through their own brief with an in-game test, and aren't part of this project.
