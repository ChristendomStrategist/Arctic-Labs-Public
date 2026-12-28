# Dev loop for Accessible Operator.
#   dev.ps1 start            launch directly (Steam must be running), press Play!, wait for first tick
#   dev.ps1 stop             close the game
#   dev.ps1 cmd "key Down" "wait 300" ...   send dev-channel lines, wait until consumed
#   dev.ps1 log [n]          last n log lines (default 40)
#   dev.ps1 speak [n]        last n SPEAK lines
#   dev.ps1 file <name>      print AccessibleOperator.<name>.txt (dump.ui, items.cur, ...)
param([Parameter(Position = 0)][string]$Action = 'log', [Parameter(Position = 1, ValueFromRemainingArguments = $true)][string[]]$Rest)
$Game = 'C:\Program Files (x86)\Steam\steamapps\common\911 Operator'
$LogPath = Join-Path $Game 'AccessibleOperator.log'
$CmdPath = Join-Path $Game 'AccessibleOperator.cmd'

function Read-ModLog {
    if (-not (Test-Path -LiteralPath $LogPath)) { return @() }
    $fs = [IO.File]::Open($LogPath, 'Open', 'Read', 'ReadWrite,Delete')
    try { $sr = New-Object IO.StreamReader($fs); $t = $sr.ReadToEnd() } finally { $fs.Close() }
    return $t -split "`r?`n"
}

switch ($Action) {
    'start' {
        # Direct launch: SteamStub accepts it when Steam is running and the
        # SteamAppId variables are set (without them 911.exe exits with 53).
        # Unity's "911 Operator Configuration" dialog comes first; Play! is pressed for us.
        Get-Process 911 -ErrorAction SilentlyContinue | Stop-Process -Force
        $before = if (Test-Path -LiteralPath $LogPath) { (Get-Item -LiteralPath $LogPath).LastWriteTime } else { [datetime]::MinValue }
        $psi = New-Object Diagnostics.ProcessStartInfo (Join-Path $Game '911.exe')
        $psi.WorkingDirectory = $Game; $psi.UseShellExecute = $false
        foreach ($v in 'SteamAppId', 'SteamGameId', 'SteamOverlayGameId') { $psi.EnvironmentVariables[$v] = '503560' }
        $proc = [Diagnostics.Process]::Start($psi)
        if (-not ('DevWin' -as [type])) {
            Add-Type 'using System; using System.Runtime.InteropServices; public static class DevWin { [DllImport("user32.dll")] public static extern bool PostMessage(IntPtr h, uint m, IntPtr w, IntPtr l); }'
        }
        $played = $false
        $deadline = (Get-Date).AddSeconds(120)
        while ((Get-Date) -lt $deadline) {
            Start-Sleep -Milliseconds 1000
            if ($proc.HasExited) { "game exited with code $($proc.ExitCode)"; return }
            $proc.Refresh()
            if (-not $played -and $proc.MainWindowTitle -eq '911 Operator Configuration') {
                [void][DevWin]::PostMessage($proc.MainWindowHandle, 0x111, [IntPtr]1, [IntPtr]::Zero)  # WM_COMMAND IDOK = Play!
                $played = $true
            }
            if ((Test-Path -LiteralPath $LogPath) -and (Get-Item -LiteralPath $LogPath).LastWriteTime -gt $before) {
                $l = Read-ModLog
                if ($l -match 'first tick') { Start-Sleep -Milliseconds 1500; 'started'; Read-ModLog | Select-Object -Last 15; return }
            }
        }
        'timeout waiting for first tick'
        Read-ModLog | Select-Object -Last 20
    }
    'stop' {
        Get-Process 911 -ErrorAction SilentlyContinue | Stop-Process -Force
        Start-Sleep -Milliseconds 1500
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
    'log' { $n = if ($Rest) { [int]$Rest[0] } else { 40 }; Read-ModLog | Select-Object -Last $n }
    'speak' { $n = if ($Rest) { [int]$Rest[0] } else { 20 }; Read-ModLog | Where-Object { $_ -match ' SPEAK' } | Select-Object -Last $n }
    'file' { Get-Content -Encoding UTF8 -LiteralPath (Join-Path $Game ('AccessibleOperator.' + $Rest[0] + '.txt')) }
}
