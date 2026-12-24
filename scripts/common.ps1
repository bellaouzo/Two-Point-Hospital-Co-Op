# Shared helpers. Dot-source this from the other scripts.

$ErrorActionPreference = 'Stop'
$RepoDir = Split-Path $PSScriptRoot -Parent
$RealDataDir = Join-Path $env:USERPROFILE 'AppData\LocalLow\Two Point Studios\Two Point Hospital'
$ProfilesDir = Join-Path $env:LOCALAPPDATA 'TphCoop\profiles'

function Get-GameDir {
    $props = Join-Path $RepoDir 'TphCoop.local.props'
    if (-not (Test-Path $props)) {
        throw 'TphCoop.local.props is missing. Copy TphCoop.local.props.example and set GameDir.'
    }
    $dir = ([xml](Get-Content $props -Raw)).Project.PropertyGroup.GameDir
    if (-not $dir -or -not (Test-Path (Join-Path $dir 'TPH.exe'))) {
        throw "GameDir in TphCoop.local.props is not a game folder: '$dir'"
    }
    return $dir.TrimEnd('\')
}

# The marker is written by install-loader.ps1. It stops the scripts from changing a normal game folder.
function Get-DevGameDir {
    $dir = Get-GameDir
    if (-not (Test-Path (Join-Path $dir 'tphcoop-dev-copy.txt'))) {
        throw "'$dir' is not set up as a development copy. Run scripts\install-loader.ps1 first."
    }
    return $dir
}

function Get-FolderHash([string]$Path) {
    if (-not (Test-Path $Path)) { return @() }
    Get-ChildItem $Path -Recurse -File -Force | Sort-Object FullName | ForEach-Object {
        '{0} {1}' -f (Get-FileHash $_.FullName -Algorithm SHA256).Hash, $_.FullName.Substring($Path.Length)
    }
}

# Unity keeps the window size of every copy, including your real one, in one place in the registry.
# These two functions let a test run put your own settings back afterwards.
$WindowSettingsKey = 'HKCU:\Software\Two Point Studios\Two Point Hospital'
$WindowSettingsFile = Join-Path $env:LOCALAPPDATA 'TphCoop\window-settings.json'

function Save-WindowSettings {
    # A file that is still there is from a run that was cut off. It holds the real settings, so it must not be replaced.
    if ((Test-Path $WindowSettingsFile) -or -not (Test-Path $WindowSettingsKey)) { return }
    $key = Get-Item $WindowSettingsKey
    $values = @{}
    $key.GetValueNames() | Where-Object { $_ -match '^(Screenmanager|UnitySelectMonitor|UnityGraphicsQuality)' } |
        ForEach-Object { $values[$_] = $key.GetValue($_) }
    New-Item -ItemType Directory -Force (Split-Path $WindowSettingsFile) | Out-Null
    $values | ConvertTo-Json | Set-Content $WindowSettingsFile -Encoding utf8
}

function Restore-WindowSettings {
    if (-not (Test-Path $WindowSettingsFile)) { return }
    $values = Get-Content $WindowSettingsFile -Raw | ConvertFrom-Json
    foreach ($value in $values.PSObject.Properties) {
        Set-ItemProperty $WindowSettingsKey -Name $value.Name -Value ([int]$value.Value) -Type DWord
    }
    Remove-Item $WindowSettingsFile
}
