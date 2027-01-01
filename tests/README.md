# Offline logic tests

Plain C# tests for game-free script files. They link the existing sources; they do not copy them. Game DLLs are not available yet, so these tests compile only files that use no Space Engineers types.

## Run

From the repo root:

```text
dotnet test tests/GridSystems.LogicTests/GridSystems.LogicTests.csproj
```

On Linux, run the `net8.0` target (the `net48` target needs a Windows runtime):

```text
dotnet test tests/GridSystems.LogicTests/GridSystems.LogicTests.csproj -f net8.0
```

CI runs both `net48` and `net8.0` on Windows.

## Add a linked source file

Add one explicit compile item to `tests/GridSystems.LogicTests/GridSystems.LogicTests.csproj`. Do not copy the file into `tests/`. Paths with spaces must stay quoted in the `Include` attribute:

```xml
<Compile Include="..\..\Shared\FleetMsg.cs" Link="Linked\Shared\FleetMsg.cs" />
```

Link only files that compile without game DLLs. Script types are internal, so public test methods must not take those types as parameters. Pass strings or ints into `[Theory]` data, or loop over `Enum.GetValues` inside a `[Fact]`.
