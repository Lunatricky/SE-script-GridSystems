# Deployed-size report and D-13 byte-identity check.
# Informational only: pack failures are reported as FAILED and the script still exits 0
# unless SE_BIN is missing or a required argument is wrong.
#
# Usage:
#   powershell -NoProfile -File tests/run-size-report.ps1 -SeBin "<Bin64 or DedicatedServer64>"
#   powershell -NoProfile -File tests/run-size-report.ps1 -SeBin "<path>" -OutDir size-report-out -MutationCheck
#   powershell -NoProfile -File tests/run-size-report.ps1 -SeBin "<path>" -RawHash
#
# Run from a clean detached worktree. APPDATA is pointed at a temp folder so the
# player's real %APPDATA%\SpaceEngineers\IngameScripts\local is never overwritten.
# Untracked <Name>.mdk.local.ini files are written at run time and deleted afterwards.

param(
    [string]$SeBin = "",
    [string]$OutDir = "",
    [switch]$MutationCheck,
    [switch]$WriteBaseline,
    [switch]$RawHash
)

$ErrorActionPreference = "Stop"

$Limit = 100000
$NearHeadroom = 1000
$D13Scripts = @("AMSW", "AMSM", "Flight Systems")
$ScriptNames = @(
    "AMSM",
    "AMSW",
    "Auto CTC Setup",
    "BB receiver",
    "BB sender",
    "BurstBroadcast",
    "Combat Drone",
    "Combat Systems",
    "Dock Control",
    "Dock Pilot",
    "Flight Systems",
    "GimbalCockpit",
    "IGC Radar Relay",
    "IGCRelay",
    "MissileGuidance",
    "MotherShip",
    "Railgun GAU",
    "Raycast Test",
    "RotorSkid",
    "Sensor Detection",
    "Ship manager",
    "SmartGridAI",
    "TargetControl",
    "Where's Waldo"
)

function Get-RepoRoot {
    $root = Split-Path -Parent $PSScriptRoot
    if (-not (Test-Path -LiteralPath (Join-Path $root "tests"))) {
        $root = $PSScriptRoot
        if ((Split-Path -Leaf $root) -eq "tests") {
            $root = Split-Path -Parent $root
        }
    }
    return $root
}

