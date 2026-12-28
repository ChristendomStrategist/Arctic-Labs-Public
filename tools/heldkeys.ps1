# Dev helper: checks that a held flying key reaches the game once and other programs once.
#   heldkeys.ps1 watch <seconds> <file>   run BEFORE the game starts: a keyboard hook in the place a
#                                         screen reader's is, noting every key-down and key-up of D it sees
#   heldkeys.ps1 drop <seconds> <file>    a hook in another program that drops the repeats of D
#   heldkeys.ps1 hold [ms]                holds D as the keyboard would (a repeat every 33 ms), only
#                                         while the game is the window in front
param([Parameter(Mandatory = $true)][string]$Mode, [int]$Amount = 1200, [string]$File)
Add-Type -ReferencedAssemblies System.Windows.Forms -TypeDefinition @'
using System;
using System.IO;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows.Forms;
public static class HeldKeyTest
{
    delegate IntPtr Proc(int code, IntPtr w, IntPtr l);
    [DllImport("user32.dll", SetLastError = true)] static extern IntPtr SetWindowsHookEx(int id, Proc p, IntPtr mod, uint thread);
    [DllImport("user32.dll")] static extern IntPtr CallNextHookEx(IntPtr h, int code, IntPtr w, IntPtr l);
    [DllImport("user32.dll")] static extern bool UnhookWindowsHookEx(IntPtr h);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern IntPtr GetModuleHandle(string n);
    [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
    [DllImport("user32.dll")] public static extern void keybd_event(byte vk, byte scan, uint flags, UIntPtr extra);
    static Proc keep; static StreamWriter log;
    public static void Drop(int seconds, string file)
    {
        log = new StreamWriter(file) { AutoFlush = true };
        bool down = false; int dropped = 0;
        keep = delegate(int code, IntPtr w, IntPtr l)
        {
            if (code >= 0 && Marshal.ReadInt32(l) == 0x44)
            {
                if ((int)w == 0x100) { if (down) { dropped++; return (IntPtr)1; } down = true; }
                else down = false;
            }
            return CallNextHookEx(IntPtr.Zero, code, w, l);
        };
        IntPtr h = SetWindowsHookEx(13, keep, GetModuleHandle(null), 0);
        log.WriteLine("dropping " + (h != IntPtr.Zero));
        var t = new Timer { Interval = seconds * 1000 };
        t.Tick += delegate { Application.ExitThread(); };
        t.Start();
        Application.Run();
        UnhookWindowsHookEx(h);
        log.WriteLine("dropped " + dropped);
        log.Close();
    }
    public static void Watch(int seconds, string file)
    {
        log = new StreamWriter(file) { AutoFlush = true };
        keep = delegate(int code, IntPtr w, IntPtr l)
        {
            if (code >= 0 && Marshal.ReadInt32(l) == 0x44) log.WriteLine(DateTime.Now.ToString("HH:mm:ss.fff") + ((int)w == 0x100 ? " down" : " up"));
            return CallNextHookEx(IntPtr.Zero, code, w, l);
        };
        IntPtr h = SetWindowsHookEx(13, keep, GetModuleHandle(null), 0);
        log.WriteLine("watching " + (h != IntPtr.Zero));
        var t = new Timer { Interval = seconds * 1000 };
        t.Tick += delegate { Application.ExitThread(); };
        t.Start();
        Application.Run();
        UnhookWindowsHookEx(h);
        log.Close();
    }
    public static uint FrontPid() { uint p; GetWindowThreadProcessId(GetForegroundWindow(), out p); return p; }
}
'@
if ($Mode -eq 'drop') { [HeldKeyTest]::Drop($Amount, $File); return }
if ($Mode -eq 'watch') { [HeldKeyTest]::Watch($Amount, $File); return }
$game = Get-Process -Name "Sunless Skies" -ErrorAction SilentlyContinue | Select-Object -First 1
if (-not $game) { "game not running"; exit 1 }
if ([HeldKeyTest]::FrontPid() -ne $game.Id) { "game is not in front; nothing sent"; exit 2 }
$n = 0; $end = (Get-Date).AddMilliseconds($Amount)
while ((Get-Date) -lt $end) {
    if ([HeldKeyTest]::FrontPid() -ne $game.Id) { break }
    [HeldKeyTest]::keybd_event(0x44, 0x20, 0, [UIntPtr]::Zero); $n++
    Start-Sleep -Milliseconds 30
}
[HeldKeyTest]::keybd_event(0x44, 0x20, 2, [UIntPtr]::Zero)
[DateTime]::Now.Ticks | Set-Content (Join-Path $env:TEMP 'darkestskies-lastkey.txt')
"sent $n key-downs and one key-up"
