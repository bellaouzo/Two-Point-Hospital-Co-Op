<#
.SYNOPSIS
Installs the pinned BepInEx version into a separate development copy of the game.

.DESCRIPTION
Copy your game folder first and set that copy as GameDir in TphCoop.local.props.
Never run this on your normal game folder.
#>
param(
    # Confirms that GameDir is a separate copy. Only needed the first time.
    [switch]$IsSeparateCopy
)

. "$PSScriptRoot\common.ps1"

$version = '5.4.23.6'
$sha256 = '6c57a714a892efb4e9e1fef63d608a3391f30ec984031c465404e4ee381a0755'
$url = "https://github.com/BepInEx/BepInEx/releases/download/v$version/BepInEx_win_x64_$version.zip"

$game = Get-GameDir
$marker = Join-Path $game 'tphcoop-dev-copy.txt'
if (-not (Test-Path $marker) -and -not $IsSeparateCopy) {
    throw "This changes files in '$game'. If that is a separate copy, run again with -IsSeparateCopy."
}

$temp = Join-Path ([IO.Path]::GetTempPath()) ("tphcoop-" + [Guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory $temp | Out-Null
try {
    $zip = Join-Path $temp 'loader.zip'
    [Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12
    $ProgressPreference = 'SilentlyContinue'
    Invoke-WebRequest $url -OutFile $zip -UseBasicParsing

    $actual = (Get-FileHash $zip -Algorithm SHA256).Hash
    if ($actual -ne $sha256) { throw "Checksum mismatch for ${url}: $actual" }

    Expand-Archive $zip $game -Force
}
finally {
    Remove-Item $temp -Recurse -Force
}

# The game allows only one running copy. Testing co-op on one PC needs two.
$boot = Join-Path $game 'TPH_Data\boot.config'
$lines = [IO.File]::ReadAllLines($boot)
$kept = @($lines | Where-Object { $_ -notmatch '^single-instance' })
if ($kept.Count -ne $lines.Count) { [IO.File]::WriteAllLines($boot, [string[]]$kept) }

Set-Content $marker "Development copy for the co-op mod. BepInEx $version. Do not use for normal play." -Encoding ascii
Write-Host "BepInEx $version installed in $game"
