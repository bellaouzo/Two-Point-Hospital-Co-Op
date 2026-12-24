<#
.SYNOPSIS
Starts one or two test copies of the game, each with its own save profile, and shows their logs.

.EXAMPLE
.\scripts\launch.ps1 -Deploy
Builds, deploys and starts one copy.

.EXAMPLE
.\scripts\launch.ps1 -Count 2
Starts a host and a client copy side by side.
#>
param(
    [ValidateRange(1, 2)][int]$Count = 1,
    [switch]$Deploy,
    [switch]$SelfTest,
    # Close the games again once they reach the main menu.
    [switch]$ExitAtMenu,
    # Return as soon as the games are running instead of following the logs.
    [switch]$NoFollow,
    [int]$TimeoutSeconds = 90
)

. "$PSScriptRoot\common.ps1"

if ($Deploy) { & "$PSScriptRoot\deploy.ps1" }

$game = Get-DevGameDir
$exe = Join-Path $game 'TPH.exe'
$profileNames = @('host', 'client')[0..($Count - 1)]
$realBefore = Get-FolderHash $RealDataDir
$copies = @()

function Stop-Copy($Copy) {
    if (-not $Copy.Process.HasExited) {
        $Copy.Process.CloseMainWindow() | Out-Null
        if (-not $Copy.Process.WaitForExit(10000)) { $Copy.Process.Kill(); $Copy.Process.WaitForExit() }
    }
}

function Show-NewLines($Copy) {
    if (-not (Test-Path $Copy.Log)) { return }
    $stream = [IO.File]::Open($Copy.Log, 'Open', 'Read', 'ReadWrite')
    try {
        $stream.Position = $Copy.Position
        $text = (New-Object IO.StreamReader($stream)).ReadToEnd()
        $Copy.Position = $stream.Position
    }
    finally { $stream.Dispose() }
    foreach ($line in ($text -split "`r?`n")) {
        if (-not $line) { continue }
        if ($line -like '*Save profile * active*') { $Copy.Safe = $true }
        if ($line -like '*Main menu reached*') { $Copy.AtMenu = $true }
        Write-Host ('[{0}] {1}' -f $Copy.Name, $line)
    }
}

try {
    foreach ($name in $profileNames) {
        $folder = Join-Path $env:LOCALAPPDATA "TphCoop\profiles\$name"
        New-Item -ItemType Directory -Force $folder | Out-Null
        $log = Join-Path $folder 'coop.log'
        if (Test-Path $log) { Remove-Item $log }

        $arguments = @('-coop-profile', $name, '-logFile', "`"$(Join-Path $folder 'Player.log')`"",
            '-screen-fullscreen', '0', '-screen-width', '1280', '-screen-height', '720')
        if ($SelfTest) { $arguments += '-coop-selftest' }

        $process = Start-Process $exe -ArgumentList $arguments -WorkingDirectory $game -PassThru
        $copy = [pscustomobject]@{ Name = $name; Process = $process; Log = $log; Position = 0; Safe = $false; AtMenu = $false }
        $copies += $copy

        # Without this line the game would use the real saves. It starts writing about 30 seconds in.
        $deadline = (Get-Date).AddSeconds(15)
        while (-not $copy.Safe) {
            Start-Sleep -Milliseconds 100
            Show-NewLines $copy
            if ($process.HasExited) { throw "[$name] The game closed during startup. See $folder" }
            if ((Get-Date) -gt $deadline) { $process.Kill(); throw "[$name] The save profile was not active in time, so the game was stopped." }
        }
    }

    if (-not $NoFollow) {
        $deadline = (Get-Date).AddSeconds($TimeoutSeconds)
        while (@($copies | Where-Object { -not $_.Process.HasExited }).Count -gt 0) {
            $copies | ForEach-Object { Show-NewLines $_ }
            $waiting = @($copies | Where-Object { -not $_.AtMenu }).Count
            if ($ExitAtMenu -and $waiting -eq 0) { Start-Sleep 2; break }
            if ($waiting -gt 0 -and (Get-Date) -gt $deadline) {
                throw "The main menu was not reached within $TimeoutSeconds seconds."
            }
            Start-Sleep -Milliseconds 250
        }
        $copies | ForEach-Object { Show-NewLines $_ }
    }
}
catch {
    $copies | ForEach-Object { Stop-Copy $_ }
    throw
}
finally {
    if ($ExitAtMenu) { $copies | ForEach-Object { Stop-Copy $_ } }
}

if ($NoFollow) {
    Write-Host 'Running. The real save folder was not checked, because the games are still open.'
    return
}
# Unity's own analytics folder is written by the engine and cannot be moved. It holds no game data.
$changed = @(Compare-Object @($realBefore) @(Get-FolderHash $RealDataDir) |
    ForEach-Object { $_.InputObject.Substring(66) } | Where-Object { $_ -notlike 'Unity\*' } | Sort-Object -Unique)
if ($changed -contains 'localpreferences.json') {
    Write-Warning 'Your real localpreferences.json changed. The NVIDIA app does this when it optimizes the game.'
    $changed = @($changed | Where-Object { $_ -ne 'localpreferences.json' })
}
if ($changed.Count -gt 0) { throw "Files in the real save folder changed during this run: $($changed -join ', ')" }
Write-Host 'Your real saves are unchanged.'
