# Dev loop for Darkest Skies.
#   dev.ps1 start [muted]    launch directly (Steam must be running), wait for the mod's first tick
#   dev.ps1 stop             close the game (window close first, then kill)
#   dev.ps1 restart [muted]  build, stop, start
#   dev.ps1 cmd "key Down" "wait 300" ...   send dev-channel lines, wait until consumed, print new log lines
#   dev.ps1 log [n]          last n log lines (default 40)
#   dev.ps1 speak [n]        last n SPEAK lines
#   dev.ps1 file <name>      print DarkestSkies.<name>.txt (dump.ui, items.cur, dump.props, ...)
#   dev.ps1 bep [n]          last n lines of BepInEx\LogOutput.log
param([Parameter(Position = 0)][string]$Action = 'log', [Parameter(Position = 1, ValueFromRemainingArguments = $true)][string[]]$Rest)
$Game = 'C:\Program Files (x86)\Steam\steamapps\common\Sunless Skies'
$Exe = 'Sunless Skies'
$AppId = '596970'
$LogPath = Join-Path $Game 'DarkestSkies.log'
$CmdPath = Join-Path $Game 'DarkestSkies.cmd'
$Root = Split-Path $PSScriptRoot -Parent

function Read-ModLog {
    if (-not (Test-Path -LiteralPath $LogPath)) { return @() }
    $fs = [IO.File]::Open($LogPath, 'Open', 'Read', 'ReadWrite,Delete')
    try { $sr = New-Object IO.StreamReader($fs); $t = $sr.ReadToEnd() } finally { $fs.Close() }
    return $t -split "`r?`n"
}

