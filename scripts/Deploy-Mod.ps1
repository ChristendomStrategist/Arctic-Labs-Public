<#
.SYNOPSIS
  Copies the built mod into the game (closing the game first: the DLLs are locked while it runs).
#>
param(
    [string]$GameDir = "C:\Program Files (x86)\Steam\steamapps\common\AreYouSmarterThanA5thGrader"
)
$ErrorActionPreference = "Stop"
$repo = Split-Path -Parent $PSScriptRoot
$build = Join-Path $repo "build"
$bin = Join-Path $GameDir "FifthGrader\Binaries\Win64"
if (-not (Test-Path (Join-Path $bin "FifthGrader-Win64-Shipping.exe"))) { throw "Game not found at $GameDir" }

Get-Process FifthGrader-Win64-Shipping, FifthGrader -ErrorAction SilentlyContinue | Stop-Process -Force
Start-Sleep -Milliseconds 500

$modDir = Join-Path $bin "TriviaTVI"
New-Item -ItemType Directory -Force $modDir | Out-Null

function Copy-Retry($src, $dst) {
    for ($i = 0; $i -lt 20; $i++) {
        try { Copy-Item $src $dst -Force; return } catch { Start-Sleep -Milliseconds 300 }
    }
    throw "Could not copy $src to $dst"
}

Copy-Retry (Join-Path $build "XINPUT1_3.dll") (Join-Path $bin "XINPUT1_3.dll")
Copy-Retry (Join-Path $build "TriviaTVI.dll") (Join-Path $modDir "TriviaTVI.dll")
Copy-Retry (Join-Path $build "TriviaTVIKeys.exe") (Join-Path $modDir "TriviaTVIKeys.exe")   # closes with the game
foreach ($f in Get-ChildItem (Join-Path $repo "vendor\tolk") -Filter *.dll) {
    $dst = Join-Path $modDir $f.Name
    if (-not (Test-Path $dst) -or (Get-Item $dst).Length -ne $f.Length) { Copy-Retry $f.FullName $dst }
}
Write-Host "Deployed to $bin"
