<#
.SYNOPSIS
  Builds Trivia TVI: the ilasm XInput bootstrap and the C# core.

.DESCRIPTION
  Output goes to <repo>\build:
    XINPUT1_3.dll          -> <game>\FifthGrader\Binaries\Win64\
    TriviaTVI.dll          -> <game>\FifthGrader\Binaries\Win64\TriviaTVI\
    TriviaTVIKeys.exe      -> the same folder (keeps held keys from silencing the screen reader)
  Needs only the .NET SDK (for dotnet build) and the in-box .NET Framework 4
  64-bit ilasm. The net48 reference assemblies come from the NuGet cache.
#>
param(
    [string]$Configuration = "Release"
)
$ErrorActionPreference = "Stop"
$repo = Split-Path -Parent $PSScriptRoot
$build = Join-Path $repo "build"
New-Item -ItemType Directory -Force $build | Out-Null

# 64-bit ilasm: the bootstrap must be a PE32+ image with x64 export stubs.
$ilasm = Join-Path $env:WINDIR "Microsoft.NET\Framework64\v4.0.30319\ilasm.exe"
if (-not (Test-Path $ilasm)) { throw "ilasm not found at $ilasm" }
$il = Join-Path $repo "src\Boot\XInputBoot.il"
$bootOut = Join-Path $build "XINPUT1_3.dll"
& $ilasm /nologo /quiet /dll /x64 /pe64 "/output=$bootOut" $il
if ($LASTEXITCODE -ne 0) { throw "ilasm failed ($LASTEXITCODE)" }
Write-Host "Built $bootOut"

# The held-keys helper: a plain .NET Framework 4 program without a window.
$fw = Join-Path $env:WINDIR "Microsoft.NET\Framework64\v4.0.30319"
$keysOut = Join-Path $build "TriviaTVIKeys.exe"
& (Join-Path $fw "csc.exe") /nologo /noconfig /target:winexe /platform:anycpu /optimize+ /debug- /nostdlib+ "/out:$keysOut" `
    "/reference:$(Join-Path $fw 'mscorlib.dll')" "/reference:$(Join-Path $fw 'System.dll')" (Join-Path $repo "src\HeldKeys\HeldKeys.cs")
if ($LASTEXITCODE -ne 0) { throw "csc failed ($LASTEXITCODE)" }
Write-Host "Built $keysOut"

$proj = Join-Path $repo "src\TriviaTVI\TriviaTVI.csproj"
& dotnet build $proj -c $Configuration --nologo -v:minimal
if ($LASTEXITCODE -ne 0) { throw "dotnet build failed ($LASTEXITCODE)" }
Write-Host "Built $(Join-Path $build 'TriviaTVI.dll')"
