# Dev helper: the test pilot flies to a target by the steering sounds alone, from where the
# locomotive is or from a given spot. Prints what was said and how it ended; -Full adds each second.
param([Parameter(Mandatory = $true)][string]$Target, [int]$Seconds = 60, [string]$From = "", [switch]$Full)
$d = Join-Path $PSScriptRoot "dev.ps1"
$log = "C:\Program Files (x86)\Steam\steamapps\common\Sunless Skies\DarkestSkies.log"
$mark = (Get-Content $log).Count
$c = @()
if ($From) { $c += "tp $From"; $c += "wait 800" }
$c += "select $Target"; $c += "blind $Seconds"
[void](& $d cmd @c)
$end = (Get-Date).AddSeconds($Seconds + 12)
do {
    Start-Sleep -Milliseconds 700
    $l = Get-Content $log | Select-Object -Skip $mark
} until (($l -match "blind pilot done") -or (Get-Date) -gt $end)
$keep = if ($Full) { "SPEAK|ERR|INFO|selected|done|PILT" } else { "SPEAK|ERR|INFO|selected|done" }
$l | Select-String $keep | ForEach-Object { $_.Line.Substring(0, [Math]::Min(300, $_.Line.Length)) }
