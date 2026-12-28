# Dev loop for Accessible Operator II.
#   dev.ps1 start            launch directly (Steam must be running), wait for first tick
#   dev.ps1 stop             close the game (window close first, then kill)
#   dev.ps1 cmd "key Down" "wait 300" ...   send dev-channel lines, wait until consumed
#   dev.ps1 log [n]          last n log lines (default 40)
#   dev.ps1 speak [n]        last n SPEAK lines
#   dev.ps1 file <name>      print AccessibleOperatorII.<name>.txt (dump.ui, items.cur, ...)
param([Parameter(Position = 0)][string]$Action = 'log', [Parameter(Position = 1, ValueFromRemainingArguments = $true)][string[]]$Rest)
$Game = 'C:\Program Files (x86)\Steam\steamapps\common\112 Operator'
$Exe = 'Operator 112'
$AppId = '793460'
$LogPath = Join-Path $Game 'AccessibleOperatorII.log'
$CmdPath = Join-Path $Game 'AccessibleOperatorII.cmd'

function Read-ModLog {
    if (-not (Test-Path -LiteralPath $LogPath)) { return @() }
    $fs = [IO.File]::Open($LogPath, 'Open', 'Read', 'ReadWrite,Delete')
    try { $sr = New-Object IO.StreamReader($fs); $t = $sr.ReadToEnd() } finally { $fs.Close() }
    return $t -split "`r?`n"
}

switch ($Action) {
    'start' {
        if (Get-Process $Exe -ErrorAction SilentlyContinue) { 'already running'; return }
        $before = if (Test-Path -LiteralPath $LogPath) { (Get-Item -LiteralPath $LogPath).LastWriteTime } else { [datetime]::MinValue }
        # Mute from the first frame: the start-up line would otherwise talk over the user's screen reader.
        if ($Rest -contains 'muted') { Set-Content -LiteralPath $CmdPath -Value 'mute' -Encoding UTF8 }
        # Shell launch with the Steam ids in this process's environment: the child inherits them,
        # and its console chatter does not land in this window.
        foreach ($v in 'SteamAppId', 'SteamGameId', 'SteamOverlayGameId') { Set-Item -Path "env:$v" -Value $AppId }
        $proc = Start-Process -FilePath (Join-Path $Game ($Exe + '.exe')) -WorkingDirectory $Game -PassThru
        $deadline = (Get-Date).AddSeconds(150)
        while ((Get-Date) -lt $deadline) {
            Start-Sleep -Milliseconds 1000
            if ($proc.HasExited) { "game exited with code $($proc.ExitCode)"; return }
            if ((Test-Path -LiteralPath $LogPath) -and (Get-Item -LiteralPath $LogPath).LastWriteTime -gt $before) {
                $l = Read-ModLog
                if ($l -match 'first tick') { Start-Sleep -Milliseconds 1500; 'started'; Read-ModLog | Select-Object -Last 15; return }
            }
        }
        'timeout waiting for first tick'
        Read-ModLog | Select-Object -Last 20
    }
    'stop' {
        $p = Get-Process $Exe -ErrorAction SilentlyContinue
        if ($p) {
            [void]$p.CloseMainWindow()
            if (-not $p.WaitForExit(15000)) { $p | Stop-Process -Force }
        }
        'stopped'
    }
    'cmd' {
        $mark = (Read-ModLog).Count
        Set-Content -LiteralPath $CmdPath -Value $Rest -Encoding UTF8
        $deadline = (Get-Date).AddSeconds(30)
        while ((Test-Path -LiteralPath $CmdPath) -and (Get-Date) -lt $deadline) { Start-Sleep -Milliseconds 100 }
        # let queued keys and waits run
        $waitMs = 600
        foreach ($r in $Rest) { if ($r -match '^wait (\d+)') { $waitMs += [int]$Matches[1] } elseif ($r -match '^key ') { $waitMs += 60 } }
        Start-Sleep -Milliseconds $waitMs
        $l = Read-ModLog
        if ($l.Count -gt $mark) { $l[$mark..($l.Count - 1)] }
    }
    'reload' {
        # Build, then load the new DLL into the running game (dev only: the old copy unpatches itself).
        $root = Split-Path $PSScriptRoot -Parent
        & py (Join-Path $root 'build.py') | Select-Object -Last 3
        if ($LASTEXITCODE -ne 0) { 'build failed'; return }
        $mark = (Read-ModLog).Count
        Set-Content -LiteralPath $CmdPath -Value ('reload ' + (Join-Path $root 'dist\AccessibleOperatorII.dll')) -Encoding UTF8
        Start-Sleep -Milliseconds 1500
        $l = Read-ModLog
        if ($l.Count -gt $mark) { $l[$mark..($l.Count - 1)] }
    }
    'log' { $n = if ($Rest) { [int]$Rest[0] } else { 40 }; Read-ModLog | Select-Object -Last $n }
    'speak' { $n = if ($Rest) { [int]$Rest[0] } else { 20 }; Read-ModLog | Where-Object { $_ -match ' SPEAK' } | Select-Object -Last $n }
    'file' { Get-Content -Encoding UTF8 -LiteralPath (Join-Path $Game ('AccessibleOperatorII.' + $Rest[0] + '.txt')) }
}
