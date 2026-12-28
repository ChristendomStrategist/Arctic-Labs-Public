# Dev loop helpers. Dot-source:  . "<Mods folder>\Trivia TVI\tools\dev.ps1"
#
#   Restart-TVI [-NoBuild] [-Real] [-Loud]
#                                    build, deploy, launch, wait for "Mod.Init". Speech goes to
#                                    the log only (the user works with NVDA); -Loud speaks it
#   Cmd-TVI "ui main" "wait 500" ... write the .cmd file, wait until consumed, print new log lines
#   Log-TVI [-Tail 40]               show the log
#   Speech-TVI [-Since <line>]       only SPEAK lines
#
# Test runs launch the shipping exe directly, windowed, with -userdir pointing at
# a scratch profile, so they never touch the player's own saves or settings in
# %LOCALAPPDATA%\FifthGrader. -Real launches through Steam with the real profile.

$script:TviRepo = Split-Path -Parent $PSScriptRoot
$script:TviGame = "C:\Program Files (x86)\Steam\steamapps\common\AreYouSmarterThanA5thGrader"
$script:TviBin = Join-Path $TviGame "FifthGrader\Binaries\Win64"
$script:TviMod = Join-Path $TviBin "TriviaTVI"
$script:TviLog = Join-Path $TviMod "TriviaTVI.log"
$script:TviProfile = Join-Path $env:LOCALAPPDATA "Temp\TriviaTVI-testprofile"

function Get-TviLogLines {
    if (-not (Test-Path $TviLog)) { return @() }
    $fs = [System.IO.File]::Open($TviLog, 'Open', 'Read', 'ReadWrite')
    try {
        $sr = New-Object System.IO.StreamReader($fs)
        $text = $sr.ReadToEnd()
    } finally { $fs.Close() }
    return $text -split "`r?`n"
}

