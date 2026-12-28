<#
.SYNOPSIS
  Installs or removes FtlAccess Plus in the FTL folder.

.DESCRIPTION
  Install copies build\WINMM.dll and build\FtlAccessPlus\ next to FTLGame.exe.
  Nothing of FTL or FtlAccess is changed. -Remove deletes exactly those files
  (and the add-on's own logs and test files), refusing to delete a WINMM.dll
  that is not this add-on's proxy.

.PARAMETER Dev
  Also creates FtlAccessPlus\dev.flag: test mode, speech logged and not spoken.
#>
param(
    [string]$GameDir = "C:\Program Files (x86)\Steam\steamapps\common\FTL Faster Than Light",
    [switch]$Remove,
    [switch]$Dev
)
$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot
$build = Join-Path $root "build"
if (-not (Test-Path (Join-Path $GameDir "FTLGame.exe"))) { throw "FTLGame.exe not found in $GameDir" }
if (Get-Process FTLGame -ErrorAction SilentlyContinue) { throw "FTL is running; close it first." }

$proxy = Join-Path $GameDir "WINMM.dll"
$addon = Join-Path $GameDir "FtlAccessPlus"

function Test-OurProxy($path) {
    # Our proxy is tiny and forwards to the system winmm by full path.
    if (-not (Test-Path $path)) { return $false }
    $bytes = [IO.File]::ReadAllBytes($path)
    if ($bytes.Length -gt 65536) { return $false }
    $text = [Text.Encoding]::ASCII.GetString($bytes)
    return $text.Contains("FtlAccessPlus\") -or $text.Contains("System32\winmm.timeGetTime")
}

if ($Remove) {
    if (Test-Path $proxy) {
        if (-not (Test-OurProxy $proxy)) { throw "$proxy is not FtlAccess Plus's proxy; leaving it." }
        Remove-Item $proxy -Force
        Write-Host "Removed $proxy"
    }
    if (Test-Path $addon) {
        Remove-Item $addon -Recurse -Force
        Write-Host "Removed $addon"
    }
    return
}

if ((Test-Path $proxy) -and -not (Test-OurProxy $proxy)) { throw "$proxy exists and is not FtlAccess Plus's proxy." }
New-Item -ItemType Directory -Force $addon | Out-Null
Copy-Item (Join-Path $build "WINMM.dll") $proxy -Force
Copy-Item (Join-Path $build "FtlAccessPlus\FtlAccessPlus.Boot.dll") $addon -Force
Copy-Item (Join-Path $build "FtlAccessPlus\FtlAccessPlus.dll") $addon -Force
$flag = Join-Path $addon "dev.flag"
if ($Dev) { Set-Content -Path $flag -Value "quiet" -Encoding ASCII } elseif (Test-Path $flag) { Remove-Item $flag -Force }
Write-Host "Installed FtlAccess Plus into $GameDir$(if ($Dev) { ' (test mode)' })"
