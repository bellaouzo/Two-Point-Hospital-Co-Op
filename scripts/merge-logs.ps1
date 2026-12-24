<#
.SYNOPSIS
Prints several coop.log files as one, in order of time. Without paths it uses the two test profiles.

.EXAMPLE
.\scripts\merge-logs.ps1 | Set-Content merged.log
#>
param([string[]]$Path)

. "$PSScriptRoot\common.ps1"

if (-not $Path) { $Path = 'host', 'client' | ForEach-Object { Join-Path $ProfilesDir "$_\coop.log" } }

$entries = New-Object Collections.Generic.List[object]
foreach ($file in $Path) {
    foreach ($line in [IO.File]::ReadLines((Resolve-Path $file).ProviderPath)) {
        if ($line -match '^\d{4}-\d\d-\d\dT\d\d:\d\d:\d\d\.\d{3}Z ') {
            $entries.Add([pscustomobject]@{ Time = $line.Substring(0, 24); Order = $entries.Count; Text = $line })
        }
        # Further lines of one entry are indented and stay with it.
        elseif ($entries.Count -gt 0) { $entries[$entries.Count - 1].Text += "`n$line" }
    }
}
$entries | Sort-Object Time, Order | ForEach-Object { $_.Text }
