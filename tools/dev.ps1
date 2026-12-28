# Test helpers for FtlAccess Plus in a running FTL (test mode: dev.flag present).
# Dot-source it:  . .\tools\dev.ps1
#   Backup-FtlSaves / Restore-FtlSaves   copy Documents\My Games\FasterThanLight aside and back
#   Start-Ftl / Stop-Ftl                 FtlAccessLauncher.exe / kill FTLGame (nothing gets saved)
#   Send-Ftl 'key down','key s'          queue dev commands (one per frame)
#   Get-FtlSpeech [-Since n]             the speech log's lines
#   Get-FtlLog                           FtlAccessPlus.log

$script:FtlDir = "C:\Program Files (x86)\Steam\steamapps\common\FTL Faster Than Light"
$script:AddonDir = Join-Path $script:FtlDir "FtlAccessPlus"
$script:SaveDir = Join-Path ([Environment]::GetFolderPath("MyDocuments")) "My Games\FasterThanLight"
$script:SaveBackup = Join-Path $env:TEMP "FtlAccessPlus-save-backup"

function Backup-FtlSaves {
    if (Test-Path $script:SaveBackup) { Remove-Item $script:SaveBackup -Recurse -Force }
    Copy-Item $script:SaveDir $script:SaveBackup -Recurse
    Get-ChildItem $script:SaveBackup | Select-Object Name, Length, LastWriteTime
}

function Restore-FtlSaves {
    if (-not (Test-Path $script:SaveBackup)) { throw "no backup at $script:SaveBackup" }
    if (Get-Process FTLGame -ErrorAction SilentlyContinue) { throw "FTL is running" }
    Get-ChildItem $script:SaveDir | Where-Object { -not (Test-Path (Join-Path $script:SaveBackup $_.Name)) } | Remove-Item -Recurse -Force
    Copy-Item (Join-Path $script:SaveBackup "*") $script:SaveDir -Recurse -Force
    Get-ChildItem $script:SaveDir | Select-Object Name, Length, LastWriteTime
}

function Start-Ftl {
    # FtlAccess's own launcher checks FTLGame.exe and then starts it through Steam.
    $launcher = Join-Path $script:FtlDir "FtlAccessLauncher.exe"
    if (Test-Path $launcher) { Start-Process $launcher -WorkingDirectory $script:FtlDir } else { Start-Process "steam://run/212680" }
    for ($i = 0; $i -lt 60; $i++) {
        Start-Sleep -Milliseconds 500
        if (Get-Process FTLGame -ErrorAction SilentlyContinue) { return "FTL started" }
    }
    throw "FTL did not start"
}

function Stop-Ftl { Get-Process FTLGame -ErrorAction SilentlyContinue | Stop-Process -Force }

function Send-Ftl([string[]]$Commands) {
    $f = Join-Path $script:AddonDir "dev.cmd"
    for ($i = 0; $i -lt 40 -and (Test-Path $f); $i++) { Start-Sleep -Milliseconds 100 }
    Set-Content -Path $f -Value $Commands -Encoding UTF8
}

function Get-FtlSpeech([int]$Since = 0) {
    $f = Join-Path $script:AddonDir "FtlAccessPlus-speech.log"
    if (Test-Path $f) { Get-Content $f -Encoding UTF8 | Select-Object -Skip $Since }
}

function Get-FtlLog { Get-Content (Join-Path $script:AddonDir "FtlAccessPlus.log") -Encoding UTF8 }
