# Dev helper: a real key press (keybd_event) for the game's own keys, which only Rewired reads.
# Sent only while Sunless Skies is the foreground window, so it can never land in another program.
param([Parameter(Mandatory = $true)][string]$Key, [int]$HoldMs = 120)
Add-Type -Namespace SSA -Name Win -MemberDefinition @'
[DllImport("user32.dll")] public static extern System.IntPtr GetForegroundWindow();
[DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(System.IntPtr h, out uint pid);
[DllImport("user32.dll")] public static extern void keybd_event(byte vk, byte scan, uint flags, System.UIntPtr extra);
[DllImport("user32.dll")] public static extern uint MapVirtualKey(uint code, uint type);
'@
$game = Get-Process -Name "Sunless Skies" -ErrorAction SilentlyContinue | Select-Object -First 1
if (-not $game) { "game not running"; exit 1 }
$fgPid = 0
[void][SSA.Win]::GetWindowThreadProcessId([SSA.Win]::GetForegroundWindow(), [ref]$fgPid)
if ($fgPid -ne $game.Id) { "game is not in front; key not sent"; exit 2 }
$vk = [byte][char]$Key.ToUpper()
$scan = [byte][SSA.Win]::MapVirtualKey($vk, 0)
[SSA.Win]::keybd_event($vk, $scan, 0, [UIntPtr]::Zero)
Start-Sleep -Milliseconds $HoldMs
[SSA.Win]::keybd_event($vk, $scan, 2, [UIntPtr]::Zero)
"sent $Key"
