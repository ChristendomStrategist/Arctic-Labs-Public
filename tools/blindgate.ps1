# Dev helper: wreck.ps1 (armed ship), then the test pilot to New Winchester by sound alone,
# through the wreckage barricade it has to shoot, answering Whitlock's summons on the way.
& (Join-Path $PSScriptRoot "wreck.ps1")
$d = Join-Path $PSScriptRoot "dev.ps1"
& $d cmd "select New Winchester" "blind 240" "waitscreen main 60000" "wait 1500" `
    "key down" "key Enter" "wait 3500" "key down" "key Enter" "wait 3500" "key Enter" "wait 3000" "key Enter" "wait 3000" "key Enter" `
    "waitscreen none 8000" "wait 170000" "guide" "ship" |
    Select-String "SPEAK|SCRN|ERR|waitscreen|guide|grid|done|ship pos" | ForEach-Object { $_.Line -replace ' cam=.*$', '' } |
    ForEach-Object { $_.Substring(0, [Math]::Min(230, $_.Length)) }
