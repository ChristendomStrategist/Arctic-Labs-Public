<#
.SYNOPSIS
  Saves a PNG of the King of Dragon Pass window (development only). Uses
  PrintWindow with PW_RENDERFULLCONTENT, so it works while other windows cover the game.
#>
param([string]$Out = "$env:TEMP\kodp.png")
Add-Type -AssemblyName System.Drawing
Add-Type @"
using System;
using System.Runtime.InteropServices;
public static class KoDPShot {
  [StructLayout(LayoutKind.Sequential)] public struct RECT { public int L, T, R, B; }
  [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out RECT r);
  [DllImport("user32.dll")] public static extern bool PrintWindow(IntPtr h, IntPtr hdc, uint flags);
  [DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
}
"@
[KoDPShot]::SetProcessDPIAware() | Out-Null
$p = Get-Process -Name "King of Dragon Pass" -ErrorAction Stop | Select-Object -First 1
$r = New-Object KoDPShot+RECT
[KoDPShot]::GetWindowRect($p.MainWindowHandle, [ref]$r) | Out-Null
$w = $r.R - $r.L; $h = $r.B - $r.T
$bmp = New-Object System.Drawing.Bitmap $w, $h
$g = [System.Drawing.Graphics]::FromImage($bmp)
$hdc = $g.GetHdc()
[KoDPShot]::PrintWindow($p.MainWindowHandle, $hdc, 2) | Out-Null
$g.ReleaseHdc($hdc)
$bmp.Save($Out, [System.Drawing.Imaging.ImageFormat]::Png)
"$Out ${w}x${h}"
