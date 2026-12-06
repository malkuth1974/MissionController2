<#
.SYNOPSIS
    Fast diagnostic scanner for KSP.log filtered to Mission Controller 3 (MC3/MCE).
.DESCRIPTION
    Streams <KSP>\KSP.log with FileShare.ReadWrite (safe while KSP is running),
    surfaces any [EXC]/[ERR]/Exception lines mentioning MissionController/MCE/MC3,
    and prints a chronological timeline of [MCE]/[MC3] state transitions.
#>
param(
    [string]$LogPath = "",
    [int]$ContextLines = 3,
    [switch]$NoPause
)

Set-StrictMode -Version Latest
$ErrorActionPreference = "Stop"

# Resolve KSP.log path using the same convention as deploy.bat
if ([string]::IsNullOrWhiteSpace($LogPath)) {
    $kspDir = if (-not [string]::IsNullOrWhiteSpace($env:KSPDIR)) {
        $env:KSPDIR
    } else {
        "C:\Program Files (x86)\Steam\steamapps\common\Kerbal Space Program"
    }
    $LogPath = Join-Path $kspDir "KSP.log"
}

if (-not (Test-Path -LiteralPath $LogPath)) {
    Write-Host "[CheckLog] KSP.log not found at: $LogPath" -ForegroundColor Red
    exit 1
}

$sw = [System.Diagnostics.Stopwatch]::StartNew()
$errors = New-Object System.Collections.Generic.List[string]
$timeline = New-Object System.Collections.Generic.List[string]

$errorHeaderRegex = [regex]'^\[(EXC|ERR)\b'
$mcMentionRegex = [regex]'(?i)(MissionController|MCE|MC3)'
$timelineRegex = [regex]'\[MCE\b|\[MC3\b'

$fs = [System.IO.File]::Open($LogPath, [System.IO.FileMode]::Open, [System.IO.FileAccess]::Read, [System.IO.FileShare]::ReadWrite)
$sr = New-Object System.IO.StreamReader($fs)

try {
    $lineNum = 0
    $captureRemaining = 0
    $pendingBlock = New-Object System.Collections.Generic.List[string]
    $pendingHasMc = $false

    while (-not $sr.EndOfStream) {
        $line = $sr.ReadLine()
        $lineNum++

        # Track [EXC]/[ERR] blocks and surface them if MissionController/MCE/MC3 appears
        if ($errorHeaderRegex.IsMatch($line)) {
            if ($pendingBlock.Count -gt 0 -and $pendingHasMc) {
                foreach ($b in $pendingBlock) { $errors.Add($b) }
                $errors.Add("---")
            }
            $pendingBlock.Clear()
            $pendingHasMc = $mcMentionRegex.IsMatch($line)
            $pendingBlock.Add("L${lineNum}: $line")
            $captureRemaining = $ContextLines
            continue
        }

        if ($captureRemaining -gt 0) {
            $pendingBlock.Add("L${lineNum}: $line")
            if ($mcMentionRegex.IsMatch($line)) { $pendingHasMc = $true }
            $captureRemaining--
            if ($captureRemaining -eq 0 -and $pendingHasMc) {
                foreach ($b in $pendingBlock) { $errors.Add($b) }
                $errors.Add("---")
                $pendingBlock.Clear()
                $pendingHasMc = $false
            }
            continue
        }

        # Chronological [MCE] / [MC3] state transitions
        if ($timelineRegex.IsMatch($line)) {
            $timeline.Add("L${lineNum}: $line")
        }
    }

    if ($pendingBlock.Count -gt 0 -and $pendingHasMc) {
        foreach ($b in $pendingBlock) { $errors.Add($b) }
    }
}
finally {
    $sr.Dispose()
    $fs.Dispose()
}

$sw.Stop()

Write-Host "=== MC3 KSP.log Diagnostic ($($sw.ElapsedMilliseconds) ms) ===" -ForegroundColor Cyan
Write-Host "Log: $LogPath`n" -ForegroundColor DarkGray

Write-Host "--- Errors & Exceptions ($($errors.Count) lines) ---" -ForegroundColor Yellow
if ($errors.Count -eq 0) {
    Write-Host "No MissionController/MCE/MC3 errors or exceptions found." -ForegroundColor Green
} else {
    foreach ($e in $errors) { Write-Host $e -ForegroundColor Red }
}

Write-Host "`n--- Chronological [MCE] / [MC3] Timeline ($($timeline.Count) events) ---" -ForegroundColor Yellow
if ($timeline.Count -eq 0) {
    Write-Host "No [MCE] or [MC3] log events found." -ForegroundColor DarkGray
} else {
    foreach ($t in $timeline) { Write-Host $t }
}

# Pause when double-clicked from File Explorer so the window stays open
if (-not $NoPause -and $Host.Name -eq 'ConsoleHost' -and -not [Console]::IsInputRedirected) {
    Write-Host ""
    Read-Host "Press Enter to close"
}
