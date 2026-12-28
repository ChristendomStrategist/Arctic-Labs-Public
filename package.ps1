# Builds the release and packs it as ..\PIE-AccessV<version>\ and .zip.
$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
& "$root\build.ps1"
$version = (Get-Content "$root\out\PIE-Access\pie-access-version.txt").Trim()
$dest = Join-Path (Split-Path $root) "PIE-AccessV$version"
if (Test-Path $dest) { Remove-Item -Recurse -Force $dest }
New-Item -ItemType Directory $dest | Out-Null
Copy-Item -Recurse "$root\out\*" $dest
Copy-Item "$root\package\*.cmd" $dest
Copy-Item "$root\package\LICENSES.txt", "$root\package\PRISM-LICENSES.txt" "$dest\PIE-Access"
foreach ($f in 'INSTALL.txt','KEYS.md','CHANGELOG.md') {
    $text = [IO.File]::ReadAllText("$root\package\$f").Replace('@VERSION@', $version).Replace("`r`n", "`n").Replace("`n", "`r`n")
    [IO.File]::WriteAllText("$dest\$f", $text, (New-Object Text.UTF8Encoding $false))
}
if (Test-Path "$dest.zip") { Remove-Item "$dest.zip" }
Compress-Archive -Path "$dest\*" -DestinationPath "$dest.zip"
"packed $dest.zip, $([math]::Round((Get-Item "$dest.zip").Length/1MB,2)) MB"
