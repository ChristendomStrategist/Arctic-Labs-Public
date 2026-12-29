# Dev helper: mixer.ps1 mute|unmute   silences only the game in the Windows volume mixer, so its sounds
# can be measured at full level without anyone hearing them. Windows remembers it: always unmute after.
param([Parameter(Mandatory = $true)][ValidateSet('mute', 'unmute', 'state')][string]$Mode)
Add-Type -TypeDefinition @'
using System;
using System.Runtime.InteropServices;
public static class DSMixer
{
    [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")] class Enumerator { }
    [ComImport, InterfaceType(ComInterfaceType.InterfaceIsIUnknown), Guid("A95664D2-9614-4F35-A746-DE8DB63617E6")]
    interface IEnum { int a(); [PreserveSig] int GetDefaultAudioEndpoint(int flow, int role, out IDev dev); }
    [ComImport, InterfaceType(ComInterfaceType.InterfaceIsIUnknown), Guid("D666063F-1587-4E43-81F1-B948E807363F")]
    interface IDev { [PreserveSig] int Activate(ref Guid id, int ctx, IntPtr p, [MarshalAs(UnmanagedType.IUnknown)] out object o); }
    [ComImport, InterfaceType(ComInterfaceType.InterfaceIsIUnknown), Guid("77AA99A0-1BD6-484F-8BC7-2C654C9A9B6F")]
    interface IMgr { int a(); int b(); [PreserveSig] int GetSessionEnumerator(out ISes e); }
    [ComImport, InterfaceType(ComInterfaceType.InterfaceIsIUnknown), Guid("E2F5BB11-0570-40CA-ACDD-3AA01277DEE8")]
    interface ISes { [PreserveSig] int GetCount(out int n); [PreserveSig] int GetSession(int i, out ICtl c); }
    [ComImport, InterfaceType(ComInterfaceType.InterfaceIsIUnknown), Guid("BFB7FF88-7239-4FC9-8FA2-07C950BE9C6D")]
    interface ICtl { int a(); int b(); int c(); int d(); int e(); int f(); int g(); int h(); int i(); int j(); int k(); [PreserveSig] int GetProcessId(out uint pid); }
    [ComImport, InterfaceType(ComInterfaceType.InterfaceIsIUnknown), Guid("87CE5498-68D6-44E5-9215-6DA47EF883D8")]
    interface IVol { int a(); int b(); [PreserveSig] int SetMute(bool m, IntPtr ctx); [PreserveSig] int GetMute(out bool m); }
    public static string Do(uint pid, string mode)
    {
        IDev dev; object o; ISes ses; int n; string r = "";
        ((IEnum)new Enumerator()).GetDefaultAudioEndpoint(0, 1, out dev);
        var id = typeof(IMgr).GUID;
        dev.Activate(ref id, 1, IntPtr.Zero, out o);
        ((IMgr)o).GetSessionEnumerator(out ses);
        ses.GetCount(out n);
        for (int i = 0; i < n; i++)
        {
            ICtl c; uint p; ses.GetSession(i, out c); c.GetProcessId(out p);
            if (p != pid) continue;
            var v = (IVol)c; bool m;
            if (mode != "state") v.SetMute(mode == "mute", IntPtr.Zero);
            v.GetMute(out m); r += "game muted in the mixer: " + m + " ";
        }
        return r == "" ? "the game has no sound session" : r;
    }
}
'@
$g = Get-Process 'Type To Continue' -ErrorAction SilentlyContinue
if (-not $g) { 'game not running'; return }
[DSMixer]::Do([uint32]$g.Id, $Mode)