function Get-SafePathLabel([string]$path) {
    if ([string]::IsNullOrWhiteSpace($path)) { return "" }
    $temp = [IO.Path]::GetTempPath().TrimEnd('\', '/')
    $app = $env:APPDATA
    if (-not [string]::IsNullOrWhiteSpace($temp) -and $path.StartsWith($temp, [StringComparison]::OrdinalIgnoreCase)) {
        return "%TEMP%" + $path.Substring($temp.Length)
    }
    if (-not [string]::IsNullOrWhiteSpace($app) -and $path.StartsWith($app, [StringComparison]::OrdinalIgnoreCase)) {
        return "%APPDATA%" + $path.Substring($app.Length)
    }
    return $path
}

function Get-FirstErrorLine([string]$text) {
    if ([string]::IsNullOrWhiteSpace($text)) { return "build failed" }
    $lines = $text -split "`r`n|`n|`r"
    foreach ($line in $lines) {
        if ($line -match "error [A-Z]+[0-9]+" -or $line -match ": error ") {
            return (Protect-LogLine $line.Trim())
        }
    }
    foreach ($line in $lines) {
        if ($line -match "FAILED" -or $line -match "error") {
            return (Protect-LogLine $line.Trim())
        }
    }
    return (Protect-LogLine $lines[0].Trim())
}

function Protect-LogLine([string]$line) {
    $root = Get-RepoRoot
    if (-not [string]::IsNullOrWhiteSpace($root)) {
        $line = $line.Replace($root, ".")
        $line = $line.Replace($root.Replace('\', '/'), ".")
    }
    return $line
}

function Get-D13NormalizedText([string]$text) {
    # Drop // GS: comment lines, then neutralize the PR #2 stamp token so a later
    # stamp change does not look like a script change. No-op on this base.
    $stamp = [regex]"GS:(?:[0-9a-fA-F]{7,40}\*?|nogit)"
    $text = $stamp.Replace($text, "GS:NORMALIZED")
    $lines = $text -split "`r`n|`n|`r"
    $kept = New-Object System.Collections.Generic.List[string]
    foreach ($line in $lines) {
        if ($line.Trim().StartsWith("// GS:")) { continue }
        [void]$kept.Add($line)
    }
    return [string]::Join("`n", $kept.ToArray())
}

function Get-Sha256Lower([string]$text) {
    $sha = [System.Security.Cryptography.SHA256]::Create()
    try {
        $bytes = [System.Text.Encoding]::UTF8.GetBytes($text)
        $hash = $sha.ComputeHash($bytes)
        return ([System.BitConverter]::ToString($hash)).Replace("-", "").ToLowerInvariant()
    } finally {
        $sha.Dispose()
    }
}

function Get-RawFileSha256Lower([string]$path) {
    $sha = [System.Security.Cryptography.SHA256]::Create()
    try {
        $bytes = [IO.File]::ReadAllBytes($path)
        $hash = $sha.ComputeHash($bytes)
        return ([System.BitConverter]::ToString($hash)).Replace("-", "").ToLowerInvariant()
    } finally {
        $sha.Dispose()
    }
}

function Get-CrCount([string]$path) {
    $bytes = [IO.File]::ReadAllBytes($path)
    $cr = 0
    foreach ($b in $bytes) {
        if ($b -eq 13) { $cr++ }
    }
    return $cr
}

function Read-Baseline([string]$path) {
    $map = @{}
    if (-not (Test-Path -LiteralPath $path)) { return $map }
    foreach ($line in [IO.File]::ReadAllLines($path)) {
        $trim = $line.Trim()
        if ($trim.Length -eq 0 -or $trim.StartsWith("#")) { continue }
        $parts = $trim -split "\s+"
        if ($parts.Length -lt 3) { continue }
        $chars = $parts[$parts.Length - 1]
        $hash = $parts[$parts.Length - 2]
        $name = ($parts[0..($parts.Length - 3)] -join " ")
        $map[$name] = @{ Hash = $hash.ToLowerInvariant(); Chars = $chars }
    }
    return $map
}

function Get-Status([int]$chars) {
    $headroom = $Limit - $chars
    if ($chars -gt $Limit) { return "OVER" }
    if ($headroom -lt $NearHeadroom) { return "NEAR" }
    return "OK"
}

if ([string]::IsNullOrWhiteSpace($SeBin)) {
    if (-not [string]::IsNullOrWhiteSpace($env:SE_BIN)) {
        $SeBin = $env:SE_BIN
    }
}

if ([string]::IsNullOrWhiteSpace($SeBin) -or -not (Test-Path -LiteralPath $SeBin)) {
    Write-Host "SKIPPED: deployed-size report needs the game DLLs"
    if (-not [string]::IsNullOrWhiteSpace($env:GITHUB_STEP_SUMMARY)) {
        Add-Content -LiteralPath $env:GITHUB_STEP_SUMMARY -Value "SKIPPED: deployed-size report needs the game DLLs"
    }
    exit 0
}

$repoRoot = Get-RepoRoot
$baselinePath = Join-Path $repoRoot "tests\size-baseline.txt"
$baseline = Read-Baseline $baselinePath

if ([string]::IsNullOrWhiteSpace($OutDir)) {
    $OutDir = Join-Path $repoRoot "TestResults-size"
}
New-Item -ItemType Directory -Force -Path $OutDir | Out-Null

$prevAppData = $env:APPDATA
$tempRoot = Join-Path ([IO.Path]::GetTempPath()) ("gs-size-" + [guid]::NewGuid().ToString("N"))
$tempAppData = Join-Path $tempRoot "appdata"
$deployRoot = Join-Path $tempAppData "SpaceEngineers\IngameScripts\local"
New-Item -ItemType Directory -Force -Path $deployRoot | Out-Null

$writtenIni = New-Object System.Collections.Generic.List[string]
$backedIni = @{}

Write-Host "Deployed-size report"
Write-Host ("SE_BIN={0}" -f (Get-SafePathLabel $SeBin))
Write-Host "APPDATA=%TEMP%\gs-size-<id>\appdata"
Write-Host "Building 24 script projects with MDK2; test projects are not built."

$rows = New-Object System.Collections.Generic.List[object]
$mdkWorked = $false

try {
    $env:APPDATA = $tempAppData

    foreach ($name in $ScriptNames) {
        $projDir = Join-Path $repoRoot $name
        $csproj = Join-Path $projDir ($name + ".csproj")
        $iniPath = Join-Path $projDir ($name + ".mdk.local.ini")
        if (-not (Test-Path -LiteralPath $csproj)) {
            $rows.Add([pscustomobject]@{
                Script = $name; Chars = ""; Headroom = ""; Status = "FAILED"
                HashCheck = ""; Sha256 = ""; Error = "csproj missing"
            }) | Out-Null
            continue
        }

        if (Test-Path -LiteralPath $iniPath) {
            $backedIni[$iniPath] = [IO.File]::ReadAllText($iniPath)
        }
        $iniBody = "[mdk]`r`nbinarypath=$SeBin`r`noutput=$deployRoot`r`ninteractive=DoNothing`r`n"
        [IO.File]::WriteAllText($iniPath, $iniBody)
        [void]$writtenIni.Add($iniPath)

        $deployed = Join-Path $deployRoot (Join-Path $name "script.cs")
        if (Test-Path -LiteralPath $deployed) {
            Remove-Item -LiteralPath $deployed -Force
        }

        $buildOut = & dotnet build $csproj -c Release --nologo 2>&1 | Out-String
        $buildCode = $LASTEXITCODE

        # Linux agents cannot follow the csproj's $(APPDATA)\... strip path.
        # If MDK packed and the strip target exists, run the same strip script
        # on the real deployed path. A second strip is a no-op.
        $csprojText = [IO.File]::ReadAllText($csproj)
        if ((Test-Path -LiteralPath $deployed) -and $csprojText.Contains("StripDeployedNewlines")) {
            $strip = Join-Path $repoRoot "Shared\strip-deploy-newlines.ps1"
            $stripHost = "powershell"
            if (-not (Get-Command $stripHost -ErrorAction SilentlyContinue)) { $stripHost = "pwsh" }
            & $stripHost -NoProfile -ExecutionPolicy Bypass -File $strip -DeployedScript $deployed | Out-Null
        }

        if (-not (Test-Path -LiteralPath $deployed)) {
            $err = Get-FirstErrorLine $buildOut
            Write-Host ("FAILED {0}: {1}" -f $name, $err)
            $hashCheck = ""
            if ($D13Scripts -contains $name) { $hashCheck = "MISSING" }
            $rows.Add([pscustomobject]@{
                Script = $name; Chars = ""; Headroom = ""; Status = "FAILED"
                HashCheck = $hashCheck; Sha256 = ""; Error = $err
            }) | Out-Null
            continue
        }

        if ($buildCode -ne 0 -and -not (Test-Path -LiteralPath $deployed)) {
            $err = Get-FirstErrorLine $buildOut
            Write-Host ("FAILED {0}: {1}" -f $name, $err)
        }

        $mdkWorked = $true
        $text = [IO.File]::ReadAllText($deployed)
        $chars = $text.Length
        $headroom = $Limit - $chars
        $status = Get-Status $chars
        $hashCheck = ""
        $sha = ""
        if ($D13Scripts -contains $name) {
            $norm = Get-D13NormalizedText $text
            $sha = Get-Sha256Lower $norm
            if (-not $baseline.ContainsKey($name)) {
                $hashCheck = "MISSING"
            } elseif ($baseline[$name].Hash -eq $sha) {
                $hashCheck = "MATCH"
            } else {
                $hashCheck = "DIFFERENT"
            }
        }

        $rows.Add([pscustomobject]@{
            Script = $name; Chars = $chars; Headroom = $headroom; Status = $status
            HashCheck = $hashCheck; Sha256 = $sha; Error = ""
        }) | Out-Null
    }
} finally {
    foreach ($iniPath in $writtenIni) {
        if ($backedIni.ContainsKey($iniPath)) {
            [IO.File]::WriteAllText($iniPath, $backedIni[$iniPath])
        } elseif (Test-Path -LiteralPath $iniPath) {
            Remove-Item -LiteralPath $iniPath -Force
        }
    }
    if ($null -eq $prevAppData) {
        Remove-Item Env:APPDATA -ErrorAction SilentlyContinue
    } else {
        $env:APPDATA = $prevAppData
    }
}

if ($mdkWorked) {
    Write-Host "MDK2 packed at least one script."
} else {
    Write-Host "MDK2 did not pack any script."
}

Write-Host ""
Write-Host ("{0,-20} {1,8} {2,10} {3,-8} {4}" -f "Script", "Chars", "Headroom", "Status", "D-13")
foreach ($row in $rows) {
    $d13 = $row.HashCheck
    Write-Host ("{0,-20} {1,8} {2,10} {3,-8} {4}" -f $row.Script, $row.Chars, $row.Headroom, $row.Status, $d13)
}

$csvPath = Join-Path $OutDir "size-report.csv"
$csv = New-Object System.Collections.Generic.List[string]
[void]$csv.Add("script,chars,headroom,status,hash_check,sha256")
foreach ($row in $rows) {
    $scriptCsv = '"' + ($row.Script -replace '"', '""') + '"'
    [void]$csv.Add(("{0},{1},{2},{3},{4},{5}" -f $scriptCsv, $row.Chars, $row.Headroom, $row.Status, $row.HashCheck, $row.Sha256))
}
[IO.File]::WriteAllLines($csvPath, $csv.ToArray())

$md = New-Object System.Collections.Generic.List[string]
[void]$md.Add("## Deployed-size report")
[void]$md.Add("")
[void]$md.Add("Informational only (D-17). Limit 100000 characters. NEAR means headroom below 1000.")
[void]$md.Add("")
[void]$md.Add("| Script | Chars | Headroom | Status | D-13 |")
[void]$md.Add("| --- | ---: | ---: | --- | --- |")
foreach ($row in $rows) {
    $d13 = $row.HashCheck
    if ([string]::IsNullOrWhiteSpace($d13)) { $d13 = "" }
    [void]$md.Add(("| {0} | {1} | {2} | {3} | {4} |" -f $row.Script, $row.Chars, $row.Headroom, $row.Status, $d13))
}
$failed = @($rows | Where-Object { $_.Status -eq "FAILED" })
if ($failed.Count -gt 0) {
    [void]$md.Add("")
    foreach ($row in $failed) {
        [void]$md.Add(("FAILED {0}: {1}" -f $row.Script, $row.Error))
    }
}
$mdText = [string]::Join("`n", $md.ToArray())
Write-Host ""
Write-Host $mdText

if (-not [string]::IsNullOrWhiteSpace($env:GITHUB_STEP_SUMMARY)) {
    Add-Content -LiteralPath $env:GITHUB_STEP_SUMMARY -Value $mdText
}

if ($WriteBaseline) {
    $commit = ""
    try {
        $commit = (& git -C $repoRoot rev-parse HEAD).Trim()
    } catch {
        $commit = "unknown"
    }
    $baseLines = New-Object System.Collections.Generic.List[string]
    [void]$baseLines.Add("# D-13 deployed-script baseline. Hashes only; no script text.")
    [void]$baseLines.Add("# SHA-256 of UTF-8 deployed script.cs after dropping // GS: lines and neutralizing the PR #2 GS stamp token.")
    [void]$baseLines.Add("# chars is [IO.File]::ReadAllText(script.cs).Length of the final deployed file (BOM not counted).")
    [void]$baseLines.Add("# Created by tests/run-size-report.ps1 from commit $commit.")
    [void]$baseLines.Add("# Refresh after an intentional AMSW, AMSM or Flight Systems change: see tests/README.md.")
    foreach ($name in $D13Scripts) {
        $row = $rows | Where-Object { $_.Script -eq $name } | Select-Object -First 1
        if ($null -eq $row -or [string]::IsNullOrWhiteSpace($row.Sha256)) {
            throw "Cannot write baseline: $name was not packed"
        }
        [void]$baseLines.Add(("{0} {1} {2}" -f $name, $row.Sha256, $row.Chars))
    }
    [IO.File]::WriteAllLines($baselinePath, $baseLines.ToArray())
    Write-Host ("Wrote baseline {0}" -f "tests/size-baseline.txt")
}

if ($MutationCheck) {
    Write-Host ""
    Write-Host "D-13 mutation checks (scratch copies, not committed)"
    $probe = $rows | Where-Object { $_.Script -eq "AMSW" -and $_.Status -ne "FAILED" } | Select-Object -First 1
    if ($null -eq $probe) {
        Write-Host "MUTATION SKIPPED: AMSW was not packed"
    } else {
        $deployed = Join-Path $deployRoot "AMSW\script.cs"
        $original = [IO.File]::ReadAllText($deployed)
        $baseHash = Get-Sha256Lower (Get-D13NormalizedText $original)

        $scratch = $original
        if ($scratch.Length -lt 2) { throw "AMSW deployed script is too short to mutate" }
        $charsArr = $scratch.ToCharArray()
        if ($charsArr[0] -eq [char]"X") { $charsArr[0] = [char]"Y" } else { $charsArr[0] = [char]"X" }
        $changed = -join $charsArr
        $changedHash = Get-Sha256Lower (Get-D13NormalizedText $changed)
        $changedResult = "MATCH"
        if ($changedHash -ne $baseHash) { $changedResult = "DIFFERENT" }
        Write-Host ("MUTATION changed-character: {0}" -f $changedResult)
        Write-Host ("  baseline {0}" -f $baseHash)
        Write-Host ("  mutated  {0}" -f $changedHash)

        if ($original.EndsWith("`n")) {
            $withGs = $original + "// GS:deadbeef`n"
        } else {
            $withGs = $original + "`n// GS:deadbeef"
        }
        $gsHash = Get-Sha256Lower (Get-D13NormalizedText $withGs)
        $gsResult = "DIFFERENT"
        if ($gsHash -eq $baseHash) { $gsResult = "MATCH" }
        Write-Host ("MUTATION added-GS-line: {0}" -f $gsResult)
        Write-Host ("  baseline {0}" -f $baseHash)
        Write-Host ("  with GS  {0}" -f $gsHash)

        $reverted = [IO.File]::ReadAllText($deployed)
        if ($reverted -ne $original) {
            throw "Mutation check changed the deployed AMSW script"
        }
        Write-Host "MUTATION reverted: deployed AMSW script unchanged"
    }
}

if ($RawHash) {
    Write-Host ""
    Write-Host "Raw SHA-256 of deployed script.cs (file bytes, no line-ending normalization)"
    foreach ($name in $D13Scripts) {
        $deployed = Join-Path $deployRoot (Join-Path $name "script.cs")
        if (-not (Test-Path -LiteralPath $deployed)) {
            Write-Host ("RAW {0} MISSING" -f $name)
            continue
        }
        $rawSha = Get-RawFileSha256Lower $deployed
        $rawText = [IO.File]::ReadAllText($deployed)
        $rawBytes = ([IO.File]::ReadAllBytes($deployed)).Length
        $rawCr = Get-CrCount $deployed
        Write-Host ("RAW {0} chars={1} bytes={2} cr={3} sha256={4}" -f $name, $rawText.Length, $rawBytes, $rawCr, $rawSha)
    }
}

try {
    if (Test-Path -LiteralPath $tempRoot) {
        Remove-Item -LiteralPath $tempRoot -Recurse -Force
    }
} catch {
    Write-Host "Temp APPDATA cleanup left files under %TEMP%"
}

exit 0
