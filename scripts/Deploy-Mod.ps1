<#
.SYNOPSIS
  Copies a built Access Dragon Pass into the game folder.

.DESCRIPTION
  <game>\extensions\AccessDragonPassBoot.dll        (the Marmalade loader loads it)
  <game>\AccessDragonPass\AccessDragonPass.Core.dll       (the mod)
  <game>\AccessDragonPass\Tolk.dll, nvdaControllerClient32.dll
  The game locks these files while it runs, so close it first (-Kill does that).
#>
param(
    [string]$GameDir = "C:\Program Files (x86)\Steam\steamapps\common\King of Dragon Pass",
    [switch]$Kill
)
$ErrorActionPreference = "Stop"
$repo = Split-Path -Parent $PSScriptRoot
$build = Join-Path $repo "build"

if (-not (Test-Path (Join-Path $GameDir "King of Dragon Pass.s86"))) { throw "Not a King of Dragon Pass folder: $GameDir" }

if ($Kill) {
    Get-Process -Name "King of Dragon Pass" -ErrorAction SilentlyContinue | Stop-Process -Force
    Start-Sleep -Milliseconds 800
}

$modDir = Join-Path $GameDir "AccessDragonPass"
New-Item -ItemType Directory -Force $modDir | Out-Null

function Copy-Retry($src, $dst) {
    for ($i = 0; $i -lt 10; $i++) {
        try { Copy-Item $src $dst -Force; return } catch { Start-Sleep -Milliseconds 500 }
    }
    throw "Could not copy $src to $dst (is the game still running?)"
}

Copy-Retry (Join-Path $build "AccessDragonPassBoot.dll") (Join-Path $GameDir "extensions\AccessDragonPassBoot.dll")
Copy-Retry (Join-Path $build "AccessDragonPass.Core.dll") (Join-Path $modDir "AccessDragonPass.Core.dll")
foreach ($f in "Tolk.dll", "nvdaControllerClient32.dll") {
    Copy-Retry (Join-Path $repo "vendor\tolk\$f") (Join-Path $modDir $f)
}
Write-Host "Deployed to $GameDir"
