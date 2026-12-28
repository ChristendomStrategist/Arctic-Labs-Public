# Developer helpers. Dot-source:  . "<Mods folder>\Darkest Underworlds\scripts\dev.ps1"
#   Restart-DU [-NoBuild] [-DataDir d]  build, deploy (stops the game), launch via Steam (or directly
#                               with a test profile in d), wait for the mod
#   Cmd-DU "key Down" "wait 500" "items a"   run test commands, wait until consumed, print new log lines
#   Log-DU [n]                 last n log lines
#   Speech-DU                  SPEAK lines of this run
#   Items-DU name              show DarkestUnderworlds.items.<name>.txt
#   Dump-DU name [path]        dump the scene tree and show the file path
$script:DURoot = Split-Path -Parent $PSScriptRoot
$script:DUGame = "C:\Program Files (x86)\Steam\steamapps\common\Thousand Hells"
$script:DUMod = Join-Path $script:DUGame "DarkestUnderworlds"
$script:DULog = Join-Path $script:DUMod "DarkestUnderworlds.log"

function Restart-DU([switch]$NoBuild, [string]$DataDir = "") {
    if (-not $NoBuild) { & (Join-Path $script:DURoot "scripts\Build-Mod.ps1") | Out-Null }
    & (Join-Path $script:DURoot "scripts\Deploy-Mod.ps1")
    # The game is stopped now; only a log written after this moment is the new run's.
    $start = Get-Date
    if ($DataDir) {
        # A test profile: Godot keeps user:// under %APPDATA%, so the player's own save and
        # settings stay untouched. SteamAppId lets Steam accept a direct launch.
        New-Item -ItemType Directory -Force $DataDir | Out-Null
        $oldAppData = $env:APPDATA
        try {
            $env:APPDATA = $DataDir
            $env:SteamAppId = "3794210"
            $env:SteamGameId = "3794210"
            Start-Process (Join-Path $script:DUGame "ThousandHells.exe") -WorkingDirectory $script:DUGame
        }
        finally {
            $env:APPDATA = $oldAppData
            Remove-Item Env:SteamAppId, Env:SteamGameId -ErrorAction SilentlyContinue
        }
    }
    else { Start-Process "steam://rungameid/3794210" }
    $deadline = (Get-Date).AddSeconds(90)
    while ((Get-Date) -lt $deadline) {
        Start-Sleep -Milliseconds 500
        if ((Test-Path $script:DULog) -and ((Get-Item $script:DULog).LastWriteTime -gt $start)) {
            $t = Get-Content -Encoding UTF8 $script:DULog -Raw
            if ($t -match "SCRN  MainMenuScreen") { break }
        }
    }
    Start-Sleep -Seconds 3
    Get-Content -Encoding UTF8 $script:DULog -Tail 15
}

function Cmd-DU {
    param(
        [Parameter(Position = 0, ValueFromRemainingArguments = $true)][string[]]$Lines,
        [Parameter()][int]$TimeoutSec = 60
    )
    $cmd = Join-Path $script:DUMod "DarkestUnderworlds.cmd"
    $before = if (Test-Path $script:DULog) { (Get-Content -Encoding UTF8 $script:DULog).Count } else { 0 }
    Set-Content -Path $cmd -Value $Lines -Encoding UTF8
    $deadline = (Get-Date).AddSeconds($TimeoutSec)
    while ((Test-Path $cmd) -and (Get-Date) -lt $deadline) { Start-Sleep -Milliseconds 200 }
    # let queued commands (waits) finish
    $waits = ($Lines | Where-Object { $_ -match '^wait (\d+)' } | ForEach-Object { [int]($_ -replace '^wait ', '') } | Measure-Object -Sum).Sum
    Start-Sleep -Milliseconds ([int]$waits + 700)
    Get-Content -Encoding UTF8 $script:DULog | Select-Object -Skip $before
}

# Story autopilot for testing: Enter through text, 1 for any choice, stop at a pattern.
function Advance-DU([int]$Steps = 20, [string]$StopAt = "Challenge:|Traveling|ERROR") {
    for ($i = 0; $i -lt $Steps; $i++) {
        $o = Cmd-DU "key Enter" "wait 2500" | Where-Object { $_ -match "SPEAK|SCRN|ERROR" }
        $o
        if ($o -match "Choose (a|the) response") { Cmd-DU "key 1" "wait 2500" | Where-Object { $_ -match "SPEAK|SCRN|ERROR" } }
        if ($o -match $StopAt) { return }
    }
}

# Challenge autopilot: draw with H, play the focused tile on the first situation, read on.
function Play-DU([int]$Rounds = 7) {
    for ($round = 0; $round -lt $Rounds; $round++) {
        # draw until the hand is full ("Play an action tile" once four are drawn)
        for ($d = 0; $d -lt 4; $d++) {
            $o = Cmd-DU "key H" "wait 1500" | Where-Object { $_ -match "SPEAK|ERROR" }
            $o
            if ($o -match "Play an action") { break }
        }
        Start-Sleep -Milliseconds 800
        # first situation, then the first tile (situations come first after the score)
        Cmd-DU "key Home" "key Down" "wait 200" "key Enter" "wait 500" "key Down" "key Down" "key Down" "wait 200" "key Enter" "wait 3000" | Where-Object { $_ -match "SPEAK|ERROR" }
        for ($i = 0; $i -lt 10; $i++) {
            $q = Cmd-DU "key Enter" "wait 2200" | Where-Object { $_ -match "SPEAK|SCRN|ERROR" }
            $q
            if ($q -match "Choose (a|the) response") { Cmd-DU "key 1" "wait 2500" | Where-Object { $_ -match "SPEAK|SCRN|ERROR" } }
            if ($q -match "Challenge (won|lost)") { return }
            if ($q -match "Draw a tile") { break }
        }
    }
}

function Log-DU([int]$n = 40) { Get-Content -Encoding UTF8 $script:DULog -Tail $n }
function Speech-DU { Select-String -Path $script:DULog -Pattern " SPEAK " | ForEach-Object { $_.Line } }
function Items-DU([string]$name = "screen") { Get-Content -Encoding UTF8 (Join-Path $script:DUMod "DarkestUnderworlds.items.$name.txt") }
function Dump-DU([string]$name = "tree", [string]$path = "") {
    Cmd-DU ("dump $name $path").Trim() | Out-Null
    Join-Path $script:DUMod "DarkestUnderworlds.dump.$name.txt"
}

