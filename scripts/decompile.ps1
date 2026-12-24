<#
.SYNOPSIS
Decompiles the game code into the git-ignored decompiled\ folder, one file per class, so it can be searched.

.DESCRIPTION
Run it once per game version. It takes under a minute. The result is for reading on this PC only: never commit or
share it. Needs ilspycmd: dotnet tool install -g ilspycmd
#>
param(
    # Decompile again even if this game version is already there.
    [switch]$Force
)

. "$PSScriptRoot\common.ps1"

if (-not (Get-Command ilspycmd -ErrorAction SilentlyContinue)) {
    throw 'ilspycmd is not installed. Run: dotnet tool install -g ilspycmd'
}

$managed = Join-Path (Get-GameDir) 'TPH_Data\Managed'
# The game itself, its serializer and console, and its behaviour tree engine.
$assemblies = 'Assembly-CSharp', 'Assembly-CSharp-firstpass', 'BehaviourDesignerRuntime'
$output = Join-Path $RepoDir 'decompiled'
$stamp = Join-Path $output 'source.txt'
$hash = ($assemblies | ForEach-Object { (Get-FileHash (Join-Path $managed "$_.dll") -Algorithm SHA256).Hash }) -join ' '

# Checked before writing anything, because the output must never be able to reach a commit.
git -C $RepoDir check-ignore -q 'decompiled/source.txt'
if ($LASTEXITCODE -ne 0) { throw 'decompiled/ is not ignored by git. Add it to .gitignore first.' }

if (-not $Force -and (Test-Path $stamp) -and (Get-Content $stamp -Raw).Trim() -eq $hash) {
    Write-Host "This game version is already decompiled in $output. Use -Force to do it again."
    return
}

# Written to a second folder first, so a cancelled run never leaves a half-finished result behind.
$partial = Join-Path $RepoDir 'decompiled.partial'
git -C $RepoDir check-ignore -q 'decompiled.partial/source.txt'
if ($LASTEXITCODE -ne 0) { throw 'decompiled.partial/ is not ignored by git. Add it to .gitignore first.' }
if (Test-Path $partial) { Remove-Item $partial -Recurse -Force }
New-Item -ItemType Directory $partial | Out-Null

$timer = [Diagnostics.Stopwatch]::StartNew()
$runs = foreach ($name in $assemblies) {
    $folder = Join-Path $partial $name
    New-Item -ItemType Directory $folder | Out-Null
    $arguments = ('"{0}"' -f (Join-Path $managed "$name.dll")), '--project', '--nested-directories', '--disable-updatecheck',
        '--referencepath', "`"$managed`"", '--outputdir', "`"$folder`""
    $process = Start-Process ilspycmd -ArgumentList $arguments -NoNewWindow -PassThru
    # Without reading the handle now, PowerShell forgets the exit code.
    $process.Handle | Out-Null
    [pscustomobject]@{ Name = $name; Process = $process }
}
$runs | ForEach-Object { $_.Process.WaitForExit() }
$failed = @($runs | Where-Object { $_.Process.ExitCode -ne 0 })
if ($failed.Count -gt 0) { throw "Decompiling failed: $($failed.Name -join ', ')" }

Set-Content (Join-Path $partial 'source.txt') $hash -Encoding ascii
if (Test-Path $output) { Remove-Item $output -Recurse -Force }
Move-Item $partial $output

$count = @(Get-ChildItem $output -Recurse -Filter *.cs).Count
Write-Host ('Decompiled {0} files in {1:n0} seconds to {2}' -f $count, $timer.Elapsed.TotalSeconds, $output)
