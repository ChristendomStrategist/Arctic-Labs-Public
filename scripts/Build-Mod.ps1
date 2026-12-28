<#
.SYNOPSIS
  Builds the Voice of the Frontiers companion app (needs only the .NET SDK).
.DESCRIPTION
  Output goes to <repo>\build\VoiceOfTheFrontiers.exe. The net48 reference
  assemblies come from the NuGet cache; no game files are needed to build.
#>
param([string]$Configuration = "Release")
$ErrorActionPreference = "Stop"
$repo = Split-Path -Parent $PSScriptRoot
$proj = Join-Path $repo "src\VoiceOfTheFrontiers\VoiceOfTheFrontiers.csproj"

& dotnet build $proj -c $Configuration --nologo -v:minimal
if ($LASTEXITCODE -ne 0) { throw "dotnet build failed ($LASTEXITCODE)" }
Write-Host "Built $(Join-Path $repo 'build\VoiceOfTheFrontiers.exe')"
