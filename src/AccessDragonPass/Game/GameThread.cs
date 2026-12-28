using System;
using System.Runtime.InteropServices;
using System.Threading;

namespace AccessDragonPass.Game
{
    /// <summary>
    /// Runs mod code while the game thread is stopped at a safe point, and
    /// makes the game thread itself call game functions at that point.
    ///
    /// The game (the s86) calls every Marmalade API through a 16-byte import
    /// entry whose function pointer sits at +8; its stub is just
    /// <c>jmp [entry+8]</c>. We point s3eDeviceYield (called once per frame,
    /// between updates) at a small native stub. When the mod asks for a sync,
    /// the stub signals "parked" and waits for "resume", so the mod reads a
    /// consistent UI tree while the game sits between frames. If the mod left
    /// a call request while the game was parked, the stub makes that call on
    /// the game thread before carrying on, exactly as the game's own code would.
    ///
    /// The stub is native on purpose: the game runs on a Marmalade fiber with a
    /// 128 KB stack, and no managed code may run there.
    /// </summary>
    internal static class GameThread
    {
        // Shared data block layout (offsets from _data).
        private const int D_Counter = 0, D_State = 4, D_Parked = 8, D_Resume = 12, D_SetEvent = 16, D_Wait = 20;
        private const int D_OrigBase = 24;                  // two original function pointers
        private const int D_CallFn = 32, D_CallThis = 36, D_CallNargs = 40, D_CallArgs = 44, D_CallResult = 60;
        private const int MaxArgs = 4;

        private const int StateIdle = 0, StateRequested = 1, StateParked = 2;

        private static IntPtr _page;
        private static uint _data;
        private static IntPtr _evParked, _evResume;
        private static readonly object SyncGate = new object();

        public static bool Installed { get; private set; }

        /// <summary>Number of hooked yields so far (a frame counter).</summary>
        public static unsafe uint Frames => _data == 0 ? 0 : *(uint*)(_data + D_Counter);

        public static unsafe bool Install()
        {
            if (Installed) return true;
            _page = Native.VirtualAlloc(IntPtr.Zero, (UIntPtr)0x1000, Native.MEM_COMMIT | Native.MEM_RESERVE, Native.PAGE_EXECUTE_READWRITE);
            if (_page == IntPtr.Zero) { Log.Error("GameThread: VirtualAlloc failed"); return false; }
            _data = (uint)_page + 0x800;

            _evParked = Native.CreateEventW(IntPtr.Zero, false, false, IntPtr.Zero);
            _evResume = Native.CreateEventW(IntPtr.Zero, false, false, IntPtr.Zero);
            IntPtr k32 = Native.GetModuleHandleW("kernel32.dll");

            *(uint*)(_data + D_Counter) = 0;
            *(uint*)(_data + D_State) = StateIdle;
            *(uint*)(_data + D_Parked) = (uint)_evParked;
            *(uint*)(_data + D_Resume) = (uint)_evResume;
            *(uint*)(_data + D_SetEvent) = (uint)Native.GetProcAddress(k32, "SetEvent");
            *(uint*)(_data + D_Wait) = (uint)Native.GetProcAddress(k32, "WaitForSingleObject");
            *(uint*)(_data + D_CallFn) = 0;

            uint[] entries = { GameOffsets.S3e_DeviceYield, GameOffsets.S3e_DeviceYieldUntilEvent };
            for (int i = 0; i < entries.Length; i++)
            {
                uint slot = GameImage.Rva(entries[i]) + 8;
                uint orig = *(uint*)slot;
                if (orig == 0) { Log.Error($"GameThread: import slot {entries[i]:X} is empty"); return false; }
                uint origCell = _data + (uint)(D_OrigBase + 4 * i);
                *(uint*)origCell = orig;

                uint stub = (uint)_page + (uint)(0x100 * i);
                int len = WriteStub(stub, origCell);
                if (len > 0x100) throw new InvalidOperationException("stub too long");
                Native.FlushInstructionCache(Native.GetCurrentProcess(), (IntPtr)stub, (UIntPtr)0x100);

                // The import table lives in the s86's writable .data section.
                Native.VirtualProtect((IntPtr)slot, (UIntPtr)4, Native.PAGE_READWRITE, out uint old);
                Interlocked.Exchange(ref *(int*)slot, (int)stub);
                Native.VirtualProtect((IntPtr)slot, (UIntPtr)4, old, out _);
                Log.Info($"GameThread: hooked import {entries[i]:X} ({orig:X8} -> stub {stub:X8}, {len} bytes)");
            }
            Installed = true;
            return true;
        }

