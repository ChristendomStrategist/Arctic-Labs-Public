# Hearthstone Maccess for Windows: install, status, remove, and the background helper. (Up to Rewrite 0.4.1 the mod was
# called Hearthstone Access. The scheduled tasks, the folders for its files and the ones in ProgramData keep that name.)
#
#   hsa-windows.ps1 install       install (or update) the mod, and start the background helper
#   hsa-windows.ps1 status        what's installed now
#   hsa-windows.ps1 remove        restore the game, stop the helper and keep settings
#   hsa-windows.ps1 remove-complete  also delete Maccess settings, logs, backups and installed app
#   hsa-windows.ps1 update-game   get ready for a new version of Hearthstone (the helper runs this itself)
#   hsa-windows.ps1 watch         the background helper (a scheduled task runs it as SYSTEM, from the safe copy in
#                                      ProgramData\Hearthstone Access, at startup and logon)
#   hsa-windows.ps1 say           speaks the helper's last notice (its notices task runs it in the player's session)
#
# The Windows version of rewrite/install/hsa-rewrite.sh and the Mac app's keep-mod-installed.sh, with the same rules:
# Hearthstone must be closed to install; the game file is only ever made from a CLEAN game file (kept by checksum in
# Accessibility\HearthstoneAccess\clean); the patched file is checked (verify, ilcheck) before it goes in; the game
# file is replaced in one step and checked again. Battle.net puts the original game file back when it checks the
# game's files, and the helper puts the mod back; when Hearthstone updates, the helper makes the mod's game file
# again from the new clean file (hooks that no longer match are left out and listed in update-report.txt).
# Works with Windows PowerShell 5.1 (Windows 10 and 11). Run through "Install Hearthstone Maccess.cmd", which asks for
# administrator rights (Hearthstone is in Program Files).
#
# GLACIER: Glacier, Arctic Labs' launcher, can take the app's place. It runs install and remove with GLACIER=1 (from
# its own copy of the package). Then install doesn't keep the app in the Accessibility folder (an
# older copy goes to _to_delete) and leaves a note there, glacier.txt: the mod options open Glacier, and the helper
# leaves updates to Glacier (it never looks for a newer version itself). Any other install, and remove, take the note away.
#
# THE PLAYER'S HELPER (27 December 2026: Windows asked for administrator rights at every install and update from Glacier,
# out of nowhere). Battle.net lets every account change Hearthstone's folder, so only the helper that runs as SYSTEM needed
# those rights. Run by Glacier without them, this script sets the helper up in the player's own Windows account, as on a Mac:
#   * its safe copy is in %LOCALAPPDATA%\Hearthstone Access, and Windows starts "Hearthstone Maccess Helper.exe" there at
#     sign-in (the account's Run key), which runs "watch" with no window;
#   * .helper-disabled in the Accessibility folder says "player". A SYSTEM helper from an earlier install, which can't be
#     taken away without those rights, does nothing while that file is there. When it is there without that word, remove
#     was run, and when it's gone after another install, that one has a helper of its own: this one then goes away.
# Where the folder can't be changed, and to remove a mod that still has the SYSTEM helper, this script changes nothing and
# ends with 77: "run me again as administrator". Glacier only does that for something the player has just chosen.

param(
    [Parameter(Position = 0)] [string] $Command = "status",
    [string] $GameDir = "",
    [int] $FinishAfterApp = 0,
    [switch] $SavedOnly
)

$ErrorActionPreference = "Stop"
Set-StrictMode -Version 2
# No progress bars: Windows PowerShell 5.1 draws one for every download and unzip, which makes them crawl
$ProgressPreference = "SilentlyContinue"

# ---------- where things are ----------

