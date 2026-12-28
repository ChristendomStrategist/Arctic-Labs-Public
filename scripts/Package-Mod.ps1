<#
.SYNOPSIS
  Builds a release ZIP of Voice of the Frontiers into <repo>\dist.
.DESCRIPTION
  The ZIP is the whole thing the player needs: VoiceOfTheFrontiers.exe, the Tolk
  screen-reader bridge, and the README. No game files are included.
#>
param([switch]$NoBuild)
$ErrorActionPreference = "Stop"
$repo = Split-Path -Parent $PSScriptRoot
if (-not $NoBuild) { & (Join-Path $PSScriptRoot "Build-Mod.ps1") | Out-Null }

$version = (Select-String -Path (Join-Path $repo "src\VoiceOfTheFrontiers\Program.cs") -Pattern 'Version = "([^"]+)"').Matches[0].Groups[1].Value
$stage = Join-Path $repo "dist\stage"
if (Test-Path $stage) { Remove-Item $stage -Recurse -Force }
New-Item -ItemType Directory -Force $stage | Out-Null

Copy-Item (Join-Path $repo "build\VoiceOfTheFrontiers.exe") $stage
Copy-Item (Join-Path $repo "vendor\tolk\Tolk.dll") $stage
Copy-Item (Join-Path $repo "vendor\tolk\nvdaControllerClient32.dll") $stage
Copy-Item (Join-Path $repo "README.md") (Join-Path $stage "README.txt")

$zip = Join-Path $repo "dist\VoiceOfTheFrontiers-$version.zip"
if (Test-Path $zip) { Remove-Item $zip -Force }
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
