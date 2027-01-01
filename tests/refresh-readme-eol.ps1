# One-time refresh of tracked Instructions.readme files to the current HEAD checkout.
# After Instructions.readme text eol=lf lands, an existing Windows working copy can
# keep CRLF on disk while git status stays clean. git checkout of those paths does
# not rewrite a clean file. This script deletes each clean tracked readme and
# checks it out from HEAD so the eol=lf rule is applied.
#
# Usage, from the repo root:
#   powershell -NoProfile -File tests/refresh-readme-eol.ps1
#
# The script never touches any path other than tracked Instructions.readme files.
# A readme with staged or unstaged changes is skipped and left as it is.

$ErrorActionPreference = "Stop"

$repoRoot = (& git rev-parse --show-toplevel 2>$null)
if ($LASTEXITCODE -ne 0 -or [string]::IsNullOrWhiteSpace($repoRoot)) {
    Write-Error "Not inside a git working copy."
}
$repoRoot = $repoRoot.Trim()
Set-Location -LiteralPath $repoRoot

$tracked = @(& git ls-files -- ":(glob)**/Instructions.readme")
if ($LASTEXITCODE -ne 0) {
    Write-Error "git ls-files failed."
}

$refreshed = 0
$skipped = 0

foreach ($rel in $tracked) {
    if ([string]::IsNullOrWhiteSpace($rel)) { continue }
    $rel = $rel.Trim()
    if ($rel -notmatch '(^|/)Instructions\.readme$') {
        Write-Error "Refusing unexpected path from git ls-files: $rel"
    }

    $unstaged = @(& git diff --name-only -- $rel)
    $staged = @(& git diff --cached --name-only -- $rel)
    $dirty = $false
    foreach ($name in @($unstaged + $staged)) {
        if (-not [string]::IsNullOrWhiteSpace($name)) { $dirty = $true }
    }
    if ($dirty) {
        Write-Warning ("SKIPPED {0}: staged or unstaged changes; left unchanged" -f $rel)
        $skipped++
        continue
    }

    $full = Join-Path $repoRoot ($rel -replace '/', [IO.Path]::DirectorySeparatorChar)
    if (Test-Path -LiteralPath $full) {
        Remove-Item -LiteralPath $full -Force
    }
    & git checkout HEAD -- $rel
    if ($LASTEXITCODE -ne 0) {
        Write-Error ("git checkout failed for {0}" -f $rel)
    }
    Write-Host ("REFRESHED {0}" -f $rel)
    $refreshed++
}

Write-Host ("Refreshed {0}, skipped {1}" -f $refreshed, $skipped)
