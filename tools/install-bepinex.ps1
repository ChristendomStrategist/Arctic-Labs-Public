# Dev helper: lays BepInEx 5 (x86) into the 911 Operator folder. Reversible with -Uninstall.
param(
    [string]$Game = 'C:\Program Files (x86)\Steam\steamapps\common\911 Operator',
    [switch]$Uninstall
)
$ErrorActionPreference = 'Stop'
$src = Join-Path $PSScriptRoot '..\vendor\BepInEx5-x86'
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
Get-ChildItem -LiteralPath (Join-Path $src 'BepInEx\core') -Force | Copy-Item -Destination $core -Recurse -Force
New-Item -ItemType Directory -Force (Join-Path $Game 'BepInEx\plugins') | Out-Null
# The default entrypoint (Application) loads too early for Unity 5.4: scene scripts come up missing.
New-Item -ItemType Directory -Force (Join-Path $Game 'BepInEx\config') | Out-Null
Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'BepInEx.cfg') -Destination (Join-Path $Game 'BepInEx\config\BepInEx.cfg') -Force
Get-ChildItem -LiteralPath $Game -Recurse -File | Unblock-File
'BepInEx installed in ' + $Game
