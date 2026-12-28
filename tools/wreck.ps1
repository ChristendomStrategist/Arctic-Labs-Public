# Dev helper: restart the game muted, start a new voyage, fly to the Ozymandias wreck,
# play its story (repairs, the 'Jerusalem' cannon, the bat) and leave the ship armed beside it.
# Starts from testsaves\start (the new captain at the voyage's start); pass -Save to use another.
param([string]$Save = (Join-Path (Split-Path $PSScriptRoot) "testsaves\start\Lineage-1"))
$live = Join-Path $env:USERPROFILE "AppData\LocalLow\Failbetter Games\Sunless Skies\storage\characterrepository\Lineage-1"
$d = Join-Path $PSScriptRoot "dev.ps1"
if (-not (Test-Path $live)) { New-Item -ItemType Directory $live | Out-Null }
& $d restart muted | Where-Object { $_ -match "BUILD|error|started|timeout|exited" }
Copy-Item (Join-Path $Save "*") $live -Force
& $d cmd "waitscreen title 30000" "key Enter" "wait 12000" "tp 2700 1000 90" "wait 2500" `
    "key pgdn Shift" "key pgdn Shift" "key pgdn" "key pgdn" "key End" "wait 14000" `
    "interact" "waitscreen main 8000" "wait 1500" `
    "key Enter" "wait 3500" "key Enter" "wait 3500" "key Enter" "wait 3500" "key Enter" "wait 3500" `
    "key Enter" "wait 3500" "key End" "key Enter" "wait 3500" `
    "key Enter" "wait 3500" "key End" "key Enter" "wait 3500" `
    "key Enter" "wait 3500" "key End" "key Enter" "wait 3500" `
    "key End" "key Enter" "wait 3500" "key Enter" "waitscreen none 8000" "wait 1500" "ship" |
    Select-String "SCRN|ship pos|ERR|waitscreen" | ForEach-Object { $_.Line -replace ' cam=.*$', '' }
