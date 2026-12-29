# The player's helper (hsa-windows.ps1, THE PLAYER'S HELPER): installs, updates and removes the mod as Glacier does, with no
# administrator rights, in a copy of the game's libraries. Real patcher, real helper program; a folder, a copy and a Run key
# of its own, so nothing on this PC is touched. Run it in Windows PowerShell, not as administrator, with a package built
# from this folder:
#   test-player-helper.ps1 -Kit <Glacier's Windows package>\files -Managed <the game's Managed folder> -Clean <clean Assembly-CSharp.dll>
# -Part 1, 2 or 3 runs one of its parts (they can run at the same time).
param([Parameter(Mandatory)] [string] $Kit, [Parameter(Mandatory)] [string] $Managed, [Parameter(Mandatory)] [string] $Clean, [int] $Part = 0)
$ErrorActionPreference = "Stop"
Set-StrictMode -Version 2
$root = Join-Path ([IO.Path]::GetTempPath()) ("Maccess helper " + [guid]::NewGuid())
$hs = Join-Path $root "Hear ths(tone"   # spaces and brackets, as in Program Files (x86)
$acc = Join-Path $hs "Accessibility"
$game = Join-Path $hs "Hearthstone_Data\Managed\Assembly-CSharp.dll"
$mark = Join-Path $acc ".helper-disabled"
$system = Join-Path $root "system copy"
$mine = Join-Path $root "player copy"
$run = "HKCU:\Software\Maccess helper test $([guid]::NewGuid())"
$program = Join-Path $mine "kit\Hearthstone Maccess Helper.exe"
$shell = Join-Path $env:SystemRoot "System32\WindowsPowerShell\v1.0\powershell.exe"
$set = @{ HSA_TEST_SAFE_DIR = $system; HSA_TEST_PLAYER_DIR = $mine; HSA_TEST_RUN_KEY = $run; HSA_TEST_IGNORE_RUNNING = "1"; GLACIER = "1"; HSA_TEST_ELEVATED = "" }
$before = @{}
foreach ($k in $set.Keys) { $before[$k] = [Environment]::GetEnvironmentVariable($k); [Environment]::SetEnvironmentVariable($k, $set[$k]) }
$passed = 0
function Check([bool] $ok, [string] $what) { if (-not $ok) { throw "FAILED: $what" }; $script:passed++; Write-Output "  ok: $what" }
function Script([string] $command, [string] $from = $Kit) {
    $ErrorActionPreference = "Continue"
    $script:said = (& $shell -NoProfile -NonInteractive -ExecutionPolicy Bypass -File (Join-Path $from "hsa-windows.ps1") $command -GameDir $hs 2>&1 | Out-String)
    $script:code = $LASTEXITCODE
}
function Sum([string] $f) { if (Test-Path -LiteralPath $f) { (Get-FileHash -Algorithm MD5 -LiteralPath $f).Hash } else { "" } }
function Helpers { @(Get-Process -Name "Hearthstone Maccess Helper" -ErrorAction SilentlyContinue | Where-Object { $_.Path -eq $program }) }
function Wait-For([scriptblock] $true_, [int] $seconds = 40) {
    for ($i = 0; $i -lt $seconds * 2; $i++) { if (& $true_) { return $true }; Start-Sleep -Milliseconds 500 }
    return $false
}
function Run-Entry { try { (Get-ItemProperty -Path $run -Name "Hearthstone Maccess Helper" -ErrorAction Stop)."Hearthstone Maccess Helper" } catch { "" } }
try {
    New-Item -ItemType Directory -Force -Path (Split-Path $game), (Join-Path $hs "Strings\enUS") | Out-Null
    foreach ($f in Get-ChildItem -LiteralPath $Managed -File) { if ($f.Name -ne "Assembly-CSharp.dll") { Copy-Item -LiteralPath $f.FullName -Destination (Split-Path $game) } }
    Copy-Item -LiteralPath $Clean -Destination $game
    $original = Sum $game

    if ($Part -in @(0, 1)) {
        Write-Output "First install"
        Script "install"
        Check ($code -eq 0 -and $said -match "Done: Hearthstone Maccess is installed\. ") "installs without administrator rights: $($said.Trim().Split("`n")[-1].Trim())"
        $modded = Sum $game
        Check ($modded -ne $original -and $modded -eq (Sum (Join-Path $acc "mod\Assembly-CSharp.dll"))) "the mod is in the game"
        Check ((Get-Content -Raw $mark).Trim() -eq "player") "the marker says the player's helper"
        Check ((Run-Entry) -eq "`"$program`"") "Windows starts the helper at sign-in"
        Check (@(Helpers).Count -eq 1) "the helper runs"
        Check (-not (Test-Path $system)) "nothing in the system's folder"
        Check (@(Get-Process | Where-Object { $_.Id -in @(Get-CimInstance Win32_Process -Filter "ParentProcessId=$(@(Helpers)[0].Id)" | ForEach-Object { $_.ProcessId }) -and $_.MainWindowHandle -ne 0 }).Count -eq 0) "it has no window"
        Script "status"
        Check ($said -match "Background helper: Running \(runs as you\)" -and $said -notmatch "paused" -and $said -match "Hearthstone Maccess is installed in the game" -and $said -notmatch "Safe copy: none") "status: running, not paused"

        Write-Output "Battle.net puts the original back"
        Copy-Item -Force -LiteralPath $Clean -Destination $game
        Check (Wait-For { (Sum $game) -eq $modded }) "the helper puts the mod back"

        Write-Output "Update"
        $first = @(Helpers)[0].Id
        Script "install"
        Check ($code -eq 0 -and (Sum $game) -eq $modded) "installs over itself"
        Check (@(Helpers).Count -eq 1 -and @(Helpers)[0].Id -ne $first) "one helper, the new one"

        Write-Output "Battle.net clears the whole folder, and a SYSTEM helper's older copy gets there first"
        New-Item -ItemType Directory -Force -Path (Join-Path $system "kit") | Out-Null
        Set-Content -LiteralPath (Join-Path $system "kit\hsa-windows.ps1") -Value "old"
        $dll = Join-Path $acc "HearthstoneAccess\HearthstoneAccess.dll"
        $newDll = Sum $dll
        Remove-Item -Recurse -Force -LiteralPath $acc
        New-Item -ItemType Directory -Force -Path (Split-Path $dll), (Join-Path $acc "mod") | Out-Null
        foreach ($f in @($dll, (Join-Path $acc "mod\Assembly-CSharp.dll"), (Join-Path $acc "mod\Assembly-CSharp.dll.md5"))) {
            Set-Content -LiteralPath $f -Value "older"
            (Get-Item -LiteralPath $f).LastWriteTimeUtc = [DateTime]::UtcNow.AddDays(-5)
        }
        Copy-Item -Force -LiteralPath $Clean -Destination $game
        Check (Wait-For { (Sum $dll) -eq $newDll -and (Sum $game) -eq $modded }) "the newer mod is back, not the older one"
        Check ((Get-Content -Raw $mark).Trim() -eq "player") "the SYSTEM helper is switched off again"

        Write-Output "Removing it while the SYSTEM helper of an earlier install is there"
        Script "remove"
        Check ($code -eq 77 -and (Sum $game) -eq $modded -and @(Helpers).Count -eq 1) "asks for an administrator, and changes nothing"
        Remove-Item -Recurse -Force -LiteralPath $system

    }
    if ($Part -in @(0, 2)) {
        Script "install"
        Check ($code -eq 0 -and @(Helpers).Count -eq 1) "installs"
        $modded = Sum $game
        Write-Output "Hearthstone is updated"
        # The same code with another checksum, as when Battle.net packages it again
        $bytes = [IO.File]::ReadAllBytes($Clean) + [byte[]]::new(16)
        [IO.File]::WriteAllBytes($game, $bytes)
        $newer = Sum $game
        Check (Wait-For { (Test-Path (Join-Path $acc "HearthstoneAccess\update-report.txt")) -and (Sum $game) -ne $newer } 120) "the helper prepares the mod for it"

        Write-Output "Remove"
        Script "remove"
        Check ($code -eq 0 -and $said -match "Done: the original game file is back") "removes without administrator rights"
        Check ((Sum $game) -eq $newer) "the original game file is back"
        Check (@(Helpers).Count -eq 0 -and -not (Run-Entry) -and -not (Test-Path $mine)) "no helper, start entry or copy left"
        Script "status"
        Check ($said -match "The helper is paused" -and $said -match "The game file is the original") "status after removing"

        Write-Output "A folder this account may not change"
        $null = & icacls.exe (Split-Path $game) /deny "$($env:USERNAME):(W,D,DC)"
        try { Script "install" } finally { $null = & icacls.exe (Split-Path $game) /remove:d $env:USERNAME }
        Check ($code -eq 77 -and $said -match "Not done: this Windows account can't change" -and (Sum $game) -eq $newer) "asks for an administrator, and changes nothing"
    }
    if ($Part -in @(0, 3)) {
        Script "install"
        Check ($code -eq 0 -and @(Helpers).Count -eq 1) "installs"
        $modded = Sum $game
        Write-Output "An older version removes the mod (it empties the marker)"
        [IO.File]::WriteAllText($mark, "")
        Check (Wait-For { @(Helpers).Count -eq 0 }) "the helper goes away by itself"
        Check (-not (Run-Entry)) "and takes its start entry with it"
        Script "install"
        Check ($code -eq 0 -and @(Helpers).Count -eq 1 -and (Get-Content -Raw $mark).Trim() -eq "player") "installs again after that"

        Write-Output "Another installer takes over"
        Set-Content -LiteralPath (Join-Path $acc "mod\Assembly-CSharp.dll.md5") -Value $modded -Encoding ASCII
        Remove-Item -Force -LiteralPath $mark
        Check (Wait-For { @(Helpers).Count -eq 0 }) "the helper goes away by itself"
        Check (-not (Run-Entry) -and -not (Test-Path (Join-Path $mine "Accessibility"))) "and takes its start entry and its copy with it"


        # The same script as if run by an administrator, with no scheduled tasks and no locked folder: those need the rights
        $as = Join-Path $root "as administrator"
        Copy-Item -Recurse -LiteralPath $Kit -Destination $as
        $text = [IO.File]::ReadAllText((Join-Path $as "hsa-windows.ps1"))
        foreach ($change in @(@('Get-Command Register-ScheduledTask', 'Get-Command No-ScheduledTasks'), @('$TaskName = "Hearthstone Access helper"', '$TaskName = "Maccess test, none"'),
                @('$NoticeTask = "Hearthstone Access notices"', '$NoticeTask = "Maccess test, none 2"'), @('Get-Command icacls.exe', 'Get-Command no-icacls.exe'))) {
            if (-not $text.Contains($change[0])) { throw "FAILED: the script changed: $($change[0])" }
            $text = $text.Replace($change[0], $change[1])
        }
        [IO.File]::WriteAllText((Join-Path $as "hsa-windows.ps1"), $text)
        Script "install"
        Check ($code -eq 0 -and @(Helpers).Count -eq 1) "installs again"
        Write-Output "An administrator installs it over the player's"
        $env:HSA_TEST_ELEVATED = "1"
        Script "install" $as
        Check ($code -eq 0 -and (Sum $game) -eq $modded) "installs"
        Check (-not (Test-Path $mark) -and @(Helpers).Count -eq 0 -and -not (Run-Entry) -and -not (Test-Path $mine)) "nothing of the player's helper is left"
        Check (Test-Path (Join-Path $system "kit\hsa-windows.ps1")) "the SYSTEM helper has its copy"
        Write-Output "Glacier updates that install, with no rights"
        $env:HSA_TEST_ELEVATED = ""
        Script "install"
        Check ($code -eq 0 -and @(Helpers).Count -eq 1 -and (Get-Content -Raw $mark).Trim() -eq "player") "the player's helper takes over"
        Write-Output "An administrator removes it"
        Script "remove"
        Check ($code -eq 77) "asks for one"
        $env:HSA_TEST_ELEVATED = "1"
        Script "remove" $as
        Check ($code -eq 0 -and (Sum $game) -eq $original -and @(Helpers).Count -eq 0 -and -not (Test-Path $mine) -and -not (Test-Path $system)) "nothing is left, and the original game file is back"
    }
    Write-Output "$passed checks passed."
} catch {
    Write-Output "$($_.Exception.Message)"
    Write-Output "--- the script's last words (exit $code)"; Write-Output $said
    foreach ($l in @("install.log", "helper.log")) { $f = Join-Path $acc "HearthstoneAccess\$l"; if (Test-Path $f) { Write-Output "--- $l"; Get-Content -Tail 15 $f } }
    exit 1
} finally {
    foreach ($p in @(Helpers)) { $null = & taskkill.exe /PID $p.Id /T /F }
    foreach ($k in $before.Keys) { [Environment]::SetEnvironmentVariable($k, $before[$k]) }
    if (Test-Path $run) { Remove-Item -Recurse -Force -Path $run }
    Start-Sleep -Milliseconds 500
    if (Test-Path -LiteralPath $root) { Remove-Item -Recurse -Force -LiteralPath $root }
}