function Find-Hearthstone {
    if ($GameDir) {
        if (Test-Path -LiteralPath (Join-Path $GameDir "Hearthstone_Data\Managed\Assembly-CSharp.dll") -PathType Leaf) { return $GameDir }
        # Never redirect a repair or removal if the selected game folder disappeared.
        return $null
    }
    # Battle.net's uninstall entry
    $keys = @(
        "HKLM:\SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall\Hearthstone",
        "HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\Hearthstone"
    )
    foreach ($k in $keys) {
        try {
            $loc = (Get-ItemProperty -Path $k -ErrorAction Stop).InstallLocation
            if ($loc -and (Test-Path (Join-Path $loc "Hearthstone_Data\Managed\Assembly-CSharp.dll"))) { return $loc.TrimEnd("\") }
        } catch { }
    }
    foreach ($d in @("${env:ProgramFiles(x86)}\Hearthstone", "$env:ProgramFiles\Hearthstone", "C:\Program Files (x86)\Hearthstone")) {
        if ($d -and (Test-Path (Join-Path $d "Hearthstone_Data\Managed\Assembly-CSharp.dll"))) { return $d }
    }
    return $null
}

$Here = Split-Path -Parent $MyInvocation.MyCommand.Path
$HS = Find-Hearthstone
if (-not $HS) {
    Write-Host "Not done: Hearthstone wasn't found. Install it with Battle.net first, or run this with -GameDir followed by the Hearthstone folder."
    exit 1
}
$HS = (Get-Item -LiteralPath $HS).FullName
$Managed = Join-Path $HS "Hearthstone_Data\Managed"
$Game = Join-Path $Managed "Assembly-CSharp.dll"
$Acc = Join-Path $HS "Accessibility"
$ModDir = Join-Path $Acc "HearthstoneAccess"
$CleanDir = Join-Path $ModDir "clean"
$Stage = Join-Path $ModDir "staging"
$HelperMod = Join-Path $Acc "mod"                     # the game file the helper installs, and its checksum
$Backup = Join-Path $Acc "backup\Assembly-CSharp.original.dll"
$Disabled = Join-Path $Acc ".helper-disabled"
$ByGlacier = [bool]$env:GLACIER
$NeedsAdministrator = 77
$GlacierNote = Join-Path $Acc "glacier.txt"
$KeptMarker = "Hearthstone Maccess settings kept"
$Log = Join-Path $ModDir "install.log"
$HelperLog = Join-Path $ModDir "helper.log"
$TaskName = "Hearthstone Access helper"
$NoticeTask = "Hearthstone Access notices"
# A safe copy outside the game folder (11 December 2026, Windows testers): Battle.net can clear the Hearthstone folder,
# Accessibility folder and the helper's own script with it. The helper runs from here, as SYSTEM, and puts back any of
# the mod's files that go missing. Only administrators can change it (the helper runs what's in kit).
if ($env:HSA_TEST_SAFE_DIR) { $SystemSafe = $env:HSA_TEST_SAFE_DIR }   # tests outside Windows
elseif ($env:ProgramData) { $SystemSafe = Join-Path $env:ProgramData "Hearthstone Access" }
else { $SystemSafe = Join-Path $Acc "safe-copy-test" }
# The player's helper has its own, in the player's account
if ($env:HSA_TEST_PLAYER_DIR) { $PlayerSafe = $env:HSA_TEST_PLAYER_DIR }
elseif ($env:LOCALAPPDATA) { $PlayerSafe = Join-Path $env:LOCALAPPDATA "Hearthstone Access" }
else { $PlayerSafe = Join-Path $Acc "player-copy-test" }
$HelperExe = "Hearthstone Maccess Helper.exe"
$PlayerHelper = Join-Path $PlayerSafe "kit\$HelperExe"
$RunKey = if ($env:HSA_TEST_RUN_KEY) { $env:HSA_TEST_RUN_KEY } else { "HKCU:\Software\Microsoft\Windows\CurrentVersion\Run" }
$RunName = "Hearthstone Maccess Helper"
# With administrator rights? (outside Windows: as before)
function Is-Elevated {
    if ($env:HSA_TEST_ELEVATED) { return $env:HSA_TEST_ELEVATED -eq "1" }
    try {
        $me = New-Object Security.Principal.WindowsPrincipal ([Security.Principal.WindowsIdentity]::GetCurrent())
        return $me.IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)
    } catch { return $true }
}
# "player": the player's helper looks after the mod. "off": remove was run. "": the SYSTEM helper, or none
function Helper-Mark {
    if (-not (Test-Path -LiteralPath $Disabled)) { return "" }
    # (in quotes: an empty file gives nothing at all, not an empty text)
    if ("$(Get-Content -Raw -LiteralPath $Disabled -ErrorAction SilentlyContinue)".Trim() -eq "player") { return "player" }
    return "off"
}
$Player = switch ($Command) {
    { $_ -in @("install", "remove", "remove-complete") } { $ByGlacier -and -not (Is-Elevated) }
    { $_ -in @("watch", "update-game", "say") } { $Here -eq (Join-Path $PlayerSafe "kit") }
    default { (Helper-Mark) -eq "player" }
}
$Safe = if ($Player) { $PlayerSafe } else { $SystemSafe }
$SafeKit = Join-Path $Safe "kit"
$SafeAcc = Join-Path $Safe "Accessibility"
$SafeStrings = Join-Path $Safe "GameStrings\enUS\ACCESSIBILITY.txt"
$KitFiles = @("hsa-windows.ps1", "hsa-patcher.exe", "patcher-id.txt", "hooks.txt", "VERSION", "update-repo.txt", $HelperExe)
$RuntimeFiles = @("HearthstoneAccess.dll", "Tolk.dll", "SAAPI64.dll", "nvdaControllerClient64.dll", "Strings\enUS\ACCESSIBILITY.txt")
$SoundFiles = @("DUOS_PING_CHECK", "DUOS_PING_CROSS", "DUOS_PING_QUESTION", "DUOS_PING_WARP", "HOVER_PAIR_CANDIDATE",
    "HOVER_TEAMMATES_PAIR_CANDIDATE", "HOVER_TEAMMATES_TRIPLE_CANDIDATE", "HOVER_TRIPLE_CANDIDATE") | ForEach-Object { "BATTLEGROUNDS_$_.wav" }
$Patcher = Join-Path $Here "hsa-patcher.exe"
$env:HSA_PLATFORM = "windows"
$script:Skipped = 0
$script:PatchRecord = $null    # what the prepared game file was made from (Prepare-GameFile, Put-InPlace)
$env:HSA_MANAGED = $Managed

# ---------- small helpers ----------

function Write-Log([string] $file, [string] $text) {
    try {
        New-Item -ItemType Directory -Force -Path (Split-Path $file) | Out-Null
        # Past 1 MB the log becomes .1 (one previous file kept)
        if ((Test-Path $file) -and ((Get-Item $file).Length -gt 1MB)) { Move-Item -Force $file "$file.1" }
        Add-Content -Path $file -Value ("{0} {1}" -f (Get-Date -Format "yyyy-MM-dd HH:mm:ss"), $text) -Encoding UTF8
    } catch { }
}
function Log([string] $text) { Write-Log $Log $text }

$script:FailThrows = $false
function Fail([string] $text) {
    if ($Command -notin @("remove", "remove-complete")) { Log "FAILED: $text" }
    if ($script:FailThrows) { throw "Not done: $text" }
    Write-Host "Not done: $text"
    exit 1
}

# Nothing was changed, and only an administrator can go on
function Need-Administrator([string] $text) {
    if ($Command -notin @("remove", "remove-complete")) { Log "needs administrator rights: $text" }
    Write-Host "Not done: $text"
    exit $NeedsAdministrator
}

function Md5([string] $file) { (Get-FileHash -Algorithm MD5 -LiteralPath $file).Hash.ToLower() }

# A checksum kept in a file ("" when there's none)
function Read-Sum([string] $file) {
    if (-not (Test-Path -LiteralPath $file)) { return "" }
    return ((Get-Content -Raw -LiteralPath $file) -replace '\s', '').ToLower()
}

# What the game file the helper installs was made from (14 December 2026, player: "the update takes a pretty long
# time"): the clean file's checksum, the inputs' (the hook list and the patcher), and how many hooks were left out.
# An update whose game, hooks and patcher are unchanged reuses that file instead of preparing it again (about 15
# seconds), and finds the clean file without reading the 23 MB game file eight times (about 18 seconds).
function Read-PatchRecord {
    $r = @{ clean = ""; inputs = ""; skipped = 0 }
    $f = Join-Path $HelperMod "patched-from.txt"
    if (-not (Test-Path -LiteralPath $f)) { return $r }
    foreach ($l in @(Get-Content -LiteralPath $f)) {
        if ($l -like "clean *") { $r.clean = $l.Substring(6).Trim() }
        elseif ($l -like "inputs *") { $r.inputs = $l.Substring(7).Trim() }
        elseif ($l -like "skipped *") { $r.skipped = [int]$l.Substring(8).Trim() }
    }
    return $r
}

# Which patcher this is: a checksum of its source code, written by the build (the program itself comes out a little
# different from every build, even with the same code); the program's own checksum when there's none
function Patcher-Id {
    $f = Join-Path $Here "patcher-id.txt"
    $id = Read-Sum $f
    if ($id) { return "source-$id" }
    return (Md5 $Patcher)
}

# True when the game file is the one this script installed last (the helper's copy)
function Game-IsOurs {
    $sum = Read-Sum (Join-Path $HelperMod "Assembly-CSharp.dll.md5")
    return [bool]($sum -and (Test-Path -LiteralPath $Game) -and (Md5 $Game) -eq $sum)
}

# Runs a program and returns its output lines, the ones of its error output too (and $LASTEXITCODE). Not with "Stop":
# Windows PowerShell 5.1 then ends the whole script at the first line a program writes to its error output (PowerShell 7
# doesn't). The patcher says there which hook doesn't match a newer Hearthstone, so the mod didn't install at all instead
# of leaving that hook out (25 December 2026).
function Run-Program([string] $program, [object[]] $arguments) {
    $ErrorActionPreference = "Continue"
    return @(& $program @arguments 2>&1 | ForEach-Object { "$_" })
}

# Runs the patcher; returns its output lines (and $LASTEXITCODE)
function Patcher { return (Run-Program $Patcher $args) }

# One at a time: the helper's update-game and an install from the app make their files in the same staging folder. The
# open file is the lock, and Windows lets go of it when this script ends, however it ends.
$script:UpdateLock = $null
function Take-UpdateLock([int] $seconds) {
    New-Item -ItemType Directory -Force -Path $ModDir | Out-Null
    $until = (Get-Date).AddSeconds($seconds)
    $denied = 0
    while (-not $script:UpdateLock) {
        try {
            $script:UpdateLock = New-Object IO.FileStream((Join-Path $ModDir ".updating"), [IO.FileMode]::OpenOrCreate,
                [IO.FileAccess]::ReadWrite, [IO.FileShare]::None, 1, [IO.FileOptions]::DeleteOnClose)
        } catch {
            $why = $_.Exception.GetBaseException()
            # (access is denied for a moment while Windows deletes the file of the one that just ended)
            if ($why -is [UnauthorizedAccessException] -and $denied -lt 3) { $denied++ }
            elseif ($why -isnot [IO.IOException]) { throw }
            elseif ((Get-Date) -ge $until) { Fail "another update is running. Try again in a minute." }
            Start-Sleep -Seconds 1
        }
    }
}

# clean, rewrite, hsa (the official Hearthstone Access or build 54), or something else; missing without the file, and
# unknown when it couldn't be looked at (another program had it, or it was still being written)
function Kind-Of([string] $file) {
    if (-not (Test-Path -LiteralPath $file)) { return "missing" }
    $out = @(Patcher inspect $file)
    if ($LASTEXITCODE -eq 0 -and $out.Count -gt 0) { return ([string]$out[0]).Trim() }
    return "unknown"
}
function Mvid-Of([string] $file, [string] $kind) {
    # Kind and identity must belong to the same inspection of the file.
    $out = @(Patcher inspect $file)
    if (-not $out.Count -or ([string]$out[0]).Trim() -ne $kind) { return "" }
    foreach ($l in $out) { if ($l -like "mvid: *") { return $l.Substring(6).Trim() } }
    return ""
}

# HSA_TEST_IGNORE_RUNNING: tests against a fake game folder (-GameDir) while the real game may be open
function Hearthstone-Running {
    if ($GameDir -and $env:HSA_TEST_IGNORE_RUNNING) { return $false }
    return [bool](Get-Process -Name "Hearthstone" -ErrorAction SilentlyContinue)
}

# Hearthstone's own libraries, which the patcher reads and the game can't start without: a download or update that
# stopped half way (a full disk, say) leaves them out (23 December 2026, the first PC with Glacier's version)
function Game-Whole { return (Test-Path -LiteralPath (Join-Path $Managed "mscorlib.dll")) -and (Test-Path -LiteralPath (Join-Path $Managed "UnityEngine.CoreModule.dll")) }
function Require-WholeGame {
    if (-not (Game-Whole)) { Fail "some of Hearthstone's own files are missing. In Battle.net, select Hearthstone, open the options menu next to Play, choose Scan and Repair and wait for it to finish. Then run this again." }
}
function Require-Closed {
    if (Hearthstone-Running) { Fail "Hearthstone is running. Quit Hearthstone and run this again." }
}

# Right before the game file is replaced: it must still be the file this run started from (Battle.net may have updated
# or repaired it meanwhile). The player's commands also check that Hearthstone is closed; the watcher doesn't wait for
# that ($mayBeRunning): a file the game already has open can't be replaced, and the watcher just tries again.
function Require-GameFile([string] $expected, [bool] $mayBeRunning = $false) {
    if (-not $mayBeRunning) { Require-Closed }
    if (-not $expected -or -not (Test-Path -LiteralPath $Game) -or (Md5 $Game) -ne $expected) {
        Fail "the game file changed while preparing the mod. Wait for Battle.net to finish and try again."
    }
}

function Require-Kit {
    $needed = @("hsa-patcher.exe", "HearthstoneAccess.dll", "hooks.txt")
    if ($Player) { $needed += $HelperExe }
    foreach ($f in $needed) {
        if (-not (Test-Path (Join-Path $Here $f))) { Fail "$f is missing next to this script ($Here)." }
    }
}

# May this account change Hearthstone's folder? Battle.net sets it so that every account may; tried here before anything is
# changed, with a file of our own and with the files that will be replaced.
function May-Change {
    foreach ($folder in @($HS, $Managed, $Acc, $ModDir, $HelperMod, (Join-Path $HS "Strings\enUS"))) {
        if (-not (Test-Path -LiteralPath $folder)) { continue }
        $try = Join-Path $folder ".hsa-try.$PID"
        try { [IO.File]::WriteAllText($try, ""); [IO.File]::Delete($try) } catch [UnauthorizedAccessException] { return $false } catch { }
    }
    foreach ($file in @($Game, (Join-Path $HelperMod "Assembly-CSharp.dll"), (Join-Path $ModDir "HearthstoneAccess.dll"), $Disabled)) {
        if (-not (Test-Path -LiteralPath $file)) { continue }
        # (a file another program has open is something else, which the install itself finds)
        try { ([IO.File]::Open($file, "Open", "ReadWrite", "ReadWrite, Delete")).Dispose() } catch [UnauthorizedAccessException] { return $false } catch { }
    }
    return $true
}

# Replaces a file in one step: a copy next to it, then a move over it
function Replace-File([string] $from, [string] $to, [string] $expectedGameFile = "", [bool] $mayBeRunning = $false) {
    New-Item -ItemType Directory -Force -Path (Split-Path $to) | Out-Null
    $tmp = "$to.hsa-new.$PID"
    if ($Command -in @("remove", "remove-complete") -and -not (Plain-Path $tmp)) { throw "Cannot restore through a linked temporary file." }
    try {
        Copy-Item -Force -LiteralPath $from -Destination $tmp
        if ($expectedGameFile) { Require-GameFile $expectedGameFile $mayBeRunning }
        if (Test-Path -LiteralPath $to) {
            [IO.File]::Replace($tmp, $to, [System.Management.Automation.Language.NullString]::Value)
        } else {
            [IO.File]::Move($tmp, $to)
        }
    } finally {
        Remove-Item -LiteralPath $tmp -Force -ErrorAction SilentlyContinue
    }
}

# Says something with the Windows voice (the helper's notices; the mod itself uses the screen reader in the game), as the
# player set it in the mod options. The helper runs as SYSTEM, which has no sound in the player's session: it leaves the
# text in the safe copy and starts the notices task, which runs "say" as whoever is logged on.
function Running-AsSystem {
    try { return [Security.Principal.WindowsIdentity]::GetCurrent().User.Value -eq "S-1-5-18" } catch { return $false }
}
# One of the mod's voice settings (Mod\Platform\VoiceSettings.cs), or $null when the player never changed it
function Voice-Setting([string] $name) {
    $file = Join-Path $Acc "$name.txt"
    if (-not (Test-Path -LiteralPath $file)) { return $null }
    $value = ([string](Get-Content -Raw -LiteralPath $file)).Trim()
    if ($value) { return $value } else { return $null }
}
function Voice-Percent([string] $name, [int] $own) {
    $value = 0
    if ([int]::TryParse((Voice-Setting $name), [ref] $value)) { return [Math]::Max(0, [Math]::Min(100, $value)) }
    return $own
}
# Like WindowsVoice.cs in the mod: 50 percent is the voice's own speed or pitch, and Windows counts from -10 to 10
function Speak-AsSet([string] $text) {
    $id = Voice-Setting "windows-voice"
    $rate = Voice-Percent "windows-voice-rate" 50
    $volume = Voice-Percent "windows-voice-volume" 100
    $pitch = Voice-Percent "windows-voice-pitch" 50
    if (-not $id -and $rate -eq 50 -and $volume -eq 100 -and $pitch -eq 50) { return $false }
    $voice = New-Object -ComObject SAPI.SpVoice
    # Only from the places where installed voices are kept, which take an administrator to change: this may run as one
    if ($id -match '^HKEY_LOCAL_MACHINE\\SOFTWARE\\Microsoft\\Speech(_OneCore)?\\Voices\\Tokens\\[^\\]+$') {
        try {
            $token = New-Object -ComObject SAPI.SpObjectToken
            $token.SetId($id, "", $false)
            $voice.Voice = $token
        } catch { } # not on this PC any more: the default voice
    }
    $voice.Rate = [Math]::Max(-10, [Math]::Min(10, $voice.Rate + [int][Math]::Truncate(($rate - 50) / 5)))
    $voice.Volume = $volume
    $escaped = $text.Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;")
    $step = [int][Math]::Truncate(($pitch - 50) / 5)
    [void] $voice.Speak("<pitch absmiddle=`"$step`">$escaped</pitch>", 8) # SPF_IS_XML
    return $true
}
function Speak([string] $text) {
    if (Running-AsSystem) {
        try {
            Set-Content -Path (Join-Path $Safe "notice.txt") -Value $text -Encoding UTF8
            Start-ScheduledTask -TaskName $NoticeTask
        } catch { }
        return
    }
    try {
        if (Speak-AsSet $text) { return }
    } catch { }
    try {
        Add-Type -AssemblyName System.Speech
        $s = New-Object System.Speech.Synthesis.SpeechSynthesizer
        $s.Speak($text)
        $s.Dispose()
    } catch { }
}

# Keeps every clean game file seen, named by checksum
function Remember-Clean([string] $file) {
    $sum = Md5 $file
    New-Item -ItemType Directory -Force -Path $CleanDir | Out-Null
    $dest = Join-Path $CleanDir "$sum.dll"
    if (-not (Test-Path -LiteralPath $dest) -or (Md5 $dest) -ne $sum) {
        Replace-File $file $dest
        if ((Md5 $dest) -ne $sum) { Fail "couldn't keep a verified backup of the game file." }
        Log "saved clean game file $sum"
    }
    return $dest
}

# The clean game file for the build installed now, or $null
function Find-Clean([string] $kind = "") {
    # Quick: the game file is ours, and the clean file it was made from is still kept
    if (($kind -eq "" -or $kind -eq "rewrite") -and (Game-IsOurs)) {
        $made = (Read-PatchRecord).clean
        if ($made) {
            foreach ($f in @($Backup, (Join-Path $CleanDir "$made.dll"))) {
                if ((Test-Path -LiteralPath $f) -and (Md5 $f) -eq $made) { return $f }
            }
        }
    }
    if (-not $kind) { $kind = Kind-Of $Game }
    if ($kind -eq "clean") { return (Remember-Clean $Game) }
    $candidates = @()
    if (Test-Path -LiteralPath $Backup) { $candidates += $Backup }
    if (Test-Path -LiteralPath $CleanDir) { $candidates += (Get-ChildItem -LiteralPath $CleanDir -File -Filter *.dll | ForEach-Object { $_.FullName }) }
    $found = @()
    if ($kind -eq "rewrite") {
        # A patched file keeps the identity (MVID) of the clean file it was made from
        $mvid = Mvid-Of $Game "rewrite"
        if (-not $mvid) { return $null }
        foreach ($f in $candidates) {
            if ((Mvid-Of $f "clean") -eq $mvid) { $found += $f }
        }
    }
    $sums = @($found | ForEach-Object { Md5 $_ } | Sort-Object -Unique)
    if ($sums.Count -eq 1) { return $found[0] }
    # Battle.net can put back the same game build packaged differently (1 December 2026, Hearthstone 37.2: two clean
    # files with one identity, which patched to the same file). The backup is the newest one seen.
    if ($sums.Count -gt 1 -and ($found -contains $Backup)) { return $Backup }
    return $null
}

# Every game method and field the mod uses must exist in this game file. Hearthstone 37.2 (1 December
# 2026) changed the card lookups the mod calls, so those calls failed and a login popup went unread; the hooks can still
# match when this fails. Writes game-check.txt (the mod reads it when the game starts and says when something is
# missing) and returns how many are missing, or -1 if the check couldn't run.
function Check-ModAgainstGame([string] $clean) {
    try {
        $refs = Join-Path $Stage "refs"
        if (Test-Path $refs) { Remove-Item -Recurse -Force $refs }
        New-Item -ItemType Directory -Force -Path $refs | Out-Null
        Copy-Item -Force $clean (Join-Path $refs "Assembly-CSharp.dll")
        $mod = Join-Path $ModDir "HearthstoneAccess.dll"
        if (-not (Test-Path $mod)) { return -1 }
        Copy-Item -Force $mod $refs
        $modLines = @(Patcher refcheck $mod $refs $Managed)
        $ran = $LASTEXITCODE -in @(0, 5)
        $modLines | ForEach-Object { Log "  $_" }
        Remove-Item -Recurse -Force $refs -ErrorAction SilentlyContinue
        if (-not $ran) { Log "couldn't check HearthstoneAccess.dll against the game"; return -1 }
        $missingLines = @($modLines | Where-Object { $_ -like "MISSING *" })
        $report = @("missing $($missingLines.Count)", "mod $(Version-Here)") + $missingLines
        Set-Content -Path (Join-Path $ModDir "game-check.txt") -Value $report -Encoding UTF8
        Log "checked the mod against the game: $($missingLines.Count) missing"
        return $missingLines.Count
    } catch {
        Log "checking the mod against the game failed: $($_.Exception.Message)"
        return -1
    }
}

# The version this script comes with, and what's installed-from.txt says after an install
function Version-Here {
    $f = Join-Path $Here "VERSION"
    if (Test-Path $f) { return (Get-Content -Raw $f).Trim() }
    return ""
}
function Version-Label { return "Hearthstone Maccess $(Version-Here)" }

# Patches the clean file into the staging folder and checks the result. $skipUnmatched: leave out hooks that no longer
# match (after a Hearthstone update) instead of failing.
function Prepare-GameFile([string] $clean, [bool] $skipUnmatched) {
    New-Item -ItemType Directory -Force -Path $Stage | Out-Null
    $staged = Join-Path $Stage "Assembly-CSharp.dll"
    if (Test-Path $staged) { Remove-Item -Force $staged }
    if ($skipUnmatched) { $env:HSA_SKIP_UNMATCHED = "1" } else { Remove-Item Env:HSA_SKIP_UNMATCHED -ErrorAction SilentlyContinue }
    $hookList = Join-Path $Here "hooks.txt"
    $cleanSum = Md5 $clean
    $inputs = "$(Md5 $hookList) $(Patcher-Id)"
    $record = Read-PatchRecord
    $ready = Join-Path $HelperMod "Assembly-CSharp.dll"
    $readySum = Read-Sum (Join-Path $HelperMod "Assembly-CSharp.dll.md5")
    if ($record.clean -eq $cleanSum -and $record.inputs -eq $inputs -and $readySum -and (Test-Path -LiteralPath $ready)) {
        Copy-Item -Force -LiteralPath $ready -Destination $staged
        if ((Md5 $staged) -eq $readySum) {
            Remove-Item Env:HSA_SKIP_UNMATCHED -ErrorAction SilentlyContinue
            Log "  the game file prepared before is reused: same game, hooks and patcher ($readySum)"
            $script:Skipped = $record.skipped
            $script:PatchRecord = @("clean $cleanSum", "inputs $inputs", "skipped $($record.skipped)")
            return $staged
        }
        Remove-Item -Force $staged -ErrorAction SilentlyContinue
    }
    $out = @(Patcher patch $clean $staged $hookList)
    $code = $LASTEXITCODE
    Remove-Item Env:HSA_SKIP_UNMATCHED -ErrorAction SilentlyContinue
    $out | ForEach-Object { Log "  $_" }
    if ($code -ne 0 -and -not $skipUnmatched) {
        # A newer Hearthstone than this package was made for: leave out what no longer matches rather than not installing
        return (Prepare-GameFile $clean $true)
    }
    if ($code -ne 0) { Fail "the game file couldn't be prepared (see $Log). Nothing was changed." }
    $v = @(Patcher verify $staged)
    $v | ForEach-Object { Log "  $_" }
    if ($LASTEXITCODE -ne 0) { Fail "the prepared game file didn't pass its check. Nothing was changed." }
    $c = @(Patcher ilcheck $staged $clean $Managed)
    $c | ForEach-Object { Log "  $_" }
    if ($LASTEXITCODE -ne 0) { Fail "the prepared game file failed the code check (see $Log). Nothing was changed." }
    $script:Skipped = @($out | Where-Object { $_ -like "skipped: *" }).Count
    $script:PatchRecord = @("clean $cleanSum", "inputs $inputs", "skipped $($script:Skipped)")
    return $staged
}

# The clean game file $clean is "the original" for the helper from now on: Battle.net puts it back, and the helper answers
# with the mod's copy in $HelperMod. So it only changes after that copy, never before: an update that failed or stopped in
# between left the new Hearthstone's file as the original next to a mod file still made for the old Hearthstone, and the
# helper would have put that one into the new game (25 December 2026).
function Keep-Original([string] $clean) {
    $sum = Md5 $clean
    if (-not (Test-Path -LiteralPath $Backup) -or (Md5 $Backup) -ne $sum) {
        # The one before it stays in $CleanDir
        if ((Test-Path -LiteralPath $Backup) -and (Kind-Of $Backup) -eq "clean") { $null = Remember-Clean $Backup }
        Replace-File $clean $Backup
    }
    Set-Content -Path "$Backup.md5" -Value $sum -Encoding ASCII
}

# Puts the game file made from $clean where the helper installs from, and into the game
function Put-InPlace([string] $file, [string] $label, [string] $expected, [string] $clean) {
    Require-GameFile $expected
    $sum = Md5 $file
    $record = Join-Path $HelperMod "patched-from.txt"
    Remove-Item -Force -LiteralPath $record -ErrorAction SilentlyContinue
    Replace-File $file (Join-Path $HelperMod "Assembly-CSharp.dll")
    Set-Content -Path (Join-Path $HelperMod "installed-from.txt") -Value $label -Encoding UTF8
    Set-Content -Path (Join-Path $HelperMod "Assembly-CSharp.dll.md5") -Value $sum -Encoding ASCII
    if ($script:PatchRecord) { Set-Content -Path $record -Value $script:PatchRecord -Encoding ASCII }
    Keep-Original $clean
    Replace-File $file $Game $expected
    if ((Md5 $Game) -ne $sum) { Fail "the game file didn't come out right; run this again." }
    # The verified reusable copy lives in HelperMod. Only discard this run's staging file.
    if ($file -eq (Join-Path $Stage "Assembly-CSharp.dll")) {
        Remove-Item -Force -LiteralPath $file -ErrorAction SilentlyContinue
    }
    Log "installed $label ($sum)"
}

# What update-game and the helper need, kept next to the mod: this script, the patcher, the hook list, the version
function Keep-Kit {
    Keep-SafeKit
    if ((Resolve-Path $Here).Path -eq (Resolve-Path $ModDir -ErrorAction SilentlyContinue).Path) { return }
    foreach ($f in $KitFiles) {
        $p = Join-Path $Here $f
        if (Test-Path $p) { Replace-File $p (Join-Path $ModDir $f) }
    }
    Keep-App
}

# ---------- the safe copy (outside the game folder) ----------

# Only SYSTEM and administrators may change it; everyone may read it
function Lock-Safe {
    New-Item -ItemType Directory -Force -Path $Safe | Out-Null
    if (-not (Get-Command icacls.exe -ErrorAction SilentlyContinue)) { return }
    # Owned by Administrators: a folder someone made here first would otherwise stay theirs to change
    $null = Run-Program "icacls.exe" @($Safe, "/setowner", "*S-1-5-32-544", "/T", "/C")
    $null = Run-Program "icacls.exe" @($Safe, "/inheritance:r", "/grant:r", "*S-1-5-18:(OI)(CI)F", "*S-1-5-32-544:(OI)(CI)F", "*S-1-5-32-545:(OI)(CI)RX")
    if ($LASTEXITCODE -ne 0) { Log "couldn't lock the safe copy's folder (icacls exit $LASTEXITCODE)" }
}

# The helper's script and the patcher, from the package being installed (never from the game folder: the helper runs
# them as SYSTEM)
function Keep-SafeKit {
    if ((Test-Path $SafeKit) -and (Resolve-Path $Here).Path -eq (Resolve-Path $SafeKit).Path) { return }
    if (-not $Player) {
        Lock-Safe
        $owner = Join-Path $Safe "game-folder.txt"
        if (Plain-Path $owner) { Set-Content -LiteralPath $owner -Value $HS -Encoding UTF8 }
    }
    New-Item -ItemType Directory -Force -Path $SafeKit | Out-Null
    foreach ($f in $KitFiles) {
        $p = Join-Path $Here $f
        if (Test-Path $p) { Replace-File $p (Join-Path $SafeKit $f) }
    }
}

# Parts of the Accessibility folder that aren't kept: logs, work folders, old copies, the kit (kept from the package)
function Skip-InSafe([string] $rel) {
    $parts = @($rel -split '[\\/]')
    foreach ($p in $parts) {
        if (@("staging", ".update-download", "_to_delete") -contains $p -or $p -like "*.hsa-new*") { return $true }
    }
    $name = $parts[-1]
    # Back up only the DLLs supplied with the mod and verified copies of game files.
    if ($name -like "*.dll*") {
        if ($parts.Count -eq 2 -and $parts[0] -eq "HearthstoneAccess" -and $name -in $RuntimeFiles) { return $false }
        if ($parts.Count -eq 3 -and $parts[0] -in @("Hearthstone Maccess app", "Hearthstone Access app") -and
            $parts[1] -eq "files" -and $name -in $RuntimeFiles) { return $false }
        return ($parts -join "/") -notmatch '^(mod/Assembly-CSharp\.dll(\.md5)?|backup/Assembly-CSharp\.original\.dll(\.md5)?|HearthstoneAccess/clean/[0-9a-f]{32}\.dll)$'
    }
    if ($name -like "*.log" -or $name -like "*.log.*" -or @(".updating", ".helper-disabled") -contains $name) { return $true }
    if ($parts.Count -eq 2 -and $parts[0] -eq "HearthstoneAccess" -and $KitFiles -contains $name) { return $true }
    return $false
}

function Rel-Path([string] $root, [string] $full) { return $full.Substring($root.Length).TrimStart([char[]]@([char]92, [char]47)) }

# Makes the safe copy match the Accessibility folder (only while the mod is all there)
function Mod-Complete {
    return (Test-Path (Join-Path $ModDir "HearthstoneAccess.dll")) -and (Test-Path (Join-Path $HelperMod "Assembly-CSharp.dll"))
}
function Sync-Safe {
    try {
        if (-not (Mod-Complete) -or -not (Test-Path $Safe)) { return }
        $root = (Resolve-Path $Acc).Path
        New-Item -ItemType Directory -Force -Path $SafeAcc | Out-Null
        $safeRoot = (Resolve-Path $SafeAcc).Path
        $keep = @{}
        foreach ($f in @(Get-ChildItem -LiteralPath $root -Recurse -File -Force)) {
            $rel = Rel-Path $root $f.FullName
            if (Skip-InSafe $rel) { continue }
            $keep[$rel.ToLowerInvariant()] = $true
            $to = Join-Path $safeRoot $rel
            $t = Get-Item -LiteralPath $to -Force -ErrorAction SilentlyContinue
            if ($t -and $t.Length -eq $f.Length -and $t.LastWriteTimeUtc -eq $f.LastWriteTimeUtc) { continue }
            New-Item -ItemType Directory -Force -Path (Split-Path $to) | Out-Null
            Copy-Item -Force -LiteralPath $f.FullName -Destination $to
            (Get-Item -LiteralPath $to -Force).LastWriteTimeUtc = $f.LastWriteTimeUtc
        }
        # Retire stale copies of files the helper manages.
        foreach ($f in @(Get-ChildItem -LiteralPath $safeRoot -Recurse -File -Force)) {
            $rel = Rel-Path $safeRoot $f.FullName
            if (-not $keep.ContainsKey($rel.ToLowerInvariant()) -and -not (Skip-InSafe $rel)) { Remove-Item -Force -LiteralPath $f.FullName }
        }
        foreach ($d in @(Get-ChildItem -LiteralPath $safeRoot -Recurse -Directory -Force | Sort-Object { $_.FullName.Length } -Descending)) {
            if (@(Get-ChildItem -LiteralPath $d.FullName -Force).Count -eq 0) { Remove-Item -Force -LiteralPath $d.FullName }
        }
        $theirs = Join-Path $HS "Strings\enUS\ACCESSIBILITY.txt"
        if (Test-Path $theirs) {
            New-Item -ItemType Directory -Force -Path (Split-Path $SafeStrings) | Out-Null
            Copy-Item -Force -LiteralPath $theirs -Destination $SafeStrings
        }
    } catch {
        Log "couldn't update the safe copy: $($_.Exception.Message)"
    }
}

# Puts back every kept file that's missing (never overwrites one that's there, unless it's an $older one); returns how many
function Restore-FromSafe([bool] $older = $false) {
    $there = {
        param($from, $to)
        if (-not (Test-Path -LiteralPath $to)) { return $false }
        return -not $older -or (Get-Item -LiteralPath $to -Force).LastWriteTimeUtc -ge (Get-Item -LiteralPath $from -Force).LastWriteTimeUtc
    }
    $n = 0
    if (Test-Path $SafeAcc) {
        $safeRoot = (Resolve-Path $SafeAcc).Path
        foreach ($f in @(Get-ChildItem -LiteralPath $safeRoot -Recurse -File -Force)) {
            $rel = Rel-Path $safeRoot $f.FullName
            if (Skip-InSafe $rel) { continue }
            $to = Join-Path $Acc $rel
            if (& $there $f.FullName $to) { continue }
            New-Item -ItemType Directory -Force -Path (Split-Path $to) | Out-Null
            Copy-Item -Force -LiteralPath $f.FullName -Destination $to
            $n++
        }
    }
    foreach ($name in $KitFiles) {
        $from = Join-Path $SafeKit $name
        $to = Join-Path $ModDir $name
        if ((Test-Path $from) -and -not (& $there $from $to)) {
            New-Item -ItemType Directory -Force -Path $ModDir | Out-Null
            Copy-Item -Force -LiteralPath $from -Destination $to
            $n++
        }
    }
    $theirs = Join-Path $HS "Strings\enUS\ACCESSIBILITY.txt"
    if ((Test-Path $SafeStrings) -and (Test-Path (Split-Path $theirs)) -and -not (& $there $SafeStrings $theirs)) {
        Copy-Item -Force -LiteralPath $SafeStrings -Destination $theirs
        $n++
    }
    return $n
}

# The app (Hearthstone Maccess.exe, next to the files folder this script is in) is kept in the Accessibility folder,
# with its files: the mod options in the game open it from there (message editor, update check), and Repair works
# from it. The copy it replaces goes to _to_delete, and so does the one under the mod's old name.
$InstalledApp = Join-Path $Acc "Hearthstone Maccess app"
$OldNamedApp = Join-Path $Acc "Hearthstone Access app"
function Set-AppAside([string] $folder) {
    if (-not (Test-Path -LiteralPath $folder)) { return }
    $to = Join-Path $Acc "_to_delete"
    New-Item -ItemType Directory -Force -Path $to | Out-Null
    Move-Item -Force -LiteralPath $folder -Destination (Join-Path $to "$(Split-Path -Leaf $folder) (before $(Get-Date -Format 'yyyyMMdd-HHmmss'))")
}
# A locked app must not leave Repair pointing to the previous mod. Keep a
# complete copy from the installer in the protected kit area for a later retry.
$PendingApp = Join-Path $Safe "pending-app"
function Install-AppCopy([string] $from) {
    $tmp = "$InstalledApp.hsa-new.$PID"
    $previous = $null
    try {
        if (Test-Path -LiteralPath $tmp) { Remove-Item -Recurse -Force -LiteralPath $tmp }
        Copy-Item -Recurse -Force -LiteralPath $from -Destination $tmp
        Remove-Item -Force -Path (Join-Path $tmp "Hearthstone Access.exe*")
        if (Test-Path -LiteralPath $InstalledApp) {
            $dir = Join-Path $Acc "_to_delete"
            New-Item -ItemType Directory -Force -Path $dir | Out-Null
            $backup = Join-Path $dir "Hearthstone Maccess app (before $(Get-Date -Format 'yyyyMMdd-HHmmssfff'))"
            [IO.Directory]::Move($InstalledApp, $backup)
            $previous = $backup
        }
        [IO.Directory]::Move($tmp, $InstalledApp)
    } catch {
        if ($previous -and -not (Test-Path -LiteralPath $InstalledApp)) {
            [IO.Directory]::Move($previous, $InstalledApp)
        }
        throw
    } finally {
        if (Test-Path -LiteralPath $tmp) { Remove-Item -Recurse -Force -LiteralPath $tmp -ErrorAction SilentlyContinue }
    }
    Log "app kept in $InstalledApp"
    Retire-OldNamedApp
}

function Keep-App {
    if ($ByGlacier) { Retire-App; return }
    $package = Split-Path -Parent $Here
    if ((Split-Path -Leaf $Here) -ne "files" -or -not (Test-Path (Join-Path $package "Hearthstone Maccess.exe"))) { return }
    $from = (Resolve-Path $package).Path
    # A new installation supersedes any queued copy, even at the same version.
    if (Test-Path -LiteralPath $PendingApp) { Remove-Item -Recurse -Force -LiteralPath $PendingApp }
    if ((Test-Path $InstalledApp) -and ((Resolve-Path $InstalledApp).Path -eq $from)) { return }
    try {
        Install-AppCopy $from
    } catch {
        Log "couldn't replace the app yet: $($_.Exception.Message)"
        $temp = "$PendingApp.$PID"
        try {
            if (Test-Path -LiteralPath $temp) { Remove-Item -Recurse -Force -LiteralPath $temp }
            Copy-Item -Recurse -Force -LiteralPath $from -Destination $temp
            [IO.Directory]::Move($temp, $PendingApp)
            Write-Host "Close the previous Maccess app. The helper will finish updating it."
        } catch {
            Log "couldn't queue the app update: $($_.Exception.Message)"
            Write-Host "Close the previous Maccess app and run Repair from the download to update the app."
        }
    }
}

function Retry-AppUpdate {
    if ((Test-Path -LiteralPath $GlacierNote) -or -not (Test-Path -LiteralPath $PendingApp) -or -not (Mod-Complete)) { return }
    # The game may have been repaired from another copy since the failed update.
    foreach ($name in @("HearthstoneAccess.dll", "hsa-windows.ps1")) {
        if ((Md5 (Join-Path $PendingApp "files\$name")) -ne (Md5 (Join-Path $ModDir $name))) { return }
    }
    Install-AppCopy $PendingApp
    Remove-Item -Recurse -Force -LiteralPath $PendingApp
    Sync-Safe
}

# Tried again by the helper when it doesn't work (Windows keeps the folder while the app in it is open)
function Retire-OldNamedApp {
    try {
        if (Test-Path (Join-Path $InstalledApp "Hearthstone Maccess.exe")) { Set-AppAside $OldNamedApp }
    } catch {
        Log "couldn't move the app's copy under the old name to _to_delete yet: $($_.Exception.Message)"
    }
}

# Glacier keeps the mod now: the app kept in the Accessibility folder goes to _to_delete, so nothing opens an older copy
# of it, and the address for newer versions goes from the kit
function Retire-App {
    foreach ($folder in @($InstalledApp, $OldNamedApp)) {
        try {
            if (Test-Path -LiteralPath $folder) {
                Set-AppAside $folder
                Log "Glacier installed the mod: moved $(Split-Path -Leaf $folder) to _to_delete"
            }
        } catch {
            Log "couldn't move $(Split-Path -Leaf $folder) out of the Accessibility folder: $($_.Exception.Message)"
        }
    }
    if (Test-Path -LiteralPath $PendingApp) { Remove-Item -Recurse -Force -LiteralPath $PendingApp -ErrorAction SilentlyContinue }
    foreach ($f in @((Join-Path $ModDir "update-repo.txt"), (Join-Path $SafeKit "update-repo.txt"))) {
        Remove-Item -Force -LiteralPath $f -ErrorAction SilentlyContinue
    }
}

# Glacier's note (see GLACIER at the top): written when Glacier runs install, removed by any other install and by remove
function Set-GlacierNote([bool] $on) {
    try {
        if ($on) {
            $text = "Hearthstone Maccess was installed by Glacier (Arctic Labs), which keeps it up to date.`r`n" +
                "The mod options in the game (F3) open Glacier for ""Change what the mod says"", ""Check for a newer version"", ""Repair Hearthstone Maccess"" and bug reports.`r`n"
            [IO.File]::WriteAllText($GlacierNote, $text, (New-Object Text.UTF8Encoding $false))
        } elseif (Test-Path -LiteralPath $GlacierNote) {
            Remove-Item -Force -LiteralPath $GlacierNote
            Log "Glacier's note removed"
        }
    } catch {
        Log "couldn't $(if ($on) { 'write' } else { 'remove' }) Glacier's note: $($_.Exception.Message)"
    }
}

# The scheduled task that runs the helper. As SYSTEM since 11 December 2026 (Windows testers): it ran as the account
# that installed it, which on a standard account (or when another account gave the administrator password) had no
# right to change the game file, or only ran when that other account logged on. It starts with Windows and at every
# logon, and is started again if it stops. It runs the script in the safe copy, which Battle.net can't remove.
function Account-Name([string] $sid) {
    return (New-Object Security.Principal.SecurityIdentifier $sid).Translate([Security.Principal.NTAccount]).Value
}
function Register-Helper {
    if (-not (Get-Command Register-ScheduledTask -ErrorAction SilentlyContinue)) {
        Log "no scheduled tasks here (a test outside Windows): helper not registered"
        return
    }
    $script = Join-Path $SafeKit "hsa-windows.ps1"
    if (-not (Test-Path $script)) { $script = Join-Path $ModDir "hsa-windows.ps1" }
    $arg = "-NoProfile -NonInteractive -WindowStyle Hidden -ExecutionPolicy Bypass -File `"$script`" watch -GameDir `"$HS`""
    $action = New-ScheduledTaskAction -Execute "powershell.exe" -Argument $arg
    $triggers = @((New-ScheduledTaskTrigger -AtStartup), (New-ScheduledTaskTrigger -AtLogOn))
    $principal = New-ScheduledTaskPrincipal -UserId (Account-Name "S-1-5-18") -LogonType ServiceAccount -RunLevel Highest
    $settings = New-ScheduledTaskSettingsSet -AllowStartIfOnBatteries -DontStopIfGoingOnBatteries -ExecutionTimeLimit ([TimeSpan]::Zero) -MultipleInstances IgnoreNew -RestartCount 999 -RestartInterval (New-TimeSpan -Minutes 1)
    # Don't stop the task that's running this very update, even before registering the new script.
    if (-not $env:HSA_NO_HELPER_RESTART) {
        try { Stop-ScheduledTask -TaskName $TaskName -ErrorAction SilentlyContinue } catch { }
    }
    Register-ScheduledTask -TaskName $TaskName -Action $action -Trigger $triggers -Principal $principal -Settings $settings -Force | Out-Null
    # The helper's spoken notices, in the session of whoever is logged on (any account in Users)
    try {
        $sayArg = "-NoProfile -NonInteractive -WindowStyle Hidden -ExecutionPolicy Bypass -File `"$script`" say -GameDir `"$HS`""
        $sayAction = New-ScheduledTaskAction -Execute "powershell.exe" -Argument $sayArg
        $sayPrincipal = New-ScheduledTaskPrincipal -GroupId (Account-Name "S-1-5-32-545") -RunLevel Limited
        $saySettings = New-ScheduledTaskSettingsSet -AllowStartIfOnBatteries -DontStopIfGoingOnBatteries -ExecutionTimeLimit (New-TimeSpan -Minutes 2) -MultipleInstances IgnoreNew
        Register-ScheduledTask -TaskName $NoticeTask -Action $sayAction -Principal $sayPrincipal -Settings $saySettings -Force | Out-Null
    } catch {
        Log "couldn't set up the helper's spoken notices: $($_.Exception.Message)"
    }
    # An automatic update run by the helper itself: restarting the task would stop the update half way. The helper goes on
    # with the new script when the update is done (Cmd-Watch).
    if ($env:HSA_NO_HELPER_RESTART) { return }
    # Running now: restart it so it uses this version of the script
    try { Stop-ScheduledTask -TaskName $TaskName -ErrorAction SilentlyContinue } catch { }
    Start-ScheduledTask -TaskName $TaskName
    Log "helper registered and started"
}

# ---------- the player's helper ----------

# A SYSTEM helper (or an early one, in the game's folder) from an install with administrator rights
function System-HelperThere {
    if (Test-Path -LiteralPath (Join-Path $SystemSafe "kit\hsa-windows.ps1")) { return $true }
    if ($env:HSA_TEST_PLAYER_DIR -or -not (Get-Command Get-ScheduledTask -ErrorAction SilentlyContinue)) { return $false }
    return [bool](Get-ScheduledTask -TaskName $TaskName -ErrorAction SilentlyContinue)
}
function Player-HelperRuns {
    return @(Get-Process -Name $RunName -ErrorAction SilentlyContinue | Where-Object { $_.Path -eq $PlayerHelper })
}
function Stop-PlayerHelper {
    foreach ($p in @(Player-HelperRuns)) {
        # With the PowerShell it runs
        $null = Run-Program "taskkill.exe" @("/PID", $p.Id, "/T", "/F")
        try { $null = $p.WaitForExit(5000) } catch { }
    }
}
function Register-PlayerHelper {
    Set-Content -LiteralPath (Join-Path $PlayerSafe "game-folder.txt") -Value $HS -Encoding UTF8
    if (-not (Test-Path $RunKey)) { New-Item -Path $RunKey -Force | Out-Null }
    Set-ItemProperty -Path $RunKey -Name $RunName -Value "`"$PlayerHelper`""
    # (not as part of this script's own output: Glacier would wait for the helper to end)
    Start-Process -FilePath $PlayerHelper -WorkingDirectory $PlayerSafe
    for ($i = 0; $i -lt 20 -and -not @(Player-HelperRuns).Count; $i++) { Start-Sleep -Milliseconds 250 }
    if (-not @(Player-HelperRuns).Count) { Fail "the background helper couldn't be started. Your antivirus may have stopped it." }
    Log "the player's helper is set up and started$(if (System-HelperThere) { '; the SYSTEM helper from an earlier install does nothing from now on' })"
}
# Retire only the helper for this game. Windows keeps the running program locked.
function Retire-PlayerHelper([bool] $itself = $false) {
    $marker = Join-Path $PlayerSafe "game-folder.txt"
    if (-not (Plain-Path $marker) -or -not [IO.File]::Exists($marker) -or [IO.File]::ReadAllText($marker).Trim() -ne $HS) { return }
    if (-not $itself) { Stop-PlayerHelper }
    Remove-ItemProperty -Path $RunKey -Name $RunName -ErrorAction SilentlyContinue
    Remove-SafeFiles $PlayerSafe $itself
}

# Is the mod still the player's helper's? Asked every two seconds. True: go on. "gone": it was removed, or another
# installer put it in with a helper of its own. "back": Battle.net cleared the folder, .helper-disabled with it, so a SYSTEM
# helper from an earlier install may have put its older copy of the mod there: ours goes over it.
function Player-Check {
    $mark = Helper-Mark
    if ($mark -eq "player") { return "ours" }
    if ($mark -eq "off") { return "gone" }
    $sum = Join-Path $HelperMod "Assembly-CSharp.dll.md5"
    $kept = Join-Path $SafeAcc "mod\Assembly-CSharp.dll.md5"
    if (Test-Path -LiteralPath $sum) {
        # An install writes this file anew; a copy put back keeps its time
        if (-not (Test-Path -LiteralPath $kept)) { return "gone" }
        if ((Get-Item -LiteralPath $sum).LastWriteTimeUtc -gt (Get-Item -LiteralPath $kept).LastWriteTimeUtc) { return "gone" }
    }
    if (-not (Test-Path -LiteralPath $kept)) { return "ours" }   # nothing there and nothing kept: nothing to do
    return "back"
}

# ---------- commands ----------

function Cmd-Install {
    Require-Kit
    Require-WholeGame
    Require-Closed
    if ($Player -and -not (May-Change)) { Need-Administrator "this Windows account can't change the Hearthstone folder ($HS)." }
    Take-UpdateLock 90
    Write-Host "Progress: Checking the original game files."
    $expected = Md5 $Game
    $kind = if (Game-IsOurs) { "rewrite" } else { Kind-Of $Game }
    if ($kind -eq "hsa") {
        Fail "Hearthstone has another version of Hearthstone Access in it (such as the official one). In Battle.net, select Hearthstone, open the options menu next to Play, choose Scan and Repair and wait for it to finish. Then run this again."
    }
    $clean = Find-Clean $kind
    if (-not $clean) {
        Fail "couldn't find the original game file for this version of Hearthstone. In Battle.net, select Hearthstone, open the options menu next to Play, choose Scan and Repair, then run this again."
    }
    Log "using clean game file $(Md5 $clean)"
    Write-Host "Progress: Preparing the game files."
    $staged = Prepare-GameFile $clean $false
    Require-GameFile $expected

    # The mod's files: the mod, its speech (Tolk and its helpers, loaded from this folder), strings and sounds
    Write-Host "Progress: Copying the mod and speech files."
    New-Item -ItemType Directory -Force -Path $ModDir | Out-Null
    Replace-File (Join-Path $Here "HearthstoneAccess.dll") (Join-Path $ModDir "HearthstoneAccess.dll")
    foreach ($f in @("Tolk.dll", "nvdaControllerClient64.dll", "SAAPI64.dll")) {
        $p = Join-Path $Here $f
        if (Test-Path $p) { Replace-File $p (Join-Path $ModDir $f) }
    }
    $strings = Join-Path $Here "Strings"
    if (Test-Path $strings) {
        New-Item -ItemType Directory -Force -Path (Join-Path $ModDir "Strings") | Out-Null
        Copy-Item -Recurse -Force -Path (Join-Path $strings "*") -Destination (Join-Path $ModDir "Strings")
        # The game's own Strings folder is read first: put the mod's messages there too (an older copy is kept)
        $mine = Join-Path $strings "enUS\ACCESSIBILITY.txt"
        $theirs = Join-Path $HS "Strings\enUS\ACCESSIBILITY.txt"
        if ((Test-Path $mine) -and (Test-Path (Split-Path $theirs))) {
            if ((Test-Path $theirs) -and -not (Test-Path "$theirs.before-hearthstone-access")) { Copy-Item -Force $theirs "$theirs.before-hearthstone-access" }
            Replace-File $mine $theirs
        }
    }
    $sounds = Join-Path $Here "Sounds"
    if (Test-Path $sounds) {
        New-Item -ItemType Directory -Force -Path (Join-Path $Acc "Sounds") | Out-Null
        Copy-Item -Force -Path (Join-Path $sounds "*.wav") -Destination (Join-Path $Acc "Sounds")
    }
    Put-InPlace $staged (Version-Label) $expected $clean
    Write-Host "Progress: Setting up the background helper."
    if ($Player) {
        if ((Helper-Mark) -ne "player") { Set-Content -LiteralPath $Disabled -Value "player" -Encoding ASCII }
        Stop-PlayerHelper
    } else {
        if (Test-Path $Disabled) { Remove-Item -Force $Disabled }
        Retire-PlayerHelper
    }
    Keep-Kit
    Set-GlacierNote $ByGlacier
    Sync-Safe
    if ($Player) { Register-PlayerHelper } else { Register-Helper }
    Write-Host "Progress: Checking compatibility with Hearthstone."
    $missing = Check-ModAgainstGame $clean
    if ($missing -gt 0) { Write-Host "Compatibility: Some features may be unavailable. Check for updates." }
    elseif ($missing -lt 0) { Write-Host "Compatibility: The check could not finish." }
    if ($script:Skipped -gt 0) {
        Write-Host "Done: Hearthstone Maccess is installed, but $($script:Skipped) of its game hooks don't match this version of Hearthstone, so some things may not be read. Start Hearthstone from Battle.net as usual."
    } else {
        Write-Host "Done: Hearthstone Maccess is installed. Start Hearthstone from Battle.net as usual. A background helper keeps it installed when Battle.net checks the game files or updates Hearthstone."
    }
}

function Cmd-UpdateGame {
    Require-Closed
    Take-UpdateLock 0
    $expected = Md5 $Game
    if ((Kind-Of $Game) -ne "clean") { Fail "the game file isn't a clean Hearthstone file." }
    $clean = Remember-Clean $Game
    $sum = Md5 $clean
    if ($sum -ne $expected) { Fail "the game file changed before it could be backed up." }
    Log "Hearthstone was updated: new clean game file $sum"
    $staged = Prepare-GameFile $clean $true
    Put-InPlace $staged (Version-Label) $expected $clean
    $report = @("$(Get-Date -Format 'yyyy-MM-dd HH:mm:ss') game file $sum", "Hooks left out because they no longer match the game: $($script:Skipped)")
    Set-Content -Path (Join-Path $ModDir "update-report.txt") -Value $report -Encoding UTF8
    $missing = Check-ModAgainstGame $clean
    Sync-Safe
    if ($missing -gt 0) {
        # The helper checks for a newer version straight away when it sees this
        Speak "Hearthstone was updated, and parts of Hearthstone Maccess don't match it yet, so some things may not work until Hearthstone Maccess is updated. If the game is already open, restart it."
    } elseif ($script:Skipped -gt 0) {
        Speak "Hearthstone Maccess is ready for the new version of Hearthstone, but $($script:Skipped) of its game hooks no longer match, so some things may not be read."
    } else {
        Speak "Hearthstone Maccess is ready for the new version of Hearthstone. If the game is already open, restart it."
    }
}

function Cmd-Status {
    Write-Host "Hearthstone folder: $HS"
    $product = Join-Path $HS ".product.db"
    try {
        if ((Test-Path -LiteralPath $product) -and (Get-Content -LiteralPath $product -Raw -Encoding ASCII) -match '[0-9]+\.[0-9]+\.[0-9]+\.[0-9]+') {
            Write-Host "Hearthstone build: $($Matches[0])"
        }
    } catch { Log "game version unavailable" }
    $ours = Game-IsOurs
    $whole = Game-Whole
    $kind = if ($ours) { "rewrite" } elseif ($whole) { Kind-Of $Game } else { "missing files" }
    if (-not $whole) { Write-Host "Some of Hearthstone's own files are missing." }
    switch ($kind) {
        "clean" { Write-Host "The game file is the original (no mod)." }
        "rewrite" { Write-Host "Hearthstone Maccess is installed in the game." }
        "hsa" { Write-Host "Another version of Hearthstone Access (such as the official one) is in the game." }
        "missing files" { }
        default { Write-Host "The game file isn't one this script knows: Hearthstone was probably updated." }
    }
    $from = Join-Path $HelperMod "installed-from.txt"
    if ($kind -eq "rewrite" -and -not $ours) { Write-Host "Game file differs from helper copy." }
    if (Test-Path $from) {
        $label = Get-Content -LiteralPath $from -TotalCount 1
        if ($label) { Write-Host "Helper installs: $($label.Trim())" }
    }
    if ($kind -eq "rewrite" -or (Test-Path $from)) {
        # Read only the public mod counts from the last check. A report left behind by a
        # previous installation cannot establish that today's files are compatible.
        foreach ($name in @("HearthstoneAccess.dll", "Tolk.dll", "nvdaControllerClient64.dll", "SAAPI64.dll", "Strings\enUS\ACCESSIBILITY.txt", "hooks.txt", "VERSION")) {
            $file = Join-Path $ModDir $name
            if (-not (Test-Path -LiteralPath $file -PathType Leaf) -or (Get-Item -LiteralPath $file).Length -eq 0) {
                Write-Host "Mod files: incomplete"
                break
            }
        }
        try {
            $inputs = Join-Path $HelperMod "patched-from.txt"
            if ($ours -and (Test-Path -LiteralPath $inputs)) {
                foreach ($line in Get-Content -LiteralPath $inputs) {
                    if ($line -match '^skipped ([0-9]+)$') { Write-Host "Hooks skipped: $($Matches[1])" }
                }
            }
            $check = Join-Path $ModDir "game-check.txt"
            if ($ours -and (Test-Path -LiteralPath $check) -and (Test-Path -LiteralPath $from) -and
                (Get-Item -LiteralPath $check).LastWriteTimeUtc -ge (Get-Item -LiteralPath $from).LastWriteTimeUtc) {
                $first = Get-Content -LiteralPath $check -TotalCount 1
                if ($first -match '^missing ([0-9]+)$') { Write-Host "Missing game references: $($Matches[1])" }
            }
        } catch { Log "previous compatibility report unreadable" }
    }
    $task = $null
    if (-not $Player -and (Get-Command Get-ScheduledTask -ErrorAction SilentlyContinue)) { $task = Get-ScheduledTask -TaskName $TaskName -ErrorAction SilentlyContinue }
    if ($Player) {
        Write-Host "Background helper: $(if (-not (Test-Path -LiteralPath $PlayerHelper)) { 'not set up' } elseif (@(Player-HelperRuns).Count) { 'Running' } else { 'Not running' }) (runs as you)"
    } elseif ($task) { Write-Host "Background helper: $($task.State) (runs as $($task.Principal.UserId))" } else { Write-Host "Background helper: not set up" }
    if (Test-Path (Join-Path $SafeKit "hsa-windows.ps1")) { Write-Host "Safe copy: $Safe" } else { Write-Host "Safe copy: none yet (install again to make one)" }
    if ((Helper-Mark) -eq "off") { Write-Host "The helper is paused (remove was run)." }
    if ($kind -eq "clean" -and (Saved-MaccessFiles)) { Write-Host "Saved Maccess files remain." }
    if (Test-Path -LiteralPath $GlacierNote) { Write-Host "Updates: by Glacier" }
    $report = Join-Path $ModDir "update-report.txt"
    if (Test-Path $report) { Write-Host "Last automatic update: $((Get-Content $report) -join ' ')" }
}

# Windows PowerShell follows directory junctions. Check every component, including
# the leaf. A missing component is safe to skip, an inaccessible one is an error.
function Plain-Path([string] $path) {
    $path = [IO.Path]::GetFullPath($path)
    while ($path) {
        try {
            if ([IO.File]::GetAttributes($path) -band [IO.FileAttributes]::ReparsePoint) { return $false }
        } catch [IO.FileNotFoundException] {
        } catch [IO.DirectoryNotFoundException] {
        }
        $path = [IO.Path]::GetDirectoryName($path)
    }
    return $true
}

function Maccess-Label {
    $label = Join-Path $HelperMod "installed-from.txt"
    return ((Plain-Path $label) -and [IO.File]::Exists($label) -and
        (Get-Content -LiteralPath $label -TotalCount 1) -match '^Hearthstone (Maccess |Access Rewrite )\d')
}

function Saved-MaccessFiles {
    if (-not (Plain-Path $Disabled) -or -not [IO.File]::Exists($Disabled)) { return $false }
    $marker = [IO.File]::ReadAllText($Disabled).Trim()
    # Older standalone versions kept the installed label and an empty pause file.
    return ($marker -eq $KeptMarker -or ($marker -eq "" -and (Maccess-Label)))
}

function Remove-Files([string] $folder, [string[]] $names) {
    if (-not (Plain-Path $folder) -or -not [IO.Directory]::Exists($folder)) { return }
    foreach ($name in $names) {
        $path = Join-Path $folder $name
        if ([IO.File]::Exists($path) -and (Plain-Path $path)) { [IO.File]::Delete($path) }
    }
}

# Never remove a tree. Keep folders containing any unrecognized files.
function Remove-Empty([string] $folder) {
    if ((Plain-Path $folder) -and [IO.Directory]::Exists($folder) -and
        [IO.Directory]::GetFileSystemEntries($folder).Length -eq 0) { [IO.Directory]::Delete($folder) }
}

function Remove-AppFiles([string] $folder) {
    if (-not (Plain-Path $folder) -or -not [IO.Directory]::Exists($folder)) { return }
    $files = Join-Path $folder "files"
    # Earlier versions were named Hearthstone Access. Leave any unrelated app of that name alone.
    if (-not [IO.File]::Exists((Join-Path $files "hsa-windows.ps1")) -and
        -not [IO.File]::Exists((Join-Path $folder "Hearthstone Maccess.exe"))) { return }
    Remove-Files $files ($KitFiles + $RuntimeFiles + @("short-phrases.txt", "phrases-catalog.json",
        "README-Windows.txt", "Install Hearthstone Maccess.cmd", "Install Hearthstone Access.cmd"))
    Remove-Files (Join-Path $files "Sounds") $SoundFiles
    foreach ($d in @("Sounds", "Strings\enUS", "Strings")) { Remove-Empty (Join-Path $files $d) }
    Remove-Empty $files
    Remove-Files $folder @("Hearthstone Maccess.exe.config", "Hearthstone Access.exe.config", "README.txt", "changelog.txt",
        "Quick-Install.txt", "installation.html", "key-bindings.html", "features.html", "Hearthstone Access.exe", "Hearthstone Maccess.exe")
    Remove-Empty $folder
}

function Remove-InstallationFiles([string] $root, [bool] $complete) {
    if (-not (Plain-Path $root) -or -not [IO.Directory]::Exists($root)) { return }
    $mod = Join-Path $root "HearthstoneAccess"
    Remove-Files $mod ($KitFiles + $RuntimeFiles + @("game-check.txt", "update-report.txt",
        "staging\Assembly-CSharp.dll", "staging\refs\Assembly-CSharp.dll"))
    Remove-Files (Join-Path $root "mod") @("Assembly-CSharp.dll", "Assembly-CSharp.dll.md5", "installed-from.txt", "patched-from.txt")
    Remove-Files (Join-Path $root "Sounds") $SoundFiles
    Remove-Files $root @(".quit-game-request", "glacier.txt")
    if ($complete) {
        Remove-Files $root @("windows-voice.txt", "windows-voice-rate.txt", "windows-voice-pitch.txt", "windows-voice-volume.txt",
            "windows-use-windows-voice.txt", "macos-friends-order.txt", "macos-zone-names.txt", "macos-tips.txt",
            "macos-phrases.txt", "no-auto-update", "no-update-check", "disable-mercenaries.txt",
            "backup\Assembly-CSharp.original.dll", "backup\Assembly-CSharp.original.dll.md5")
        Remove-Files $mod @("classic-options.txt", "verbose-log.txt", "app.log", "app.log.1", "install.log", "install.log.1",
            "helper.log", "helper.log.1", "HearthstoneAccess.log", "HearthstoneAccess.log.1", "HearthstoneAccess (older version).log")
        $sets = Join-Path $root "phrase-sets"
        if ((Plain-Path $sets) -and [IO.Directory]::Exists($sets)) {
            foreach ($file in Get-ChildItem -LiteralPath $sets -File -Force -Filter "*.txt") {
                if ((Plain-Path $file.FullName) -and (Get-Content -LiteralPath $file.FullName -TotalCount 2 |
                    Where-Object { $_ -match '^# (Set: |Wording for Hearthstone (Maccess|Access) messages)' })) {
                    Remove-Files $sets @($file.Name)
                }
            }
        }
        $cleanFolder = Join-Path $mod "clean"
        if ((Plain-Path $cleanFolder) -and [IO.Directory]::Exists($cleanFolder)) {
            foreach ($file in Get-ChildItem -LiteralPath $cleanFolder -File -Force -Filter "*.dll") {
                if ($file.Name -match '^[0-9a-f]{32}\.dll$' -and (Plain-Path $file.FullName) -and (Md5 $file.FullName) -eq $file.BaseName) {
                    Remove-Files $cleanFolder @($file.Name)
                }
            }
        }
        $retired = Join-Path $root "_to_delete"
        if ((Plain-Path $retired) -and [IO.Directory]::Exists($retired)) {
            foreach ($dir in Get-ChildItem -LiteralPath $retired -Directory -Force) {
                if ($dir.Name -match '^Hearthstone (Maccess|Access) app \(before \d{8}-\d{6}(\d{3})?\)$') { Remove-AppFiles $dir.FullName }
            }
        }
        foreach ($name in @("Hearthstone Maccess app", "Hearthstone Access app")) { Remove-AppFiles (Join-Path $root $name) }
        foreach ($d in @("backup", "_to_delete", "phrase-sets", "HearthstoneAccess\clean")) {
            Remove-Empty (Join-Path $root $d)
        }
    }
    foreach ($d in @("Strings\enUS", "Strings", "staging\refs", "staging")) { Remove-Empty (Join-Path $mod $d) }
    foreach ($d in @("mod", "HearthstoneAccess", "Sounds")) { Remove-Empty (Join-Path $root $d) }
}

# The task names and ProgramData directory are shared across installations.
# For installations predating game-folder.txt, the registered helper supplies ownership.
function Stop-OwnedHelper {
    $owner = Join-Path $Safe "game-folder.txt"
    $marked = (Plain-Path $owner) -and [IO.File]::Exists($owner)
    $ours = $marked -and ([IO.File]::ReadAllText($owner).Trim() -eq $HS)
    $other = $marked -and -not $ours
    if (Get-Command Get-ScheduledTask -ErrorAction SilentlyContinue) {
        $tasks = @(Get-ScheduledTask -TaskPath "\" -ErrorAction Stop | Where-Object { $_.TaskName -in @($TaskName, $NoticeTask) })
        foreach ($task in $tasks) {
            $action = @($task.Actions)
            $verb = if ($task.TaskName -eq $TaskName) { "watch" } else { "say" }
            if ($action.Count -ne 1 -or [IO.Path]::GetFileName($action[0].Execute) -ne "powershell.exe" -or
                $action[0].Arguments -notmatch ('-File\s+"([^"]+)"\s+' + $verb + '\s+-GameDir\s+"([^"]+)"\s*$')) {
                throw "The existing helper could not be identified. Its files were left in place."
            }
            $target = [IO.Path]::GetFullPath($Matches[2]).TrimEnd('\','/')
            $scriptPath = $Matches[1]
            if ($target -ne $HS) { $other = $true; continue }
            if ($scriptPath -notin @((Join-Path $SafeKit "hsa-windows.ps1"), (Join-Path $ModDir "hsa-windows.ps1"))) {
                throw "The helper for this game is managed by another installer."
            }
            if ($task.TaskName -eq $TaskName -and -not $marked) { $ours = $true }
            Stop-ScheduledTask -InputObject $task -ErrorAction Stop | Out-Null
            $until = (Get-Date).AddSeconds(10)
            while ((Get-ScheduledTask -TaskPath "\" -TaskName $task.TaskName -ErrorAction Stop).State -in @("Running","Queued")) {
                if ((Get-Date) -ge $until) { throw "The background helper did not stop." }
                Start-Sleep -Milliseconds 200
            }
            Unregister-ScheduledTask -InputObject $task -Confirm:$false -ErrorAction Stop | Out-Null
        }
    } elseif ($env:OS -eq "Windows_NT") {
        throw "Cannot check the Windows background helper."
    }
    return ($ours -and -not $other)
}

# The player and SYSTEM helpers can both exist during a Glacier upgrade.
# Stop only the player helper registered for this game, leaving its safe copy
# in place until the original game assembly has been verified.
function Stop-OwnedPlayer {
    $marker = Join-Path $PlayerSafe "game-folder.txt"
    if (-not (Plain-Path $marker) -or -not [IO.File]::Exists($marker) -or [IO.File]::ReadAllText($marker).Trim() -ne $HS) {
        if ((Helper-Mark) -eq "player") { throw "Could not verify this game's player helper. Remove it from the Windows account that installed it." }
        return $false
    }
    if (-not (Plain-Path $PlayerHelper)) { throw "Cannot safely remove a linked player helper." }
    Stop-PlayerHelper
    if (@(Player-HelperRuns).Count) { throw "The player's background helper did not stop." }
    if (Test-Path -LiteralPath $RunKey) {
        $key = Get-Item -LiteralPath $RunKey
        if ($key.GetValue($RunName) -eq ('"' + $PlayerHelper + '"')) {
            Remove-ItemProperty -LiteralPath $RunKey -Name $RunName -ErrorAction Stop
        }
    }
    return $true
}

function Remove-SafeFiles([string] $root, [bool] $running = $false) {
    if (-not (Plain-Path $root)) { return }
    Remove-InstallationFiles (Join-Path $root "Accessibility") $true
    Remove-AppFiles (Join-Path $root "pending-app")
    $kit = $KitFiles
    if ($running) { $kit = @($kit | Where-Object { $_ -ne $HelperExe }) }
    Remove-Files (Join-Path $root "kit") $kit
    Remove-Files $root @("notice.txt", "GameStrings\enUS\ACCESSIBILITY.txt", "game-folder.txt")
    foreach ($dir in @("GameStrings\enUS", "GameStrings", "kit", "Accessibility")) { Remove-Empty (Join-Path $root $dir) }
    Remove-Empty $root
}

function Restore-GameStrings {
    $strings = Join-Path $HS "Strings\enUS\ACCESSIBILITY.txt"
    $original = "$strings.before-hearthstone-access"
    $mine = Join-Path $ModDir "Strings\enUS\ACCESSIBILITY.txt"
    if (-not (Plain-Path $strings) -or -not (Plain-Path $original) -or -not (Plain-Path $mine)) { return }
    if ([IO.File]::Exists($strings) -and (-not [IO.File]::Exists($mine) -or (Md5 $strings) -ne (Md5 $mine))) { return }
    if ([IO.File]::Exists($original)) {
        $sum = Md5 $original
        Replace-File $original $strings
        if ((Md5 $strings) -ne $sum) { throw "Could not verify the restored game messages." }
        [IO.File]::Delete($original)
    } elseif ([IO.File]::Exists($strings)) { [IO.File]::Delete($strings) }
}

function Cmd-Remove([bool] $complete = $false) {
    foreach ($path in @($Game, $Backup, $CleanDir, $HelperMod, $Patcher, $Disabled, (Join-Path $ModDir ".updating"))) {
        if (-not (Plain-Path $path)) { throw "Cannot safely restore a linked game or mod folder." }
    }
    # Glacier can run a per-user helper instead of our two Windows tasks.
    if (-not $ByGlacier -and (Helper-Mark) -eq "player") {
        throw "Glacier manages this installation's background helper. Uninstall Hearthstone Maccess in Glacier."
    }
    Require-Closed
    if ($Player -and (System-HelperThere)) {
        Need-Administrator "an earlier version set up its background helper as a part of Windows, and only an administrator can remove that."
    }
    if ($Player -and -not (May-Change)) { Need-Administrator "this Windows account can't change the Hearthstone folder ($HS)." }
    Take-UpdateLock 90
    Write-Host "Progress: Checking the original game files."
    $expected = Md5 $Game
    $kind = Kind-Of $Game
    $saved = Saved-MaccessFiles
    if ($SavedOnly -and (-not $complete -or -not $saved -or $kind -ne "clean")) {
        throw "The installation changed. Check the menu and choose again."
    }
    if ($kind -eq "clean") {
        if (-not $saved -and -not (Maccess-Label)) {
            throw "No matching Maccess installation was found."
        }
        $clean = $Game
    } elseif ($kind -eq "rewrite") {
        $clean = Find-Clean $kind
    } else { throw "The game file is not a recognized Maccess installation." }
    if (-not $clean -or -not (Plain-Path $clean) -or (Kind-Of $clean) -ne "clean") {
        throw "Could not verify the original game file for this Hearthstone build. Use Scan and Repair in Battle.net."
    }
    if ($kind -eq "rewrite") {
        $identity = Mvid-Of $Game "rewrite"
        if (-not $identity -or $identity -ne (Mvid-Of $clean "clean")) { throw "The original file belongs to another Hearthstone build." }
    }
    $sum = Md5 $clean
    Require-GameFile $expected
    if (-not [IO.File]::Exists($Disabled)) { [IO.File]::Open($Disabled, [IO.FileMode]::CreateNew).Dispose() }
    $removeSystem = -not $Player -and (Stop-OwnedHelper)
    $removePlayer = Stop-OwnedPlayer
    Write-Host "Progress: Restoring the original game files."
    if ($clean -ne $Game) { Replace-File $clean $Game $expected }
    if ((Kind-Of $Game) -ne "clean" -or (Md5 $Game) -ne $sum) { throw "Could not verify the restored game file. Backups were kept." }
    Restore-GameStrings
    Require-GameFile $sum
    Write-Host "Progress: Removing Hearthstone Maccess files."
    if ($removeSystem) { Remove-SafeFiles $SystemSafe }
    if ($removePlayer) { Remove-SafeFiles $PlayerSafe }
    Remove-InstallationFiles $Acc $complete
    $script:UpdateLock.Dispose()
    if ($complete) {
        Remove-Files $Acc @(".helper-disabled")
        Remove-Empty $ModDir
        Remove-Empty $Acc
        return "Hearthstone was restored. Maccess, its settings, phrase sets, logs and backups were removed."
    } else {
        [IO.File]::WriteAllText($Disabled, $KeptMarker)
        return "the original game file is back. Your Maccess settings and saved wording were kept."
    }
}

# The background helper: every couple of seconds, if the game file changed, put the mod back (Battle.net restored the
# original) or get ready for a new Hearthstone (an unknown clean file). It never touches a file it doesn't recognise.
function Cmd-Watch {
    Write-Log $HelperLog "helper started ($HS)"
    $lastStamp = ""
    $sumStamp = ""
    $current = ""
    $lastNote = ""
    $lastUpdateSum = ""
    $lastUpdateAt = [DateTime]::MinValue
    $nextReplace = [DateTime]::MinValue
    $self = Join-Path $Here "hsa-windows.ps1"
    $selfSum = Md5 $self
    # Windows PowerShell, for running update-game (pwsh when testing outside Windows)
    $shell = "pwsh"
    if ($env:SystemRoot) {
        $winShell = Join-Path $env:SystemRoot "System32\WindowsPowerShell\v1.0\powershell.exe"
        if (Test-Path $winShell) { $shell = $winShell }
    }
    if ($env:HSA_TEST_SHELL) { $shell = $env:HSA_TEST_SHELL }   # tests outside Windows
    $nextUpdateCheck = (Get-Date).AddMinutes(2)
    $nextSync = Get-Date
    $nextAppRetry = Get-Date
    $nextRestore = Get-Date
    $cameBack = $false
    $gone = 0
    while ($true) {
        Start-Sleep -Seconds 2
        try {
            if ($Player) {
                # The program that runs this was stopped
                if ($env:HSA_HELPER_PROCESS -and -not (Get-Process -Id $env:HSA_HELPER_PROCESS -ErrorAction SilentlyContinue)) { exit 0 }
                if (-not (Test-Path $Game)) { continue }
                $state = Player-Check
                # (seen twice: the file may be read just while an installer writes it)
                if ($state -eq "gone") { $gone++ } else { $gone = 0 }
                if ($gone -eq 1) { continue }
                if ($gone) {
                    Write-Log $HelperLog "the mod was removed, or another installer looks after it now: this helper goes away"
                    Retire-PlayerHelper $true
                    exit 0
                }
                if ($state -eq "back") {
                    New-Item -ItemType Directory -Force -Path $Acc | Out-Null
                    Set-Content -LiteralPath $Disabled -Value "player" -Encoding ASCII
                    # A SYSTEM helper may be half way: it sees that file when it's done
                    if (System-HelperThere) { Start-Sleep -Seconds 5 }
                    $n = Restore-FromSafe $true
                    Write-Log $HelperLog "the Hearthstone folder was cleared: put back $n of the mod's files"
                    $cameBack = $true
                    $lastStamp = ""
                    continue
                }
            }
            # The player's helper looks after the mod now, also instead of an early one that runs from the game's folder
            elseif (Test-Path $Disabled) { continue }
            # The mod's files gone from the game folder (Battle.net cleared it): put them back from the safe copy,
            # before looking at the game file (its checksums are among them). Not when Hearthstone itself is gone.
            if ((Test-Path $Game) -and -not (Mod-Complete) -and (Test-Path $SafeAcc) -and (Get-Date) -ge $nextRestore) {
                $nextRestore = (Get-Date).AddSeconds(30)   # only every 30 s if nothing could be put back
                $n = Restore-FromSafe
                if ($n -gt 0) {
                    $nextRestore = Get-Date
                    Write-Log $HelperLog "put back $n of the mod's files that were missing from the Hearthstone folder"
                    $lastStamp = ""
                    if (-not $Player -and (Test-Path $Disabled)) { continue }
                }
            }
            if ((Get-Date) -ge $nextAppRetry) {
                $nextAppRetry = (Get-Date).AddSeconds(30)
                try { Retry-AppUpdate } catch { Write-Log $HelperLog "app update still waiting: $($_.Exception.Message)" }
            }
            if ((Get-Date) -ge $nextSync) {
                $nextSync = (Get-Date).AddMinutes(10)
                Retire-OldNamedApp
                Sync-Safe
            }
            if ((Get-Date) -ge $nextUpdateCheck) {
                $nextUpdateCheck = (Get-Date).AddHours(6)
                Auto-Update $shell
                # The update brought a new version of this script: go on with that one, still as the same task (it would
                # otherwise be used from the next start of Windows, which can be weeks away)
                if ((Md5 $self) -ne $selfSum) {
                    Write-Log $HelperLog "this script was updated; going on with the new one"
                    & $self watch -GameDir $HS
                    exit
                }
            }
            if (-not (Test-Path $Game)) { continue }
            $item = Get-Item -LiteralPath $Game
            $stamp = "$($item.Length)|$($item.LastWriteTimeUtc.Ticks)"
            if ($stamp -eq $lastStamp) { continue }
            # (read again only when it changed: this comes by every two seconds while the file has to wait)
            if ($stamp -ne $sumStamp) { $current = Md5 $Game; $sumStamp = $stamp }
            $modFile = Join-Path $HelperMod "Assembly-CSharp.dll"
            $modSum = ""
            $sumFile = Join-Path $HelperMod "Assembly-CSharp.dll.md5"
            if (Test-Path $sumFile) { $modSum = (Get-Content -Raw $sumFile).Trim() }
            $origSum = ""
            if (Test-Path "$Backup.md5") { $origSum = (Get-Content -Raw "$Backup.md5").Trim() }
            if ($current -eq $modSum) { $lastStamp = $stamp; continue }
            # Only when the mod's copy was made from this very file (Prepare-GameFile writes that down, since 14 December
            # 2026): one made for an older Hearthstone must never go into a newer one. Otherwise the mod prepares itself
            # again, below.
            $madeFrom = (Read-PatchRecord).clean
            if ($current -eq $origSum -and (Test-Path $modFile) -and (-not $madeFrom -or $madeFrom -eq $current)) {
                # Hearthstone already running with the original file keeps it open. Trying (a copy of the 22 MB file) every
                # two seconds wouldn't help the game: again once it's closed, or in 30 seconds.
                if ((Get-Date) -lt $nextReplace -and (Hearthstone-Running)) { continue }
                try {
                    # Not waiting for Hearthstone to close (5 December 2026 review): the mod has to be back before a
                    # starting game loads the file. Nothing is replaced if the file changed meanwhile (an update).
                    $script:FailThrows = $true
                    Replace-File $modFile $Game $current $true
                    if ((Md5 $Game) -eq $modSum) { Write-Log $HelperLog "mod installed (replaced the original game file)" }
                    $lastStamp = ""   # check the result next time round
                } catch {
                    $nextReplace = (Get-Date).AddSeconds(30)
                    $note = "couldn't replace the game file yet: $($_.Exception.Message)"
                    if ($note -ne $lastNote) { Write-Log $HelperLog $note; $lastNote = $note }
                } finally {
                    $script:FailThrows = $false
                }
                continue
            }
            # Don't launch the patcher every two seconds while waiting for a retry or for the game to close.
            if ($current -eq $lastUpdateSum -and (Get-Date) -lt $lastUpdateAt.AddMinutes(10)) { continue }
            if (Hearthstone-Running) { continue }
            $kind = Kind-Of $Game
            if ($kind -eq "clean") {
                $lastUpdateSum = $current
                $lastUpdateAt = Get-Date
                Write-Log $HelperLog "new clean game file $($current): getting ready for the new version of Hearthstone"
                # (not with *>>: Windows PowerShell 5.1 adds UTF-16 to the log's UTF-8, and the app shows nothing after it)
                $out = Run-Program $shell @("-NoProfile", "-NonInteractive", "-ExecutionPolicy", "Bypass", "-File", (Join-Path $Here "hsa-windows.ps1"), "update-game", "-GameDir", $HS)
                Write-Log $HelperLog "update-game finished (exit $LASTEXITCODE): $($out -join ' ')"
                # Parts of the mod don't match the new game: look for a newer version now, not in 6 hours
                $check = Join-Path $ModDir "game-check.txt"
                if ((Test-Path $check) -and ((Get-Content -TotalCount 1 $check) -match '^missing [1-9]')) {
                    Write-Log $HelperLog "parts of the mod don't match the new game; checking for a newer version next"
                    $nextUpdateCheck = Get-Date
                }
                $lastStamp = ""
                continue
            }
            if ($kind -eq "rewrite" -and $cameBack -and $madeFrom) {
                # Ours for this very Hearthstone, but from the SYSTEM helper's older copy
                $cameBack = $false
                $clean = Find-Clean "rewrite"
                if ($clean -and (Md5 $clean) -eq $madeFrom) {
                    $script:FailThrows = $true
                    try { Replace-File $modFile $Game $current $true } finally { $script:FailThrows = $false }
                    Write-Log $HelperLog "mod installed (replaced an older copy of it)"
                    $lastStamp = ""
                    continue
                }
            }
            if ($kind -eq "unknown") {
                # Again in a minute, or as soon as the file changes
                $lastUpdateSum = $current
                $lastUpdateAt = (Get-Date).AddMinutes(-9)
                $note = "couldn't look at the game file ($current); trying again"
                if ($note -ne $lastNote) { Write-Log $HelperLog $note; $lastNote = $note }
                continue
            }
            $note = "the game file ($current, $kind) isn't one this helper installs; leaving it alone"
            if ($note -ne $lastNote) { Write-Log $HelperLog $note; $lastNote = $note }
            $lastStamp = $stamp
        } catch {
            Write-Log $HelperLog "helper error: $($_.Exception.Message)"
        }
    }
}

# ---------- updates of the mod itself ----------

# The same release page and files as the Mac (update-repo.txt: "owner/name"): Hearthstone-Maccess-for-Windows.zip and
# SHA256SUMS.txt in the latest release. A file named no-update-check in the Accessibility folder turns checks off,
# no-auto-update only the automatic install. Glacier's note (glacier.txt) turns them off too: Glacier updates the mod.
function Update-Repo {
    if ((Test-Path (Join-Path $Acc "no-update-check")) -or (Test-Path -LiteralPath $GlacierNote)) { return $null }
    $f = Join-Path $ModDir "update-repo.txt"
    if (-not (Test-Path $f)) { return $null }
    $repo = (Get-Content -Raw $f).Trim()
    if ($repo -notmatch '^[A-Za-z0-9._-]+/[A-Za-z0-9._-]+$') { return $null }
    return $repo
}

# The number in "v37.2", "Hearthstone Maccess 37.2" or "Hearthstone Access Rewrite 0.4.1"
function Version-Number([string] $label) {
    $m = [regex]::Match($label, '\d+(\.\d+)+')
    if (-not $m.Success) { return $null }
    try { return [version]$m.Value } catch { return $null }
}

# The background helper, every 6 hours while Hearthstone is closed: installs a newer release with no questions, then
# says so with the Windows voice
function Auto-Update([string] $shell) {
    try {
        if ($Player -or (Test-Path (Join-Path $Acc "no-auto-update"))) { return }
        $repo = Update-Repo
        if (-not $repo) { return }
        if (Hearthstone-Running) { return }
        if ((Kind-Of $Game) -ne "rewrite") { return }
        $have = Version-Number (Version-Label-Installed)
        if (-not $have) { return }
        [Net.ServicePointManager]::SecurityProtocol = [Net.ServicePointManager]::SecurityProtocol -bor [Net.SecurityProtocolType]::Tls12
        $release = Invoke-RestMethod -UseBasicParsing -TimeoutSec 20 -Headers @{ "Accept" = "application/vnd.github+json"; "User-Agent" = "HearthstoneAccess" } "https://api.github.com/repos/$repo/releases/latest"
        if ($release.draft -or $release.prerelease) { return }
        $latest = Version-Number ([string]$release.tag_name)
        if (-not $latest -or $latest -le $have) { return }
        # The renamed 37.2 includes all three earlier patch releases.
        if ($have -eq [version]'37.2' -and $latest.ToString() -match '^37\.2\.[1-3]$') { return }
        # Only files on the release's own page, under the name the project has on GitHub now (it may have been renamed
        # since this script was installed; GitHub answers for the old name too)
        if ([string]$release.html_url -notmatch '^(https://github\.com/[^/]+/[^/]+/releases/)tag/') { return }
        $prefix = "$($Matches[1])download/"
        $asset = "Hearthstone-Maccess-for-Windows.zip"
        $zipUrl = $null; $sumsUrl = $null
        foreach ($a in $release.assets) {
            $url = [string]$a.browser_download_url
            if (-not $url.StartsWith($prefix)) { continue }
            if ($a.name -eq $asset) { $zipUrl = $url }
            if ($a.name -eq "SHA256SUMS.txt") { $sumsUrl = $url }
        }
        if (-not $zipUrl -or -not $sumsUrl) { Write-Log $HelperLog "update ${latest}: no Windows download in the release"; return }
        Write-Log $HelperLog "update: $latest is out (this is $have); downloading"
        # In the safe copy's folder, which only administrators can change: its script runs as SYSTEM
        $work = Join-Path $Safe "update-download"
        foreach ($old in @($work, (Join-Path $Acc ".update-download"))) { if (Test-Path $old) { Remove-Item -Recurse -Force $old } }
        New-Item -ItemType Directory -Force -Path $work | Out-Null
        $zip = Join-Path $work $asset
        Invoke-WebRequest -UseBasicParsing -TimeoutSec 600 -Headers @{ "User-Agent" = "HearthstoneAccess" } -Uri $sumsUrl -OutFile (Join-Path $work "sums.txt")
        Invoke-WebRequest -UseBasicParsing -TimeoutSec 600 -Headers @{ "User-Agent" = "HearthstoneAccess" } -Uri $zipUrl -OutFile $zip
        $expected = ""
        foreach ($line in Get-Content (Join-Path $work "sums.txt")) {
            $f = $line -split '\s+'
            if ($f.Count -ge 2 -and $f[1].TrimStart('*') -eq $asset) { $expected = $f[0].ToLower() }
        }
        $actual = (Get-FileHash -Algorithm SHA256 -Path $zip).Hash.ToLower()
        if (-not $expected -or $expected -ne $actual) { Write-Log $HelperLog "update: the download doesn't match its checksum"; return }
        $unpacked = Join-Path $work "unpacked"
        Expand-Archive -Path $zip -DestinationPath $unpacked -Force
        $script = Get-ChildItem -Path $unpacked -Recurse -Filter "hsa-windows.ps1" | Select-Object -First 1
        if (-not $script) { Write-Log $HelperLog "update: the download has no installer"; return }
        if (Hearthstone-Running) { Write-Log $HelperLog "update: Hearthstone started; trying again later"; return }
        $env:HSA_NO_HELPER_RESTART = "1"
        $out = Run-Program $shell @("-NoProfile", "-NonInteractive", "-ExecutionPolicy", "Bypass", "-File", $script.FullName, "install", "-GameDir", $HS)
        $code = $LASTEXITCODE
        Remove-Item Env:\HSA_NO_HELPER_RESTART
        Write-Log $HelperLog "update: install finished (exit $code): $($out -join ' ')"
        if ($code -eq 0) {
            Speak "Hearthstone Maccess is updated to $latest."
            Remove-Item -Recurse -Force $work -ErrorAction SilentlyContinue
        }
    } catch {
        Write-Log $HelperLog "update check failed: $($_.Exception.Message)"
    }
}

function Version-Label-Installed {
    $from = Join-Path $HelperMod "installed-from.txt"
    if (Test-Path $from) { return (Get-Content -Raw $from).Trim() }
    return (Version-Label)
}

switch ($Command) {
    "install" { Cmd-Install }
    "status" { Cmd-Status }
    { $_ -in @("remove", "remove-complete") } {
        $showResult = $FinishAfterApp -gt 0 -and $Command -eq "remove-complete"
        $failed = $false
        $script:FailThrows = $true
        try {
            if ($showResult) {
                Add-Type -AssemblyName System.Windows.Forms
                $app = Get-Process -Id $FinishAfterApp -ErrorAction SilentlyContinue
                if ($app -and -not $app.WaitForExit(15000)) { throw "Close the Maccess app and try again." }
            }
            $message = Cmd-Remove ($Command -eq "remove-complete")
            Write-Host "Done: $message"
        } catch {
            $message = "Not done: " + ($_.Exception.Message -replace '^Not done: ', '')
            Write-Host $message
            $failed = $true
        }
        finally { if ($script:UpdateLock) { $script:UpdateLock.Dispose() } }
        if ($showResult) { [void][System.Windows.Forms.MessageBox]::Show($message, "Hearthstone Maccess") }
        if ($failed) { exit 1 }
    }
    "update-game" { Cmd-UpdateGame }
    "watch" { Cmd-Watch }
    "say" { $f = Join-Path $Safe "notice.txt"; if (Test-Path $f) { Speak ((Get-Content -Raw $f).Trim()) } }
    default { Write-Host "usage: hsa-windows.ps1 install | status | remove | remove-complete | update-game | watch"; exit 2 }
}