# The game takes the front window when it starts; whoever is at the computer gets theirs back.
if (-not ("TviFront.W" -as [type])) {
    Add-Type -Namespace TviFront -Name W -MemberDefinition @'
[DllImport("user32.dll")] public static extern System.IntPtr GetForegroundWindow();
[DllImport("user32.dll")] public static extern bool SetForegroundWindow(System.IntPtr h);
[DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(System.IntPtr h, out uint pid);
[DllImport("user32.dll")] static extern bool AttachThreadInput(uint a, uint b, bool on);
[DllImport("kernel32.dll")] static extern uint GetCurrentThreadId();
[DllImport("user32.dll")] static extern bool IsWindow(System.IntPtr h);
public static bool GiveBack(uint game, System.IntPtr to)
{
    uint pid; uint t = GetWindowThreadProcessId(GetForegroundWindow(), out pid);
    if (pid != game || to == System.IntPtr.Zero || !IsWindow(to)) return false;
    uint me = GetCurrentThreadId();
    AttachThreadInput(me, t, true);
    SetForegroundWindow(to);
    AttachThreadInput(me, t, false);
    return true;
}
'@
}

function Restart-TVI {
    param([switch]$NoBuild, [switch]$Real, [switch]$Loud, [int]$TimeoutSec = 180)
    if (-not $NoBuild) { & (Join-Path $TviRepo "scripts\Build-Mod.ps1") | Out-Host }
    & (Join-Path $TviRepo "scripts\Deploy-Mod.ps1") | Out-Host
    $start = Get-Date
    $front = [TviFront.W]::GetForegroundWindow()
    $proc = $null
    if ($Real) {
        Start-Process "steam://rungameid/1521160"
    } else {
        New-Item -ItemType Directory -Force $TviProfile | Out-Null
        $env:SteamAppId = "1521160"; $env:SteamGameId = "1521160"
        $env:TRIVIATVI_QUIET = $(if ($Loud) { $null } else { "1" })
        $proc = Start-Process -PassThru -FilePath (Join-Path $TviBin "FifthGrader-Win64-Shipping.exe") `
            -ArgumentList @("-windowed", "-ResX=1280", "-ResY=720", "-userdir=`"$TviProfile`"") `
            -WorkingDirectory $TviBin
        $env:TRIVIATVI_QUIET = $null
    }
    while (((Get-Date) - $start).TotalSeconds -lt $TimeoutSec) {
        for ($i = 0; $i -lt 10; $i++) { Start-Sleep -Milliseconds 100; if ($proc) { [void][TviFront.W]::GiveBack([uint32]$proc.Id, $front) } }
        if ((Test-Path $TviLog) -and (Get-Item $TviLog).LastWriteTime -gt $start) {
            $lines = Get-TviLogLines
            if ($lines | Select-String -SimpleMatch "Mod.Init") {
                $lines | Out-Host
                for ($i = 0; $i -lt 30; $i++) { Start-Sleep -Milliseconds 100; if ($proc) { [void][TviFront.W]::GiveBack([uint32]$proc.Id, $front) } }
                return
            }
            if ($lines | Select-String -SimpleMatch "ERROR") { $lines | Out-Host }
        }
        if (Test-Path (Join-Path $TviBin "TriviaTVI-boot-error.txt")) {
            Get-Content (Join-Path $TviBin "TriviaTVI-boot-error.txt") | Out-Host
        }
    }
    Write-Host "Timed out waiting for Mod.Init"
    Get-TviLogLines | Select-Object -Last 30 | Out-Host
}

function Cmd-TVI {
    [CmdletBinding(PositionalBinding = $false)]
    param([Parameter(ValueFromRemainingArguments = $true)][string[]]$Lines, [int]$SettleMs = 600)
    # A minimized game is paused: bring it back (behind other windows) first.
    if (-not ($Lines -contains "unpause")) {
        $p = Get-Process FifthGrader-Win64-Shipping -ErrorAction SilentlyContinue
        if ($p -and ("TviWin.U" -as [type]) -and [TviWin.U]::IsIconic($p.MainWindowHandle)) { Wake-TVI | Out-Host }
        elseif ($p -and -not ("TviWin.U" -as [type])) { Wake-TVI | Out-Null }
    }
    $before = (Get-TviLogLines).Count
    $cmd = Join-Path $TviMod "TriviaTVI.cmd"
    [System.IO.File]::WriteAllLines($cmd, $Lines)
    $t = Get-Date
    while ((Test-Path $cmd) -and ((Get-Date) - $t).TotalSeconds -lt 30) { Start-Sleep -Milliseconds 100 }
    if (Test-Path $cmd) { Write-Host "command not consumed (game not ticking?)"; return }
    # wait for 'wait' lines to finish
    $waits = ($Lines | Where-Object { $_ -match '^wait (\d+)' } | ForEach-Object { [int]($_ -replace '^wait ', '') } | Measure-Object -Sum).Sum
    Start-Sleep -Milliseconds ([int]$waits + $SettleMs)
    $all = Get-TviLogLines
    $all | Select-Object -Skip $before | Out-Host
}

# From a fresh launch: wait for "Press any button", press Enter, wait for the main menu.
function Menu-TVI {
    param([int]$TimeoutSec = 90)
    $t = Get-Date
    while (((Get-Date) - $t).TotalSeconds -lt $TimeoutSec) {
        Start-Sleep 1
        if ((Get-TviLogLines | Select-String -SimpleMatch "Press any button").Count -gt 0) { break }
    }
    Start-Sleep 1
    Cmd-TVI "gamekey Return" -SettleMs 300 | Out-Null
    $t = Get-Date
    while (((Get-Date) - $t).TotalSeconds -lt 40) {
        Start-Sleep 1
        if ((Get-TviLogLines | Select-String -SimpleMatch "screen WBP_MainMenuListVertical_C").Count -gt 0) { Write-Host "Main menu."; return }
    }
    Write-Host "Timed out waiting for the main menu."
}

# The game pauses when its window loses focus (or is minimized). Bring it back
# without taking focus: restore it behind every other window, then unpause.
function Wake-TVI {
    if (-not ("TviWin.U" -as [type])) {
        Add-Type -Namespace TviWin -Name U -MemberDefinition @'
[DllImport("user32.dll")] public static extern bool IsIconic(IntPtr h);
[DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr h, int c);
[DllImport("user32.dll")] public static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int cx, int cy, uint f);
'@
    }
    $p = Get-Process FifthGrader-Win64-Shipping -ErrorAction SilentlyContinue
    if (-not $p) { Write-Host "game not running"; return }
    $h = $p.MainWindowHandle
    if ([TviWin.U]::IsIconic($h)) { [TviWin.U]::ShowWindow($h, 4) | Out-Null }   # SW_SHOWNOACTIVATE
    [TviWin.U]::SetWindowPos($h, [IntPtr]1, 0, 0, 0, 0, 0x0013) | Out-Null       # HWND_BOTTOM, no move/size/activate
    Cmd-TVI "unpause" -SettleMs 200 | Select-String "unpause:" | ForEach-Object { $_.Line.Trim() }
}

function Log-TVI { param([int]$Tail = 40) Get-TviLogLines | Select-Object -Last $Tail }

function Speech-TVI { param([int]$Tail = 40) Get-TviLogLines | Where-Object { $_ -match 'SPEAK|KEY|SCRN' } | Select-Object -Last $Tail }

function Dump-TVI { param([string]$Name) Get-Content (Join-Path $TviMod "dump\$Name.txt") }

function Stop-TVI { Get-Process FifthGrader-Win64-Shipping, FifthGrader -ErrorAction SilentlyContinue | Stop-Process -Force }
