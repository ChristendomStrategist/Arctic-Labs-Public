# Dev helper: the captain just out of the Blue Kingdom relay (testsaves\relay), docked there with its story
# done, then undocked: the spot where the first long test flight went wrong. Muted.
$live = Join-Path $env:USERPROFILE "AppData\LocalLow\Failbetter Games\Sunless Skies\storage\characterrepository\Lineage-5"
$d = Join-Path $PSScriptRoot "dev.ps1"
& $d stop | Out-Null
if (-not (Test-Path $live)) { New-Item -ItemType Directory $live | Out-Null }
Copy-Item (Join-Path (Split-Path $PSScriptRoot) "testsaves\relay\Lineage-5\*") $live -Recurse -Force
& $d restart muted | Where-Object { $_ -match "BUILD|error|started|timeout|exited" }
& $d cmd "waitscreen title 30000" "wait 500" "key Enter" "waitscreen main 30000" "wait 1500" "key End" "wait 300" "key Enter" "wait 3500" "key Enter" "wait 3000" "ship" |
    Select-String "ERR|ship pos" | ForEach-Object { $_.Line -replace ' up=.* dock=', ' dock=' -replace ' cruise=.*$', '' }
