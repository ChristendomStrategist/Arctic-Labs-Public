<#
.SYNOPSIS
  Saves a PNG of the AreYouSmarterThanA5thGrader window (development only). Uses
  PrintWindow with PW_RENDERFULLCONTENT, so it works while other windows cover the game.
#>
param([string]$Out = "$env:TEMP\tvi.png", [int]$MaxWidth = 1280)
Add-Type -AssemblyName System.Drawing
Add-Type @"
using System;
using System.Runtime.InteropServices;
public static class GssShot {
  [StructLayout(LayoutKind.Sequential)] public struct RECT { public int L, T, R, B; }
  [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out RECT r);
  [DllImport("user32.dll")] public static extern bool PrintWindow(IntPtr h, IntPtr hdc, uint flags);
  [DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
}
"@
[GssShot]::SetProcessDPIAware() | Out-Null
$p = Get-Process -Name "FifthGrader-Win64-Shipping" -ErrorAction Stop | Select-Object -First 1
$r = New-Object GssShot+RECT
[GssShot]::GetWindowRect($p.MainWindowHandle, [ref]$r) | Out-Null
$w = $r.R - $r.L; $h = $r.B - $r.T
$bmp = New-Object System.Drawing.Bitmap $w, $h
$g = [System.Drawing.Graphics]::FromImage($bmp)
$hdc = $g.GetHdc()
[GssShot]::PrintWindow($p.MainWindowHandle, $hdc, 2) | Out-Null
$g.ReleaseHdc($hdc)
if ($w -gt $MaxWidth) {
    $nh = [int]($h * $MaxWidth / $w)
    $small = New-Object System.Drawing.Bitmap $MaxWidth, $nh
    $g2 = [System.Drawing.Graphics]::FromImage($small)
    $g2.DrawImage($bmp, 0, 0, $MaxWidth, $nh)
    $bmp = $small
}
$bmp.Save($Out, [System.Drawing.Imaging.ImageFormat]::Png)
"$Out ${w}x${h}"
