<#
.SYNOPSIS
Starts one or two test copies of the game, each with its own save profile, and shows their logs.

.EXAMPLE
.\scripts\launch.ps1 -Deploy
Builds, deploys and starts one copy.

.EXAMPLE
.\scripts\launch.ps1 -Count 2
Starts a host and a client copy side by side.

.EXAMPLE
.\scripts\launch.ps1 -Count 2 -Run 'load 901; wait 5; status; quit'
Lets both copies carry out the same steps by themselves. Give two scripts, separated by a comma, to use a different one
for each copy. The steps are listed in src\TphCoop.Core\Development\DevScript.cs.
#>
param(
    [ValidateRange(1, 2)][int]$Count = 1,
    [switch]$Deploy,
    [switch]$SelfTest,
    [ValidateCount(1, 2)][string[]]$Run,
    # Close the games again once they reach the main menu.
    [switch]$ExitAtMenu,
    # Return as soon as the games are running instead of following the logs.
    [switch]$NoFollow,
    # A separate copy of the game where the launcher installed the mod. The mod loader is switched on the way the launcher does it.
    [string]$InstalledCopy,
    [int]$TimeoutSeconds = 90
)

. "$PSScriptRoot\common.ps1"

if ($Deploy) { & "$PSScriptRoot\deploy.ps1" }

$game = if ($InstalledCopy) { $InstalledCopy.TrimEnd('\') } else { Get-DevGameDir }
if ($InstalledCopy -and -not (Test-Path (Join-Path $game 'BepInEx\tphcoop-install.json'))) { throw "The launcher did not install the mod in '$game'." }
$exe = Join-Path $game 'TPH.exe'
$profileNames = @('host', 'client')[0..($Count - 1)]
$realBefore = Get-FolderHash $RealDataDir
$copies = @()

Add-Type -AssemblyName System.Windows.Forms
Add-Type -Namespace TphCoop -Name Window -MemberDefinition @'
[DllImport("user32.dll")] public static extern bool SetWindowPos(IntPtr window, IntPtr after, int x, int y, int width, int height, uint flags);
'@

# Side by side on the main screen, so both can be watched. Every start sets this again, so the copies cannot affect each other.
function Move-ToPlace($Copy) {
    $Copy.Process.Refresh()
    $window = $Copy.Process.MainWindowHandle
    if ($Copy.Process.HasExited -or $window -eq [IntPtr]::Zero) { return }
    $area = [Windows.Forms.Screen]::PrimaryScreen.WorkingArea
    $x = $area.X + $Copy.Index * [int]($area.Width / 2)
    $keepSizeOrderAndFocus = 0x1 -bor 0x4 -bor 0x10
    $Copy.Placed = [TphCoop.Window]::SetWindowPos($window, [IntPtr]::Zero, $x, $area.Y, 0, 0, $keepSizeOrderAndFocus)
}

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
        if ($line -like '*`[Startup`] Main menu reached*') { $Copy.AtMenu = $true }
        if ($line -like '*`[Startup`] Co-op is off*') { $Copy.AtMenu = $true; $Copy.Failed = $true }
        if ($line -like '*`[Script`]*Script finished*') { $Copy.Finished = $true }
        if ($line -like '*`[SelfTest`]*FAILED*' -or $line -like '*Script failed*') { $Copy.Failed = $true }
        Write-Host ('[{0}] {1}' -f $Copy.Name, $line)
    }
}

if ($Run -and $Run.Count -gt 1 -and $Run.Count -ne $Count) { throw 'Give one script for all copies, or one for each copy.' }

# A copy that is still open from an earlier run would share the profile, and its settings would be mistaken for yours.
$open = @(Get-Process TPH -ErrorAction SilentlyContinue)
if ($open.Count -gt 0) { throw 'The game is already running. Close it first.' }
Restore-WindowSettings
Save-WindowSettings

try {
    foreach ($name in $profileNames) {
        $folder = Join-Path $ProfilesDir $name
        New-Item -ItemType Directory -Force $folder | Out-Null
        $log = Join-Path $folder 'coop.log'
        if (Test-Path $log) { Remove-Item $log }

        $arguments = @('-coop-profile', $name, '-logFile', "`"$(Join-Path $folder 'Player.log')`"",
            '-screen-fullscreen', '0', '-screen-width', '1280', '-screen-height', '720')
        if ($InstalledCopy) { $arguments = @('--doorstop-enabled', 'true') + $arguments }
        if ($SelfTest) { $arguments += '-coop-selftest' }
        if ($Run) { $arguments += '-coop-run', ('"{0}"' -f $Run[[Math]::Min($copies.Count, $Run.Count - 1)]) }

        $process = Start-Process $exe -ArgumentList $arguments -WorkingDirectory $game -PassThru
        $copy = [pscustomobject]@{
            Name = $name; Index = $copies.Count; Process = $process; Log = $log; Position = 0
            Safe = $false; Placed = $false; AtMenu = $false; Finished = $false; Failed = $false
        }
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
            $copies | ForEach-Object { Show-NewLines $_; if (-not $_.Placed) { Move-ToPlace $_ } }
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
    Restore-WindowSettings
    throw
}
finally {
    if ($ExitAtMenu) { $copies | ForEach-Object { Stop-Copy $_ } }
}

if ($NoFollow) {
    Write-Host 'Running. Your saves were not checked and your window settings not put back, because the games are still open.'
    Write-Host 'The next run of this script puts the window settings back.'
    return
}
Restore-WindowSettings
# Unity's own analytics folder is written by the engine and cannot be moved. It holds no game data.
$changed = @(Compare-Object @($realBefore) @(Get-FolderHash $RealDataDir) |
    ForEach-Object { $_.InputObject.Substring(66) } | Where-Object { $_ -notlike 'Unity\*' } | Sort-Object -Unique)
if ($changed -contains 'localpreferences.json') {
    Write-Warning 'Your real localpreferences.json changed. The NVIDIA app does this when it optimizes the game.'
    $changed = @($changed | Where-Object { $_ -ne 'localpreferences.json' })
}
if ($changed.Count -gt 0) { throw "Files in the real save folder changed during this run: $($changed -join ', ')" }
Write-Host 'Your real saves are unchanged.'

$failed = @($copies | Where-Object { $_.Failed -or ($Run -and -not $_.Finished) })
if ($failed.Count -gt 0) { throw "The run failed in: $($failed.Name -join ', '). See the log above." }
