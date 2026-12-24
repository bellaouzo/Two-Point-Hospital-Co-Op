<#
.SYNOPSIS
Runs the state tool: the inventory of everything the game saves, and the comparison of two saves.

.EXAMPLE
.\scripts\state.ps1 inventory

.EXAMPLE
.\scripts\state.ps1 diff before.level.json after.level.json
#>
. "$PSScriptRoot\common.ps1"

dotnet run --project (Join-Path $RepoDir 'tools\TphCoop.StateTool') -v quiet -- @args
exit $LASTEXITCODE
