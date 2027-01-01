# Offline logic tests

Plain C# tests for script files. This is the complete how-to: what runs where, how to run locally, how to add tests, the game-free guard, skip conventions, culture, and the deployed-size report.

Game-free tests live in `tests/GridSystems.LogicTests` and link sources that use no Space Engineers types. Tests that need the real game DLLs live in `tests/GridSystems.GameTests` (`MyIni`, `VRageMath`, `ScriptIni`) and in `tests/AMSW.LogicTests` / `tests/AMSM.LogicTests` (whole-script compiles). Those projects build only when `SE_BIN` points at a folder that holds the game DLLs. They never copy DLLs into git.

## What runs where

| Assembly | Needs `SE_BIN` | Framework | What it covers |
|---|---|---|---|
| `GridSystems.LogicTests` | no | `net48` and `net8.0` | Game-free linked sources, plus the game-free guard |
| `GridSystems.GameTests` | yes | `net48` x64 | `MyIni`, `VRageMath`, `ScriptIni` rule tests |
| `AMSW.LogicTests` | yes | `net48` x64 | Whole AMSW compile against the real game DLLs |
| `AMSM.LogicTests` | yes | `net48` x64 | Whole AMSM compile against the real game DLLs |

CI workflow `.github/workflows/logic-tests.yml` (`logic-tests`) runs on `windows-latest`:

- Job `test`: game-free tests on `net48` and `net8.0`. Artifact `TestResults` holds the TRX files.
- Job `game-tests`: downloads the Dedicated Server DLL subset (or restores the cache), runs the three game-DLL projects, then the informational size report. Artifact `TestResults-game` holds the TRX files. Artifact `TestResults-size` holds only `size-report.csv`.

A full run currently reports 82 / 48 / 97 / 75 tests, with 9 skips (see Skip conventions).

## Run locally

From the repo root.

### Without `SE_BIN` (game-free only)

```text
dotnet test tests/GridSystems.LogicTests/GridSystems.LogicTests.csproj
```

On Linux, run the `net8.0` target. Plain `dotnet test` also builds `net48`, and that target exits 1 when Mono is not installed:

```text
dotnet test tests/GridSystems.LogicTests/GridSystems.LogicTests.csproj -f net8.0
```

Without `SE_BIN`, `dotnet test` of a game-DLL project prints `SKIPPED: game DLLs unavailable (SE_BIN is not set).` and exits 0:

```text
dotnet test tests/GridSystems.GameTests/GridSystems.GameTests.csproj -c Release
dotnet test tests/AMSW.LogicTests/AMSW.LogicTests.csproj -c Release
dotnet test tests/AMSM.LogicTests/AMSM.LogicTests.csproj -c Release
```

A machine with no game install still gets a green game-free run.

### With `SE_BIN`

Set `SE_BIN` to the folder that contains `VRage.Game.dll` and `VRage.Math.dll`:

- Game install: `C:\Program Files (x86)\Steam\steamapps\common\SpaceEngineers\Bin64`
- Dedicated Server: `<DedicatedServer install>\DedicatedServer64`
- Another Steam library: `D:\SteamLibrary\steamapps\common\SpaceEngineers\Bin64`

Then run. These three commands are Windows-only (`net48`):

```text
dotnet test tests/GridSystems.GameTests/GridSystems.GameTests.csproj -c Release
dotnet test tests/AMSW.LogicTests/AMSW.LogicTests.csproj -c Release
dotnet test tests/AMSM.LogicTests/AMSM.LogicTests.csproj -c Release
```

Or use the helper (Windows), which sets `SE_BIN`, prints each referenced DLL `FileVersion`, size in bytes and SHA-256, and runs the three game projects:

```text
powershell -NoProfile -File tests/run-game-tests.ps1
powershell -NoProfile -File tests/run-game-tests.ps1 -SeBin "C:\Program Files (x86)\Steam\steamapps\common\SpaceEngineers\Bin64"
```

If `-SeBin` is omitted, the script uses the `SE_BIN` environment variable, then the default Steam `Bin64` path above.

`SE_BIN` is an MSBuild property and an environment variable. The game DLLs are 64-bit, so these projects target `net48` and x64.

To find which assembly holds a type, without guessing from file names:

```text
dotnet run --project tests/IdentifyGameTypes/IdentifyGameTypes.csproj -c Release -- <Bin64 or DedicatedServer64 path>
```

## Culture (D-36)

Every test in the four assemblies runs under `CultureInfo.InvariantCulture` and the invariant UI culture, because that is the culture the game gives programmable block scripts (D-36). Each assembly applies an `InvariantCulture` `BeforeAfterTestAttribute` on every test class, including the AMSW/AMSM discovery wrappers (D-40).

Custom Data and `D|` cases that still document culture-variant parsing set `en-US` or `de-DE` inside `WithCulture` and restore the previous culture afterwards. All four assemblies disable xUnit parallelization so a culture change cannot leak into another test.

