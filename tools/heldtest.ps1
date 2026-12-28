# Dev helper: with the game flying, brings it to the front for about twelve seconds and holds D three
# times: no hook, the mod's own hook, and a hook in another program. Shows for each what the game did
# and what a screen reader would have seen, then puts the old window back.
# Does nothing when someone has used the computer in the last two minutes; a key this test itself
# sent (heldkeys.ps1 notes the time) does not count as someone.
$tool = Join-Path $PSScriptRoot 'heldkeys.ps1'
$game = 'C:\Program Files (x86)\Steam\steamapps\common\Sunless Skies'
$w = Join-Path $env:TEMP 'darkestskies-watch.txt'; $d = Join-Path $env:TEMP 'darkestskies-drop.txt'
$mine = Join-Path $env:TEMP 'darkestskies-lastkey.txt'
Remove-Item $w, $d -ErrorAction SilentlyContinue
Add-Type -Namespace DSHeld2 -Name W -MemberDefinition @'
[StructLayout(LayoutKind.Sequential)] public struct LII { public uint cb; public uint t; }
[DllImport("user32.dll")] public static extern bool GetLastInputInfo(ref LII p);
[DllImport("user32.dll")] public static extern System.IntPtr GetForegroundWindow();
[DllImport("user32.dll")] public static extern bool SetForegroundWindow(System.IntPtr h);
[DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(System.IntPtr h, out uint pid);
'@
function Front { $p = 0; [void][DSHeld2.W]::GetWindowThreadProcessId([DSHeld2.W]::GetForegroundWindow(), [ref]$p); $p }
function Someone {
    $l = New-Object DSHeld2.W+LII; $l.cb = 8; [void][DSHeld2.W]::GetLastInputInfo([ref]$l)
    $idle = ([uint32][Environment]::TickCount - $l.t) / 1000
    $at = (Get-Date).AddSeconds(-$idle)
    $own = (Test-Path $mine) -and [Math]::Abs(($at - [DateTime][long](Get-Content $mine)).TotalSeconds) -lt 1.5
    $idle -lt 120 -and -not $own
}
if (Someone) { 'someone is at the keyboard; not now'; return }
$g = Get-Process 'Sunless Skies' -ErrorAction SilentlyContinue
if (-not $g) { 'game not running'; return }
function Helper($mode, $secs, $file) {
    [void](Start-Process powershell.exe -WindowStyle Hidden -PassThru -ArgumentList '-NoProfile', '-ExecutionPolicy', 'Bypass', '-File', "`"$tool`"", $mode, $secs, "`"$file`"")
    for ($i = 0; $i -lt 60 -and -not (Test-Path $file); $i++) { Start-Sleep -Milliseconds 200 }
    Start-Sleep -Milliseconds 400
}
function Send-Mod([string[]]$lines) { Set-Content -LiteralPath "$game\DarkestSkies.cmd" -Value $lines -Encoding UTF8; Start-Sleep -Milliseconds 700 }
function Seen { @(Get-Content $w) }
Helper 'watch' 40 $w
Send-Mod 'held off'
$was = [DSHeld2.W]::GetForegroundWindow()
[void](New-Object -ComObject WScript.Shell).AppActivate($g.Id)
Start-Sleep -Milliseconds 1200
"game in front: $((Front) -eq $g.Id)"
foreach ($case in 'no hook', 'the mod''s hook', 'a hook in another program') {
    if ((Front) -ne $g.Id) { 'the game lost the front; stopped'; break }
    if ($case -like 'the mod*') { Send-Mod 'held on' }
    if ($case -like 'a hook*') { Send-Mod 'held off'; Helper 'drop' 4 $d }
    $mark = @(Get-Content "$game\DarkestSkies.log").Count; $saw = (Seen).Count
    Send-Mod 'turnlog 2600'
    $sent = & $tool hold 1000
    Start-Sleep -Milliseconds 1100
    Send-Mod 'held'
    $t = @(Get-Content "$game\DarkestSkies.log" | Select-Object -Skip $mark)
    $turn = @($t -match 'TURN'); $new = @(Seen | Select-Object -Skip $saw)
    "== $case : $sent"
    "   screen reader's place saw $(@($new -match ' down').Count) downs, $(@($new -match ' up').Count) ups; game saw D held in $(@($turn -match 'D held').Count) of $($turn.Count) samples"
    "   first: $($turn[0])"; "   last:  $($turn[-1])"
    "   " + (@($t -match 'held keys:')[-1])
}
Send-Mod 'held on'   # the setting is saved: never leave it off
[void][DSHeld2.W]::SetForegroundWindow($was)
Start-Sleep -Milliseconds 3500
"back in front: $((Get-Process -Id (Front)).ProcessName)"
Get-Content $d -ErrorAction SilentlyContinue
