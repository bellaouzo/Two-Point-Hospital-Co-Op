<#
.SYNOPSIS
Packs the Steam connection test into one .zip file, to give to a friend. It holds nothing of the game and not the mod.
#>
. "$PSScriptRoot\common.ps1"

$project = Join-Path $RepoDir 'tools\TphCoop.SteamTest'
dotnet build $project -c Release --nologo -v quiet
if ($LASTEXITCODE -ne 0) { throw 'Build failed.' }

$output = Join-Path $project 'bin\Release\net48'
& (Join-Path $output 'TphCoop.SteamTest.exe') --dry-run | Select-Object -Last 1
if ($LASTEXITCODE -ne 0) { throw 'The dry run failed.' }

# Without the .pdb files, because they contain folder names of this PC.
$files = 'TphCoop.SteamTest.exe', 'TphCoop.SteamTest.exe.config', 'TphCoop.Core.dll', 'LiteNetLib.dll', 'Steamworks.NET.dll',
    'steam_api64.dll', 'steam_appid.txt', 'Steamworks.NET-licence.txt' | ForEach-Object { Join-Path $output $_ }
$files += Join-Path $project 'HOW-TO.txt'
$files += Join-Path $RepoDir 'src\TphCoop.Launcher\Licences\LiteNetLib.txt'
$zip = Join-Path $RepoDir 'artifacts\steam-test.zip'
New-Item -ItemType Directory -Force (Split-Path $zip) | Out-Null
Compress-Archive $files $zip -Force
Write-Host "Packed: $zip"
