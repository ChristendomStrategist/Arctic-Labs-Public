using System;
using System.Runtime.InteropServices;
using System.Text;

namespace TriviaTVI.UE
{
    /// <summary>
    /// Raw in-process memory access. All game reads happen on the game thread
    /// between frames, where the engine's structures are consistent, so plain
    /// pointer reads are safe; <see cref="Readable"/> guards the heuristic scans
    /// that may meet garbage.
    /// </summary>
    internal static unsafe class Mem
    {
        public static IntPtr Ptr(IntPtr p) => p == IntPtr.Zero ? IntPtr.Zero : *(IntPtr*)p;
        public static IntPtr Ptr(IntPtr p, int off) => *(IntPtr*)((byte*)p + off);
        public static int I32(IntPtr p, int off) => *(int*)((byte*)p + off);
        public static uint U32(IntPtr p, int off) => *(uint*)((byte*)p + off);
        public static long I64(IntPtr p, int off) => *(long*)((byte*)p + off);
        public static ulong U64(IntPtr p, int off) => *(ulong*)((byte*)p + off);
        public static short I16(IntPtr p, int off) => *(short*)((byte*)p + off);
        public static ushort U16(IntPtr p, int off) => *(ushort*)((byte*)p + off);
        public static byte U8(IntPtr p, int off) => *((byte*)p + off);
        public static float F32(IntPtr p, int off) => *(float*)((byte*)p + off);
        public static double F64(IntPtr p, int off) => *(double*)((byte*)p + off);

        public static void WriteI32(IntPtr p, int off, int v) => *(int*)((byte*)p + off) = v;
        public static void WriteF32(IntPtr p, int off, float v) => *(float*)((byte*)p + off) = v;
        public static void WritePtr(IntPtr p, int off, IntPtr v) => *(IntPtr*)((byte*)p + off) = v;
        public static void WriteU8(IntPtr p, int off, byte v) => *((byte*)p + off) = v;

        public static IntPtr Add(IntPtr p, long off) => (IntPtr)((long)p + off);

        /// <summary>Plausible user-mode heap/image pointer (does not prove it is mapped).</summary>
        public static bool Plausible(IntPtr p)
        {
            long v = (long)p;
            return v > 0x10000 && v < 0x7FFFFFFFFFFF && (v & 7) == 0;
        }

        /// <summary>True when [p, p+size) is committed, readable memory. Slow: use for scans only.</summary>
        public static bool Readable(IntPtr p, int size)
        {
            if ((long)p < 0x10000 || (long)p > 0x7FFFFFFFFFFF) return false;
            long end = (long)p + size;
            long cur = (long)p;
            while (cur < end)
            {
                if (Native.VirtualQuery((IntPtr)cur, out var mbi, (UIntPtr)sizeof(Native.MEMORY_BASIC_INFORMATION)) == UIntPtr.Zero) return false;
                if (mbi.State != Native.MEM_COMMIT) return false;
                uint prot = mbi.Protect & 0xFF;
                const uint readable = 0x02 | 0x04 | 0x08 | 0x20 | 0x40 | 0x80;
                if ((prot & readable) == 0 || (mbi.Protect & 0x100) != 0) return false; // PAGE_GUARD
                cur = (long)mbi.BaseAddress + (long)mbi.RegionSize;
            }
            return true;
        }

        /// <summary>Reads an FString / TArray&lt;TCHAR&gt; at p: { TCHAR* Data; int Num; int Max }.</summary>
        public static string FString(IntPtr p)
        {
            if (p == IntPtr.Zero) return null;
            IntPtr data = *(IntPtr*)p;
            int num = *(int*)((byte*)p + 8);
            if (data == IntPtr.Zero || num <= 0) return "";
            if (num > 1 << 20) return "";
            int len = num - 1; // Num counts the terminator
            if (len > 0 && ((char*)data)[len] != '\0') len = num;
            return new string((char*)data, 0, len);
        }

        public static string Ansi(IntPtr p, int max = 512)
        {
            if (p == IntPtr.Zero) return null;
            return Marshal.PtrToStringAnsi(p);
        }

        public static string Hex(IntPtr p) => "0x" + ((long)p).ToString("X");
    }

    /// <summary>A TArray header { T* Data; int Num; int Max }.</summary>
    internal readonly unsafe struct TArray
    {
        public readonly IntPtr Data;
        public readonly int Num;
        public readonly int Max;

        public TArray(IntPtr at)
        {
            Data = *(IntPtr*)at;
            Num = *(int*)((byte*)at + 8);
            Max = *(int*)((byte*)at + 12);
            if (Num < 0 || Num > Max || Num > 10_000_000 || (Num > 0 && Data == IntPtr.Zero)) { Num = 0; }
        }

        public IntPtr PtrAt(int i) => *(IntPtr*)((byte*)Data + (long)i * 8);
        public IntPtr ElemAddr(int i, int elemSize) => (IntPtr)((byte*)Data + (long)i * elemSize);
    }
}
