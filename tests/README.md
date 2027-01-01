# Offline logic tests

Plain C# tests for script files. Game-free tests live in `tests/GridSystems.LogicTests` and link sources that use no Space Engineers types. Tests that need the real game DLLs live in `tests/GridSystems.GameTests` (`MyIni`, `VRageMath`, `ScriptIni`) and in `tests/AMSW.LogicTests` / `tests/AMSM.LogicTests` (whole-script compiles). Those projects build only when `SE_BIN` points at a folder that holds the game DLLs. They never copy DLLs into git.

## Game-free tests

From the repo root:

```text
dotnet test tests/GridSystems.LogicTests/GridSystems.LogicTests.csproj
```

On Linux, run the `net8.0` target. Plain `dotnet test` exits 1 there because `net48` cannot run without a Windows runtime:

```text
dotnet test tests/GridSystems.LogicTests/GridSystems.LogicTests.csproj -f net8.0
```

CI runs both `net48` and `net8.0` on Windows.

Without `SE_BIN`, `dotnet test` of the game-DLL projects prints `SKIPPED: game DLLs unavailable` and exits 0, so a machine with no game install still gets a green game-free run.

## Game DLL tests

Set `SE_BIN` to the folder that contains `VRage.Game.dll` and `VRage.Math.dll`:

- Game install: `C:\Program Files (x86)\Steam\steamapps\common\SpaceEngineers\Bin64`
- Dedicated Server: `<DedicatedServer install>\DedicatedServer64`
- Another Steam library: `D:\SteamLibrary\steamapps\common\SpaceEngineers\Bin64`

Then run:

```text
dotnet test tests/GridSystems.GameTests/GridSystems.GameTests.csproj -c Release
dotnet test tests/AMSW.LogicTests/AMSW.LogicTests.csproj -c Release
dotnet test tests/AMSM.LogicTests/AMSM.LogicTests.csproj -c Release
```

Or use the helper, which sets `SE_BIN`, prints each referenced DLL `FileVersion`, size in bytes and SHA-256, and runs the three game projects:

```text
powershell -NoProfile -File tests/run-game-tests.ps1
powershell -NoProfile -File tests/run-game-tests.ps1 -SeBin "C:\Program Files (x86)\Steam\steamapps\common\SpaceEngineers\Bin64"
```

If `-SeBin` is omitted, the script uses the `SE_BIN` environment variable, then the default Steam `Bin64` path above.

`SE_BIN` is an MSBuild property and an environment variable. The game DLLs are 64-bit, so these projects target `net48` and x64.

Every test in the four assemblies runs under `CultureInfo.InvariantCulture` and the invariant UI culture (D-36), through an `InvariantCulture` `BeforeAfterTestAttribute` on each test class. Custom Data and `D|` cases that still document culture-variant parsing set `en-US` or `de-DE` inside `WithCulture` and restore the previous culture afterwards. All four assemblies disable xUnit parallelization so a culture change cannot leak into another test.

To find which assembly holds a type, without guessing from file names:

```text
dotnet run --project tests/IdentifyGameTypes/IdentifyGameTypes.csproj -c Release -- <Bin64 or DedicatedServer64 path>
```

## Add a linked source file

Add one explicit compile item to the matching test csproj. Do not copy the file into `tests/`. Paths with spaces must stay quoted in the `Include` attribute:

```xml
<Compile Include="..\..\Shared\FleetMsg.cs" Link="Linked\Shared\FleetMsg.cs" />
```

`tests/GridSystems.LogicTests` links only files that compile without game DLLs. Script types are internal, so public test methods must not take those types as parameters. Pass strings or ints into `[Theory]` data, or loop over `Enum.GetValues` inside a `[Fact]`.

`tests/AMSW.LogicTests` and `tests/AMSM.LogicTests` link the whole compile list of that script, including `Program.cs`. Test classes for those scripts are nested in `partial class Program` in namespace `IngameScript`. Public top-level wrapper facts call the nested tests so xUnit v2 can discover them.
