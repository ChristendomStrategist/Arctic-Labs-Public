# Dev helper: put back the start of the voyage (testsaves\start), restart muted and continue it.
# It writes to the player's save folder: move their captains aside first and put them back after.
param([string]$Save = (Join-Path (Split-Path $PSScriptRoot) "testsaves\start\Lineage-1"))
$live = Join-Path $env:USERPROFILE "AppData\LocalLow\Failbetter Games\Sunless Skies\storage\characterrepository\Lineage-1"
$d = Join-Path $PSScriptRoot "dev.ps1"
& $d restart muted | Select-Object -First 12 | Where-Object { $_ -match "BUILD|error|started|timeout|exited" }
if (-not (Get-Process "Sunless Skies" -ErrorAction SilentlyContinue)) { "not running"; return }
Copy-Item (Join-Path $Save "*") $live -Force
& $d cmd "waitscreen title 30000" "key Enter" "wait 14000" "ship" |
    Select-String "ERR|waitscreen|grid|ship pos" | ForEach-Object { $_.Line -replace ' cam=.*$', '' }