# The game takes the front window when it starts; whoever is at the computer gets theirs back at once.
Add-Type -Namespace DSFront -Name W -MemberDefinition @'
[DllImport("user32.dll")] public static extern System.IntPtr GetForegroundWindow();
[DllImport("user32.dll")] public static extern bool SetForegroundWindow(System.IntPtr h);
[DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(System.IntPtr h, out uint pid);
[DllImport("user32.dll")] public static extern bool AttachThreadInput(uint a, uint b, bool on);
[DllImport("kernel32.dll")] public static extern uint GetCurrentThreadId();
[DllImport("user32.dll")] static extern System.IntPtr GetWindow(System.IntPtr h, uint cmd);
[DllImport("user32.dll")] static extern bool IsWindow(System.IntPtr h);
[DllImport("user32.dll")] static extern bool IsWindowVisible(System.IntPtr h);
[DllImport("user32.dll")] static extern bool IsIconic(System.IntPtr h);
[DllImport("user32.dll")] static extern int GetWindowTextLength(System.IntPtr h);
public static uint PidOf(System.IntPtr h) { uint p; GetWindowThreadProcessId(h, out p); return p; }
// The window that was in front, or the next one behind the game when that is gone or was the game itself.
public static bool GiveBack(uint game, System.IntPtr to)
{
    System.IntPtr front = GetForegroundWindow();
    uint pid; uint t = GetWindowThreadProcessId(front, out pid);
    if (pid != game) return false;
    if (to == System.IntPtr.Zero || !IsWindow(to) || !IsWindowVisible(to) || PidOf(to) == game)
    {
        to = front;
        while ((to = GetWindow(to, 2)) != System.IntPtr.Zero)
            if (IsWindowVisible(to) && !IsIconic(to) && GetWindowTextLength(to) > 0 && PidOf(to) != game) break;
        if (to == System.IntPtr.Zero) return false;
    }
    uint me = GetCurrentThreadId();
    AttachThreadInput(me, t, true);
    SetForegroundWindow(to);
    AttachThreadInput(me, t, false);
    return true;
}
'@ -ErrorAction SilentlyContinue

function Start-Game([bool]$muted) {
    if (Get-Process $Exe -ErrorAction SilentlyContinue) { 'already running'; return }
    $flag = Join-Path $Game 'DarkestSkies.dev.flag'
    if (-not (Test-Path -LiteralPath $flag)) { Set-Content -LiteralPath $flag -Value 'dev' }
    $before = if (Test-Path -LiteralPath $LogPath) { (Get-Item -LiteralPath $LogPath).LastWriteTime } else { [datetime]::MinValue }
    # Mute from the first frame: the start-up line would otherwise talk over the user's screen reader.
    if ($muted) { Set-Content -LiteralPath $CmdPath -Value 'mute' -Encoding UTF8 }
    foreach ($v in 'SteamAppId', 'SteamGameId', 'SteamOverlayGameId') { Set-Item -Path "env:$v" -Value $AppId }
    $front = [DSFront.W]::GetForegroundWindow(); $gaveBack = 0
    $proc = Start-Process -FilePath (Join-Path $Game ($Exe + '.exe')) -WorkingDirectory $Game -PassThru
    $deadline = (Get-Date).AddSeconds(180)
    while ((Get-Date) -lt $deadline) {
        for ($i = 0; $i -lt 10; $i++) { Start-Sleep -Milliseconds 100; if ([DSFront.W]::GiveBack([uint32]$proc.Id, $front)) { $gaveBack++ } }
        if ($proc.HasExited) { "game exited with code $($proc.ExitCode)"; return }
        if ((Test-Path -LiteralPath $LogPath) -and (Get-Item -LiteralPath $LogPath).LastWriteTime -gt $before) {
            $l = Read-ModLog
            if ($l -match 'first tick') { for ($i = 0; $i -lt 30; $i++) { Start-Sleep -Milliseconds 100; if ([DSFront.W]::GiveBack([uint32]$proc.Id, $front)) { $gaveBack++ } }; 'started'; "front window given back $gaveBack times"; Read-ModLog | Select-Object -Last 15; return }
        }
    }
    'timeout waiting for first tick'
    Read-ModLog | Select-Object -Last 20
}

function Stop-Game {
    $p = Get-Process $Exe -ErrorAction SilentlyContinue
    if ($p) {
        [void]$p.CloseMainWindow()
        if (-not $p.WaitForExit(10000)) { $p | Stop-Process -Force; Start-Sleep -Milliseconds 500 }
    }
    'stopped'
}

switch ($Action) {
    'start' { Start-Game ($Rest -contains 'muted') }
    'stop' { Stop-Game }
    'restart' {
        Stop-Game
        & py (Join-Path $Root 'build.py') | Select-Object -Last 12
        if ($LASTEXITCODE -ne 0) { 'build failed'; return }
        Start-Game ($Rest -contains 'muted')
    }
    'cmd' {
        $gp = Get-Process $Exe -ErrorAction SilentlyContinue | Select-Object -First 1
        if ($gp) { [void][DSFront.W]::GiveBack([uint32]$gp.Id, [IntPtr]::Zero) }
        $mark = (Read-ModLog).Count
        $tag = [guid]::NewGuid().ToString('N').Substring(0, 8)
        Set-Content -LiteralPath $CmdPath -Value (@($Rest) + "mark $tag") -Encoding UTF8
        $deadline = (Get-Date).AddSeconds(30)
        while ((Test-Path -LiteralPath $CmdPath) -and (Get-Date) -lt $deadline) { Start-Sleep -Milliseconds 100 }
        # The queue ends with a mark; wait for the mod to reach it, then a little longer
        # for the speech the last command caused.
        $limitMs = 20000
        foreach ($r in $Rest) {
            if ($r -match '^wait (\d+)') { $limitMs += [int]$Matches[1] }
            elseif ($r -match '^waitscreen \S+ (\d+)') { $limitMs += [int]$Matches[1] }
            elseif ($r -match '^waitscreen') { $limitMs += 30000 }
        }
        $end = (Get-Date).AddMilliseconds($limitMs)
        while ((Get-Date) -lt $end) {
            Start-Sleep -Milliseconds 250
            $t = Read-ModLog
            if ($t.Count -gt $mark -and ($t[$mark..($t.Count - 1)] -match ('CMD  mark ' + $tag + '$'))) { break }
        }
        Start-Sleep -Milliseconds 700
        $l = Read-ModLog
        if ($l.Count -gt $mark) { $l[$mark..($l.Count - 1)] }
    }
    'log' { $n = if ($Rest) { [int]$Rest[0] } else { 40 }; Read-ModLog | Select-Object -Last $n }
    'speak' { $n = if ($Rest) { [int]$Rest[0] } else { 20 }; Read-ModLog | Where-Object { $_ -match ' SPEAK' } | Select-Object -Last $n }
    'file' { Get-Content -Encoding UTF8 -LiteralPath (Join-Path $Game ('DarkestSkies.' + $Rest[0] + '.txt')) }
    'bep' { $n = if ($Rest) { [int]$Rest[0] } else { 40 }; Get-Content -LiteralPath (Join-Path $Game 'BepInEx\LogOutput.log') | Select-Object -Last $n }
}
