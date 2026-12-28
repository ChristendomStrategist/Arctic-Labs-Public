# Dev helper: lays BepInEx 5 (x64) into the 112 Operator folder. Reversible with -Uninstall.
param(
    [string]$Game = 'C:\Program Files (x86)\Steam\steamapps\common\112 Operator',
    [switch]$Uninstall
)
$ErrorActionPreference = 'Stop'
$src = Join-Path $PSScriptRoot '..\vendor\BepInEx5-x64'
if ($Uninstall) {
    foreach ($p in 'winhttp.dll', 'doorstop_config.ini', '.doorstop_version', 'BepInEx') {
        $t = Join-Path $Game $p
        if (Test-Path -LiteralPath $t) { Remove-Item -LiteralPath $t -Recurse -Force }
    }
    'BepInEx removed'
    return
}
foreach ($f in 'winhttp.dll', 'doorstop_config.ini', '.doorstop_version') {
    Copy-Item -LiteralPath (Join-Path $src $f) -Destination $Game -Force
}
$core = Join-Path $Game 'BepInEx\core'
New-Item -ItemType Directory -Force $core | Out-Null
Get-ChildItem -LiteralPath (Join-Path $src 'BepInEx\core') -Force | Where-Object { $_.Extension -ne '.xml' } | Copy-Item -Destination $core -Recurse -Force
New-Item -ItemType Directory -Force (Join-Path $Game 'BepInEx\plugins') | Out-Null
Get-ChildItem -LiteralPath $Game -File | Unblock-File
Get-ChildItem -LiteralPath (Join-Path $Game 'BepInEx') -Recurse -File | Unblock-File
'BepInEx installed in ' + $Game
