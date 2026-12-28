# Copies build\package\DarkestUnderworlds into the game folder and runs the installer
# (quietly) so HellHeist.dll carries the current loader. Stops the game first if it runs.
param(
    [string]$GameDir = "C:\Program Files (x86)\Steam\steamapps\common\Thousand Hells",
    [switch]$NoInstaller
)
$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot
$pkg = Join-Path $root "build\package\DarkestUnderworlds"
$dest = Join-Path $GameDir "DarkestUnderworlds"

$running = Get-Process -Name ThousandHells -ErrorAction SilentlyContinue
if ($running) {
    $running | Stop-Process -Force
    Start-Sleep -Milliseconds 1500
}
New-Item -ItemType Directory -Force $dest | Out-Null
Copy-Item (Join-Path $pkg "*") $dest -Force
if (-not $NoInstaller) {
    & (Join-Path $dest "DarkestUnderworldsInstaller.exe") --quiet
    if ($LASTEXITCODE -ne 0) { throw "installer failed with $LASTEXITCODE" }
}
