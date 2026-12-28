# Dev helper: wreck.ps1 (armed ship), then Captain Whitlock's summons, then a jump to
# New Winchester's dock and the docking itself. Leaves the game docked at New Winchester.
& (Join-Path $PSScriptRoot "wreck.ps1")
$d = Join-Path $PSScriptRoot "dev.ps1"
& $d cmd "waitscreen main 40000" "wait 1500" `
    "key down" "key Enter" "wait 3500" "key down" "key Enter" "wait 3500" "key Enter" "wait 3000" "key Enter" "wait 3000" "key Enter" `
    "waitscreen none 8000" "wait 1000" "tp 212 -544 300" "wait 2000" "interact port" "wait 15000" "screen" |
    Select-String "SCRN|ERR|waitscreen|interact" | ForEach-Object { $_.Line }
