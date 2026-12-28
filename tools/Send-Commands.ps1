<#
.SYNOPSIS
  Development helper: send commands to a running Access Dragon Pass and print the log lines they produce.

.EXAMPLE
  tools\Send-Commands.ps1 "key Down Down Enter" "wait 1500" "key Ctrl+Shift+D"
#>
param([Parameter(ValueFromRemainingArguments = $true)][string[]]$Commands, [int]$WaitMs = 1500)
$g = "C:\Program Files (x86)\Steam\steamapps\common\King of Dragon Pass"
$log = Join-Path $g "AccessDragonPass.log"
$before = (Get-Content $log -Encoding UTF8 | Measure-Object -Line).Lines
Set-Content (Join-Path $g "AccessDragonPass.cmd") ($Commands -join "`r`n") -Encoding ASCII
$deadline = (Get-Date).AddSeconds(120)
while ((Get-Date) -lt $deadline) {
    $new = Get-Content $log -Encoding UTF8 | Select-Object -Skip $before
    if ($new -match "CMD done") { break }
    Start-Sleep -Milliseconds 200
}
Start-Sleep -Milliseconds $WaitMs
Get-Content $log -Encoding UTF8 | Select-Object -Skip $before
