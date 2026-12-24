<#
.SYNOPSIS
Builds the mod, runs the tests and copies the mod into the development copy of the game.
#>
param(
    [ValidateSet('Debug', 'Release')][string]$Configuration = 'Debug',
    [switch]$SkipTests
)

. "$PSScriptRoot\common.ps1"

$game = Get-DevGameDir
Push-Location $RepoDir
try {
    dotnet build TphCoop.slnx -c $Configuration --nologo -v quiet
    if ($LASTEXITCODE -ne 0) { throw 'Build failed.' }

    if (-not $SkipTests) {
        dotnet test TphCoop.slnx -c $Configuration --no-build --nologo -v quiet
        if ($LASTEXITCODE -ne 0) { throw 'Tests failed.' }
    }
}
finally {
    Pop-Location
}

$output = Join-Path $RepoDir "src\TphCoop.Plugin\bin\$Configuration\net472"
$target = Join-Path $game 'BepInEx\plugins\TphCoop'
New-Item -ItemType Directory -Force $target | Out-Null

foreach ($file in 'TphCoop.Plugin.dll', 'TphCoop.Plugin.pdb', 'TphCoop.Core.dll', 'TphCoop.Core.pdb', 'LiteNetLib.dll') {
    try {
        Copy-Item (Join-Path $output $file) $target -Force
    }
    catch [IO.IOException] {
        throw "Could not replace $file. Close the development copy of the game and try again."
    }
}

$version = [Diagnostics.FileVersionInfo]::GetVersionInfo((Join-Path $target 'TphCoop.Plugin.dll')).ProductVersion
Write-Host "Deployed $version ($Configuration) to $target"
