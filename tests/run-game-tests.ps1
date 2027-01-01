# Run the game-DLL test projects against a local Space Engineers Bin64 folder.
# Usage:
#   powershell -NoProfile -File tests/run-game-tests.ps1
#   powershell -NoProfile -File tests/run-game-tests.ps1 -SeBin "C:\Program Files (x86)\Steam\steamapps\common\SpaceEngineers\Bin64"
#   $env:SE_BIN = "<Bin64 path>"; powershell -NoProfile -File tests/run-game-tests.ps1
#
# Default -SeBin is the Steam install path. Override with -SeBin or the SE_BIN environment variable.
# Dedicated Server layout uses DedicatedServer64 instead of Bin64; pass that folder if you use the server files.

param(
    [string]$SeBin = ""
)

$ErrorActionPreference = "Stop"

if ([string]::IsNullOrWhiteSpace($SeBin)) {
    if (-not [string]::IsNullOrWhiteSpace($env:SE_BIN)) {
        $SeBin = $env:SE_BIN
    } else {
        $SeBin = "C:\Program Files (x86)\Steam\steamapps\common\SpaceEngineers\Bin64"
    }
}

if (-not (Test-Path -LiteralPath $SeBin)) {
    Write-Error "SE_BIN path not found: $SeBin"
}

$required = @(
    "VRage.Game.dll",
    "VRage.Math.dll",
    "VRage.Library.dll",
    "Sandbox.Common.dll",
    "Sandbox.Game.dll",
    "SpaceEngineers.Game.dll"
)

foreach ($name in $required) {
    $path = Join-Path $SeBin $name
    if (-not (Test-Path -LiteralPath $path)) {
        Write-Error "Required DLL missing: $path"
    }
}

Write-Host "SE_BIN=$SeBin"
Write-Host "Referenced DLL FileVersion values:"
foreach ($name in $required) {
    $path = Join-Path $SeBin $name
    $item = Get-Item -LiteralPath $path
    $version = [System.Diagnostics.FileVersionInfo]::GetVersionInfo($path).FileVersion
    $hash = (Get-FileHash -LiteralPath $path -Algorithm SHA256).Hash
    Write-Host ("  {0}  FileVersion={1} Size={2} SHA256={3}" -f $name, $version, $item.Length, $hash)
}

$env:SE_BIN = $SeBin
$repoRoot = Split-Path -Parent $PSScriptRoot
if (-not (Test-Path -LiteralPath (Join-Path $repoRoot "tests"))) {
    $repoRoot = $PSScriptRoot
    if ((Split-Path -Leaf $repoRoot) -eq "tests") {
        $repoRoot = Split-Path -Parent $repoRoot
    }
}

$gameTests = Join-Path $repoRoot "tests\GridSystems.GameTests\GridSystems.GameTests.csproj"
$amswTests = Join-Path $repoRoot "tests\AMSW.LogicTests\AMSW.LogicTests.csproj"
$amsmTests = Join-Path $repoRoot "tests\AMSM.LogicTests\AMSM.LogicTests.csproj"

Write-Host "Running GridSystems.GameTests"
dotnet test $gameTests -c Release --nologo
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

Write-Host "Running AMSW.LogicTests"
dotnet test $amswTests -c Release --nologo
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

Write-Host "Running AMSM.LogicTests"
dotnet test $amsmTests -c Release --nologo
exit $LASTEXITCODE
