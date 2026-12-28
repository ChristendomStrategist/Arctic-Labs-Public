# Dev helper: put back the saved "docked at New Winchester" game, restart muted and continue it.
# The copy lives in testsaves\port (made after the first docking); pass -Save to use another.
param([string]$Save = (Join-Path (Split-Path $PSScriptRoot) "testsaves\port\Lineage-1"))
$live = Join-Path $env:USERPROFILE "AppData\LocalLow\Failbetter Games\Sunless Skies\storage\characterrepository\Lineage-1"
$d = Join-Path $PSScriptRoot "dev.ps1"
& $d restart muted | Select-Object -Last 1
Copy-Item (Join-Path $Save "*") $live -Force
& $d cmd "waitscreen title 30000" "key Enter" "waitscreen main 30000" "wait 3000" |
    Select-String "SCRN|ERR|waitscreen|SPEAK" | ForEach-Object { $_.Line.Substring(0, [Math]::Min(400, $_.Line.Length)) }
