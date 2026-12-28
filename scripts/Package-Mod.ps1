# Builds (unless -NoBuild) and zips the shippable folder: dist\DarkestUnderworlds-<version>.zip
# The ZIP holds one folder, DarkestUnderworlds\, to extract into the game folder.
param([switch]$NoBuild)
$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot
if (-not $NoBuild) { & (Join-Path $root "scripts\Build-Mod.ps1") | Out-Null }

$entry = Get-Content (Join-Path $root "src\DarkestUnderworlds\Entry.cs") -Raw
if ($entry -notmatch 'Version = "([^"]+)"') { throw "no Version in Entry.cs" }
$version = $Matches[1]

$pkgRoot = Join-Path $root "build\package"
$dist = Join-Path $root "dist"
New-Item -ItemType Directory -Force $dist | Out-Null
$zip = Join-Path $dist "DarkestUnderworlds-$version.zip"
if (Test-Path $zip) { Remove-Item $zip }
Add-Type -AssemblyName System.IO.Compression
Add-Type -AssemblyName System.IO.Compression.FileSystem
# Entries are added one by one so their names use "/" (Windows PowerShell's CreateFromDirectory
# writes "\", which some unzip tools treat as part of the file name).
$archive = [System.IO.Compression.ZipFile]::Open($zip, [System.IO.Compression.ZipArchiveMode]::Create)
try {
    Get-ChildItem $pkgRoot -Recurse -File | ForEach-Object {
        $rel = $_.FullName.Substring($pkgRoot.Length + 1).Replace('\', '/')
        [System.IO.Compression.ZipFileExtensions]::CreateEntryFromFile($archive, $_.FullName, $rel, [System.IO.Compression.CompressionLevel]::Optimal) | Out-Null
    }
}
finally { $archive.Dispose() }
Get-Item $zip | Select-Object Name, Length
