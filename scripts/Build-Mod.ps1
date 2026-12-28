# Builds the bootstrap template, the installer and the mod, and lays out the folder that
# ships inside the game directory: build\package\DarkestUnderworlds\
param(
    [string]$GameDir = "C:\Program Files (x86)\Steam\steamapps\common\Thousand Hells"
)
$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot

function Build([string]$proj) {
    & dotnet build (Join-Path $root $proj) -c Release -nologo -v q "-p:GameDir=$GameDir"
    if ($LASTEXITCODE -ne 0) { throw "build failed: $proj" }
}

Build "src\Bootstrap\Bootstrap.csproj"
Build "src\Installer\Installer.csproj"
Build "src\DarkestUnderworlds\DarkestUnderworlds.csproj"

$pkg = Join-Path $root "build\package\DarkestUnderworlds"
if (Test-Path $pkg) { Remove-Item -Recurse -Force $pkg }
New-Item -ItemType Directory -Force $pkg | Out-Null
Copy-Item (Join-Path $root "build\mod\DarkestUnderworlds.dll") $pkg
Copy-Item (Join-Path $root "build\installer\DarkestUnderworldsInstaller.exe") $pkg
Copy-Item (Join-Path $root "build\installer\Mono.Cecil.dll") $pkg
Copy-Item (Join-Path $root "vendor\tolk\*.dll") $pkg
Copy-Item (Join-Path $root "README.md") (Join-Path $pkg "README.txt")
Copy-Item (Join-Path $root "docs\Uninstall.cmd") $pkg
Get-ChildItem $pkg | Select-Object Name, Length | Format-Table -AutoSize
