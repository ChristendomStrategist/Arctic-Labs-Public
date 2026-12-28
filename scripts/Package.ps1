<#
.SYNOPSIS
  Builds FtlAccess Plus and packs it into <plugin>\dist:
    FtlAccessPlus-<version>.zip          for players
    FtlAccessPlus-<version>-source.zip   the source alone

.DESCRIPTION
  The player zip holds, at its top level:
    Install.cmd, Uninstall.cmd   run files\setup.ps1
    Read me.txt                  for players
    LICENSE.txt                  GPL version 3, as FtlAccess
    files\                       WINMM.dll, FtlAccessPlus\*.dll, setup.ps1
    source\                      the add-on's source, as in the source zip

  The source zip holds README.md, LICENSE.txt, src, tools, scripts, tests and
  package: everything Build.ps1 needs, without build output. tools\ also gets
  binmodel.py and demangle.py from ..\decompiled\tools, which gen_targets.py
  uses to regenerate Targets.g.cs.

  No file of FTL or FtlAccess goes in either zip. The version comes from
  Entry.Version, and the FtlAccess hash the installer checks from Targets.g.cs.

  Entries are written straight into the zip, with "/" in their names: in
  Windows PowerShell, Compress-Archive and CreateFromDirectory write "\",
  which some unzip tools mishandle. There is no staging folder, and no top
  folder: Extract All already makes one named after the zip.

.PARAMETER NoBuild
  Pack the existing build output without building first.
#>
param([switch]$NoBuild)
$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot
$build = Join-Path $root "build"

if (-not $NoBuild) { & (Join-Path $PSScriptRoot "Build.ps1") }

$version = [regex]::Match((Get-Content (Join-Path $root "src\FtlAccessPlus\Entry.cs") -Raw), 'Version = "([^"]+)"').Groups[1].Value
$hash = [regex]::Match((Get-Content (Join-Path $root "src\FtlAccessPlus\Targets.g.cs") -Raw), 'FtlAccessSha256 = "([0-9a-fA-F]{64})"').Groups[1].Value
if (-not $version -or -not $hash) { throw "Version or FtlAccess hash not found in the source." }
$name = "FtlAccessPlus-$version"

# gen_targets.py's PE and symbol helpers. They are this project's own scripts
# (no FtlAccess code), kept with the fork's decompiled reports.
$helpers = "binmodel.py", "demangle.py" | ForEach-Object {
    $p = Join-Path $root "..\decompiled\tools\$_"
    if (-not (Test-Path $p)) { throw "Missing $p (gen_targets.py needs it)." }
    (Resolve-Path $p).Path
}

$dist = Join-Path $root "dist"
New-Item -ItemType Directory -Force $dist | Out-Null

Add-Type -AssemblyName System.IO.Compression, System.IO.Compression.FileSystem
$level = [IO.Compression.CompressionLevel]::Optimal
$utf8 = New-Object Text.UTF8Encoding $false

function Open-Zip($path) {
    if (Test-Path $path) { Remove-Item $path -Force }
    [IO.Compression.ZipFile]::Open($path, [IO.Compression.ZipArchiveMode]::Create)
}

function Add-File($zip, $from, $entry) {
    [IO.Compression.ZipFileExtensions]::CreateEntryFromFile($zip, $from, $entry, $level) | Out-Null
}

# Text for players: placeholders filled in, Windows line endings, no BOM.
function Add-Text($zip, $from, $entry) {
    $t = [IO.File]::ReadAllText($from)
    $t = $t.Replace("@VERSION@", $version).Replace("@FTLACCESS_SHA256@", $hash.ToUpperInvariant())
    $t = ($t -replace "`r`n", "`n") -replace "`n", "`r`n"
    if ($entry.EndsWith(".ps1") -and $t -match '[^\x00-\x7F]') { throw "$from must stay ASCII (Windows PowerShell reads it as ANSI)." }
    $w = New-Object IO.StreamWriter($zip.CreateEntry($entry, $level).Open(), $utf8)
    try { $w.Write($t) } finally { $w.Dispose() }
}

# The add-on's source, without build output, under $prefix.
function Add-Source($zip, $prefix) {
    Add-File $zip (Join-Path $root "README.md") "${prefix}README.md"
    foreach ($d in "src", "tools", "scripts", "tests", "package") {
        $from = Join-Path $root $d
        Get-ChildItem $from -Recurse -File |
            Where-Object { $_.FullName.Substring($from.Length) -notmatch '\\(bin|obj|__pycache__)\\' } |
            ForEach-Object { Add-File $zip $_.FullName ("$prefix$d/" + $_.FullName.Substring($from.Length + 1).Replace('\', '/')) }
    }
    foreach ($h in $helpers) { Add-File $zip $h ("${prefix}tools/" + (Split-Path -Leaf $h)) }
}

$license = Join-Path $root "..\LICENSE"

$zipPath = Join-Path $dist "$name.zip"
$zip = Open-Zip $zipPath
try {
    $pkg = Join-Path $root "package"
    foreach ($f in "Install.cmd", "Uninstall.cmd", "Read me.txt") { Add-Text $zip (Join-Path $pkg $f) $f }
    Add-Text $zip $license "LICENSE.txt"
    Add-Text $zip (Join-Path $pkg "setup.ps1") "files/setup.ps1"
    Add-File $zip (Join-Path $build "WINMM.dll") "files/WINMM.dll"
    foreach ($f in "FtlAccessPlus.Boot.dll", "FtlAccessPlus.dll") {
        Add-File $zip (Join-Path $build "FtlAccessPlus\$f") "files/FtlAccessPlus/$f"
    }
    Add-Source $zip "source/"
}
finally { $zip.Dispose() }
"{0}  ({1:N0} bytes)" -f $zipPath, (Get-Item $zipPath).Length

$srcPath = Join-Path $dist "$name-source.zip"
$zip = Open-Zip $srcPath
try {
    Add-Text $zip $license "LICENSE.txt"
    Add-Source $zip ""
}
finally { $zip.Dispose() }
"{0}  ({1:N0} bytes)" -f $srcPath, (Get-Item $srcPath).Length
