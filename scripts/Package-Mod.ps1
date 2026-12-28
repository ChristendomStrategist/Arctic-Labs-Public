<#
.SYNOPSIS
  Builds a release ZIP of Trivia TVI into <repo>\dist.

.DESCRIPTION
  The ZIP mirrors the game folder, so installing is "extract into the game
  folder":
    FifthGrader\Binaries\Win64\XINPUT1_3.dll
    FifthGrader\Binaries\Win64\TriviaTVI\TriviaTVI.dll, TriviaTVIKeys.exe
    FifthGrader\Binaries\Win64\TriviaTVI\Tolk.dll, nvdaControllerClient64.dll, SAAPI64.dll
    FifthGrader\Binaries\Win64\TriviaTVI\README.txt
  No game files are included.
#>
param([switch]$NoBuild)
$ErrorActionPreference = "Stop"
$repo = Split-Path -Parent $PSScriptRoot
if (-not $NoBuild) { & (Join-Path $PSScriptRoot "Build-Mod.ps1") | Out-Null }

$version = (Select-String -Path (Join-Path $repo "src\TriviaTVI\Entry.cs") -Pattern 'Version = "([^"]+)"').Matches[0].Groups[1].Value
$stage = Join-Path $repo "dist\stage"
if (Test-Path $stage) { Remove-Item $stage -Recurse -Force }
$bin = Join-Path $stage "FifthGrader\Binaries\Win64"
$mod = Join-Path $bin "TriviaTVI"
New-Item -ItemType Directory -Force $mod | Out-Null

Copy-Item (Join-Path $repo "build\XINPUT1_3.dll") $bin
Copy-Item (Join-Path $repo "build\TriviaTVI.dll") $mod
Copy-Item (Join-Path $repo "build\TriviaTVIKeys.exe") $mod
Copy-Item (Join-Path $repo "vendor\tolk\*.dll") $mod
Copy-Item (Join-Path $repo "README.md") (Join-Path $mod "README.txt")

$zip = Join-Path $repo "dist\TriviaTVI-$version.zip"
if (Test-Path $zip) { Remove-Item $zip -Force }
# Compress-Archive in Windows PowerShell writes "\" into entry names, which some
# unzip tools take literally; build the archive with "/" separators instead.
Add-Type -AssemblyName System.IO.Compression, System.IO.Compression.FileSystem
$archive = [System.IO.Compression.ZipFile]::Open($zip, [System.IO.Compression.ZipArchiveMode]::Create)
try {
    Get-ChildItem $stage -Recurse -File | ForEach-Object {
        $entry = $_.FullName.Substring($stage.Length + 1).Replace('\', '/')
        [System.IO.Compression.ZipFileExtensions]::CreateEntryFromFile($archive, $_.FullName, $entry) | Out-Null
    }
} finally { $archive.Dispose() }
Remove-Item $stage -Recurse -Force
$size = [Math]::Round((Get-Item $zip).Length / 1KB)
Write-Host "Packaged $zip ($size KB)"
