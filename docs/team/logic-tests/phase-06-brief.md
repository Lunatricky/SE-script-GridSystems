# Phase brief

Written by the analyst. Dev works only from this file.

## Phase

- Number: 06
- Name: Protocol format round trips: `FleetMsg`, `DockMsg`, `EscMsg`, and the proven AMS message encoders

## Goal

Pin the wire format of the Grid Systems messages (plan row 06, D-15):

- For the **unproven** scripts (Combat Drone, Dock Pilot, Dock Control), test **only** the format: build, split, read back the same values, and version or field-count checks. No behavior (D-12).
- For the **proven** AMS scripts, the format can be locked in normally.

Tests describe today's behavior, including how malformed and other-version messages are handled today. Anything that looks wrong is skipped with `bug: <one line>` and reported, and no script is fixed (D-10). No script code changes (D-13). Tests run under the invariant culture (D-36, D-40).

## Inputs

- Repo `Lunatricky/SE-script-GridSystems`. **Branch from `cursor/logic-tests-05-65bc`** (PR #7) and open the PR against it. If PRs have merged when you start, use the lowest unmerged base: `cursor/logic-tests-05-65bc` while PR #7 is open, otherwise `refactor/consolidate-system-scripts` (D-41).
- Earlier output:
  - `tests/GridSystems.LogicTests/`: game-free, with `FleetMsgTests.cs` from phase 01, `GameFreeGuard.cs`, `GameFreeGuardTests.cs`, `RemainingEnumTests.cs` and `InvariantCultureAttribute.cs`.
  - `tests/GridSystems.GameTests/` (`SE_BIN`-gated).
  - `tests/AMSW.LogicTests/` and `tests/AMSM.LogicTests/` (`ProgramFixture.cs`).
  - `phase-05-dev-report.md` and `phase-05-test-report.md`.
- Decisions: `docs/team/logic-tests/decisions.md`, especially D-10, D-12, D-13, D-14, D-26, D-36, D-38 to D-41.
- Shared protocol files, and the scripts that link them (from each script's `.csproj`):

| File | Game namespaces | Linked by | Test project |
|---|---|---|---|
| `Shared/FleetMsg.cs` | none | Combat Drone, Dock Pilot, Dock Control | `GridSystems.LogicTests` (already linked, under the guard). Also link it into `GridSystems.GameTests`, because `DockMsg` calls it. |
| `Shared/EscortProtocol.cs` (`EscMsg`) | none | Combat Drone, Dock Control | `GridSystems.LogicTests` (new link, under the guard) for the constants. Also link it into `GridSystems.GameTests` for the built-message field counts. |
| `Shared/DockProtocol.cs` (`DockMsg`) | `using VRageMath;` (line 2). `Vector3D` in `Add` (line 32) and `V` (line 36). | Combat Drone, Dock Pilot, Dock Control | `GridSystems.GameTests` (`SE_BIN`-gated). Not game-free, so not under the guard. |
| `Shared/AmsProtocol.cs` (AMS encoders) | `Sandbox.ModAPI.Ingame`, `VRage.Game.ModAPI.Ingame`, `VRageMath` (lines 3–5) | AMSW, AMSM (proven) | `AMSW.LogicTests` (the encoders are instance methods of `Program`; use `ProgramFixture`). Use `AMSM.LogicTests` only where an AMSM reader is checked. |

- Not protocol, so out of scope:
  - `Shared/CopyStamp.cs` (Storage copy stamp for the new scripts; already under Later, D-12).
  - `Shared/Common.cs` (constants).
  - `Shared/RepeatIgcSender.cs`: resend queue and `IgcDedup`. That's transport, not format; listed under Later.
  - `DockAxes`, `GridGeom`, `CappedLidar`, slot assignment, hull box math and lane geometry: behavior, already under Later.
- Coverage today:
  - `FleetMsgTests.cs` has two tests: `Head` round trip, and `Is` rejecting a wrong version.
  - No test calls any AMS `Encode*` method, `TryVec`, `TryParseObb`, `FmtObb` or `SanitizeName`.
  - Phase 04 covered AMS Storage, the unicast tag and `AcceptOrder`, not the message fields.

### What the code does today (analyst's reading, to be confirmed by the tests)

- **`FleetMsg`** (`Shared/FleetMsg.cs`):
  - Header `<KIND>|<Version>|<seq>`, where `Version = "1"` and `Sep = '|'` (lines 8–14).
  - `Is(p, kind, min)` (line 17) is true only when there are at least 3 parts, at least `min` parts, `p[0] == kind` and `p[1] == "1"`, compared as exact strings. So `"01"`, `"1.0"`, `"0"` and `"2"` are all rejected; there is no older-version fallback.
  - `Seq(p)` (line 22) returns 0 for a missing or non-integer seq.
- **`DockMsg`** (`Shared/DockProtocol.cs`):
  - Layouts are documented in lines 9–19: DREQ, DGNT, DBCN, DSTA, DREL, DPHB.
  - `Start` (line 28) clears and reuses **one static `StringBuilder`**, so a second `Start` discards the first message.
  - `Add(string)` (line 29) replaces `|` with `/` and writes `null` as empty.
  - `Add(long)`; `Add(double)` writes `ToString("R")`, which round-trips exactly under the invariant culture.
  - `Add(Vector3D)` writes three doubles.
  - Readers (lines 34–37):
    - `D` and `L` return 0 for an out-of-range index or an unparsable field. They don't reject anything.
    - `V` reads three fields.
    - `State(s)` returns `StateNames[s]` for 0–6, otherwise `"?"`.
  - The unproven receivers' minimum field counts, cited only as format constants (no behavior is tested):
    - DREQ 6 and DSTA 13 (`Dock Control/Features/Comms.cs` lines 43, 57)
    - DREL 4 (line 72)
    - DGNT 8 and DBCN 33 (`Dock Pilot/Features/Comms.cs` lines 26–27)
  - The documented full layouts are DREQ 12, DGNT 8, DBCN 33, DSTA 25, DREL 4 and DPHB 4 fields. DREQ and DSTA keep legacy minimums below their full length.
- **`EscMsg`** (`Shared/EscortProtocol.cs`):
  - Kinds ECAL, ESTA, MSTA, EENY.
  - `StatusFields = 15`, `MotherFields = 17`, `EnemyFields = 10` (line 15). These match the documented layouts in lines 5–11 (`[0..14]`, `[0..16]`, `[0..9]`).
  - Receivers use `Is(p, EscMsg.Call, 4)` (`Combat Drone/Features/Comms.cs` line 85), `MotherFields` (86), `EnemyFields` (101) and `StatusFields` (`Dock Control/Features/Comms.cs` line 42).
- **AMS** (`Shared/AmsProtocol.cs`):
  - The header is `<KIND>|<seq>` with **no version field**; the channel tag `AMS_V1` (line 26) carries the version.
  - Encoders:
    - `EncodeReg` (line 413) plus `EncodeRegCut` (425, indexes 25–33)
    - `EncodeLim` (431)
    - `EncodeJob` (475) plus `EncodeJobTail` (437, from index 31)
    - `EncodeShaft` (446), `EncodeResult` (452), `EncodeEnd` (458), `EncodeHover` (465)
    - `EncodeAck` (490), `EncodeStat` (495), `EncodeDockReq` (505), `EncodeBind` (510), `EncodeDockBcn` (515)
    - `FmtObb` (530, 9 fields with a leading `|`)
    - `EncodeCmd` (553)
  - Numbers use `FmtD` = `ToString("0.###")` (line 46), so more than 3 decimals are rounded.
  - `TryParseDouble`, `TryParseLong` and `TryParseInt` (lines 51–70) reject empty text.
  - `TryVec` (108) fails on a short array or a non-number.
  - `TryParseObb` (538):
    - It fails on fewer than 9 fields, a non-number, `|f|² < 0.25`, `|u|² < 0.25` or `h.X <= 0.1`, and then leaves the defaults Forward / Up / Zero.
    - Otherwise it normalizes `f` and `u`.
  - `SanitizeName` (173): empty → `"Miner"`; `|`, `\n` and `\r` → space; trimmed; cut to 24 characters; blank after trimming → `"Miner"`.
  - `OreName` / `OreIndex` (75, 93) share the bit order in line 72.
  - Receivers (proven), with their minimums and the optional tails:
    - AMSW `Features/Comms.cs`: JOB 13, 19, OBB at 19, 31, 48, 50 (lines 254–353); SHF 10 (366); END 4 (430); HVR 9, 10, 22 (447–467); DBCN 16, 22, OBB at 22 (491–534); RCL/SKP/STP 3 (553–578); BND 5 (114); LIM 4 (`NeighborStagger.cs` line 23).
    - AMSM `Features/DockBeacon.cs`: REG 10, 15, 16, 17, 19, 25, 34 (69–124); ACK 5, 6, 7 (154–164); STAT 10, 17, 18, 19, 20, 21, 22, 23 (182–250); SRES 10, 11 (283–296); DREQ 4, 5, 6 (313–322).
  - The encoder comments say older receivers ignore trailing fields and treat a missing tail as 0 or unknown.

## Constraints

- **Deployed output unchanged (D-13):** the diff touches only `tests/`, `.github/workflows/` and `docs/team/logic-tests/`. Don't touch any script folder, `Shared/`, any `*.csproj` or `*.mdk.ini` outside `tests/`, `GridSystems.sln`, the root `README.md`, `.gitignore`, `AGENTS.md`, `nuget.config` or any root `Directory.Build.*`.
- **No game files** in git or artifacts (D-27). Artifacts stay `TestResults` only.
- **D-12:** for Combat Drone, Dock Pilot and Dock Control, test only `FleetMsg`, `DockMsg` and `EscMsg`. Don't compile or call those scripts' `Program` code. Build messages in the test with `DockMsg` following the documented layouts, and read them back with `FleetMsg.Is` and `DockMsg.D` / `L` / `V`. The receivers' minimum field counts may appear as test constants with a source citation. No slot, hull-box, lane, approach or escort logic.
- **Linking:** link, never copy.
  - `Shared/EscortProtocol.cs` goes into `GridSystems.LogicTests`. The guard's minimum linked-file count goes up accordingly.
  - `Shared/DockProtocol.cs`, `Shared/FleetMsg.cs` and `Shared/EscortProtocol.cs` go into `GridSystems.GameTests`.
  - Check for type-name clashes with files already linked there (`ScriptIni.cs`).
- **AMS tests** go in `tests/AMSW.LogicTests/AmsProtocolFormatTests.cs`, a nested class in `partial class Program` with D-26 wrappers, using `ProgramFixture`. Add `tests/AMSM.LogicTests/AmsReaderFormatTests.cs` only if an AMSM reader check is needed.
- **Culture:** every new test class carries the invariant-culture attribute (D-40). No `de-DE` cases are needed in this phase. If one is added, it's a documented test-time note per D-36, not a bug.
- Synthetic data only. No personal names, usernames or machine names in files or commits. Small commits prefixed `test:`, `ci:` and `docs:`.

## Acceptance criteria

- [ ] The branch and PR follow D-41 (base `cursor/logic-tests-05-65bc`, or the lowest unmerged base).
- [ ] **Deployed output unchanged:** `git diff --stat <base>...<branch>` lists only files under `tests/`, `.github/workflows/` and `docs/team/logic-tests/`. None of them is compiled into any script (D-13, proof (a)). The tester confirms this from the diff list.
- [ ] No `.dll`, `.exe` or `.pdb` in the diff. No copied script sources under `tests/` (content-hash check). `upload-artifact` paths are still only `TestResults`.
- [ ] **`FleetMsg`** (`GridSystems.LogicTests`, extend `FleetMsgTests.cs`):
  - `Head` for every DockMsg and EscMsg kind starts `<KIND>|1|<seq>`.
  - `Is` rejects, one case each: fewer than 3 parts, fewer than `min`, wrong kind, versions `"0"`, `"2"`, `"01"` and empty.
  - `Is` accepts exactly at `min`.
  - `Seq` returns the value, 0 for missing, 0 for non-integer, and handles a negative value as today.
- [ ] **`EscMsg`** (`GridSystems.LogicTests`): the kinds are the four documented strings, and the field-count constants are 15, 17 and 10.
- [ ] **`DockMsg`** (`GridSystems.GameTests`):
  - For each kind (DREQ, DGNT, DBCN, DSTA, DREL, DPHB), build a message with distinct values in every documented field. Split it, assert the field count equals the documented layout, `FleetMsg.Is` accepts it at the receiver's minimum, and each field reads back the same value with `D` / `L` / `V` / the raw string. Doubles round-trip exactly (`"R"`), including negatives, very large and very small values.
  - Each message cut to one field below the receiver's minimum is rejected by `Is`. The same message with version `2` is rejected.
  - `Add(string)` turns `|` into `/` and `null` into empty.
  - `D` and `L` return 0 for an index past the end and for text.
  - `State` covers 0–6, -1 and 7.
  - Calling `Start` a second time discards the first builder's content (pinned as today's behavior).
- [ ] **`EscMsg` built messages** (`GridSystems.GameTests`): ECAL, ESTA, MSTA and EENY built with `DockMsg` to the documented layouts have exactly 4, `StatusFields`, `MotherFields` and `EnemyFields` parts, and read back the same values. One field fewer is rejected by `Is`.
- [ ] **AMS encoders** (`AMSW.LogicTests`):
  - For every encoder listed above, the header is `<KIND>|<seq>` (no version), and the field count is pinned. The full JOB (`EncodeJob` + `EncodeJobTail`) and REG (`EncodeReg` + `EncodeRegCut`) counts must be at least the highest `p.Length` their receivers check.
  - Every field a receiver reads at index *i* is the value the encoder wrote at *i*. Cite the receiver line for each index group in a comment.
  - `FmtD` rounding is pinned (for example `1.23456` → `"1.235"`, `2.0` → `"2"`, `-0.0004` as today).
  - `TryVec` and `TryParseObb` round-trip `FmtObb` output.
  - Each `TryParseObb` rejection case above gives false and the defaults.
  - `SanitizeName` covers all of its cases.
  - `OreName` / `OreIndex` round-trip for indexes 0–9, and unknown values are handled as today.
  - Older-receiver tails: a JOB cut to 13 fields, a REG cut to 10 and a STAT cut to 10 still pass their receiver's minimum.
- [ ] **Phase 05 notes, folded in:**
  - `RemainingEnumTests.AssertEnumOrder` and any other test that relies on `Enum.GetValues` order take expected **(name, value) pairs** and assert each value explicitly, instead of assuming index = value. `Enum.GetValues` sorts by value, so the current check only holds for implicit values.
  - If it's a one-line change, the guard (`GameFreeGuard.cs`) also accepts `Include='...'` (single quotes), with a detector unit test. Otherwise say why in the dev report.
- [ ] **Skips:** only `bug:` skips, plus the existing `test-time only:` skip (D-36). Each new skip is listed in the dev report with expected vs actual.
- [ ] **CI:** on the **final PR head**, the workflow is green. The log shows `GridSystems.LogicTests` (both frameworks), `GridSystems.GameTests`, `AMSW.LogicTests` and `AMSM.LogicTests` with higher passed counts than phase 05. The dev report cites the final-head runs (links and counts).
- [ ] **Local check:** the tester runs the game-free tests and `tests/run-game-tests.ps1` (or the box equivalent) and gets the same counts as CI.
- [ ] No personal names, usernames or machine names in added files or commit messages.

## Not in this phase (Later)

- Behavior of Combat Drone, Dock Pilot and Dock Control: Fibonacci slot assignment, hull box math (`GridGeom`), lane or corridor geometry, `DockAxes`, `CappedLidar` and `CopyStamp`. These wait for the user's in-game test pass (D-12).
- `RepeatIgcSender` / `IgcDedup` transport behavior.
- The `skip_game_dlls` `workflow_dispatch` run and the D-30 "build id unavailable" path. They stay open in `status.md` and need someone with GitHub Actions write access.
- Fixing the phase 03 Custom Data bugs (a candidate separate project for the user).

## Rules to follow

- `universal/` in `Lunatricky/SE-Policies`: [safety-and-privacy.md](https://github.com/Lunatricky/SE-Policies/blob/main/universal/safety-and-privacy.md), [communication.md](https://github.com/Lunatricky/SE-Policies/blob/main/universal/communication.md) (honest reports, never claim unmeasured numbers), [work-style.md](https://github.com/Lunatricky/SE-Policies/blob/main/universal/work-style.md)
- Role: [roles/dev.md](https://github.com/Lunatricky/SE-Policies/blob/main/roles/dev.md)
- Coding: [categories/coding/testing.md](https://github.com/Lunatricky/SE-Policies/blob/main/categories/coding/testing.md), [git.md](https://github.com/Lunatricky/SE-Policies/blob/main/categories/coding/git.md), [definition-of-done.md](https://github.com/Lunatricky/SE-Policies/blob/main/categories/coding/definition-of-done.md)
- Space Engineers: [common-rules.md](https://github.com/Lunatricky/SE-Policies/blob/main/categories/coding/domains/space-engineers/common-rules.md), [knowledge/space-engineers.md](https://github.com/Lunatricky/SE-Policies/blob/main/knowledge/space-engineers.md)
- Project: [projects/grid-systems/logic/amsw.md](https://github.com/Lunatricky/SE-Policies/blob/main/projects/grid-systems/logic/amsw.md), [amsm.md](https://github.com/Lunatricky/SE-Policies/blob/main/projects/grid-systems/logic/amsm.md)
- This project: `docs/team/logic-tests/plan.md` and `decisions.md` (D-10, D-12 to D-14, D-26, D-36, D-38 to D-41)

## Report back

- Dev writes `docs/team/logic-tests/phase-06-dev-report.md` on the same branch and pastes it into the PR description. It covers:
  - what changed and the linked files per project;
  - a message × field-count × receiver-minimum table;
  - exact commands and outputs, and **CI run links on the final head**;
  - every skip with expected vs actual;
  - the phase 05 note results;
  - anything unclear.
  Dev doesn't mark the phase done or fix script code.
- The tester writes `docs/team/logic-tests/phase-06-test-report.md` from `templates/test-report.md`: CI first, then each criterion, then the local run.
- The analyst turns each confirmed `bug:` into a fix proposal for the user. Script fixes go through their own brief with an in-game test, and aren't part of this project.
