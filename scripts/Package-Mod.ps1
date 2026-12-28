<#
.SYNOPSIS
  Builds a release ZIP of Access Dragon Pass into <repo>\dist.

.DESCRIPTION
  The ZIP mirrors the game folder, so installing is "extract into the King
  of Dragon Pass folder":
    extensions\AccessDragonPassBoot.dll
    AccessDragonPass\AccessDragonPass.Core.dll
    AccessDragonPass\Tolk.dll, AccessDragonPass\nvdaControllerClient32.dll
    AccessDragonPass\README.txt
  No game files are included.
#>
param([switch]$NoBuild)
$ErrorActionPreference = "Stop"
$repo = Split-Path -Parent $PSScriptRoot
if (-not $NoBuild) { & (Join-Path $PSScriptRoot "Build-Mod.ps1") | Out-Null }

$version = (Select-String -Path (Join-Path $repo "src\AccessDragonPass\Entry.cs") -Pattern 'Version = "([^"]+)"').Matches[0].Groups[1].Value
$stage = Join-Path $repo "dist\stage"
if (Test-Path $stage) { Remove-Item $stage -Recurse -Force }
New-Item -ItemType Directory -Force (Join-Path $stage "extensions"), (Join-Path $stage "AccessDragonPass") | Out-Null

Copy-Item (Join-Path $repo "build\AccessDragonPassBoot.dll") (Join-Path $stage "extensions\")
Copy-Item (Join-Path $repo "build\AccessDragonPass.Core.dll") (Join-Path $stage "AccessDragonPass\")
Copy-Item (Join-Path $repo "vendor\tolk\Tolk.dll") (Join-Path $stage "AccessDragonPass\")
Copy-Item (Join-Path $repo "vendor\tolk\nvdaControllerClient32.dll") (Join-Path $stage "AccessDragonPass\")
Copy-Item (Join-Path $repo "README.md") (Join-Path $stage "AccessDragonPass\README.txt")

$zip = Join-Path $repo "dist\AccessDragonPass-$version.zip"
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
