# Presses game keys one by one and prints what the mod said after each (test runs).
#   Walk-Game.ps1 Return Down Down "hold Return 1500" "key F3" -Ms 900
# A bare word is a key posted to the game; anything with a space is a dev command as it is.
[CmdletBinding(PositionalBinding = $false)]
param([Parameter(ValueFromRemainingArguments = $true)][string[]]$Keys, [int]$Ms = 900, [switch]$All)
. (Join-Path $PSScriptRoot 'dev.ps1')
Wake-TVI | Out-Null
foreach ($k in $Keys) {
    $before = @(Get-TviLogLines | Where-Object { $_ -ne '' }).Count
    $line = if ($k -match ' ' -or $k -cmatch '^(mapsurvey|mapscan|prompts|subparts|ui)$') { $k } else { "gamekey $k" }
    $cmd = Join-Path $TviMod 'TriviaTVI.cmd'
    [IO.File]::WriteAllLines($cmd, @($line))
    $t = Get-Date
    while ((Test-Path $cmd) -and ((Get-Date) - $t).TotalSeconds -lt 10) { Start-Sleep -Milliseconds 50 }
    Start-Sleep -Milliseconds $Ms
    if ($line -match '^hold \S+ (\d+)') { Start-Sleep -Milliseconds ([int]$Matches[1]) }
    Write-Output "> $k"
    $new = @(Get-TviLogLines | Where-Object { $_ -ne '' }) | Select-Object -Skip $before
    foreach ($l in $new) { if ($All -or $l -match 'SPEAK|SCRN|EXC|ERROR|WARN|overlay') { Write-Output ('    ' + ($l -replace '^\s*[\d.]+ \[\s*\d+\]\s*', '')) } }
}

