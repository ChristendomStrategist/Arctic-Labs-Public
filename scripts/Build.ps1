<#
.SYNOPSIS
  Builds FtlAccess Plus into <plugin>\build:
    WINMM.dll                                  -> <FTL folder>\
    FtlAccessPlus\FtlAccessPlus.Boot.dll       -> <FTL folder>\FtlAccessPlus\
    FtlAccessPlus\FtlAccessPlus.dll            -> <FTL folder>\FtlAccessPlus\

.DESCRIPTION
  Needs Python 3 with pefile and capstone, the .NET SDK (net48 reference
  assemblies come from the NuGet cache), and the in-box 32-bit ilasm.
  Targets.g.cs is regenerated from FtlAccess.dll 1.2.0 when that file is
  found; otherwise the checked-in Targets.g.cs is used.

.PARAMETER FtlAccessDll
  FtlAccess.dll 1.2.0 to regenerate Targets.g.cs from, for example the one in
  the FTL folder. Default: ..\decompiled\binaries\FtlAccess.dll.
#>
param(
    [string]$Configuration = "Release",
    [string]$FtlAccessDll
)
$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot
$build = Join-Path $root "build"
$out = Join-Path $build "FtlAccessPlus"
New-Item -ItemType Directory -Force $out | Out-Null

$dll = if ($FtlAccessDll) { $FtlAccessDll } else { Join-Path $root "..\decompiled\binaries\FtlAccess.dll" }
if ($FtlAccessDll -and -not (Test-Path $dll)) { throw "Not found: $dll" }
if (Test-Path $dll) {
    & py -I -X utf8 (Join-Path $root "tools\gen_targets.py") $dll (Join-Path $root "src\FtlAccessPlus\Targets.g.cs")
    if ($LASTEXITCODE -ne 0) { throw "gen_targets failed" }
}

$proxyOut = & py -I -X utf8 (Join-Path $root "tools\make_proxy.py") (Join-Path $build "WINMM.dll")
if ($LASTEXITCODE -ne 0) { $proxyOut; throw "make_proxy failed" }
$proxyOut | Select-Object -First 1

$ilasm = Join-Path $env:WINDIR "Microsoft.NET\Framework\v4.0.30319\ilasm.exe"
& $ilasm /nologo /quiet /dll "/output=$(Join-Path $out 'FtlAccessPlus.Boot.dll')" (Join-Path $root "src\Boot\FtlAccessPlus.Boot.il")
if ($LASTEXITCODE -ne 0) { throw "ilasm failed" }

& dotnet build (Join-Path $root "src\FtlAccessPlus\FtlAccessPlus.csproj") -c $Configuration --nologo -v:minimal
if ($LASTEXITCODE -ne 0) { throw "dotnet build failed" }

Get-ChildItem $build -Recurse -File -Include *.dll | ForEach-Object { "{0,8}  {1}" -f $_.Length, $_.FullName.Substring($build.Length + 1) }
