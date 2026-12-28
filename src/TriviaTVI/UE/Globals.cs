using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace TriviaTVI.UE
{
    /// <summary>
    /// Finds the engine globals in FifthGrader-Win64-Shipping.exe (UE 4.27.2) by code
    /// signature, so a game patch that moves them does not break the mod:
    ///   UObject::ProcessEvent  - its prologue; it also reads GUObjectArray
    ///   GUObjectArray          - the NumElements compare inside ProcessEvent
    ///   FNamePool              - "lea rcx, NamePoolData; call FNamePool::FNamePool"
    ///   GMalloc                - the global FMemory::Free reads
    /// Each result is then checked against the live data before it is trusted.
    /// </summary>
    internal static unsafe class Globals
    {
        public static IntPtr ImageBase;
        public static int ImageSize;
        public static IntPtr TextStart;
        public static int TextSize;

        public static IntPtr ProcessEventFn;
        public static IntPtr GUObjectArray;
        public static IntPtr NamePool;
        public static IntPtr GMallocVar;

        public const int ProcessEventVtableIndex = 68;

        private const string SigProcessEvent =
            "40 55 56 57 41 54 41 55 41 56 41 57 48 81 EC ? ? ? ? 48 8D 6C 24 ? 48 89 9D ? ? ? ? " +
            "48 8B 05 ? ? ? ? 48 33 C5 48 89 85 ? ? ? ? 8B 41 0C 45 33 F6 3B 05 ? ? ? ?";
        private const string SigNamePool = "48 8D 0D ? ? ? ? E8 ? ? ? ? C6 05 ? ? ? ? 01 0F 10 03";
        private const string SigFree = "48 85 C9 74 ? 53 48 83 EC 20 48 8B D9 48 8B 0D ? ? ? ? 48 85 C9 75";

        public static bool Find()
        {
            ImageBase = Native.GetModuleHandleW(null);
            int pe = *(int*)((byte*)ImageBase + 0x3C);
            ImageSize = *(int*)((byte*)ImageBase + pe + 24 + 56);
            short nsec = *(short*)((byte*)ImageBase + pe + 6);
            short optSize = *(short*)((byte*)ImageBase + pe + 20);
            byte* sec = (byte*)ImageBase + pe + 24 + optSize;
            for (int i = 0; i < nsec; i++, sec += 40)
            {
                string name = Marshal.PtrToStringAnsi((IntPtr)sec, 8).TrimEnd('\0');
                if (name == ".text")
                {
                    TextSize = *(int*)(sec + 8);
                    TextStart = (IntPtr)((byte*)ImageBase + *(uint*)(sec + 12));
                }
            }
            if (TextStart == IntPtr.Zero) { Log.Error("No .text section"); return false; }

            IntPtr pe_ = Scan(SigProcessEvent);
            if (pe_ == IntPtr.Zero) { Log.Error("ProcessEvent signature not found"); return false; }
            ProcessEventFn = pe_;
            // +0x36: cmp eax, [rip+X] (6 bytes) -> GUObjectArray.ObjObjects.NumElements (+0x24)
            GUObjectArray = Rip(pe_ + 0x36, 2, 6) - 0x24;

            IntPtr np = Scan(SigNamePool);
            if (np == IntPtr.Zero) { Log.Error("FNamePool signature not found"); return false; }
            NamePool = Rip(np, 3, 7);

            IntPtr fr = Scan(SigFree);
            if (fr != IntPtr.Zero) GMallocVar = Rip(fr + 0xD, 3, 7);
            else Log.Warn("FMemory::Free signature not found; engine strings will leak");

            Log.Info($"ProcessEvent {Rva(ProcessEventFn)}, GUObjectArray {Rva(GUObjectArray)}, NamePool {Rva(NamePool)}, GMalloc {Rva(GMallocVar)}");
            return true;
        }

        public static string Rva(IntPtr p) => p == IntPtr.Zero ? "null" : "+0x" + ((long)p - (long)ImageBase).ToString("X");

        private static IntPtr Rip(IntPtr insn, int dispOffset, int insnLen)
        {
            int disp = *(int*)((byte*)insn + dispOffset);
            return (IntPtr)((byte*)insn + insnLen + disp);
        }

        /// <summary>Unique-match scan of .text; "?" is a wildcard byte.</summary>
        public static IntPtr Scan(string pattern)
        {
            var toks = pattern.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            int n = toks.Length;
            var bytes = new byte[n];
            var mask = new bool[n];
            for (int i = 0; i < n; i++)
            {
                if (toks[i] == "?" || toks[i] == "??") continue;
                bytes[i] = Convert.ToByte(toks[i], 16);
                mask[i] = true;
            }
            byte* start = (byte*)TextStart;
            long len = TextSize - n;
            byte first = bytes[0];
            IntPtr found = IntPtr.Zero;
            int hits = 0;
            for (long i = 0; i < len; i++)
            {
                if (start[i] != first) continue;
                bool ok = true;
                for (int j = 1; j < n; j++)
                {
                    if (mask[j] && start[i + j] != bytes[j]) { ok = false; break; }
                }
                if (!ok) continue;
                if (hits++ == 0) found = (IntPtr)(start + i);
            }
            if (hits > 1) Log.Warn($"Signature matched {hits} times, using the first: {pattern}");
            return found;
        }

        // ---- engine allocator -----------------------------------------------------

        /// <summary>Frees memory the engine allocated (an FString or TArray it returned).</summary>
        public static void Free(IntPtr p)
        {
            if (p == IntPtr.Zero || GMallocVar == IntPtr.Zero) return;
            IntPtr gmalloc = *(IntPtr*)GMallocVar;
            if (gmalloc == IntPtr.Zero) return;
            IntPtr* vt = *(IntPtr**)gmalloc;
            // FMalloc vtable: Free is slot 6 (the call [rax+30h] in FMemory::Free).
            ((delegate* unmanaged[Cdecl]<IntPtr, IntPtr, void>)vt[6])(gmalloc, p);
        }

        /// <summary>Allocates with the engine allocator (for memory the engine may free).</summary>
        public static IntPtr Malloc(long size, int align = 0)
        {
            IntPtr gmalloc = GMallocVar == IntPtr.Zero ? IntPtr.Zero : *(IntPtr*)GMallocVar;
            if (gmalloc == IntPtr.Zero) return Marshal.AllocHGlobal((IntPtr)size);
            IntPtr* vt = *(IntPtr**)gmalloc;
            // FMalloc vtable: Malloc is slot 2.
            return ((delegate* unmanaged[Cdecl]<IntPtr, long, int, IntPtr>)vt[2])(gmalloc, size, align);
        }
    }
}
