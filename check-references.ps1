# Confirms every type and member the mod is compiled against exists in both the game's and the
# Scenario Creator's libraries. Run it after a Plague Inc update; build.ps1 runs it every time.
param([string]$Game = 'C:\Program Files (x86)\Steam\steamapps\common\PlagueInc', [string]$Built = "$PSScriptRoot\out\PIE-Access")
$ErrorActionPreference = 'Stop'
Add-Type -Path "$PSScriptRoot\vendor\Mono.Cecil.dll"
$bad = 0
foreach ($app in 'PlagueIncEvolved_Data', 'ScenarioCreator\PlagueIncSC_Data') {
    $resolver = New-Object Mono.Cecil.DefaultAssemblyResolver
    foreach ($d in $resolver.GetSearchDirectories()) { $resolver.RemoveSearchDirectory($d) }
    $resolver.AddSearchDirectory("$Game\$app\Managed")
    $resolver.AddSearchDirectory($Built)
    $n = 0
    foreach ($dll in 'Accessibility', 'PieLoader') {
        $p = New-Object Mono.Cecil.ReaderParameters
        $p.AssemblyResolver = $resolver
        $module = [Mono.Cecil.ModuleDefinition]::ReadModule("$Built\$dll.dll", $p)
        foreach ($ref in @($module.GetTypeReferences()) + @($module.GetMemberReferences())) {
            if ($ref.DeclaringType -is [Mono.Cecil.ArrayType]) { continue }
            $n++
            $found = $null
            try { $found = $ref.Resolve() } catch { }
            if ($null -eq $found) { $bad++; "MISSING in ${app}: $dll uses $($ref.FullName)" }
        }
        $module.Dispose()
    }
    "$app`: $n references checked"
}
if ($bad) { throw "$bad references are missing" }
