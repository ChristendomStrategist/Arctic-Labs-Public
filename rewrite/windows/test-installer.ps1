# Run in PowerShell 7 after building windows/App. Checks use a temporary game and simulated helper tasks.
# No installer UI, network requests, patcher, helper registration or game installation is needed.
param([string] $App = (Join-Path $PSScriptRoot "App/bin/Release/net48/Hearthstone Maccess.exe"))
$ErrorActionPreference = "Stop"
Set-StrictMode -Version Latest
$assembly = [Reflection.Assembly]::LoadFrom((Resolve-Path -LiteralPath $App).Path)
$program = $assembly.GetType("HearthstoneAccessApp.Program", $true)
$flags = [Reflection.BindingFlags]"NonPublic, Static"
$menu = $program.GetMethod("MenuItems", $flags)
$describe = $program.GetMethod("Describe", $flags)
$parse = $program.GetMethod("ParseStatus", $flags)
function Assert-Condition([bool] $ok, [string] $reason) {
    if (-not $ok) { throw $reason }
}
function Read-TestStatus {
    $result = [Activator]::CreateInstance($program.GetNestedType("ScriptResult", "NonPublic"))
    $lines = & $scriptPath status -GameDir $root 6>&1
    foreach ($line in $lines) { $result.Lines.Add([string]$line) }
    return $parse.Invoke($null, @($result))
}
# Stub the patcher and task scheduler in a disposable copy of the installer.
# No scheduled tasks, running applications or installation directories are touched.
function Test-Removal([string] $scenario, [string] $action = "remove-complete") {
    $folder = Join-Path $root $(if ($scenario -eq "linked") { "test linked" } else { "test [$scenario]" })
    $acc = Join-Path $folder "Accessibility"
    $copy = Join-Path $folder "safe"
    $env:HSA_TEST_SAFE_DIR = $copy
    $env:HSA_TEST_IGNORE_RUNNING = "1"
    $gameFile = Join-Path $folder "Hearthstone_Data/Managed/Assembly-CSharp.dll"
    $original = Join-Path $acc "backup/Assembly-CSharp.original.dll"
    $message = Join-Path $folder "Strings/enUS/ACCESSIBILITY.txt"
    $app = Join-Path $acc "Hearthstone Maccess app"
    $modPath = Join-Path $acc "HearthstoneAccess"
    $other = Join-Path $folder "unrelated"
    function Put([string] $path, [string] $value) {
        [void][IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($path))
        [IO.File]::WriteAllText($path, $value)
    }
    Put $gameFile "patched"
    Put "$folder/Hearthstone_Data/Managed/mscorlib.dll" "runtime"
    Put "$folder/Hearthstone_Data/Managed/UnityEngine.CoreModule.dll" "engine"
    Put $original "original"
    Put "$acc/mod/Assembly-CSharp.dll.md5" (Get-FileHash -LiteralPath $gameFile -Algorithm MD5).Hash
    Put "$acc/mod/installed-from.txt" "Hearthstone Maccess 37.2"
    $sum = (Get-FileHash -LiteralPath $original -Algorithm MD5).Hash
    Put "$acc/mod/patched-from.txt" "clean $sum"
    Put "$modPath/clean/$sum.dll" "original"
    Put "$modPath/HearthstoneAccess.dll" "dll"
    Put "$modPath/install.log" "log"
    Put "$modPath/classic-options.txt" "settings"
    Put "$modPath/Strings/enUS/ACCESSIBILITY.txt" "mod words"
    Put $message "mod words"
    Put "$message.before-hearthstone-access" "game words"
    Put "$app/Hearthstone Maccess.exe" "app"
    Put "$app/files/hsa-windows.ps1" "kit"
    Put "$acc/windows-voice.txt" "voice"
    Put "$acc/phrase-sets/saved.txt" "# Set: saved"
    Put "$acc/phrase-sets/notes.txt" "notes"
    Put "$copy/kit/hsa-windows.ps1" "kit"
    Put "$copy/Accessibility/windows-voice.txt" "voice"
    Put "$copy/other.txt" "notes"
    Put "$other/BATTLEGROUNDS_DUOS_PING_CHECK.wav" "other"
    Put "$copy/Accessibility/HearthstoneAccess/custom.dll" "other"
    Put "$modPath/custom.dll" "unrelated"
    if ($scenario -eq "foreign") { Put "$copy/game-folder.txt" $other }
    if ($scenario -eq "player") { Put "$acc/.helper-disabled" "player" }
    if ($scenario -eq "clean") { Put $gameFile "original" }
    if ($scenario -eq "strings") { Put $message "newer game words" }
    if ($scenario -eq "bad") { Put $original "wrong"; Put "$modPath/clean/$sum.dll" "wrong" }
    if ($scenario -eq "linked") {
        $link = if ($IsWindows) { "Junction" } else { "SymbolicLink" }
        [void](New-Item -ItemType $link -Path "$app/files/Sounds" -Target $other)
    }
    $stubs = @'
function Kind-Of([string] $path) {
    if ([IO.File]::ReadAllText($path) -eq "original") {
        if ($path -eq $Game -and $HS.Contains("[verify]")) { return "unknown" }
        return "clean"
    }
    return "rewrite"
}
function Mvid-Of($path, $kind) {
    if ($HS.Contains("[mismatch]") -and $kind -eq "clean") { return "old" }
    return "current"
}
function Get-ScheduledTask($TaskPath,$TaskName) {
    if ([IO.File]::Exists((Join-Path $HS "unregistered"))) { return }
    $target = if ($HS.Contains("[foreign]")) { Join-Path $HS "unrelated" } else { $HS }
    $line = '-File "' + (Join-Path $SafeKit "hsa-windows.ps1") + '" watch -GameDir "' + $target + '"'
    [pscustomobject]@{ TaskName = "Hearthstone Access helper"; State = "Ready"; Actions = @([pscustomobject]@{ Execute = "powershell.exe"; Arguments = $line }) }
}
function Stop-ScheduledTask($InputObject) {
    if ($HS.Contains("[stop]")) { throw "failed to stop" }
    [IO.File]::WriteAllText((Join-Path $HS "stopped"),"yes")
}
function Unregister-ScheduledTask($InputObject,$Confirm) {
    if (-not [IO.File]::Exists((Join-Path $HS "stopped"))) { throw "unregistered before stopping" }
    [IO.File]::WriteAllText((Join-Path $HS "unregistered"),"yes")
}
'@
    $scriptFile = Join-Path $folder "test.ps1"
    $source = [IO.File]::ReadAllText($scriptPath)
    $point = $source.LastIndexOf('switch ($Command)')
    Put $scriptFile ($source.Insert($point, $stubs + [Environment]::NewLine))
    $shell = (Get-Process -Id $PID).Path
    $hostArgs = @()
    if ([IO.Path]::GetFileNameWithoutExtension($shell) -eq "dotnet") { $hostArgs += (Join-Path $PSHOME "pwsh.dll") }
    $output = & $shell @hostArgs -NoProfile -NonInteractive -File $scriptFile $action -GameDir $folder 2>&1
    if ($scenario -in @("stop","bad","verify","mismatch","player")) {
        Assert-Condition ($LASTEXITCODE -ne 0 -and [IO.File]::Exists($original) -and [IO.File]::Exists("$modPath/HearthstoneAccess.dll") -and
            [IO.File]::Exists("$copy/kit/hsa-windows.ps1") -and [IO.File]::Exists("$acc/windows-voice.txt")) "$scenario must protect files"
        Assert-Condition ([IO.File]::ReadAllText($gameFile) -eq $(if ($scenario -eq "verify") { "original" } else { "patched" })) "$scenario wrong failure phase"
        return
    }
    Assert-Condition ($LASTEXITCODE -eq 0 -and ($output -match "^Done:")) "$scenario failed $output"
    Assert-Condition ([IO.File]::ReadAllText($gameFile) -eq "original") "game was restored"
    Assert-Condition ([IO.File]::ReadAllText($message) -eq $(if ($scenario -eq "strings") { "newer game words" } else { "game words" })) "game messages"
    Assert-Condition (-not [IO.File]::Exists("$modPath/HearthstoneAccess.dll")) "runtime removed"
    foreach ($path in @("$acc/windows-voice.txt", "$modPath/classic-options.txt", "$acc/phrase-sets/saved.txt", "$modPath/install.log",
        "$app/Hearthstone Maccess.exe", "$modPath/clean/$sum.dll", $original)) {
        Assert-Condition ([IO.File]::Exists($path) -eq ($action -eq "remove")) "$scenario file retention $path"
    }
    Assert-Condition ([IO.File]::Exists("$copy/kit/hsa-windows.ps1") -eq ($scenario -eq "foreign")) "safe copy ownership"
    Assert-Condition ([IO.File]::Exists("$folder/stopped") -ne ($scenario -eq "foreign")) "task ownership"
    foreach ($path in @("$other/BATTLEGROUNDS_DUOS_PING_CHECK.wav", "$copy/Accessibility/HearthstoneAccess/custom.dll", "$modPath/custom.dll", "$copy/other.txt", "$acc/phrase-sets/notes.txt")) {
        Assert-Condition ([IO.File]::Exists($path)) "unrelated file $path"
    }
    if ($action -eq "remove") {
        $after = & $shell @hostArgs -NoProfile -NonInteractive -File $scriptFile status -GameDir $folder 2>&1
        Assert-Condition ($after -contains "Saved Maccess files remain.") "recognize settings kept after removal"
        Put "$acc/.helper-disabled" "unrelated"
        $null = & $shell @hostArgs -NoProfile -NonInteractive -File $scriptFile remove-complete -SavedOnly -GameDir $folder 2>&1
        Assert-Condition ($LASTEXITCODE -ne 0 -and [IO.File]::Exists("$modPath/classic-options.txt")) "recheck ownership after confirmation"
        Put "$acc/.helper-disabled" "Hearthstone Maccess settings kept"
        $again = & $shell @hostArgs -NoProfile -NonInteractive -File $scriptFile remove-complete -SavedOnly -GameDir $folder 2>&1
        Assert-Condition ($LASTEXITCODE -eq 0 -and -not [IO.File]::Exists("$modPath/classic-options.txt") -and
            -not [IO.File]::Exists($original)) "later complete uninstall $again"
    }
}

