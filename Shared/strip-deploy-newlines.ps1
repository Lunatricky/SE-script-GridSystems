# Removes safe line breaks that MDK2 minify inserts (it wraps the deployed script at about 175 characters).
# Runs after the MDK deploy (Flight Systems, AMSW, AMSM). Only the deployed script.cs passed in -DeployedScript is changed.
# A newline is removed only when it is outside every string, char, verbatim and interpolated literal
# and outside comments, and it is not the only separator between two identifier characters or two operator
# characters (so tokens such as '- -', '+ +' or '/ /' never merge).
param([Parameter(Mandatory = $true)][string]$DeployedScript)
$ErrorActionPreference = 'Stop'
if (-not (Test-Path -LiteralPath $DeployedScript)) { throw "Deployed script not found: $DeployedScript" }

$bytes = [IO.File]::ReadAllBytes($DeployedScript)
$bom = ($bytes.Length -ge 3 -and $bytes[0] -eq 0xEF -and $bytes[1] -eq 0xBB -and $bytes[2] -eq 0xBF)
$s = [IO.File]::ReadAllText($DeployedScript)
$n = $s.Length

function IsId([char]$c) { return [char]::IsLetterOrDigit($c) -or $c -eq '_' -or [int]$c -gt 127 }
function IsOp([char]$c) { return '+-*/%<>=!&|^?:.'.IndexOf($c) -ge 0 }

# Pass 1: mark every character that is code (not inside a literal or comment).
$code = New-Object bool[] $n
$stack = New-Object System.Collections.Stack   # frames: 'code' depth, 'istr', 'ivt'
$mode = 'code'; $depth = 0
$i = 0
while ($i -lt $n) {
    $c = $s[$i]
    $c1 = if ($i + 1 -lt $n) { $s[$i + 1] } else { [char]0 }
    switch ($mode) {
        'code' {
            if ($c -eq '/' -and $c1 -eq '/') { $mode = 'line'; $i += 2; continue }
            if ($c -eq '/' -and $c1 -eq '*') { $mode = 'block'; $i += 2; continue }
            if ($c -eq '"') { $mode = 'str'; $i++; continue }
            if ($c -eq "'") { $mode = 'chr'; $i++; continue }
            if ($c -eq '@' -and $c1 -eq '"') { $mode = 'vt'; $i += 2; continue }
            if ($c -eq '$' -and $c1 -eq '"') { $stack.Push(@($mode, $depth)); $mode = 'istr'; $i += 2; continue }
            if (($c -eq '$' -and $c1 -eq '@' -and $i + 2 -lt $n -and $s[$i + 2] -eq '"') -or ($c -eq '@' -and $c1 -eq '$' -and $i + 2 -lt $n -and $s[$i + 2] -eq '"')) { $stack.Push(@($mode, $depth)); $mode = 'ivt'; $i += 3; continue }
            if ($c -eq '@' -and [char]::IsLetter($c1)) { $code[$i] = $true; $code[$i + 1] = $true; $i += 2; continue }  # verbatim identifier @class
            if ($stack.Count -gt 0) {
                if ($c -eq '{') { $depth++; $code[$i] = $true; $i++; continue }
                if ($c -eq '}') {
                    if ($depth -eq 0) { $f = $stack.Pop(); $mode = $f[0]; $depth = $f[1]; $i++; continue }  # end of hole... handled below for interpolation hole
                    $depth--; $code[$i] = $true; $i++; continue
                }
            }
            $code[$i] = $true; $i++; continue
        }
        'line' { if ($c -eq "`n") { $mode = 'code' }; $i++; continue }
        'block' { if ($c -eq '*' -and $c1 -eq '/') { $mode = 'code'; $i += 2; continue }; $i++; continue }
        'str' {
            if ($c -eq '\') { $i += 2; continue }
            if ($c -eq '"' -or $c -eq "`n") { $mode = 'code' }
            $i++; continue
        }
        'chr' {
            if ($c -eq '\') { $i += 2; continue }
            if ($c -eq "'" -or $c -eq "`n") { $mode = 'code' }
            $i++; continue
        }
        'vt' {
            if ($c -eq '"') { if ($c1 -eq '"') { $i += 2; continue }; $mode = 'code' }
            $i++; continue
        }
        'istr' {
            if ($c -eq '\') { $i += 2; continue }
            if ($c -eq '"') { $f = $stack.Pop(); $mode = $f[0]; $depth = $f[1]; $i++; continue }
            if ($c -eq '{') {
                if ($c1 -eq '{') { $i += 2; continue }
                $stack.Push(@('istr', 0)); $mode = 'code'; $depth = 0; $i++; continue
            }
            $i++; continue
        }
        'ivt' {
            if ($c -eq '"') {
                if ($c1 -eq '"') { $i += 2; continue }
                $f = $stack.Pop(); $mode = $f[0]; $depth = $f[1]; $i++; continue
            }
            if ($c -eq '{') {
                if ($c1 -eq '{') { $i += 2; continue }
                $stack.Push(@('ivt', 0)); $mode = 'code'; $depth = 0; $i++; continue
            }
            $i++; continue
        }
    }
}
if ($mode -ne 'code' -or $stack.Count -gt 0) { throw "strip-deploy-newlines: lexer did not end in code (mode=$mode). script.cs left unchanged." }

# Pass 2: drop code newlines unless both neighbours are identifier characters or both are operator characters.
$sb = New-Object System.Text.StringBuilder $n
$removed = 0; $kept = 0
for ($k = 0; $k -lt $n; $k++) {
    $c = $s[$k]
    if (($c -eq "`n" -or $c -eq "`r") -and $code[$k]) {
        $p = if ($k -gt 0) { $s[$k - 1] } else { [char]0 }
        if ($c -eq "`n" -and $p -eq "`r") { $p = if ($k -gt 1) { $s[$k - 2] } else { [char]0 } }
        $q = if ($k + 1 -lt $n) { $s[$k + 1] } else { [char]0 }
        if ($c -eq "`r" -and $q -eq "`n") { $q = if ($k + 2 -lt $n) { $s[$k + 2] } else { [char]0 } }
        if (((IsId $p) -and (IsId $q)) -or ((IsOp $p) -and (IsOp $q))) { [void]$sb.Append($c); $kept++ } else { $removed++ }
        continue
    }
    [void]$sb.Append($c)
}
$out = $sb.ToString()
[IO.File]::WriteAllText($DeployedScript, $out, (New-Object System.Text.UTF8Encoding($bom)))
Write-Host ("strip-deploy-newlines: removed $removed, kept $kept separator newlines; " + $s.Length + " -> " + $out.Length + " chars")

