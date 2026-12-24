# Shared helpers. Dot-source this from the other scripts.

$ErrorActionPreference = 'Stop'
$RepoDir = Split-Path $PSScriptRoot -Parent
$RealDataDir = Join-Path $env:USERPROFILE 'AppData\LocalLow\Two Point Studios\Two Point Hospital'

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
