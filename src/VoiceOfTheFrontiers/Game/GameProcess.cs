using System;
using System.Text;

namespace VoiceOfTheFrontiers.Game
{
    /// <summary>
    /// The attached game process: its handle, the exe's load base (the game has
    /// ASLR, so this is read live, never assumed), and typed reads across the
    /// process boundary. A failed read returns 0/null and never throws — reading
    /// another process cannot corrupt it, so there is no equivalent of the
    /// in-process access-violation guard the other mods needed.
    /// </summary>
    internal sealed class GameProcess
    {
        // The retail exe and the Steam "modversion" build both ship; accept either.
        private static readonly string[] ExeNames =
            { "StarTradersFrontiers.exe", "StarTradersFrontiersMods.exe" };

        public IntPtr Handle { get; private set; }
        public uint Pid { get; private set; }
        public uint Base { get; private set; }      // exe load base
        public uint Size { get; private set; }      // exe image size
        public string ExeName { get; private set; }

        private readonly byte[] _tmp = new byte[8];

        public bool Attached => Handle != IntPtr.Zero;

        /// <summary>Absolute address of a game RVA (RVA is relative to the exe's own image base).</summary>
        public uint Abs(uint rva) => Base + rva;

        // ---------------- cocos2d singletons ----------------
        // The static pointer variables that hold the director and the sprite frame
        // cache, found in the running image (they move with every game update).

        public GameImage Image { get; private set; }
        public Rtti Rtti { get; private set; }
        public uint DirectorVar { get; private set; }
        public uint FrameCacheVar { get; private set; }
        private int _lastResolve = int.MinValue / 2;

        /// <summary>Read the game's image and its class map. False if the image could not be read.</summary>
        public bool LoadImage()
        {
            Image = GameImage.Read(this);
            if (Image == null) return false;
            Rtti = Rtti.FromImage(Image);
            if (Rtti.VtableCount < 100) { Log.Error("RTTI: too few vtables found; is this Star Traders: Frontiers?"); return false; }
            ResolveStatics(force: true);
            return true;
        }

        /// <summary>Find the singleton statics if not found yet (they are set as the game starts). At most every 2 s.</summary>
        public void ResolveStatics(bool force = false)
        {
            if (Image == null || DirectorVar != 0 && FrameCacheVar != 0) return;
            int now = Environment.TickCount;
            if (!force && now - _lastResolve < 2000) return;
            _lastResolve = now;
            var sw = System.Diagnostics.Stopwatch.StartNew();
            var found = GameImage.FindStatics(this, Image, Rtti, "cocos2d::CCDirector", "cocos2d::CCSpriteFrameCache");
            if (DirectorVar == 0) DirectorVar = found["cocos2d::CCDirector"];
            if (FrameCacheVar == 0) FrameCacheVar = found["cocos2d::CCSpriteFrameCache"];
            Log.Info($"statics: director at RVA {(DirectorVar == 0 ? "?" : (DirectorVar - Base).ToString("X"))}, " +
                     $"sprite frame cache at RVA {(FrameCacheVar == 0 ? "?" : (FrameCacheVar - Base).ToString("X"))} ({sw.ElapsedMilliseconds} ms)");
        }

        /// <summary>Find and open the running game. Returns false if it is not running.</summary>
        public static GameProcess Find()
        {
            uint pid = 0;
            string name = null;
            IntPtr snap = Native.CreateToolhelp32Snapshot(Native.TH32CS_SNAPPROCESS, 0);
            if (snap == (IntPtr)(-1)) return null;
            try
            {
                var e = new Native.PROCESSENTRY32W { dwSize = (uint)System.Runtime.InteropServices.Marshal.SizeOf<Native.PROCESSENTRY32W>() };
                for (bool ok = Native.Process32FirstW(snap, ref e); ok; ok = Native.Process32NextW(snap, ref e))
                {
                    foreach (string want in ExeNames)
                        if (string.Equals(e.szExeFile, want, StringComparison.OrdinalIgnoreCase))
                        {
                            pid = e.th32ProcessID;
                            name = e.szExeFile;
                            break;
                        }
                    if (pid != 0) break;
                }
            }
            finally { Native.CloseHandle(snap); }
            if (pid == 0) return null;

            IntPtr h = Native.OpenProcess(Native.PROCESS_VM_READ | Native.PROCESS_QUERY_INFORMATION, false, pid);
            if (h == IntPtr.Zero)
                h = Native.OpenProcess(Native.PROCESS_VM_READ | Native.PROCESS_QUERY_LIMITED_INFORMATION, false, pid);
            if (h == IntPtr.Zero)
            {
                Log.Error($"OpenProcess failed for pid {pid} ({name}); err {System.Runtime.InteropServices.Marshal.GetLastWin32Error()}");
                return null;
            }

            var gp = new GameProcess { Handle = h, Pid = pid, ExeName = name };
            if (!gp.ResolveExeModule())
            {
                gp.Dispose();
                return null;
            }
            Log.Info($"Attached to {name} pid {pid}, base {gp.Base:X8}, size {gp.Size:X}");
            return gp;
        }

