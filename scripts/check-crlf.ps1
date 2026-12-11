#!/usr/bin/env pwsh
<#
.SYNOPSIS
    Fails when a tracked C# file does not use CRLF line endings.

.DESCRIPTION
    Read-only check over every tracked .cs file. A file fails when it contains a
    bare LF, a bare CR, or no final CRLF. Only tracked files are inspected, so
    worktrees under .wt/ and ignored trees are never scanned.
#>
[CmdletBinding()]
param()

$ErrorActionPreference = 'Stop'

$root = & git rev-parse --show-toplevel 2>$null
$rootExit = $LASTEXITCODE
$root = @($root)[0]
if ($rootExit -ne 0 -or [string]::IsNullOrWhiteSpace($root)) {
    Write-Host 'check-crlf: unable to resolve the repository root with git.'
    exit 1
}
$root = $root.Trim()

$output = (& git -C $root -c core.quotePath=false ls-files -z --full-name -- '*.cs') -join "`n"
if ($LASTEXITCODE -ne 0) {
    Write-Host 'check-crlf: unable to list tracked C# files with git.'
    exit 1
}

$files = @($output.Split([char]0) | Where-Object { $_ -ne '' })
$bad = [System.Collections.Generic.List[string]]::new()

foreach ($file in $files) {
    $path = Join-Path $root $file
    if (-not (Test-Path -LiteralPath $path -PathType Leaf)) {
        $bad.Add("$file (missing)")
        continue
    }

    $text = [System.IO.File]::ReadAllText($path)
    if ($text -match '(?<!\r)\n|\r(?!\n)') {
        $bad.Add("$file (LF or bare CR)")
    }
    elseif (-not $text.EndsWith("`r`n")) {
        $bad.Add("$file (no final CRLF)")
    }
}

if ($bad.Count -gt 0) {
    Write-Host "check-crlf: $($bad.Count) of $($files.Count) tracked C# files are not CRLF-terminated:"
    $bad | Sort-Object | ForEach-Object { Write-Host "  $_" }
    exit 1
}

Write-Host "check-crlf: all $($files.Count) tracked C# files use CRLF line endings."
exit 0
