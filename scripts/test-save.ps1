<#
.SYNOPSIS
Keeps named test saves outside the repo and copies them into a test profile.

.EXAMPLE
.\scripts\test-save.ps1 add medium 'D:\backup\Saves\Slot1'
Stores a copy of that slot folder under the name "medium". The original is only read.

.EXAMPLE
.\scripts\test-save.ps1 use medium host
Replaces slot 1 of the host profile with "medium".

.EXAMPLE
.\scripts\test-save.ps1 list
#>
param(
    [Parameter(Mandatory)][ValidateSet('add', 'use', 'list')][string]$Action,
    [ValidatePattern('^[A-Za-z0-9_-]+$')][string]$Name,
    # The slot folder for "add", or the profile for "use".
    [string]$Target
)

. "$PSScriptRoot\common.ps1"

$library = Join-Path $env:LOCALAPPDATA 'TphCoop\test-saves'

if ($Action -eq 'list') {
    if (Test-Path $library) {
        Get-ChildItem $library -Directory | ForEach-Object {
            '{0}: {1}' -f $_.Name, ((Get-ChildItem $_.FullName -File).Name -join ', ')
        }
    }
    return
}

if (-not $Name -or -not $Target) { throw "'$Action' needs a name and a target. See Get-Help $PSCommandPath" }
$stored = Join-Path $library $Name

# Only the newest files. Rolling backups (.bak) would only make the copies bigger.
function Copy-Slot([string]$From, [string]$To) {
    if (-not (Test-Path (Join-Path $From 'career.csav'))) { throw "'$From' has no career.csav, so it is not a save slot." }
    New-Item -ItemType Directory -Force $To | Out-Null
    Get-ChildItem $From -File | Where-Object { $_.Extension -in '.sav', '.csav' } | Copy-Item -Destination $To
}

if ($Action -eq 'add') {
    if (Test-Path $stored) { throw "There is already a test save called '$Name' in $stored" }
    Copy-Slot $Target $stored
    Write-Host "Stored as '$Name' in $stored"
    return
}

if ($Target -notmatch '^[A-Za-z0-9_][A-Za-z0-9_-]{0,31}$') { throw "'$Target' is not a profile name." }
if (Get-Process TPH -ErrorAction SilentlyContinue) { throw 'The game is running. Close it first.' }

# The game names this folder after the player's account, so it only exists once a copy has run with the profile.
$cloud = Join-Path $ProfilesDir "$Target\Cloud"
$account = @(Get-ChildItem $cloud -Directory -ErrorAction SilentlyContinue)
if ($account.Count -ne 1) { throw "Start the '$Target' copy once first: .\scripts\launch.ps1 -Count 2 -ExitAtMenu" }

$slot = Join-Path $account[0].FullName 'Saves\Slot1'
if (Test-Path $slot) { Get-ChildItem $slot -File | Remove-Item }
Copy-Slot $stored $slot
Write-Host "Slot 1 of '$Target' is now '$Name'"
