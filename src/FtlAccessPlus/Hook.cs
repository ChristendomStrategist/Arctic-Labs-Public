using System;
using System.Runtime.InteropServices;
using System.Threading;

namespace FtlAccessPlus
{
    /// <summary>
    /// One FtlAccess function the add-on hooks. Its first whole instructions
    /// (at least 5 bytes, worked out offline by tools/gen_targets.py) are copied
    /// to a trampoline that jumps back to the rest of the function; the start of
    /// the function becomes a jump to the managed detour.
    /// </summary>
    internal sealed class HookSite
    {
        public readonly string Name;
        public readonly int Rva;
        public readonly byte[] Stolen;      // as on disk (preferred base)
        public readonly int[] Relocs;       // offsets of 32-bit absolute addresses in Stolen

        private Delegate _detour;     // keeps the reverse P/Invoke thunk alive
        private IntPtr _detourPtr;
        private bool _active;

        public HookSite(string name, int rva, byte[] stolen, int[] relocs = null)
        {
            Name = name;
            Rva = rva;
            Stolen = stolen;
            Relocs = relocs ?? new int[0];
        }

        public IntPtr Address => Mem.At(Rva);

        /// <summary>
        /// The bytes in memory are the disk bytes, with any absolute address
        /// moved by the same amount as the DLL (FtlAccess.dll has ASLR on).
        /// </summary>
        private unsafe bool MatchesMemory()
        {
            byte* p = (byte*)Address;
            int delta = Mem.Base.ToInt32() - unchecked((int)Targets.PreferredBase);
            for (int i = 0; i < Stolen.Length; i++)
            {
                int r = Array.IndexOf(Relocs, i);
                if (r >= 0)
                {
                    if (*(int*)(p + i) - delta != BitConverter.ToInt32(Stolen, i)) return false;
                    i += 3;
                    continue;
                }
                if (p[i] != Stolen[i]) return false;
            }
            return true;
        }

        /// <summary>
        /// Builds the trampoline and returns a delegate that calls the original
        /// function. Nothing in FtlAccess changes until <see cref="Activate"/>,
        /// so the caller can store the original before any call can arrive.
        /// </summary>
        public unsafe T Prepare<T>(T detour) where T : class
        {
            if (!MatchesMemory())
                throw new InvalidOperationException(Name + ": unexpected bytes at " + Mem.Hex(Address) + ": " + Mem.Bytes(Address, Stolen.Length));
            IntPtr tramp = Patcher.AllocExec(Stolen.Length + 5);
            // Copy from memory: absolute addresses there are already relocated.
            for (int i = 0; i < Stolen.Length; i++) ((byte*)tramp)[i] = ((byte*)Address)[i];
            Patcher.EmitJump(tramp + Stolen.Length, Address + Stolen.Length);
            _detour = (Delegate)(object)detour;
            _detourPtr = Marshal.GetFunctionPointerForDelegate(_detour);
            return (T)(object)Marshal.GetDelegateForFunctionPointer(tramp, typeof(T));
        }

        public void Activate()
        {
            if (_active) return;
            Patcher.WriteEntryJump(Address, _detourPtr);
            _active = true;
            Log.Info("hooked " + Name + " at " + Mem.Hex(Address));
        }
    }

    internal static unsafe class Patcher
    {
        private static IntPtr _pool;
        private static int _used;
        private const int PoolSize = 0x1000;
        private static readonly object Gate = new object();

        public static IntPtr AllocExec(int size)
        {
            lock (Gate)
            {
                size = (size + 15) & ~15;
                if (_pool == IntPtr.Zero || _used + size > PoolSize)
                {
                    _pool = Native.VirtualAlloc(IntPtr.Zero, (UIntPtr)PoolSize, Native.MEM_COMMIT | Native.MEM_RESERVE, Native.PAGE_EXECUTE_READWRITE);
                    if (_pool == IntPtr.Zero) throw new InvalidOperationException("VirtualAlloc failed: " + Marshal.GetLastWin32Error());
                    _used = 0;
                }
                IntPtr p = _pool + _used;
                _used += size;
                for (int i = 0; i < size; i++) ((byte*)p)[i] = 0xCC;
                return p;
            }
        }

        /// <summary>Writes "jmp to" at <paramref name="at"/> (memory we own).</summary>
        public static void EmitJump(IntPtr at, IntPtr to)
        {
            byte* p = (byte*)at;
            p[0] = 0xE9;
            *(int*)(p + 1) = to.ToInt32() - (at.ToInt32() + 5);
        }

        /// <summary>
        /// Replaces the first 5 bytes of a function with "jmp to". The function
        /// starts on an 8-byte boundary (clang aligns functions to 16), so the
        /// jump and the 3 bytes after it are written as one atomic 8-byte store:
        /// another thread sees either the old code or the new jump, never half.
        /// </summary>
        public static void WriteEntryJump(IntPtr at, IntPtr to)
        {
            if ((at.ToInt32() & 7) != 0) throw new InvalidOperationException("hook site not 8-byte aligned: " + Mem.Hex(at));
            Protect(at, 8, () =>
            {
                long* q = (long*)at;
                long old = *q;
                uint rel = (uint)(to.ToInt32() - (at.ToInt32() + 5));
                // byte 0 = E9, bytes 1-4 = rel32, bytes 5-7 unchanged
                long jump = (old & unchecked((long)0xFFFFFF0000000000UL)) | ((long)rel << 8) | 0xE9;
                long replaced = Interlocked.CompareExchange(ref *q, jump, old);
                if (replaced != old) throw new InvalidOperationException("hook site changed while patching: " + Mem.Hex(at));
            });
        }

        private static void Protect(IntPtr at, int size, Action write)
        {
            if (!Native.VirtualProtect(at, (UIntPtr)size, Native.PAGE_EXECUTE_READWRITE, out uint old))
                throw new InvalidOperationException("VirtualProtect failed: " + Marshal.GetLastWin32Error());
            try { write(); }
            finally
            {
                Native.VirtualProtect(at, (UIntPtr)size, old, out _);
                Native.FlushInstructionCache(Native.GetCurrentProcess(), at, (UIntPtr)size);
            }
        }
    }
}
