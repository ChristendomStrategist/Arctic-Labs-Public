# Dev helper: from the relay to the wreck with New Winchester picked: -Auto by autopilot, else by the cues alone.
param([switch]$Auto, [int]$Times = 1)
$d = Join-Path $PSScriptRoot "dev.ps1"
for ($i = 0; $i -lt $Times; $i++) {
    if (-not $Auto) { & (Join-Path $PSScriptRoot "relay.ps1"); & $d cmd "select New Winchester" "wait 5000" | Out-Null
        & (Join-Path $PSScriptRoot "blind.ps1") -Target "New Winchester" -Seconds 150 | Where-Object { $_ -cmatch "Hull|done|ERR" }; continue }
    & (Join-Path $PSScriptRoot "relay.ps1")
    $l = & $d cmd "select New Winchester" "wait 6000" "key End" "wait 70000" "ship"
    $l | Where-Object { $_ -cmatch "Hull|stopped|engaged|ERR|stuck" } | ForEach-Object { $_.Substring(0, [Math]::Min(160, $_.Length)) }
    "blocked traces: " + @($l | Where-Object { $_ -match "BLOCKED" }).Count
}
