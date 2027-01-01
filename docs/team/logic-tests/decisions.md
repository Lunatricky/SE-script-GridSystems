# Decisions

Project: offline logic tests. Append only. Technical choices made by the analyst under `roles/analyst.md` ("pick, log, and proceed").

## 2027-01-01 — D-01 Project repo: Grid Systems

- Decision: The tests live in `Lunatricky/SE-script-GridSystems`, in `tests/GridSystems.LogicTests/`.
- Why: every script listed in the project (Flight Systems, Combat Systems, AMSM/AMSW, the Shared protocols) is in this repo on `refactor/consolidate-system-scripts`, and linking the source needs the same tree. A separate repo would need submodules or copies.
- Alternatives rejected: a separate `SE-tests-*` repo (source drift, cross-repo CI), tests inside each script folder (MDK projects would try to pack them).

## 2027-01-01 — D-02 Team files in a per-project subfolder

- Decision: Plan, status, decisions, briefs and reports go in `docs/team/logic-tests/`, not directly in `docs/team/`.
- Why: `templates/README.md` puts one `docs/team/status.md` in each project repo, but Combat Drone is active in the same repo (`projects/README.md`), so two projects would fight over one file. A subfolder keeps the template's file names. A policy tweak ("`docs/team/<project>/` when one repo hosts several projects") is proposed to the Infrastructure team.
- Alternatives rejected: sharing one status.md for two projects (breaks "resume in minutes"), keeping the files in SE-Policies (breaks "handoffs through files in the project repo").

## 2027-01-01 — D-03 Base branch and branch per phase

