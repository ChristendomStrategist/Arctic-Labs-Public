# Dev helper: wreck.ps1 (armed ship), then the autopilot to New Winchester through the
# wreckage barricade, answering Captain Whitlock's summons on the way. Checks the barrier shooting.
param([string]$Target = "New Winchester")
& (Join-Path $PSScriptRoot "wreck.ps1")
$d = Join-Path $PSScriptRoot "dev.ps1"
& $d cmd "select $Target" "wait 300" "key End" "waitscreen main 40000" "wait 1500" `
    "key down" "key Enter" "wait 3500" "key down" "key Enter" "wait 3500" "key Enter" "wait 3000" "key Enter" "wait 3000" "key Enter" `
    "waitscreen none 8000" "wait 120000" "ship" |
    Where-Object { $_ -notmatch "AP   Route|AP   Slot" } |
    Select-String "SPEAK|SCRN|ERR|waitscreen|autopilot|AP   Shoot|ship pos" | ForEach-Object { $_.Line -replace ' cam=.*$', '' } |
    ForEach-Object { $_.Substring(0, [Math]::Min(220, $_.Length)) }
