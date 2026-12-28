<#
.SYNOPSIS
  Installs or removes FtlAccess Plus @VERSION@. Run it through Install.cmd or
  Uninstall.cmd, which sit next to the "files" folder this script is in.

.DESCRIPTION
  Finds FTL through Steam's library folders (or GOG's registry entries),
  otherwise asks for the folder. Install checks that FtlAccess 1.2.0 is there,
  then copies WINMM.dll and the FtlAccessPlus folder next to FTLGame.exe.
  Remove deletes exactly those, and never a WINMM.dll that belongs to
  something else. FTL and FtlAccess are not changed either way. When the FTL
  folder is not writable, the script asks Windows for administrator rights
  and runs again.
#>
param(
    [string]$GameDir,
    [switch]$Remove,
    [switch]$Elevated
)
$ErrorActionPreference = "Stop"
$Version = "@VERSION@"
$FtlAccessHash = "@FTLACCESS_SHA256@"
$here = $PSScriptRoot

function Get-SteamLibraries {
    $roots = @()
    foreach ($key in "HKCU:\Software\Valve\Steam", "HKLM:\SOFTWARE\WOW6432Node\Valve\Steam", "HKLM:\SOFTWARE\Valve\Steam") {
        $p = Get-ItemProperty $key -ErrorAction SilentlyContinue
        if ($p) { foreach ($v in $p.SteamPath, $p.InstallPath) { if ($v) { $roots += ($v -replace "/", "\") } } }
    }
    $libs = @()
    foreach ($r in $roots) {
        $libs += $r
        $vdf = Join-Path $r "steamapps\libraryfolders.vdf"
        if (Test-Path -LiteralPath $vdf) {
            foreach ($m in [regex]::Matches((Get-Content -LiteralPath $vdf -Raw), '"path"\s+"([^"]+)"')) {
                $libs += ($m.Groups[1].Value -replace '\\\\', '\')
            }
        }
    }
    $libs | Select-Object -Unique
}

function Find-GameDir {
    $candidates = @()
    foreach ($lib in Get-SteamLibraries) {
        $dir = "FTL Faster Than Light"
        $acf = Join-Path $lib "steamapps\appmanifest_212680.acf"
        if (Test-Path -LiteralPath $acf) {
            $m = [regex]::Match((Get-Content -LiteralPath $acf -Raw), '"installdir"\s+"([^"]+)"')
            if ($m.Success) { $dir = $m.Groups[1].Value }
        }
        $candidates += (Join-Path $lib "steamapps\common\$dir")
    }
    foreach ($root in "HKLM:\SOFTWARE\WOW6432Node\GOG.com\Games", "HKLM:\SOFTWARE\GOG.com\Games") {
        foreach ($key in Get-ChildItem $root -ErrorAction SilentlyContinue) {
            $p = (Get-ItemProperty $key.PSPath -ErrorAction SilentlyContinue).path
            if ($p) { $candidates += $p }
        }
    }
    foreach ($c in $candidates) {
        if (Test-Path -LiteralPath (Join-Path $c "FTLGame.exe")) { return $c }
    }
    return $null
}

function Test-OurProxy($path) {
    # FtlAccess Plus's proxy is tiny and forwards to the system winmm by full path.
    $bytes = [IO.File]::ReadAllBytes($path)
    if ($bytes.Length -gt 65536) { return $false }
    $text = [Text.Encoding]::ASCII.GetString($bytes)
    return $text.Contains("FtlAccessPlus\") -or $text.Contains("System32\winmm.timeGetTime")
}

function Test-Writable($dir) {
    $probe = Join-Path $dir "FtlAccessPlus-write-test.tmp"
    try {
        New-Item -ItemType File -Path $probe -Force -ErrorAction Stop | Out-Null
        Remove-Item -LiteralPath $probe -Force -ErrorAction Stop
        return $true
    }
    catch { return $false }
}

function Invoke-Elevated {
    Write-Host "Windows needs administrator permission to change the FTL folder."
    Write-Host "Accept the permission prompt. The rest happens in a new window."
    $list = @("-NoProfile", "-ExecutionPolicy", "Bypass", "-File", "`"$PSCommandPath`"", "-GameDir", "`"$GameDir`"", "-Elevated")
    if ($Remove) { $list += "-Remove" }
    try { $p = Start-Process powershell.exe -Verb RunAs -ArgumentList $list -Wait -PassThru }
    catch { throw "Administrator permission was not given, so nothing was changed." }
    if ($p.ExitCode -eq 0) { Write-Host "Done." } else { Write-Host "It did not finish. The other window said why." }
    exit $p.ExitCode
}

function Install-Addon {
    $ftlAccess = Join-Path $GameDir "FtlAccess.dll"
    if (-not (Test-Path -LiteralPath $ftlAccess)) {
        throw "FtlAccess is not installed in this FTL folder. Install FtlAccess 1.2.0 first, then run this again."
    }
    $hash = (Get-FileHash -LiteralPath $ftlAccess -Algorithm SHA256).Hash
    if ($hash -ne $FtlAccessHash) {
        throw "This FtlAccess is not version 1.2.0. FtlAccess Plus $Version only works with FtlAccess 1.2.0, so it was not installed."
    }
    $proxy = Join-Path $GameDir "WINMM.dll"
    if ((Test-Path -LiteralPath $proxy) -and -not (Test-OurProxy $proxy)) {
        throw "The FTL folder already has a WINMM.dll from another mod. FtlAccess Plus was not installed, so that mod keeps working."
    }
    $addon = Join-Path $GameDir "FtlAccessPlus"
    $upgrade = Test-Path -LiteralPath $addon
    New-Item -ItemType Directory -Force $addon | Out-Null
    Copy-Item -LiteralPath (Join-Path $here "WINMM.dll") -Destination $proxy -Force
    foreach ($f in "FtlAccessPlus.Boot.dll", "FtlAccessPlus.dll") {
        Copy-Item -LiteralPath (Join-Path $here "FtlAccessPlus\$f") -Destination (Join-Path $addon $f) -Force
    }
    # Copies of downloaded files keep the "downloaded" mark; clear it.
    Get-ChildItem -LiteralPath $addon -File | Unblock-File
    Unblock-File -LiteralPath $proxy
    foreach ($f in "dev.flag", "dev.cmd") {
        $p = Join-Path $addon $f
        if (Test-Path -LiteralPath $p) { Remove-Item -LiteralPath $p -Force }
    }
    if ($upgrade) { Write-Host "FtlAccess Plus $Version is installed. It replaced the copy that was there." }
    else { Write-Host "FtlAccess Plus $Version is installed." }
    Write-Host "Start FTL through FtlAccessLauncher as usual."
}

function Remove-Addon {
    $proxy = Join-Path $GameDir "WINMM.dll"
    $addon = Join-Path $GameDir "FtlAccessPlus"
    $found = $false
    if (Test-Path -LiteralPath $proxy) {
        if (Test-OurProxy $proxy) { Remove-Item -LiteralPath $proxy -Force; $found = $true }
        else { Write-Host "The WINMM.dll in the FTL folder belongs to something else, so it was left alone." }
    }
    if (Test-Path -LiteralPath $addon) { Remove-Item -LiteralPath $addon -Recurse -Force; $found = $true }
    if ($found) { Write-Host "FtlAccess Plus is removed. FtlAccess itself was not changed." }
    else { Write-Host "FtlAccess Plus was not installed in this FTL folder." }
}

$code = 0
try {
    if ($Remove) { Write-Host "Removing FtlAccess Plus $Version." } else { Write-Host "Installing FtlAccess Plus $Version." }
    if (-not $GameDir) { $GameDir = Find-GameDir }
    if (-not $GameDir) {
        Write-Host "FTL was not found through Steam or GOG."
        Write-Host "Type or paste the folder that holds FTLGame.exe, then press Enter."
        $GameDir = (Read-Host "FTL folder").Trim().Trim('"')
    }
    if (-not $GameDir -or -not (Test-Path -LiteralPath (Join-Path $GameDir "FTLGame.exe"))) {
        throw "FTLGame.exe is not in that folder, so nothing was changed."
    }
    $GameDir = (Resolve-Path -LiteralPath $GameDir).Path
    Write-Host "FTL folder: $GameDir"
    if (Get-Process FTLGame -ErrorAction SilentlyContinue) {
        throw "FTL is running. Close it, then run this again."
    }
    if (-not (Test-Writable $GameDir)) {
        if ($Elevated) { throw "Even with administrator rights, the FTL folder cannot be changed." }
        Invoke-Elevated
    }
    if ($Remove) { Remove-Addon } else { Install-Addon }
}
catch {
    Write-Host "Error: $($_.Exception.Message)"
    $code = 1
}
if ($Elevated) { Read-Host "Press Enter to close this window" | Out-Null }
exit $code