A `de-DE` result that the game cannot reach is skipped with `test-time only:`, not `bug:` (D-36). See `docs/team/logic-tests/decisions.md`.

## The guard

`GameFreeGuard` reads every `<Compile Include>` path in `tests/GridSystems.LogicTests/GridSystems.LogicTests.csproj` that points outside the test project folder, then scans those linked files for a game namespace: `VRageMath`, `VRageRender`, `VRage`, `Sandbox`, `SpaceEngineers`, `Malware`. Comments and string literals are ignored.

The check is the fact `Linked_game_free_files_use_no_game_namespace`. A failure looks like:

```text
Assert.True() Failure
<path-to-linked-file> line <n>: using VRageMath
```

or `line <n>: VRageMath.` for a qualified name.

If the guard fails, the linked file uses a game type. Move that file's tests to a game-DLL project (`GridSystems.GameTests`, or a whole-script project). Do not leave a game namespace in a `GridSystems.LogicTests` link.

## Skip conventions

Tests describe today's behavior (D-10).

- A confirmed script bug gets `Skip = "bug: <what is wrong>"`. That skip is the acceptance test of the later fix: unskip it when the fix lands.
- A behavior the game cannot reach gets `Skip = "test-time only: <why>"` (D-36).
- No other skip reasons.
- Nested AMSW/AMSM tests live in `partial class Program`. xUnit v2 does not discover those nested facts, so each one has a public wrapper (D-26). Put the same `Skip` on the nested fact and on its wrapper.

A full run skips 9 tests. The source has 17 skip attributes (15 `bug:`, 2 `test-time only:`) because each nested AMSW/AMSM skip is written twice.

| Test | Reason | Status item |
|---|---|---|
| `GridSystems.GameTests.ScriptIniRuleTests.R3_ForeignByteForByte` | `bug: foreign sections rebuilt key by key; comments, blank lines and position lost` | Candidate AMS fix: Custom Data R3, foreign sections rebuilt |
| AMSW `IngameScript.CustomDataDiscoveryTests.R3_ForeignByteForByte` | same | same |
| AMSM `IngameScript.CustomDataDiscoveryTests.R3_ForeignByteForByte` | same | same |
| AMSW `IngameScript.CustomDataDiscoveryTests.R3_EmptyForeignSectionKept` | `bug: empty foreign section dropped because the snapshot is per key` | Candidate AMS fix: Custom Data R3, empty foreign section dropped |
| AMSM `IngameScript.CustomDataDiscoveryTests.R3_EmptyForeignSectionKept` | same | same |
| AMSW `IngameScript.CustomDataDiscoveryTests.R4_BrokenHeaderOnlyText` | `bug: header not treated as own section in MentionsOwnedSection` | Candidate AMS fix: Custom Data R4, header-only broken text |
| AMSM `IngameScript.CustomDataDiscoveryTests.R4_BrokenHeaderOnlyText` | same | same |
| AMSW `IngameScript.AmsProtocolFormatDiscoveryTests.TryParseObb_weak_axes_leave_defaults` | `bug: TryParseObb magnitude rejection leaves parsed f/u/h instead of Forward/Up/Zero` | Candidate AMS fix: `TryParseObb` hover goal |
| AMSM `IngameScript.StorageDiscoveryTests.D_4_9_under_de_DE_is_rejected` | `test-time only: not reachable in game (PB scripts run under InvariantCulture, D-36); D\|4.9 under de-DE parses as 49` | D-36; not part of the AMS fix project |

## Add tests for a new script

D-12: write behavior tests only for scripts that have been proven in game. For Combat Drone, Dock Pilot, Dock Control, and their shared files, write format and version tests only, until the user's in-game pass.

### Game-free code

1. Link the source into `tests/GridSystems.LogicTests/GridSystems.LogicTests.csproj`. Do not copy the file into `tests/`. Paths with spaces must stay quoted:

```xml
<Compile Include="..\..\Shared\FleetMsg.cs" Link="Linked\Shared\FleetMsg.cs" />
```

2. Add tests in `tests/GridSystems.LogicTests`. Script types are internal, so public test methods must not take those types as parameters. Pass strings or ints into `[Theory]` data, or loop over `Enum.GetValues` inside a `[Fact]`.
3. Put `[InvariantCulture]` on the test class.
4. Run the game-free tests and confirm `Linked_game_free_files_use_no_game_namespace` still passes.

### Whole-script compile

Copy the `tests/AMSW.LogicTests` pattern:

- Target `net48`, `PlatformTarget` x64, `LangVersion` 6, ImplicitUsings and Nullable disabled.
- Its own `RootNamespace` (AMSW and AMSM both define `IngameScript.Program`, so they cannot share an assembly).
- `SE_BIN` gating: skip the build and print `SKIPPED: game DLLs unavailable` when `SE_BIN` is empty.
- Reference the game DLLs from `$(SE_BIN)` and copy the runtime dependency list after build.
- `ProgramFixture` creates `Program` with `FormatterServices.GetUninitializedObject` and fills only the fields the path uses.
- Nested tests in `partial class Program` in namespace `IngameScript`, with public top-level wrapper facts (D-26).
- `[InvariantCulture]` on every test class, including wrappers.
- `xunit.runner.json` with assembly and collection parallelization off.
- Pin the same package versions as the existing test projects.

