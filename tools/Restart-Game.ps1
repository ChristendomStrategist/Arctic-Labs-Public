<#
.SYNOPSIS
  Development loop: build, deploy (closing the game), relaunch through Steam,
  and wait until the mod reports the main menu.
#>
param([switch]$NoBuild, [int]$TimeoutSec = 60)
$ErrorActionPreference = "Stop"
$repo = Split-Path -Parent $PSScriptRoot
$g = "C:\Program Files (x86)\Steam\steamapps\common\King of Dragon Pass"
if (-not $NoBuild) { & (Join-Path $repo "scripts\Build-Mod.ps1") | Out-Null }
& (Join-Path $repo "scripts\Deploy-Mod.ps1") -Kill | Out-Null
Start-Sleep 2
Start-Process "steam://rungameid/352220"
$log = Join-Path $g "AccessDragonPass.log"
$deadline = (Get-Date).AddSeconds($TimeoutSec)
Start-Sleep 5
while ((Get-Date) -lt $deadline) {
    if ((Test-Path $log) -and (Select-String -Path $log -Pattern "-> 'MenuController'" -Quiet)) { "Game at main menu."; exit 0 }
    Start-Sleep -Milliseconds 500
}
"Timed out waiting for the main menu."
Get-Content $log -Encoding UTF8 -Tail 20
