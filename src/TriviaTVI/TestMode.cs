using System;
using System.Runtime.InteropServices;

namespace TriviaTVI
{
    /// <summary>
    /// Test runs only (TRIVIATVI_QUIET, set by tools\dev.ps1): a game played by the
    /// test scripts must not unlock achievements on the Steam account of whoever is
    /// logged in. In this one process, setting an achievement and storing the stats
    /// do nothing. A game started from Steam never gets here.
    /// </summary>
    internal static unsafe class TestMode
    {
        [DllImport("steam_api64.dll", CallingConvention = CallingConvention.Cdecl)]
        private static extern IntPtr SteamAPI_SteamUserStats_v012();

        // ISteamUserStats (version 12), in the order of its virtual functions.
        private const int SetAchievement = 7, StoreStats = 10;
        private static bool _done;

        public static void Tick()
        {
            if (_done || !Speech.Quiet) return;
            try
            {
                if (Native.GetModuleHandleW("steam_api64.dll") == IntPtr.Zero) return;
                IntPtr stats = SteamAPI_SteamUserStats_v012();
                if (stats == IntPtr.Zero) return;
                _done = true;
                // mov al, 1; ret
                byte* ok = (byte*)Native.VirtualAlloc(IntPtr.Zero, (UIntPtr)16, 0x3000, Native.PAGE_EXECUTE_READWRITE);
                ok[0] = 0xB0; ok[1] = 0x01; ok[2] = 0xC3;
                IntPtr* table = *(IntPtr**)stats;
                foreach (int slot in new[] { SetAchievement, StoreStats })
                {
                    Native.VirtualProtect((IntPtr)(table + slot), (UIntPtr)8, Native.PAGE_READWRITE, out uint old);
                    table[slot] = (IntPtr)ok;
                    Native.VirtualProtect((IntPtr)(table + slot), (UIntPtr)8, old, out _);
                }
                Log.Info("Test mode: no achievements are stored on Steam.");
            }
            catch (Exception ex) { _done = true; Log.Exception("TestMode", ex); }
        }
    }
}
