using System;

namespace AccessDragonPass.Game
{
    /// <summary>
    /// Records the URL every time the game navigates its web view (the manual,
    /// myths and other HTML pages are shown in an embedded browser that the
    /// IwUI tree cannot see).
    ///
    /// The game calls s3eWebViewNavigate(view, url) through a small wrapper
    /// whose first 8 bytes are <c>push ebp; mov ebp,esp; call ext_init</c>.
    /// We replace them with a jump to a native stub that copies the URL into
    /// our buffer, replays those three instructions and jumps back.
    /// </summary>
    internal static class WebViewHook
    {
        private const uint RvaNavigateWrapper = 0x1DFF40;
        private const uint RvaExtInit = 0x1DFEA0;
        private static readonly byte[] Expected = { 0x55, 0x8B, 0xEC, 0xE8, 0x58, 0xFF, 0xFF, 0xFF };

        private const int BufSize = 2048;
        private static uint _page, _seq, _buf;
        private static uint _lastSeq;

        public static bool Installed { get; private set; }

        /// <summary>Install while the game thread is parked.</summary>
        public static unsafe bool Install()
        {
            if (Installed) return true;
            uint target = GameImage.Rva(RvaNavigateWrapper);
            for (int i = 0; i < Expected.Length; i++)
                if (*(byte*)(target + i) != Expected[i])
                {
                    Log.Warn("WebViewHook: unexpected bytes at navigate wrapper; not hooking");
                    return false;
                }

            _page = (uint)Native.VirtualAlloc(IntPtr.Zero, (UIntPtr)0x2000, Native.MEM_COMMIT | Native.MEM_RESERVE, Native.PAGE_EXECUTE_READWRITE);
            if (_page == 0) return false;
            _seq = _page + 0x100;
            _buf = _page + 0x800;
            *(uint*)_seq = 0;
            *(byte*)_buf = 0;

            var e = new X86Code(_page);
            e.B(0x60);                          // pushad
            e.B(0x9C);                          // pushfd
            e.B(0xFC);                          // cld
            e.B(0x8B, 0x74, 0x24, 0x2C);        // mov esi, [esp+0x2C]   (url: 2nd argument)
            e.B(0xBF); e.D(_buf);               // mov edi, buf
            e.B(0xB9); e.D(BufSize - 1);        // mov ecx, BufSize-1
            e.B(0x85, 0xF6);                    // test esi, esi
            int toTerm = e.Jz8();
            int loop = e.Pos;
            e.B(0xAC);                          // lodsb
            e.B(0xAA);                          // stosb
            e.B(0x84, 0xC0);                    // test al, al
            int toDone = e.Jz8();
            e.B(0x49);                          // dec ecx
            e.B(0x75, (byte)(loop - (e.Pos + 2)));  // jnz loop
            e.Patch8(toTerm);
            e.B(0xC6, 0x07, 0x00);              // mov byte [edi], 0
            e.Patch8(toDone);
            e.B(0xF0, 0xFF, 0x05); e.D(_seq);   // lock inc dword [seq]
            e.B(0x9D);                          // popfd
            e.B(0x61);                          // popad
            e.B(0x55);                          // push ebp        (replayed)
            e.B(0x8B, 0xEC);                    // mov ebp, esp    (replayed)
            e.CallAbs(GameImage.Rva(RvaExtInit)); // call ext_init (replayed)
            e.JmpAbs(target + 8);               // back into the wrapper

            Native.VirtualProtect((IntPtr)target, (UIntPtr)8, Native.PAGE_EXECUTE_READWRITE, out uint old);
            var p = new X86Code(target);
            p.JmpAbs(_page);
            p.B(0x90, 0x90, 0x90);
            Native.VirtualProtect((IntPtr)target, (UIntPtr)8, old, out _);
            Native.FlushInstructionCache(Native.GetCurrentProcess(), (IntPtr)target, (UIntPtr)8);
            Installed = true;
            Log.Info($"WebViewHook: installed at {target:X8}");
            return true;
        }

        /// <summary>The URL of the latest navigation if it happened since the last call, else null.</summary>
        public static unsafe string TakeNewUrl()
        {
            if (!Installed) return null;
            uint seq = *(uint*)_seq;
            if (seq == _lastSeq) return null;
            _lastSeq = seq;
            return Mem.Utf8(_buf, BufSize);
        }

        /// <summary>The URL of the latest navigation, whether or not it was already taken.</summary>
        public static string LastUrl => Installed ? Mem.Utf8(_buf, BufSize) : null;
    }

    /// <summary>Byte emitter with relative jump helpers, for hand-written stubs.</summary>
    internal unsafe sealed class X86Code
    {
        private readonly uint _base;
        public int Pos { get; private set; }

        public X86Code(uint at) { _base = at; }

        private uint Here => _base + (uint)Pos;

        public void B(params byte[] bytes) { foreach (byte b in bytes) *(byte*)(_base + Pos++) = b; }
        public void D(uint v) { *(uint*)(_base + (uint)Pos) = v; Pos += 4; }

        public void CallAbs(uint to) { B(0xE8); D(to - (Here + 4)); }
        public void JmpAbs(uint to) { B(0xE9); D(to - (Here + 4)); }

        /// <summary><c>jz rel8</c> with the offset patched later.</summary>
        public int Jz8() => Jcc8(0x74);

        /// <summary>A short conditional jump (opcode 0x70..0x7F) with the offset patched later.</summary>
        public int Jcc8(byte opcode) { B(opcode, 0x00); return Pos; }
        public void Patch8(int after) { *(byte*)(_base + (uint)after - 1) = (byte)(Pos - after); }
    }
}
