using System;
using System.Runtime.ExceptionServices;
using System.Security;
using System.Text;

namespace AccessDragonPass.Game
{
    /// <summary>
    /// Raw reads of game memory. Only call these while the game thread is
    /// parked (see <see cref="GameThread.RunParked"/>) and inside
    /// <see cref="Guard"/>, which turns a stray access violation into a
    /// skipped tick instead of a crashed game.
    /// </summary>
    internal static unsafe class Mem
    {
        public static bool Plausible(uint p) => p >= 0x10000 && p < 0x7FFF0000;

        /// <summary>The 4 bytes at <paramref name="p"/> are committed, readable memory (for probing unknown pointers).</summary>
        public static unsafe bool Readable(uint p)
        {
            if (!Plausible(p)) return false;
            if (Native.VirtualQuery((IntPtr)p, out var mbi, sizeof(Native.MEMORY_BASIC_INFORMATION)) == 0) return false;
            const uint NoAccess = 0x01, Guard = 0x100;
            if (mbi.State != Native.MEM_COMMIT || (mbi.Protect & (NoAccess | Guard)) != 0 || mbi.Protect == 0) return false;
            return p + 8 <= (uint)mbi.BaseAddress + (uint)mbi.RegionSize;
        }

        public static uint U32(uint a) => Plausible(a) ? *(uint*)a : 0;
        public static int I32(uint a) => Plausible(a) ? *(int*)a : 0;
        public static short I16(uint a) => Plausible(a) ? *(short*)a : (short)0;
        public static byte U8(uint a) => Plausible(a) ? *(byte*)a : (byte)0;
        public static float F32(uint a) => Plausible(a) ? *(float*)a : 0f;

        public static void W32(uint a, uint v) { if (Plausible(a)) *(uint*)a = v; }
        public static void W8(uint a, byte v) { if (Plausible(a)) *(byte*)a = v; }

        /// <summary>Read a NUL-terminated UTF-8 string (the game's text encoding).</summary>
        public static string Utf8(uint a, int max = 16384)
        {
            if (!Plausible(a)) return null;
            byte* p = (byte*)a;
            int n = 0;
            while (n < max && p[n] != 0) n++;
            if (n == 0) return "";
            return Encoding.UTF8.GetString(p, n);
        }

        /// <summary>Run a memory-reading action; a bad pointer costs one tick, not the game.</summary>
        [HandleProcessCorruptedStateExceptions, SecurityCritical]
        public static bool Guard(string what, Action action)
        {
            try
            {
                action();
                return true;
            }
            catch (AccessViolationException ex)
            {
                Log.Error(what + ": access violation " + ex.Message);
                return false;
            }
            catch (Exception ex)
            {
                Log.Exception(what, ex);
                return false;
            }
        }
    }
}