- Decision: Each phase is a new short-lived branch from `refactor/consolidate-system-scripts`, with a PR back into it. The team docs are committed there too.
- Why: `refactor/consolidate-system-scripts` is where all current script work and the open PRs #1 and #2 are based. `main` is an old snapshot (AMSM/AMSW only, last changed 2026-12-23). This follows the branch-per-development rule (`categories/coding/git.md`) without touching `main`.
- Alternatives rejected: branching from `main` (the scripts under test aren't there), one long-lived `feat/logic-tests` branch across phases (long-lived, and hides per-phase review).

## 2027-01-01 — D-04 Test framework: xUnit v2

- Decision: xUnit v2 (`xunit` 2.9.x, `xunit.runner.visualstudio`, `Microsoft.NET.Test.Sdk`), with exact versions pinned in the csproj.
- Why: it runs with plain `dotnet test` on both `net48` and `net8.0`, needs no base classes or setup attributes, and `[Theory]` with `[InlineData]` suits label and round-trip tables. It's the most common choice, so Grok Build agents use it reliably.
- Alternatives rejected: NUnit (fine, but more attributes for no gain here), MSTest (weaker data-driven tests on net48), xUnit v3 (newer runner model, less agent familiarity, and no need for it yet), a custom exe runner like Blueprint Organizer's (no CI integration).

## 2027-01-01 — D-05 Target frameworks net48 and net8.0, LangVersion 6

- Decision: `<TargetFrameworks>net48;net8.0</TargetFrameworks>` with `Microsoft.NETFramework.ReferenceAssemblies`, `LangVersion 6`, `ImplicitUsings` and `Nullable` disabled, and `RootNamespace GridSystems.LogicTests`.
- Why: the game runs scripts on .NET Framework 4.8, and `double.ToString()` / `"R"` and parsing behave differently on .NET Core 3.0+. So `net48` is the target that decides pass or fail, and `net8.0` lets Linux dev agents run the tests. LangVersion 6 makes CI also catch C# 7+ syntax in the linked script files, because CI can't build the MDK projects. Implicit usings need C# 10 and would bring in `System.Threading.Tasks.Task`, which clashes with Flight Systems' `Task` enum. The different RootNamespace keeps PR #2's version-stamp targets (gated on `RootNamespace == IngameScript`) off the test project.
- Alternatives rejected: `net8.0` only (number formatting differs from the game), `net48` only (Linux agents couldn't run the tests), LangVersion `latest` (loses the C# 6 check; fallback only if generated code forces it, logged as a new entry).

## 2027-01-01 — D-06 How tests find the source: explicit linked Compile items

- Decision: The test csproj lists each script file it compiles with `<Compile Include="..\..\<folder>\<file>.cs" Link="Linked\<folder>\<file>.cs" />`. Test files for nested `Program` types (phase 05 onward) go in a `partial class Program` in namespace `IngameScript` inside the test project, and `Program.cs` and the `: MyGridProgram` part are never compiled.
- Why: this is the same mechanism the script csproj files use for `Shared/` (`scripts/settled.md`: explicit `<Compile>` list), so no source is copied or rewritten. Compiling only game-free files keeps game types out. A nested test class can reach the private nested classes (`ShaftPlan`, `VeinPlanner`, `IgcDedup`).
- Alternatives rejected: copying source into the tests (drift), `InternalsVisibleTo` (doesn't reach private nested types), making script types public (changes shipped code), compiling whole script projects against fakes of the game API (huge stand-in surface, brittle).

## 2027-01-01 — D-07 Game DLL strategy: none in phases 01–02, spike real DLLs in phase 03

- Decision: Phases 01–02 test only files with no game types. Phase 03 tries to get the real assemblies on CI by downloading the Space Engineers Dedicated Server anonymously with SteamCMD in the workflow and caching it with `actions/cache`. Only the DLLs that hold `VRageMath` and `MyIni` are referenced, from a path variable (`SE_BIN`). Tests that need them are skipped with a message when `SE_BIN` is missing. The DLLs are never committed.
- Why: `MyIni` parsing and preservation is exactly the behavior to pin, and a hand-written stand-in would test the stand-in, not the game. `Mal.Mdk2.References` needs a local game install, which runners don't have. Committing Keen's DLLs to a public repo isn't acceptable. The Dedicated Server is a free anonymous download, so CI can get it without an account or secret.
- Alternatives rejected: a self-hosted runner on the user's PC (a public repo would let fork PRs run code on that PC, and the PC must be on), committing DLLs (redistribution), a full fake of `MyIni` (not the real behavior), running game-DLL tests only locally (no CI safety net). The last one stays as the fallback if the spike fails, together with a minimal `Vector3D` stand-in for pure math only.

## 2027-01-01 — D-08 CI: GitHub Actions on windows-latest

- Decision: A `.github/workflows/logic-tests.yml` workflow named `logic-tests`, triggered by push (all branches), pull_request and workflow_dispatch, running on `windows-latest` with setup-dotnet 8.0.x. `dotnet test` runs both target frameworks. TRX results are uploaded, with a 10-minute timeout, cancel-in-progress per ref, and read-only permissions.
- Why: Windows runs `net48` natively, and the Dedicated Server from phase 02 is Windows-only. The repo is public, so Actions minutes cost nothing. Pushes on every branch give Grok Build agents feedback before a PR exists.
- Alternatives rejected: `ubuntu-latest` only (can't run `net48` without Mono, and no DS DLLs), a matrix of both OSes (doubles runs for little gain; can be added later), a required status check now (decided in phase 08, once the suite is stable).

## 2027-01-01 — D-09 Test project not in GridSystems.sln yet

- Decision: Leave `tests/GridSystems.LogicTests` out of `GridSystems.sln` in phase 01, and reconsider in phase 08.
- Why: the solution build is the MDK deploy gate (`AGENTS.md`: `dotnet build GridSystems.sln -c Release` deploys scripts), and PR #2 also edits the .sln. Keeping the test project out avoids a merge conflict and any change to the deploy build.
- Alternatives rejected: adding it now (convenient in VS Test Explorer, but conflicts with PR #2 and changes what the deploy build restores).

## 2027-01-01 — D-10 Pin today's behavior, report bugs instead of fixing them

- Decision: Tests describe what the code does now. A test that exposes a real bug is skipped with `bug: <reason>` and reported. The fix goes through its own brief, with a regression test.
- Why: this keeps test phases free of behavior changes (`categories/coding/git.md`: don't mix refactors with behavior changes; `logic-docs.md`: behavior changes update logic files), and the owner of each script decides the fix.
- Alternatives rejected: fixing bugs inside test phases (mixes concerns, and risks in-game regressions without an in-game test).

## 2027-01-01 — D-11 Game DLL trial moves to phase 02, with a local check and a fallback (supersedes D-07's phase number and fallback)

- Decision: The DLL trial is phase 02, ahead of all `MyIni` work. It downloads the Dedicated Server with SteamCMD on CI, caches it, and references `VRage.Math` and the assembly that holds `MyIni` from `SE_BIN`. It also runs the same tests locally against the game's `Bin64`. The rest of D-07 (no committed DLLs, no self-hosted runner, no stand-in `MyIni`) stands. **Fallback if CI can't get the DLLs:** DLL-dependent tests (phases 03, 04, 07) run locally on a PC with the game, with `SE_BIN` set. CI reports them as skipped with the reason, so the skip count is visible. The tester then takes a local run log as the evidence for those phases, and phase 09 is dropped. There is still no stand-in `MyIni`, and a `Vector3D` stand-in is allowed only for pure math outside AMSW, AMSM and Flight Systems.
- Why: the liaison's vision check. `MyIni` lives in the game DLLs, and testing a stand-in would only test the stand-in. Knowing early whether CI can get the DLLs decides how phases 03, 04, 07 and 09 are verified.
- Alternatives rejected: keeping the trial after the game-free phases (`MyIni` work would be planned blind), a stand-in `MyIni` as the fallback (tests the stand-in).

## 2027-01-01 — D-12 No behavior lock-in for scripts that haven't run in game

- Decision: For Combat Drone, Dock Pilot and Dock Control, and their shared files (`FleetMsg`, `DockProtocol`, `EscortProtocol`, `Mini`, `DockAxes`, `CappedLidar`, plus `GridGeom` and `CopyStamp`, which only they use), tests check only message format round trips and version tags (phase 01 for `FleetMsg`, phase 06 for the protocols). Behavior tests (Fibonacci slot assignment, hull box math, lane geometry, `CopyStamp`, `CappedLidar`, `DockAxes`) are recorded as "Later" in plan.md and status.md and wait for the user's in-game test pass.
- Why: those scripts have never run in game and will change. Tests that pin today's behavior would have to be rewritten with every fix, which is cost without safety. Format and version checks stay valid across changes because the protocol is versioned.
- Alternatives rejected: full tests now (churn), no tests at all for them (the message format is the one part other ships depend on).

## 2027-01-01 — D-13 Adding tests never changes AMSW, AMSM or Flight Systems deployed output

- Decision: A hard acceptance criterion in every phase: the deployed `script.cs` of AMSW, AMSM and Flight Systems stays byte-identical. There are two accepted proofs. (a) Scope: the diff touches no file compiled into them (their folders and csproj, `.mdk.ini`, the linked `Shared/AmsProtocol.cs`, `FlightMath.cs`, `RepeatIgcSender.cs` and `SeatHold.cs`, any root `Directory.Build.*`, `GridSystems.sln`). (b) Build comparison: MDK Release builds before and after, with the `GS:<hash>` stamp line from PR #2 normalized (the stamp changes whenever the script's folder or `Shared/` changes, even when the code is identical), and equal SHA-256 hashes of `script.cs`. Proof (b) runs on a PC with the game, or on CI once phase 02/09 provides MDK with the DLLs. Refactors for testability in these three scripts are not planned. Phases 03, 04 and 07 test them as they are (D-14).
- Why: the liaison's vision check. AMSW and Flight Systems sit within about 0.3–0.6 k characters of the 100,000 limit, and all three have passed in-game tests, so even harmless-looking edits are risky. Without normalization, proof (b) would always fail after PR #2 merges.
- Alternatives rejected: allowing small behavior-preserving extractions (they change minified output and size), checking size only (same size doesn't mean same code).

## 2027-01-01 — D-14 Per-script test assemblies compile AMSW and AMSM whole (changes D-06)

- Decision: From phase 03, `tests/AMSW.LogicTests/` and `tests/AMSM.LogicTests/` each compile every source file of that script, including `Program.cs` and its linked Shared files, against the real game DLLs. Test classes are nested in a test-side `partial class Program`. The `Program` instance is created without running its constructor (`FormatterServices.GetUninitializedObject` on `net48`). `Me`, `Storage`, `GridTerminalSystem`, IGC and the settings `me` argument are set through `IMyGridProgram` / fields, using small test doubles. A dynamic-proxy library (NSubstitute) is allowed **only** for game interfaces in these projects. These projects target `net48` only. `GridSystems.LogicTests` stays for game-free and types-only code. D-06's "`Program.cs` is never compiled" now applies only to `GridSystems.LogicTests`.
- Why: the rules the liaison listed (`CopiedStore`, `LoadStorage`, `Listen`/`Bind`, `AcceptOrder`, `ProcessIncomingIgc`, `SyncCustomData`, `NearTarget`) are members of `Program` or its private nested classes and use `Me`, `Storage`, `GridTerminalSystem`, IGC and `Vector3D`. D-13 rules out refactoring them. Compiling the whole script is the only way to test the real code. AMSW and AMSM both define `IngameScript.Program`, so they can't share an assembly. Hand-writing `IMyProgrammableBlock` would mean hundreds of members.
- Alternatives rejected: extraction refactors (violate D-13), reflection-only access without compiling the script (no real types), one assembly for both scripts (duplicate `Program`). Whether `Me` and IGC can be set, and whether a whole AMSW compile links, is checked in phase 02. If not, these phases fall back to parsing-only tests and are re-briefed.

## 2027-01-01 — D-15 New phase order (supersedes the earlier 8-phase table)

- Decision: 01 test project and CI (EnumLabels, plus FleetMsg format and version only). 02 game DLL trial. 03 `MyIni` Custom Data safety. 04 AMSW/AMSM Storage, binding and ID filtering. 05 remaining game-free code plus the guard test. 06 protocol format round trips. 07 honeycomb layouts. 08 Combat Systems intercept (after PR #1). 09 optional deployed-size report (only if 02 works). 10 wrap-up.
- Why: the liaison's vision check. The risky, proven code (Custom Data safety, bindings, Storage) comes first, and unproven scripts are only format-checked.
- Alternatives rejected: the previous order (game-free code first, DLL trial third).

## 2027-01-01 — D-16 Custom Data safety tests target the proven AMS settings code; ScriptIni gets rule-level tests only

- Decision: Phase 03 tests the four `scripts/data.md` rules (keep player values, rewrite only owned sections, leave foreign sections and end content untouched, never rewrite text that fails `TryParse`) on AMSW `WorkerSettings.SyncCustomData` and AMSM `MotherSettings.SyncCustomData`. `Shared/ScriptIni.cs` gets the same four tests with generic section and key names only.
- Why: `ScriptIni.cs` is linked only by Combat Drone, Dock Control, Dock Pilot and Raycast Test, which haven't run in game (D-12). The four rules are policy and won't change when those scripts do, but section names and keys will. AMSW/AMSM are proven and carry player data on real ships.
- Alternatives rejected: `ScriptIni` only (tests the unproven path and skips the proven one), full `ScriptIni` behavior tests (lock in details that will change).

## 2027-01-01 — D-17 Phase 09 size report is informational and depends on phase 02

- Decision: If phase 02 gives CI the DLLs, phase 09 adds a CI job that packs each script with MDK and prints its deployed character count against 100,000. It doesn't fail the build, and it also runs the D-13 proof (b) automatically. If phase 02 falls back, phase 09 is dropped.
- Why: MDK packing needs the game DLLs. A size table per push catches creeping size early for the scripts near the limit.
- Alternatives rejected: a hard size gate now (the limit is already enforced by the build-gate rules, and a flaky DLL setup would block merges).

## 2027-01-01 — D-18 Phase 01 package versions pinned

- Decision: Pin `xunit` 2.9.3, `xunit.runner.visualstudio` 2.8.2, `Microsoft.NET.Test.Sdk` 17.14.2, and `Microsoft.NETFramework.ReferenceAssemblies` 1.0.3.
- Why: The phase 01 brief asks for xUnit v2 on those version lines, with exact pins. Those four releases are the current stable versions inside the brief's ranges (`xunit` 2.9.x, runner 2.8.x, Test.Sdk 17.x). `Microsoft.NETFramework.ReferenceAssemblies` 1.0.3 is the current stable and is marked PrivateAssets all.
- Alternatives rejected: `Microsoft.NET.Test.Sdk` 18.13.0 and `xunit.runner.visualstudio` 4.0.2 (current overall stables, but outside the brief's 17.x and 2.8.x lines).

## 2027-01-01 — D-19 LangVersion 6 compiled with no workaround

- Decision: Keep `<LangVersion>6</LangVersion>` for `tests/GridSystems.LogicTests`. No generated-code exception was needed.
- Why: Restore, build and test succeeded for `net48` and `net8.0` with LangVersion 6. SDK-generated assembly info compiled. Test code stays in C# 6 (no `out var`, no local functions).
- Alternatives rejected: LangVersion `latest` (the brief allows it only if generated code fails under 6).

## 2027-01-01 — D-20 Phase 02 stacks on PR #3

- Decision: Phase 02 branches from `cursor/logic-tests-01-ffc7` (PR #3) and opens its PR against that branch. If PR #3 has been merged into `refactor/consolidate-system-scripts` by the time phase 02 starts, it branches from and targets `refactor/consolidate-system-scripts` instead.
- Why: phase 01 is clean but waits for the user's merge. Stacking lets phase 02 start now on top of the phase 01 test project and workflow without waiting. Targeting the PR #3 branch keeps phase 02's diff to its own changes, so review and the D-13 scope check stay simple.
- Alternatives rejected: waiting for the merge (idle time for no gain), branching from `refactor/consolidate-system-scripts` before PR #3 merges (would duplicate or lack the phase 01 files), pushing phase 02 onto the PR #3 branch (mixes a clean phase with unreviewed work).

## 2027-01-01 — D-21 Game-DLL tests in their own projects, built only when SE_BIN is set

- Decision: Tests that need the game DLLs live in separate projects: `tests/GridSystems.GameTests` for `MyIni`, `VRageMath` and other types-only tests, and `tests/<Script>.LogicTests` for whole-script tests (D-14). These projects target `net48` and x64, reference the DLLs through `$(SE_BIN)` hint paths, and skip their build with a clear message when `SE_BIN` is empty. On CI they run in a step or job that prints `SKIPPED: game DLLs unavailable` when the DLLs couldn't be fetched. `tests/GridSystems.LogicTests` stays game-free, so its job never depends on SteamCMD.
- Why: a compile-time dependency can't be "skipped at runtime" inside the game-free project without breaking its build on machines without the DLLs. Separate projects keep the always-green game-free signal and make the skip visible. The game DLLs are 64-bit, so the test host must be x64.
- Alternatives rejected: conditional compilation inside `GridSystems.LogicTests` (hidden skips, and the project behaves differently per machine), one project for everything (AMSW and AMSM both define `IngameScript.Program`), committing reference stubs of the DLLs (redistribution).

## 2027-01-01 — D-22 Phase 02 action versions off Node 20

- Decision: Pin `actions/checkout@v7`, `actions/setup-dotnet@v6`, `actions/upload-artifact@v7` and `actions/cache@v6`.
- Why: The phase 02 brief asks for the newest major of each action that no longer runs on Node 20. The official releases pages list those majors as current (`checkout` v7.0.1, `setup-dotnet` v6.1.0, `upload-artifact` v7.0.2, `cache` v6.1.0). Each `action.yml` at those tags sets `runs.using: node24`.
- Alternatives rejected: the first Node 24 majors (`checkout@v5`, `setup-dotnet@v5`, `upload-artifact@v6`, `cache@v5`) — they also leave Node 20, but the brief asks for the newest major. `upload-artifact@v5` still runs on Node 20, so a one-major bump would not have been enough.

## 2027-01-01 — D-23 NSubstitute 6.2.0 pinned in AMSW.LogicTests

- Decision: Pin `NSubstitute` 6.2.0, and only in `tests/AMSW.LogicTests/`.
- Why: D-14 allows a dynamic-proxy library only for game interfaces in the per-script projects. 6.2.0 is the current stable on NuGet and targets `netstandard2.0`, so it loads on `net48`.
- Alternatives rejected: a hand-written `IMyProgrammableBlock` (hundreds of members), NSubstitute in `GridSystems.GameTests` (that project needs no substitutes).

## 2027-01-01 — D-24 Game DLL reference set

- Decision: `tests/GridSystems.GameTests` references `VRage.Game.dll` (`MyIni`) and `VRage.Math.dll` (`Vector3D`). `tests/AMSW.LogicTests` references `Sandbox.Common.dll`, `Sandbox.Game.dll`, `VRage.Game.dll`, `VRage.Library.dll` and `VRage.Math.dll`. Both projects copy a short runtime-dependency list from `SE_BIN` after build (`VRage.dll`, `VRage.Network.dll`, `VRage.Input.dll`, `VRage.NativeWrapper.dll`, `VRage.Render.dll`, `HavokWrapper.dll`, `ProtoBuf.Net.Core.dll`, `System.Memory.dll`, `System.ComponentModel.Annotations.dll`, plus AMSW extras `System.Collections.Immutable.dll`, `SpaceEngineers.ObjectBuilders.dll`, `Sandbox.Graphics.dll`, `VRage.UserInterface.dll`). CI caches that same subset under `se-bin`.
- Why: Types were located with `tests/IdentifyGameTypes` (`System.Reflection.Metadata`), not by file name. Removing either GameTests reference failed the compile. Removing any of the five AMSW compile references failed the compile; `SpaceEngineers.Game`, `SpaceEngineers.ObjectBuilders`, `VRage` and `VRage.Input` were not required to compile AMSW. The extra files are assembly references of those DLLs and are copied so the test host can load them.
- Alternatives rejected: referencing every Dedicated Server DLL (larger cache, against "smallest set that compiles"), guessing `MyIni` from a file name.

## 2027-01-01 — D-25 Dedicated Server cache key

- Decision: Cache key `se-ds-dlls-298740-<buildid>`, where `<buildid>` is the public-branch build id from `steamcmd +login anonymous +app_info_update 1 +app_info_print 298740 +quit`. If that id cannot be read, the key is `se-ds-dlls-week-<yyyy>-<iso-week>`. Restore also falls back to that weekly key.
- Why: The brief asks to key on the Dedicated Server build id, with a weekly fallback. The public branch id changes when Keen publishes a new Dedicated Server build, so a new game version does not reuse stale DLLs. The weekly key still lets a run proceed when `app_info_print` fails.
- Alternatives rejected: caching the whole Dedicated Server install (brief allows only the referenced DLL subset), a single unversioned key (stale DLLs after a game update).

## 2027-01-01 — D-26 Public discovery wrappers for nested AMSW tests

- Decision: Keep the nested `Program.CopiedStoreTests` class required by the brief, and add a public top-level `CopiedStoreDiscoveryTests` class whose facts call those nested methods.
- Why: AMSW `Program` is internal. xUnit v2 does not discover a public nested class inside an internal outer class, so the first CI run compiled AMSW and then reported `No test is available`. Making `Program` public would need a script change, which D-13 forbids. The wrapper keeps the nested tests and lets `dotnet test` run them.
- Alternatives rejected: xUnit v3 (D-04 pins v2), changing `Program` to public (D-13), reflection-only tests with no nested class (the brief requires the nested class).

## 2027-01-01 — D-27 Game DLLs in the GitHub Actions cache are acceptable

- Decision: CI keeps the referenced Dedicated Server DLL subset in the GitHub Actions cache (D-24, D-25) and uses it for the game tests.
- Why: the Dedicated Server is a free, anonymous Steam download (app 298740), so no account or secret is involved. The Actions cache isn't publicly downloadable. Nothing from the game is committed, and nothing is uploaded as an artifact (artifacts hold `TestResults` only). The workflow runs with `permissions: contents: read`. The tester verified all of this in `phase-02-test-report.md`. The user was informed and can reverse this at any time. The fallback is the one in D-11: game tests run locally only, through `tests/run-game-tests.ps1`, and CI shows them as skipped.
- Alternatives rejected: local-only game tests now (loses the CI safety net for phases 03, 04 and 07), committing the DLLs (redistribution), a self-hosted runner (D-07).

## 2027-01-01 — D-28 Phase 03 stacks on PR #4

- Decision: Phase 03 branches from `cursor/logic-tests-02-ce8c` (PR #4) and opens its PR against it. If PRs have merged by the time phase 03 starts, it branches from and targets the lowest base that is still unmerged: `cursor/logic-tests-02-ce8c` while PR #4 is open (even if PR #3 has merged), or `refactor/consolidate-system-scripts` once PR #4 has merged.
- Why: phases 01 and 02 are clean but wait for the user's merges (#3 first, then #4). Stacking lets phase 03 start now on top of the game-test projects and workflow, and keeps its diff to its own changes for the D-13 scope check. This is the same pattern as D-20.
- Alternatives rejected: waiting for the merges (idle time), branching from `refactor/consolidate-system-scripts` before #3 and #4 merge (phase 03 would lack the phase 01–02 files), adding phase 03 commits to PR #4 (mixes a clean phase with unreviewed work).

## 2027-01-01 — D-29 AMSM.LogicTests and NSubstitute 6.2.0 (extends D-23)

- Decision: Add `tests/AMSM.LogicTests/` as a copy of the `tests/AMSW.LogicTests` pattern: `net48`, x64, LangVersion 6, ImplicitUsings and Nullable disabled, RootNamespace `AMSM.LogicTests`, `SE_BIN` gating, and the same compile references and runtime copies as AMSW. Pin `NSubstitute` 6.2.0 in that project as well. Link every `<Compile>` entry of `AMSM/AMSM.csproj` (20 files, including the linked Shared files). Do not copy script sources.
- Why: AMSW and AMSM both define `IngameScript.Program`, so they need separate assemblies (D-14). Phase 03 tests `MotherSettings.SyncCustomData` and `Store` against the real `MyIni`. NSubstitute is required for `IMyProgrammableBlock`. AMSM also needs `SpaceEngineers.Game.dll`: `IdentifyGameTypes` found `IMyBroadcastController` and `IMySoundBlock` there, and the compile failed without that reference. CI copies `SpaceEngineers.Game.dll` into the cached `se-bin` subset with the other referenced DLLs. If a restored cache is missing any needed DLL, the workflow downloads the subset again instead of compiling against an incomplete folder.
- Alternatives rejected: one assembly for both scripts (duplicate `Program`), copying AMSM sources into `tests/` (drift), a hand-written `IMyProgrammableBlock` (hundreds of members), compiling AMSM with only the AMSW DLL set (missing Space Engineers game interfaces).

## 2027-01-01 — D-30 Dedicated Server cache uses the build id only (supersedes D-25's weekly fallback)

- Decision: Cache key is `se-ds-dlls-298740-<buildid>-n19`, where `n19` is the current 19-DLL subset (the phase 02 set plus `SpaceEngineers.Game.dll`). Remove the weekly key and the weekly `restore-keys` fallback. If the public-branch build id cannot be read, do not restore or save a cache: download the Dedicated Server DLLs fresh and print `WARNING: build id unavailable, cache not used`. If a restored cache is missing any needed DLL, download the subset again.
- Why: D-25's weekly fallback could restore a stale DLL set after a Dedicated Server update within the same ISO week, and `FileVersion` cannot tell two DLL sets apart. A fresh download is slower on that rare path and keeps the tests on the current public build. GitHub cache entries are immutable per key, so the phase 02 key `se-ds-dlls-298740-<buildid>` cannot be overwritten with the extra AMSM DLL; the `-n19` suffix starts a new cache for the larger subset.
- Alternatives rejected: keeping the weekly fallback (stale DLLs), failing the job when the build id cannot be read (the game-free job must stay independent, and a download can still succeed).

## 2027-01-01 — D-31 Phase 04 stacks on PR #5

- Decision: Phase 04 branches from `cursor/logic-tests-03-d86b` (PR #5) and opens its PR against it. If PRs have merged by the time phase 04 starts, it branches from and targets the lowest base that is still unmerged: `cursor/logic-tests-03-d86b` while PR #5 is open, or `refactor/consolidate-system-scripts` once PR #5 has merged.
- Why: phases 01–03 are clean but wait for the user's merges (#3, then #4, then #5). Stacking lets phase 04 reuse the phase 03 per-script assemblies now, and keeps its diff to its own changes for the D-13 scope check. Same pattern as D-20 and D-28.
- Alternatives rejected: waiting for the merges (idle time), branching from `refactor/consolidate-system-scripts` before #3–#5 merge (phase 04 would lack `tests/AMSM.LogicTests` and the game job), adding phase 04 commits to PR #5 (mixes a clean phase with unreviewed work).

## 2027-01-01 — D-32 Phase 04 Program fixture fills only the fields each path uses

- Decision: Create AMSW and AMSM `Program` with `FormatterServices.GetUninitializedObject`. A per-project `ProgramFixture` sets `Me`, `Storage`, `GridTerminalSystem` and IGC through `IMyGridProgram`, constructs the nested settings/blocks/plan objects, and writes readonly fields by reflection. `MyIGCMessage` is built with the game constructor `(object data, string tag, long source)`. Broadcast and unicast listeners are NSubstitute doubles of `IMyBroadcastListener` / `IMyUnicastListener`.
- Why: the constructor and field initializers do not run (D-14). Readonly fields such as `_cfg`, `_blocks`, `_plan` and `_veins` cannot be assigned from test code. `IdentifyGameTypes` confirmed the IGC types live in `Sandbox.Common.dll`. Wiring only the fields a path reads keeps `Save`, `Listen`, `TryMine` and `ProcessIncomingIgc` runnable without the constructor.
- Alternatives rejected: running the real constructor (needs a full grid scan), making script fields non-readonly (D-13), hand-written game-interface fakes (D-14).

## 2027-01-01 — D-33 Culture tests run with assembly parallelization disabled

- Decision: Add `xunit.runner.json` to `GridSystems.GameTests`, `AMSW.LogicTests` and `AMSM.LogicTests` with `parallelizeAssembly` and `parallelizeTestCollections` false. Add one test per assembly that sets `de-DE` inside `WithCulture` and checks the culture is restored afterwards.
- Why: phase 03 culture tests change `CultureInfo.CurrentCulture` on the test thread. xUnit runs collections in parallel by default, so another test in the same assembly could observe `de-DE`. Disabling parallelization for these three assemblies is the small fix the phase 03 tester asked for.
- Alternatives rejected: a single shared collection across unrelated test classes (more attributes, same effect), leaving parallelization on (culture leak risk).

## 2027-01-01 — D-34 Cache key suffix comes from `tests/se-dll-subset.txt`

- Decision: Keep the needed Dedicated Server DLL names in `tests/se-dll-subset.txt`. The workflow reads that file for the cache completeness check, the download copy list, and the `-nNN` cache-key suffix (`NN` is the line count).
- Why: GitHub cache keys are immutable, so an incomplete entry cannot be re-saved under the same key. Deriving `NN` from the one list means a DLL-list change always starts a new cache key. The current list still has 19 names, so the key stays `...-n19`.
- Alternatives rejected: leaving the three hardcoded lists and the `-n19` literal (a list change could reuse a stale key), a separate cache-bust counter (easy to forget).

## 2027-01-01 — D-35 RaiseStuckAlarm field order is pinned by reading; TryMine resume is tested

- Decision: Pin the AMSW `X|` load/save round trip, `StkWhy()` and copy skip with tests. Do not call `RaiseStuckAlarm` in this phase: it needs controller velocity, `SetState`, flight stop, antenna pulse, `Save` and `SendStatus`. Record the 9-field order from `AMSW/Features/StuckAlarm.cs` lines 73–76 in the dev report. Test AMSM resume through `TryMine` after filling the separation lists that field initializers would have created.
- Why: the brief allows pinning by reading when a path needs more than modest wiring. `TryMine` itself was reachable once `_blkX` / `_blkY` / `_blkW` / `_blkOwner` were set, so the 5,000 m mother-position check is tested rather than left to reading.
- Alternatives rejected: constructing a full flight/sensor double just to call `RaiseStuckAlarm` (not modest), leaving `TryMine` untested (the brief prefers testing it when wiring is reasonable).

## 2027-01-01 — D-36 Tests of script code run under InvariantCulture by default, as in the game

- Decision: Tests that run real script code use `CultureInfo.InvariantCulture` (and the invariant UI culture) by default, because that is the culture the game gives programmable block scripts. Culture-variant cases (`de-DE` and similar) stay only as documented test-time notes. They don't count as script bugs unless the script itself changes the culture. The AMSM `D|4.9` under `de-DE` case (loads as 49; `AMSM/Program.cs` lines 69–73 call `TryParseDouble`, `Shared/AmsProtocol.cs` lines 51–56, `double.TryParse` with no culture) is reclassified from `bug:` to "not reachable in game (invariant PB culture), test-time only". Phase 05 changes its skip reason. It is **not** part of the candidate Custom Data fix project.
- Why: the tester read the game DLLs' IL (`phase-04-test-report.md`, "Script culture research"). The client and Dedicated Server `Sandbox.Game.dll` give the same IL:
  1. `Sandbox.MyInitializer.InvokeBeforeRun` → `InitExceptionHandling` sets the main thread's `CurrentCulture` and `CurrentUICulture` to `InvariantCulture`. That thread becomes `MySandboxGame`'s update thread, where scripts run.
  2. The `MyProgrammableBlock` static constructor captures the current culture into `m_safeCulture` / `m_safeUICulture`.
  3. `RunSandboxedProgramActionCore` sets that captured culture around every script run (constructor, `Save` and `Main`) and restores the previous one in `finally`.
  4. Nothing else in the game assemblies sets a culture other than invariant.
  So the `de-DE` result appears only at test time. Caveat: the culture is captured the first time a programmable block loads, so a plugin that changed the main thread's culture before that could change it. Nothing in the game does this, and it hasn't been checked in game. The report has a tiny PB script that would settle it (an optional item for the user in `status.md`).
- Alternatives rejected: keeping `de-DE` failures as script bugs (they can't happen in the game as shipped), dropping the culture-variant tests entirely (they still document the script's reliance on the invariant culture), forcing culture-explicit parsing in the scripts (script change, outside this project and D-13).

## 2027-01-01 — D-37 Phase 05 stacks on PR #6

- Decision: Phase 05 branches from `cursor/logic-tests-04-ebdf` (PR #6) and opens its PR against it. If PRs have merged by the time phase 05 starts, it branches from and targets the lowest base that is still unmerged: `cursor/logic-tests-04-ebdf` while PR #6 is open, or `refactor/consolidate-system-scripts` once PR #6 has merged.
- Why: phases 01–04 are clean but wait for the user's merges (#3, #4, #5, then #6). Stacking lets phase 05 fold in the phase 04 fixture fixes now, and keeps its diff to its own changes for the D-13 scope check. Same pattern as D-20, D-28 and D-31.
- Alternatives rejected: waiting for the merges (idle time), branching from `refactor/consolidate-system-scripts` before #3–#6 merge (phase 05 would lack the fixtures it fixes), adding phase 05 commits to PR #6 (mixes a clean phase with unreviewed work).

## 2027-01-01 — D-38 RaiseStuckAlarm field order is tested (supersedes D-35's pinned-by-reading for that record)

- Decision: Call AMSW `RaiseStuckAlarm` with one `IMyShipController` substitute and pin the 9-field `_stkRec` order with a test. Also test that `HandleCommand("reset")` clears `_stkRec`, and that `BeginJob` clears it only when the target changes. D-35's "pinned by reading" remains only for constructor order `LoadStorage` then `Listen`.
- Why: the phase 04 tester showed these paths run with the existing fixture plus one controller substitute. A test replaces the reading.
- Alternatives rejected: leaving the field order as a comment in the report (the brief asks for the test), constructing a full flight and sensor double (the substitute is enough).

## 2027-01-01 — D-39 Cache key includes a hash of `tests/se-dll-subset.txt` (extends D-34)

- Decision: The Dedicated Server cache key is `se-ds-dlls-298740-<buildid>-n<NN>-<hash>`, where `<NN>` is the subset line count and `<hash>` is the first 8 hex digits of the SHA-256 of the subset file after CRLF/CR is normalized to LF.
- Why: D-34's `-nNN` suffix changes when a DLL is added or removed, but renaming one DLL keeps the same count. A short content hash starts a new cache on a rename as well.
- Alternatives rejected: leaving the count-only suffix (a rename reuses a stale key), hashing the raw file without newline normalization (Windows and Linux checkouts could disagree).

## 2027-01-01 — D-40 Invariant culture is applied with BeforeAfterTestAttribute

- Decision: Each of the four test assemblies has an `InvariantCulture` attribute derived from `BeforeAfterTestAttribute`. It is applied to every test class, including the AMSW/AMSM discovery wrappers. `GridSystems.LogicTests` also disables xUnit parallelization.
- Why: D-36 requires every test to run under the invariant culture unless it uses `WithCulture`. One attribute per assembly is the mechanism the brief names. Parallelization stays off so a `WithCulture` change cannot leak (D-33).
- Alternatives rejected: setting the culture only in fixtures (tests that skip the fixture would miss it), a single process-wide setter at assembly load (a `WithCulture` restore would not put the next test back on invariant by itself).

## 2027-01-01 — D-41 Phase 06 stacks on PR #7

- Decision: Phase 06 branches from `cursor/logic-tests-05-65bc` (PR #7) and opens its PR against it. If PRs have merged by the time phase 06 starts, it branches from and targets the lowest base that is still unmerged: `cursor/logic-tests-05-65bc` while PR #7 is open, or `refactor/consolidate-system-scripts` once PR #7 has merged.
- Why: phases 01–05 are clean but wait for the user's merges (#3 to #7, in order). Stacking lets phase 06 use the phase 05 guard and invariant-culture setup now, and keeps its diff to its own changes for the D-13 scope check. Same pattern as D-20, D-28, D-31 and D-37.
- Alternatives rejected: waiting for the merges (idle time), branching from `refactor/consolidate-system-scripts` before #3–#7 merge (phase 06 would lack the guard and culture setup), adding phase 06 commits to PR #7 (mixes a clean phase with unreviewed work).

## 2027-01-01 — D-42 Phase 07 stacks on PR #8

- Decision: Phase 07 branches from `cursor/logic-tests-06-896f` (PR #8) and opens its PR against it. If PRs have merged by the time phase 07 starts, it branches from and targets the lowest base that is still unmerged: `cursor/logic-tests-06-896f` while PR #8 is open, or `refactor/consolidate-system-scripts` once PR #8 has merged.
- Why: phases 01–06 are clean but wait for the user's merges (#3 to #8, in order). Stacking lets phase 07 reuse the AMSW/AMSM test assemblies and phase 06 format tests now, and keeps its diff to its own changes for the D-13 scope check. Same pattern as D-20, D-28, D-31, D-37 and D-41.
- Alternatives rejected: waiting for the merges (idle time), branching from `refactor/consolidate-system-scripts` before #3–#8 merge (phase 07 would lack the fixtures and format tests it extends), adding phase 07 commits to PR #8 (mixes a clean phase with unreviewed work).

## 2027-01-01 — D-43 Phase 08 deferred until PR #1 lands; phase 09 next, then phase 10

- Decision: Phase 08 (Combat Systems intercept math) is deferred until PR #1 is merged. Phase 09 (deployed-size report) goes next, then phase 10 (wrap-up). If PR #1 is still open at wrap-up, phase 10 records phase 08 as the project's one remaining phase, with how to resume it: brief it from the plan's phase 08 row on top of the merged PR #1, and stack it on the lowest unmerged base at that time.
- Why: phase 08 tests `PredictIntercept` from PR #1's Combat Systems code (D-15). PR #1 is untested in game and unmerged, and merging it is the user's call. Testing unmerged, untested code would pin behavior that may still change. Phases 09 and 10 don't depend on PR #1.
- Alternatives rejected: briefing phase 08 against PR #1's branch now (pins unproven code and stacks the test project on an unmerged feature PR), waiting for PR #1 before phases 09–10 (idle time with no benefit).

## 2027-01-01 — D-44 Phase 09 stacks on PR #9

- Decision: Phase 09 branches from `cursor/logic-tests-07-e552` (PR #9) and opens its PR against it. If PRs have merged by the time phase 09 starts, it branches from and targets the lowest base that is still unmerged: `cursor/logic-tests-07-e552` while PR #9 is open, or `refactor/consolidate-system-scripts` once PR #9 has merged.
- Why: phases 01–07 are clean but wait for the user's merges (#3 to #9, in order). Stacking lets phase 09 extend the game job and the phase 07 Storage tests now, and keeps its diff to its own changes for the D-13 scope check. Same pattern as D-20, D-28, D-31, D-37, D-41 and D-42.
- Alternatives rejected: waiting for the merges (idle time), branching from `refactor/consolidate-system-scripts` before #3–#9 merge (phase 09 would lack the game job and DLL cache), adding phase 09 commits to PR #9 (mixes a clean phase with unreviewed work).

## 2027-01-01 — D-45 MDK2 packs on windows-latest with the cached 19-DLL subset

- Decision: Phase 09 runs the deployed-size report on CI. `windows-latest` packs all 24 script projects with MDK2 against the cached `tests/se-dll-subset.txt` folder (`SE_BIN`). Untracked `<Name>.mdk.local.ini` files set `binarypath` to `SE_BIN` and `output` to a temp folder, and `APPDATA` is pointed at that same temp tree. The 19-DLL subset is enough to pack; `Mal.Mdk2.References` also names `VRage.Audio`, `VRage.Render11` and `VRage.Scripting`, which produced MSB3245 warnings locally and did not change the AMSW packed hash. The local fallback `tests/run-size-report.ps1` is still provided for the tester.
- Why: the phase 09 brief asks Dev to find out whether MDK2 can pack on `windows-latest` with the cached DLLs, and to log that outcome. CI runs 53106678964 and 53106665972 packed every script, printed the size table, and showed D-13 `MATCH` for AMSW, AMSM and Flight Systems.
- Alternatives rejected: adding the three extra DLLs to the subset now (packing already succeeded, and a subset change would start a new cache key), skipping CI packing and using only the local script (CI packing works).

## 2027-01-01 — D-46 Phase 10 stacks on PR #10

- Decision: Phase 10 (wrap-up) branches from `cursor/logic-tests-09-9037` (PR #10) and opens its PR against it. If PRs have merged by the time phase 10 starts, it branches from and targets the lowest base that is still unmerged: `cursor/logic-tests-09-9037` while PR #10 is open, or `refactor/consolidate-system-scripts` once PR #10 has merged.
- Why: phases 01–07 and 09 are clean but wait for the user's merges (#3 to #10, in order). Phase 10 documents the size report and may add a line-ending rule that the phase 09 report proves, so it needs phase 09's files. Same pattern as D-20, D-28, D-31, D-37, D-41, D-42 and D-44.
- Alternatives rejected: waiting for the merges (idle time), branching from `refactor/consolidate-system-scripts` before #3–#10 merge (the README and size script it documents would be missing), adding phase 10 commits to PR #10 (mixes a clean phase with unreviewed work).

## 2027-01-01 — D-47 LF checkout for Instructions.readme

- Decision: Keep `Instructions.readme text eol=lf` in the root `.gitattributes`. Fresh checkouts get LF readmes, so MDK2 deployed headers no longer pick up `\r` on Windows. `tests/run-size-report.ps1` gains an optional `-RawHash` switch that prints the raw SHA-256 of the deployed AMSW, AMSM and Flight Systems `script.cs` files; the default output is unchanged.
- Why: the phase 10 brief keeps the rule only if the Windows deployed output of those three scripts is byte-identical to the LF baseline. On `windows-latest` before the rule (CI 53113050016) the raw hashes were AMSW `abfe7a11e6d23dabe9e66f4a7a5ffc4af299b66530843a7523713c2b517ed895` (97,998 chars, 3 CR), AMSM `53ee57ff07c200b54124468102b4ffd791c5c58037868561d87e483112dbf238` (95,570 chars, 26 CR) and Flight Systems `4a013a55351259105785303ccbf5a174cb1009701484ea51c1aec779a1dc6d21` (99,347 chars, 0 CR). After the rule (CI 53114239572 and 53114232787) the raw hashes equal `tests/size-baseline.txt`: AMSW `387a9c019f63c13e8a74f9d835caf5876a8a443ee670c436e41e276054cdaafe` (97,995), AMSM `c7baf5ff8e6c64900b64432344070b4bf6bebf6b45447ab0852acc4fd553d128` (95,544), Flight Systems unchanged. D-13 stayed `MATCH`. `git add --renormalize .` staged nothing. The 24-script Windows counts dropped only by the removed `\r` (readme line count). There are 22 `Instructions.readme` files, not 23; Flight Systems and GimbalCockpit have none.
- Working copies: a `windows-latest` clone with `core.autocrlf=true` at `23673cc`, then checkout of `463b5a2`, left `git status` clean. The AMSW readme on disk stayed CRLF (158 bytes, 3 CR) because Git did not rewrite the unchanged blob. `git checkout -- ":(glob)**/Instructions.readme"` rewrites 0 clean CRLF readmes, and a checkout of a dirty readme discards the local edit. The one-time refresh is `tests/refresh-readme-eol.ps1`: for each tracked `Instructions.readme`, skip it with a warning if it has staged or unstaged changes; otherwise delete it and check it out from `HEAD`. The script never touches any other path. Do not reset, stash, or renormalize the rest of the tree.
- Alternatives rejected: dropping the rule (the byte-identity proof held), a wider `eol` pattern (the file-name pattern covered every `Instructions.readme`), leaving `-RawHash` off (the brief allows the switch for the raw-hash proof).