Link every `<Compile>` entry of the script csproj, including `Program.cs` and linked `Shared/` files. Do not copy script sources.

Add the new project to `.github/workflows/logic-tests.yml` in the `game-tests` job, next to the existing `dotnet test` lines, and fail the step if the run prints `No test is available`.

## Add a linked source file

Add one explicit compile item to the matching test csproj. Do not copy the file into `tests/`.

`tests/GridSystems.LogicTests` links only files that compile without game DLLs. After adding a link, run the guard.

`tests/AMSW.LogicTests` and `tests/AMSM.LogicTests` link the whole compile list of that script, including `Program.cs`. Those two projects skip generated `Version.cs` and compile a test-only `GsStamp.cs` (`GS:test`) so `Program.cs` still builds. `GridSystems.LogicTests` and `GridSystems.GameTests` do not compile a script `Program.cs`, so they need no stamp.

## Deployed-size report

Informational only (D-17). The report packs every MDK2 script with the same Release build the game uses, then counts the final deployed `script.cs` against the 100,000-character limit. AMSW, AMSM and Flight Systems are counted after `Shared/strip-deploy-newlines.ps1`. The same run checks D-13 proof (b): SHA-256 of those three deployed files after `// GS:` lines are dropped and the PR #2 `GS:` stamp token is neutralized. That D-13 hash normalizes line endings, so it can `MATCH` even when a Windows checkout still has `\r` in the header. The baseline is hashes only, in `tests/size-baseline.txt`.

Windows counts decide `NEAR` / `OVER`. CI runs on `windows-latest`.

The root `.gitattributes` has `Instructions.readme text eol=lf`, so those files check out with LF on Windows, CI and Linux. MDK2 copies the readme lines into the deployed header as comments. With LF, the Windows counts match a Linux pack and the `chars` values in `tests/size-baseline.txt` (AMSW 98,030, AMSM 95,580, Flight Systems 99,383). Flight Systems and GimbalCockpit have no `Instructions.readme`. There are 22 `Instructions.readme` files.

A Windows working copy that was checked out before that rule can keep CRLF in the readme files after the change arrives. `git status` stays clean, because Git still treats the files as matching the LF blobs. `git checkout` and `git restore` of those paths rewrite nothing, because Git sees no change. A pack from that working copy can still count the old `\r` characters until the readme files are rewritten.

Refresh only the tracked `Instructions.readme` files with the helper. It skips any readme that has staged or unstaged changes, deletes each clean tracked readme, and checks that file out from `HEAD`. It never touches any other path.

```text
powershell -NoProfile -File tests/refresh-readme-eol.ps1
```

Warning: do not run a bare `git checkout` or `git restore` of the readmes, and do not delete them by hand. Those commands either do nothing or discard a local readme edit. Do not reset, stash, or renormalize the rest of the working copy. A fresh clone after the rule needs no extra step.

CI runs the report at the end of the `game-tests` job when `SE_BIN` is set. The job summary gets a Markdown table. The artifact `TestResults-size` holds only `size-report.csv` (names, counts, headroom, statuses, hash results). No deployed script text and no DLLs.

On a PC with the game, from a clean detached worktree (Windows):

```text
powershell -NoProfile -File tests/run-size-report.ps1 -SeBin "C:\Program Files (x86)\Steam\steamapps\common\SpaceEngineers\Bin64"
```

The script writes untracked `<Name>.mdk.local.ini` files that point `binarypath` at `-SeBin` and `output` at a temp folder, sets `APPDATA` to that temp folder, builds each script project, prints the table, then deletes the local ini files. The player's real `%APPDATA%\SpaceEngineers\IngameScripts\local` is not used.

`-MutationCheck` repeats the D-13 hash on a scratch copy of AMSW: one changed character must print `DIFFERENT`, and an added `// GS:` line must print `MATCH`. The deployed file is left unchanged.

`-RawHash` prints the raw SHA-256 of the deployed AMSW, AMSM and Flight Systems `script.cs` files, with no line-ending normalization, plus `chars`, byte length and CR count. The default output stays the same when `-RawHash` is omitted.

When `SE_BIN` is missing the script prints `SKIPPED: deployed-size report needs the game DLLs`.

### Refresh the D-13 baseline

After an intentional change to AMSW, AMSM or Flight Systems:

1. Pack with `tests/run-size-report.ps1 -SeBin <Bin64> -WriteBaseline` from a clean worktree of the new commit.
2. Confirm the printed D-13 column shows the new hashes, and that `tests/size-baseline.txt` still contains only comments plus one `<Name> <sha256> <chars>` line per script.
3. Commit only `tests/size-baseline.txt`. Do not commit deployed `script.cs` files.
