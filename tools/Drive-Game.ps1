# Auto-player for test runs: answers with -Answer, skips segments, picks subjects in $prefer order,
# confirms number lines and maps, and stops on -Stop (a log regex) or a screen it does not know.
# It reacts only to log lines written after it starts: -Back N replays the last N lines
# (a question already waiting is otherwise never answered).
# -First: the subject to pick when it is offered (Math and Measurements have the number lines).
# -Right: the right answers, as far as the test build can tell (quiet test mode only).
#   & "<Mods folder>\Trivia TVI\tools\Drive-Game.ps1" -Sec 540 -Stop 'SCRN  map ' -Back 3
param([int]$Sec = 500, [string]$Stop = 'SCRN  map |LocationPicker', [int]$Answer = 1, [int]$Back = 0, [switch]$Right, [string]$First = '')
$acted = Get-Date
$events = 'keyed WBP_MultipleChoiceWidget_C: 1,|screen WBP_SkipUI_C|screen WBP_PickSubjectWidget_C|SCRN  number line [-0-9]|SCRN  map |screen WBP_AddPointsUI_C|screen WBP_'
. "$PSScriptRoot\dev.ps1"
$prefer = @(if ($First) { $First }) + @('Geography', 'Social Studies', 'History', 'Life Sciences', 'Life Science', 'Earth Sciences', 'Physical Sciences', 'Arts', 'Music', 'Humanities', 'Measurements')
$t = Get-Date
$seen = @(Get-TviLogLines | Where-Object { $_ -ne '' }).Count - $Back
while (((Get-Date) - $t).TotalSeconds -lt $Sec) {
    Start-Sleep -Milliseconds 800
    $all = @(Get-TviLogLines | Where-Object { $_ -ne '' })
    # Nothing done for half a minute: the prompt came up before this script looked. Look again.
    if (((Get-Date) - $acted).TotalSeconds -gt 30) {
        for ($i = $all.Count - 1; $i -gt 0; $i--) { if ($all[$i] -match $events) { $seen = $i; break } }
        $acted = Get-Date
    }
    if ($all.Count -le $seen) { continue }
    $new = @($all[$seen..($all.Count - 1)])
    $seen = $all.Count
    foreach ($l in $new) { if ($l -match 'SCRN  screen|question:|keyed|EXC|ERROR|number line|SCRN  map |Plus|Medal|SPEAK') { Write-Output $l } }
    if (($new -join "`n") -match $Stop) { Write-Output 'STOP'; return }
    # Act on the latest event only.
    $ev = $new | Where-Object { $_ -match $events } | Select-Object -Last 1
    if (-not $ev) { continue }
    $acted = Get-Date
    if ($ev -match 'keyed') {
        Start-Sleep 1
        $a = $Answer
        if ($Right) {
            Cmd-TVI 'rightanswer' -SettleMs 400 | Out-Null
            $said = @(Get-TviLogLines | Where-Object { $_ -match 'rightanswer: \d' }) | Select-Object -Last 1
            if ($said -match 'rightanswer: ([1-9])') { $a = $Matches[1] }
        }
        Cmd-TVI "hold $a 1500" -SettleMs 100 | Out-Null
    }
    elseif ($ev -match 'number line|AddPointsUI|SCRN  map ') { Start-Sleep 1; if ($Right -and $ev -match 'SCRN  map ') { Cmd-TVI 'rightanswer' -SettleMs 1200 | Out-Null }; Cmd-TVI 'hold Return 1500' -SettleMs 100 | Out-Null }
    # Multiplayer: "Standard Gamer, choose a subject. Okay." and whose turn it is.
    elseif ($ev -match 'screen WBP_(PlayerChooseSubjectWidget|PlayerTurnWidget)_C') { Start-Sleep 1; Cmd-TVI 'gamekey Return' -SettleMs 100 | Out-Null }
    elseif ($ev -match 'screen WBP_' -and $ev -notmatch 'SkipUI|PickSubject') { Write-Output "UNHANDLED $ev"; return }
    elseif ($ev -match 'SkipUI') { Cmd-TVI 'hold Return 1200' -SettleMs 100 | Out-Null }
    else {
        Start-Sleep 3
        Cmd-TVI 'key Shift+F3' -SettleMs 500 | Out-Null
        $line = @(Get-TviLogLines | Where-Object { $_ -match 'SPEAK ! Choose a Category' }) | Select-Object -Last 1
        $subs = @((($line -replace '.*Choose a Category\. ', '') -replace '\.$', '') -split '\. ' | Where-Object { $_ -notmatch 'Grade' })
        $idx = 0
        foreach ($p in $prefer) { $i = [Array]::IndexOf($subs, $p); if ($i -ge 0) { $idx = $i; break } }
        Write-Output "subjects: $($subs -join ' | ') -> $idx"
        for ($k = 0; $k -lt $idx; $k++) { Cmd-TVI 'gamekey Right' -SettleMs 400 | Out-Null }
        Cmd-TVI 'hold Return 1500' -SettleMs 300 | Out-Null
    }
    # Lines written while acting are read on the next round: a prompt that came up
    # right after the action (the answers after "it's time to answer") is not lost.
}
Write-Output 'TIMEOUT'
