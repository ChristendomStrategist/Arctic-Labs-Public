# Builds Accessibility.dll and PieLoader.dll into out\. -Dev adds the dev.cmd test driver to the
# loader; -Deploy copies the result into the game.
param([switch]$Dev, [switch]$Deploy,
      [string]$Game = 'C:\Program Files (x86)\Steam\steamapps\common\PlagueInc')
$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
# Compiled against the Scenario Creator's Unity 2019 libraries, the older of the two sets. Newer
# ones forward moved types (Queue<T>, for one) but older ones cannot, so a build against the game's
# own libraries does not start in the Creator.
$managed = "$Game\ScenarioCreator\PlagueIncSC_Data\Managed"
$csc = (Get-ChildItem 'C:\Program Files\dotnet\sdk\*\Roslyn\bincore\csc.dll' | Select-Object -Last 1).FullName
$out = "$root\out\PIE-Access"
if (Test-Path "$root\out") { Remove-Item -Recurse -Force "$root\out" }
New-Item -ItemType Directory -Force $out | Out-Null
$refs = 'mscorlib','System','System.Core','UnityEngine.CoreModule','UnityEngine.InputLegacyModule' |
    ForEach-Object { "-r:`"$managed\$_.dll`"" }
$refs += "-r:`"$root\vendor\managed\0Harmony.dll`""
function Invoke-Compile($name, $source, $extra) {
    $rsp = "$root\out\$name.rsp"
    @('-nologo','-nostdlib+','-target:library','-langversion:latest','-platform:x64','-unsafe+','-optimize+',
      '-nowarn:0649,0169,0414,0436,8632', "-out:`"$out\$name.dll`"") + $refs + $extra + "-recurse:`"$source\*.cs`"" |
        Set-Content -Encoding utf8 $rsp
    & dotnet $csc -noconfig "@$rsp"
    if ($LASTEXITCODE -ne 0) { throw "$name did not compile" }
}
Invoke-Compile 'Accessibility' "$root\src\mod" @()
Invoke-Compile 'PieLoader' "$root\src\loader" @($(if ($Dev) { '-define:DEV' }))
Copy-Item "$root\vendor\managed\*.dll" $out
$version = [regex]::Match((Get-Content -Raw "$root\src\mod\PlagueIncAccess\PlagueIncAccessConstants.cs"), 'PIA_VERSION = "([^"]+)"').Groups[1].Value
Set-Content -Encoding ascii "$out\pie-access-version.txt" $version
Copy-Item "$root\vendor\doorstop\winhttp.dll", "$root\vendor\doorstop\doorstop_config.ini" "$root\out"
New-Item -ItemType Directory -Force "$root\out\ScenarioCreator" | Out-Null
Copy-Item "$root\vendor\doorstop\winhttp.dll", "$root\vendor\doorstop\doorstop_config.ini" "$root\out\ScenarioCreator"
New-Item -ItemType Directory -Force "$root\out\ScenarioCreator\PIE-Access" | Out-Null
Copy-Item "$out\PieLoader.dll" "$root\out\ScenarioCreator\PIE-Access"
Remove-Item "$root\out\*.rsp"
& "$root\check-references.ps1" -Game $Game -Built $out
"built $version$(if ($Dev) { ' (dev)' })"
if ($Deploy) {
    if (Get-Process PlagueIncEvolved, PlagueIncSC -ErrorAction SilentlyContinue) { throw 'the game is running' }
    Copy-Item -Recurse -Force "$root\out\*" $Game
    'deployed'
}
