<#
.SYNOPSIS
  Builds Access Dragon Pass: the ilasm bootstrap and the C# core.

.DESCRIPTION
  Output goes to <repo>\build:
    AccessDragonPassBoot.dll   -> <game>\extensions\
    AccessDragonPass.Core.dll  -> <game>\AccessDragonPass\
  Needs only the .NET SDK (for dotnet build) and the in-box .NET Framework 4
  ilasm. The net48 reference assemblies come from the NuGet cache.
#>
param(
    [string]$Configuration = "Release"
)
$ErrorActionPreference = "Stop"
$repo = Split-Path -Parent $PSScriptRoot
$build = Join-Path $repo "build"
New-Item -ItemType Directory -Force $build | Out-Null

# 32-bit ilasm: the bootstrap must be a PE32 image with an x86 export stub.
$ilasm = Join-Path $env:WINDIR "Microsoft.NET\Framework\v4.0.30319\ilasm.exe"
if (-not (Test-Path $ilasm)) { throw "ilasm not found at $ilasm" }
$il = Join-Path $repo "src\Boot\AccessDragonPassBoot.il"
$bootOut = Join-Path $build "AccessDragonPassBoot.dll"
& $ilasm /nologo /quiet /dll "/output=$bootOut" $il
if ($LASTEXITCODE -ne 0) { throw "ilasm failed ($LASTEXITCODE)" }
Write-Host "Built $bootOut"

$proj = Join-Path $repo "src\AccessDragonPass\AccessDragonPass.csproj"
& dotnet build $proj -c $Configuration --nologo -v:minimal
if ($LASTEXITCODE -ne 0) { throw "dotnet build failed ($LASTEXITCODE)" }
Write-Host "Built $(Join-Path $build 'AccessDragonPass.Core.dll')"