        /// <summary>Whether a DLL of this name is loaded in the game (NVDA's in-process helper, say).</summary>
        public bool HasModule(string name)
        {
            var modules = new IntPtr[1024];
            if (!Native.EnumProcessModulesEx(Handle, modules, modules.Length * IntPtr.Size, out int needed, Native.LIST_MODULES_ALL)) return false;
            int count = Math.Min(modules.Length, needed / IntPtr.Size);
            var sb = new StringBuilder(260);
            for (int i = 0; i < count; i++)
            {
                sb.Clear();
                Native.GetModuleBaseNameW(Handle, modules[i], sb, (uint)sb.Capacity);
                if (string.Equals(sb.ToString(), name, StringComparison.OrdinalIgnoreCase)) return true;
            }
            return false;
        }

        private bool ResolveExeModule()
        {
            var modules = new IntPtr[1024];
            if (!Native.EnumProcessModulesEx(Handle, modules, modules.Length * IntPtr.Size, out int needed, Native.LIST_MODULES_ALL))
            {
                Log.Error("EnumProcessModulesEx failed; err " + System.Runtime.InteropServices.Marshal.GetLastWin32Error());
                return false;
            }
            int count = Math.Min(modules.Length, needed / IntPtr.Size);
            var sb = new StringBuilder(260);
            for (int i = 0; i < count; i++)
            {
                sb.Clear();
                Native.GetModuleBaseNameW(Handle, modules[i], sb, (uint)sb.Capacity);
                string n = sb.ToString();
                foreach (string want in ExeNames)
                    if (string.Equals(n, want, StringComparison.OrdinalIgnoreCase))
                    {
                        if (Native.GetModuleInformation(Handle, modules[i], out var mi, System.Runtime.InteropServices.Marshal.SizeOf<Native.MODULEINFO>()))
                        {
                            Base = (uint)mi.lpBaseOfDll.ToInt64();
                            Size = mi.SizeOfImage;
                            return true;
                        }
                    }
            }
            Log.Error("Could not find the game exe module in the process module list");
            return false;
        }

        public void Dispose()
        {
            if (Handle != IntPtr.Zero) { Native.CloseHandle(Handle); Handle = IntPtr.Zero; }
        }

        // ---------------- reads ----------------

        /// <summary>Read <paramref name="len"/> bytes; returns bytes actually read (0 on failure).</summary>
        public int Read(uint addr, byte[] buffer, int len)
        {
            if (addr == 0 || Handle == IntPtr.Zero) return 0;
            return Native.ReadProcessMemory(Handle, (IntPtr)addr, buffer, len, out int read) ? read : 0;
        }

        public byte[] ReadBytes(uint addr, int len)
        {
            var b = new byte[len];
            return Read(addr, b, len) == len ? b : null;
        }

        public uint U32(uint addr) => Read(addr, _tmp, 4) == 4 ? BitConverter.ToUInt32(_tmp, 0) : 0;
        public int I32(uint addr) => (int)U32(addr);
        public ushort U16(uint addr) => Read(addr, _tmp, 2) == 2 ? BitConverter.ToUInt16(_tmp, 0) : (ushort)0;
        public short I16(uint addr) => (short)U16(addr);
        public byte U8(uint addr) => Read(addr, _tmp, 1) == 1 ? _tmp[0] : (byte)0;
        public float F32(uint addr) => Read(addr, _tmp, 4) == 4 ? BitConverter.ToSingle(_tmp, 0) : 0f;

        /// <summary>True if the 4 bytes at <paramref name="addr"/> can be read (pointer sanity).</summary>
        public bool CanRead(uint addr) => addr != 0 && Read(addr, _tmp, 4) == 4;

        /// <summary>A user-mode heap/image pointer, roughly (fast reject before an RPM).</summary>
        public static bool Plausible(uint p) => p >= 0x10000 && p < 0x7FFF0000;

        /// <summary>Read a NUL-terminated UTF-8 C string (cocos2d's text encoding).</summary>
        public string CStr(uint addr, int max = 4096)
        {
            if (!Plausible(addr)) return null;
            var b = ReadBytes(addr, max);
            if (b == null)
            {
                // The string may be shorter than a full page near the end of a region.
                for (int len = max / 2; len >= 16; len /= 2)
                    if ((b = ReadBytes(addr, len)) != null) break;
                if (b == null) return null;
            }
            int n = Array.IndexOf(b, (byte)0);
            if (n < 0) n = b.Length;
            return Encoding.UTF8.GetString(b, 0, n);
        }

        /// <summary>
        /// Read an MSVC (VS2012 / MSVCP110) std::string at <paramref name="addr"/>.
        /// Release layout: union{char _Buf[16]; char* _Ptr;} at +0, size_t _Size at
        /// +0x10, size_t _Res at +0x14 (verified against the game's getString:
        /// "cmp [str+0x14],0x10"). When _Res &lt; 16 the text is inline in _Buf,
        /// otherwise _Ptr points to it.
        /// </summary>
        public string StdString(uint addr)
        {
            if (!Plausible(addr)) return null;
            var head = ReadBytes(addr, 0x18);
            if (head == null) return null;
            uint size = BitConverter.ToUInt32(head, 0x10);
            uint res = BitConverter.ToUInt32(head, 0x14);
            if (size > 0x100000 || res < size) return null; // not a plausible string
            if (res < 16)
                return Encoding.UTF8.GetString(head, 0, (int)Math.Min(size, 15u));
            uint ptr = BitConverter.ToUInt32(head, 0);
            var raw = ReadBytes(ptr, (int)size);
            return raw == null ? null : Encoding.UTF8.GetString(raw, 0, raw.Length);
        }
    }
}