        private static int WriteStub(uint at, uint origCell)
        {
            var e = new X86Code(at);
            e.B(0xF0, 0xFF, 0x05); e.D(_data + D_Counter);          // lock inc [counter]
            e.B(0x60);                                               // pushad
            e.B(0x9C);                                               // pushfd
            e.B(0xB8); e.D(StateRequested);                          // mov eax, Requested
            e.B(0xB9); e.D(StateParked);                             // mov ecx, Parked
            e.B(0xF0, 0x0F, 0xB1, 0x0D); e.D(_data + D_State);       // lock cmpxchg [state], ecx
            int toSkip1 = e.Jcc8(0x75);                              // jne skip: nobody asked
            e.B(0xFF, 0x35); e.D(_data + D_Parked);                  // push [parked]
            e.B(0xFF, 0x15); e.D(_data + D_SetEvent);                // call SetEvent
            e.B(0x68); e.D(3000);                                    // push 3000: never hang the game forever
            e.B(0xFF, 0x35); e.D(_data + D_Resume);                  // push [resume]
            e.B(0xFF, 0x15); e.D(_data + D_Wait);                    // call WaitForSingleObject

            // A call the mod queued while we were parked.
            e.B(0xA1); e.D(_data + D_CallFn);                        // mov eax, [callFn]
            e.B(0x85, 0xC0);                                         // test eax, eax
            int toSkip2 = e.Jcc8(0x74);                              // jz skip
            e.B(0x8B, 0xDC);                                         // mov ebx, esp  (restored after, whatever the convention)
            e.B(0x8B, 0x15); e.D(_data + D_CallNargs);               // mov edx, [nargs]
            for (int i = MaxArgs; i >= 1; i--)
            {
                e.B(0x83, 0xFA, (byte)i);                            // cmp edx, i
                e.B(0x72, 0x06);                                     // jb +6
                e.B(0xFF, 0x35); e.D(_data + (uint)(D_CallArgs + 4 * (i - 1))); // push [arg i-1]
            }
            e.B(0x8B, 0x0D); e.D(_data + D_CallThis);                // mov ecx, [this]
            e.B(0xFF, 0xD0);                                         // call eax
            e.B(0x8B, 0xE3);                                         // mov esp, ebx
            e.B(0xA3); e.D(_data + D_CallResult);                    // mov [result], eax
            e.B(0xC7, 0x05); e.D(_data + D_CallFn); e.D(0);          // mov dword [callFn], 0

            e.Patch8(toSkip1);
            e.Patch8(toSkip2);
            e.B(0x9D);                                               // popfd
            e.B(0x61);                                               // popad
            e.B(0xFF, 0x25); e.D(origCell);                          // jmp [orig]
            return e.Pos;
        }

        /// <summary>
        /// Park the game thread at its next frame boundary and run
        /// <paramref name="action"/>. Returns false if the game did not reach a
        /// yield within <paramref name="timeoutMs"/> (loading, or minimised).
        /// </summary>
        public static unsafe bool RunParked(Action action, int timeoutMs = 400)
        {
            if (!Installed) return false;
            lock (SyncGate)
            {
                int* state = (int*)(_data + D_State);
                // A resume left signalled by a timed-out wait would let the next park fall straight through.
                ResetEvent(_evParked);
                ResetEvent(_evResume);
                Interlocked.Exchange(ref *state, StateRequested);
                uint r = Native.WaitForSingleObject(_evParked, (uint)timeoutMs);
                if (r != 0)
                {
                    // Withdraw the request. If the game took it in the meantime, it is parking now.
                    if (Interlocked.CompareExchange(ref *state, StateIdle, StateRequested) == StateRequested)
                        return false;
                    Native.WaitForSingleObject(_evParked, 1000);
                }
                try
                {
                    action();
                }
                finally
                {
                    Interlocked.Exchange(ref *state, StateIdle);
                    Native.SetEvent(_evResume);
                }
                return true;
            }
        }

        /// <summary>
        /// Have the game thread call <c>fn(this, args...)</c> (thiscall, or
        /// cdecl/stdcall with <paramref name="thisPtr"/> ignored) at its next
        /// frame boundary. Blocks until the call has run and returns its result,
        /// or null if the game did not reach a frame boundary in time.
        /// </summary>
        public static unsafe uint? Call(uint fn, uint thisPtr, params uint[] args)
        {
            if (args.Length > MaxArgs) throw new ArgumentException("too many arguments");
            bool queued = RunParked(() =>
            {
                *(uint*)(_data + D_CallThis) = thisPtr;
                *(uint*)(_data + D_CallNargs) = (uint)args.Length;
                for (int i = 0; i < args.Length; i++) *(uint*)(_data + (uint)(D_CallArgs + 4 * i)) = args[i];
                *(uint*)(_data + D_CallResult) = 0;
                *(uint*)(_data + D_CallFn) = fn;       // last: the stub keys off this
            });
            if (!queued) return null;
            // The game thread makes the call as it leaves the park; the next park comes after it.
            uint? result = null;
            if (!RunParked(() => { if (*(uint*)(_data + D_CallFn) == 0) result = *(uint*)(_data + D_CallResult); }, 1000))
                return null;
            return result;
        }

        [DllImport("kernel32.dll")]
        private static extern bool ResetEvent(IntPtr handle);
    }
}
