using System;
using System.Collections.Generic;

namespace AccessDragonPass.Game
{
    /// <summary>
    /// Where "King of Dragon Pass.s86" (the game DLL) is mapped, and the
    /// vtable map rebased to that address. The loader relocates it, so every
    /// address the mod uses is computed from <see cref="Base"/>.
    /// </summary>
    internal static class GameImage
    {
        public static uint Base { get; private set; }
        public static bool Ready => Base != 0;

        /// <summary>Absolute vtable address -> class name.</summary>
        public static readonly Dictionary<uint, string> ClassByVTable = new Dictionary<uint, string>();

        /// <summary>Class name -> absolute vtable address.</summary>
        public static readonly Dictionary<string, uint> VTableByClass = new Dictionary<string, uint>();

        public static uint Rva(uint rva) => Base + rva;

        /// <summary>Find the s86 by its PE timestamp among the process's mapped images.</summary>
        public static unsafe bool Locate()
        {
            uint addr = 0x10000;
            while (addr < 0x7FFF0000)
            {
                if (Native.VirtualQuery((IntPtr)addr, out var mbi, sizeof(Native.MEMORY_BASIC_INFORMATION)) == 0) break;
                uint regionBase = (uint)mbi.BaseAddress;
                uint size = (uint)mbi.RegionSize;
                if (mbi.State == Native.MEM_COMMIT && mbi.Type == 0x1000000 /* MEM_IMAGE */ && regionBase == (uint)mbi.AllocationBase
                    && mbi.Protect != 0x01 /* PAGE_NOACCESS */ && (mbi.Protect & 0x100) == 0 /* PAGE_GUARD */)
                {
                    byte* p = (byte*)regionBase;
                    if (p[0] == 'M' && p[1] == 'Z')
                    {
                        uint pe = *(uint*)(p + 0x3C);
                        if (pe < 0x400 && *(uint*)(p + pe) == 0x4550)
                        {
                            uint ts = *(uint*)(p + pe + 8);
                            uint imageSize = *(uint*)(p + pe + 24 + 56);
                            if (ts == GameOffsets.ImageTimestamp && imageSize == GameOffsets.ImageSize)
                            {
                                SetBase(regionBase);
                                return true;
                            }
                        }
                    }
                }
                if (size == 0) break;
                addr = regionBase + size;
            }
            return false;
        }

        private static void SetBase(uint b)
        {
            Base = b;
            ClassByVTable.Clear();
            VTableByClass.Clear();
            foreach (var kv in GameOffsets.VTables)
            {
                uint abs = b + kv.Key;
                ClassByVTable[abs] = kv.Value;
                if (!VTableByClass.ContainsKey(kv.Value)) VTableByClass[kv.Value] = abs;
            }
        }

        /// <summary>Class name of the object at <paramref name="obj"/>, or null if it has no known vtable.</summary>
        public static string ClassOf(uint obj)
        {
            uint vt = Mem.U32(obj);
            return vt != 0 && ClassByVTable.TryGetValue(vt, out string n) ? n : null;
        }
    }
}