$scriptPath = Join-Path (Split-Path $assembly.Location) "files/hsa-windows.ps1"
if (-not (Test-Path -LiteralPath $scriptPath)) { $scriptPath = Join-Path $PSScriptRoot "hsa-windows.ps1" }
$root = Join-Path ([IO.Path]::GetTempPath()) ("Maccess test " + [guid]::NewGuid())
if ($IsMacOS -and $root.StartsWith("/var/")) { $root = "/private$root" }
$previousPlayer = $env:HSA_TEST_PLAYER_DIR
$previousGlacier = $env:GLACIER
$previousIgnoreRunning = $env:HSA_TEST_IGNORE_RUNNING
$previousSafe = $env:HSA_TEST_SAFE_DIR
$previousManaged = $env:HSA_MANAGED
$previousPlatform = $env:HSA_PLATFORM
try {
    $env:GLACIER = $null
    $env:HSA_TEST_PLAYER_DIR = Join-Path $root "player"
    $env:HSA_TEST_SAFE_DIR = Join-Path $root "safe"
    $game = Join-Path $root "Hearthstone_Data/Managed/Assembly-CSharp.dll"
    $helper = Join-Path $root "Accessibility/mod"
    $mod = Join-Path $root "Accessibility/HearthstoneAccess"
    foreach ($folder in @((Split-Path $game), $helper, "$mod/Strings/enUS")) { $null = [IO.Directory]::CreateDirectory($folder) }
    Set-Content -LiteralPath "$root/.product.db" -Value "test 37.2.0.12345"
    Set-Content -LiteralPath $game -Value "game"
    Set-Content -LiteralPath "$helper/Assembly-CSharp.dll.md5" -Value (Get-FileHash $game -Algorithm MD5).Hash
    Copy-Item -LiteralPath $game -Destination $helper
    Set-Content -LiteralPath "$helper/installed-from.txt" -Value "Hearthstone Maccess 37.2"
    Set-Content -LiteralPath "$helper/patched-from.txt" -Value "skipped 3"
    Set-Content -LiteralPath "$mod/game-check.txt" -Value "missing 2"
    $s = Read-TestStatus
    Assert-Condition ($s.Installed -and $s.MissingFiles -and $s.Skipped -eq 3 -and $s.Missing -eq 2) "Incomplete install and compatibility counts"
    Assert-Condition ($s.GameBuild -eq "37.2.0.12345") "Game version"
    $sameHelper = $program.GetMethod("SameHelper", $flags)
    $acc = [string](Join-Path $root "Accessibility")
    $marker = Join-Path $acc ".helper-disabled"
    Assert-Condition ($sameHelper.Invoke($null, @($s, $acc))) "Standard helper"
    Set-Content -LiteralPath $marker -Value "player"
    Assert-Condition (-not $sameHelper.Invoke($null, @($s, $acc))) "Changed to a player helper while the menu was open"
    $player = Read-TestStatus
    Assert-Condition ($player.PlayerHelper -and -not $player.Paused -and $sameHelper.Invoke($null, @($player, $acc))) "Glacier player helper is active"
    Set-Content -LiteralPath $marker -Value "Hearthstone Maccess settings kept"
    Assert-Condition (-not $sameHelper.Invoke($null, @($player, $acc))) "Player helper was removed"
    $paused = Read-TestStatus
    Assert-Condition ($paused.Paused -and -not $paused.PlayerHelper -and $sameHelper.Invoke($null, @($paused, $acc))) "Paused helper"
    Remove-Item -Force -LiteralPath $marker
    Assert-Condition ($menu.Invoke($null, @($s, $true))[1] -eq "Repair Hearthstone Maccess") "Repair on damaged install with online update"
    foreach ($file in @("Tolk.dll", "SAAPI64.dll", "nvdaControllerClient64.dll", "Strings/enUS/ACCESSIBILITY.txt", "hooks.txt", "VERSION")) {
        Set-Content -LiteralPath "$mod/$file" -Value "37.2"
    }
    [IO.File]::WriteAllText("$mod/HearthstoneAccess.dll", "abc")
    [IO.File]::SetLastWriteTimeUtc("$mod/game-check.txt", [DateTime]::UtcNow.AddDays(-1))
    $s = Read-TestStatus
    Assert-Condition (-not $s.MissingFiles -and $null -eq $s.Missing) "Old report must be unknown"
    Assert-Condition ($describe.Invoke($null, @($s)) -like "*BA7816BF*") "Build ID"
    $s.KitVersionAtOpen = "37.2"
    $newer = $assembly.GetType("HearthstoneAccessApp.Updater", $true).GetMethod("IsNewer", $flags)
    $savedFrom = $s.From
    foreach ($tag in @("37.2.1", "37.2.2", "37.2.3", "37.2.4", "37.3")) {
        $legacy = $tag -in @("37.2.1", "37.2.2", "37.2.3")
        $s.From = "Hearthstone Maccess $tag"
        $items = $menu.Invoke($null, @($s, $false))
        Assert-Condition (($items -contains "Update Hearthstone Maccess") -eq $legacy) "Local 37.2 versus $tag"
        $offer = $newer.Invoke($null, @([version]$tag, [version]"37.2"))
        Assert-Condition ($offer -eq (-not $legacy)) "GitHub $tag versus installed 37.2"
    }
    $s.From = $savedFrom
    $s.KitHash = $s.InstalledHash
    $items = $menu.Invoke($null, @($s, $false))
    Assert-Condition (($items -join "|") -eq "Repair Hearthstone Maccess|Check for updates|Change what the mod says|Installation details|Open logs|Read me|Remove Hearthstone Maccess|Quit") "Installed menu"
    $s.KitHash = "A" * 64
    $items = $menu.Invoke($null, @($s, $true))
    Assert-Condition (($items[0..2] -join "|") -eq "Update Hearthstone Maccess|Repair Hearthstone Maccess|Install this build") "Different same-version build with online update"
    $s.KitVersionAtOpen = "37.3"
    $items = $menu.Invoke($null, @($s, $false))
    Assert-Condition (($items[0..1] -join "|") -eq "Update Hearthstone Maccess|Repair Hearthstone Maccess" -and $items -notcontains "Install this build") "Local update"
    $s.KitVersionAtOpen = "37.1"
    $items = $menu.Invoke($null, @($s, $false))
    Assert-Condition ($items[0] -eq "Repair Hearthstone Maccess" -and $items -notcontains "Install this build") "No silent downgrade"
    $s.ModInGame = $false
    $s.Original = $true
    Assert-Condition ($s.Installed) "Temporary restoration by Battle.net"
    $s.Paused = $true
    $items = $menu.Invoke($null, @($s, $false))
    Assert-Condition (($items -join "|") -eq "Install Hearthstone Maccess|Check for updates|Installation details|Open logs|Read me|Quit") "Fresh menu after removal"
    $s.SavedFiles = $true
    Assert-Condition ($menu.Invoke($null, @($s, $false)) -contains "Remove Hearthstone Maccess") "Later cleanup from saved settings"
    $command = $program.GetMethod("RemovalCommand", $flags)
    foreach ($answer in @($null, "Cancel", "Complete uninstall")) {
        Assert-Condition ($null -eq $command.Invoke($null, @($answer, $null))) "Escape or incomplete confirmation"
    }
    Assert-Condition ($command.Invoke($null, @("Uninstall and keep settings", $null)) -eq "remove") "default removal"
    Assert-Condition ($command.Invoke($null, @("Complete uninstall", "Complete uninstall")) -eq "remove-complete") "confirmed removal"
    Test-Removal "keep" "remove"
    foreach ($case in @("full", "clean", "strings", "stop", "bad", "verify", "mismatch", "foreign", "linked", "player")) { Test-Removal $case }
    Write-Output "Windows status, menu and removal checks passed."
} finally {
    $env:HSA_TEST_IGNORE_RUNNING = $previousIgnoreRunning
    $env:HSA_TEST_SAFE_DIR = $previousSafe
    $env:HSA_TEST_PLAYER_DIR = $previousPlayer
    $env:GLACIER = $previousGlacier
    $env:HSA_MANAGED = $previousManaged
    $env:HSA_PLATFORM = $previousPlatform
    if (Test-Path -LiteralPath $root) { Remove-Item -LiteralPath $root -Recurse -Force }
}
