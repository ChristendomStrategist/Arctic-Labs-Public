using System;
using System.Runtime.InteropServices;
using System.Text;

namespace FtlAccessPlus
{
    /// <summary>
    /// Memory inside the game process. FtlAccess.dll is built with clang and
    /// libstdc++, so its std::string and std::wstring are 24 bytes:
    /// { T* data; size_t length; union { T local[16 / sizeof(T)]; size_t capacity; } }.
    /// </summary>
    internal static unsafe class Mem
    {
        /// <summary>Load address of FtlAccess.dll.</summary>
        public static IntPtr Base;

        public static IntPtr At(int rva) => Base + rva;

        public static int I32(IntPtr p) => *(int*)p;
        public static byte U8(IntPtr p) => *(byte*)p;
        public static void W32(IntPtr p, int v) => *(int*)p = v;
        public static void W8(IntPtr p, byte v) => *(byte*)p = v;
        public static IntPtr Ptr(IntPtr p) => *(IntPtr*)p;

        public static string ReadWString(IntPtr ws)
        {
            if (ws == IntPtr.Zero) return "";
            IntPtr data = *(IntPtr*)ws;
            int len = *(int*)(ws + 4);
            if (data == IntPtr.Zero || len <= 0) return "";
            if (len > 1 << 20) return "";
            return new string((char*)data, 0, len);
        }

        public static bool SameBytes(IntPtr at, byte[] expected)
        {
            byte* p = (byte*)at;
            for (int i = 0; i < expected.Length; i++)
                if (p[i] != expected[i]) return false;
            return true;
        }

        public static string Hex(IntPtr p) => "0x" + p.ToInt32().ToString("X8");

        public static string Bytes(IntPtr at, int n)
        {
            var sb = new StringBuilder();
            byte* p = (byte*)at;
            for (int i = 0; i < n; i++) sb.Append(p[i].ToString("X2")).Append(i + 1 < n ? " " : "");
            return sb.ToString();
        }
    }

    /// <summary>A libstdc++ std::string in unmanaged memory, for const&amp; arguments.</summary>
    internal sealed unsafe class NativeString : IDisposable
    {
        public IntPtr Ptr { get; private set; }
        private IntPtr _heap;

        public NativeString(string value)
        {
            byte[] bytes = Encoding.UTF8.GetBytes(value);
            Ptr = Marshal.AllocHGlobal(24);
            byte* obj = (byte*)Ptr;
            for (int i = 0; i < 24; i++) obj[i] = 0;
            byte* data;
            if (bytes.Length <= 15)
            {
                data = obj + 8;
            }
            else
            {
                _heap = Marshal.AllocHGlobal(bytes.Length + 1);
                data = (byte*)_heap;
                *(int*)(obj + 8) = bytes.Length;   // capacity
            }
            for (int i = 0; i < bytes.Length; i++) data[i] = bytes[i];
            data[bytes.Length] = 0;
            *(IntPtr*)obj = (IntPtr)data;
            *(int*)(obj + 4) = bytes.Length;
        }

        public void Dispose()
        {
            if (_heap != IntPtr.Zero) { Marshal.FreeHGlobal(_heap); _heap = IntPtr.Zero; }
            if (Ptr != IntPtr.Zero) { Marshal.FreeHGlobal(Ptr); Ptr = IntPtr.Zero; }
        }
    }

    /// <summary>A libstdc++ std::wstring (UTF-16 on Windows) in unmanaged memory.</summary>
    internal sealed unsafe class NativeWString : IDisposable
    {
        public IntPtr Ptr { get; private set; }
        private IntPtr _heap;

        public NativeWString(string value)
        {
            value = value ?? "";
            Ptr = Marshal.AllocHGlobal(24);
            byte* obj = (byte*)Ptr;
            for (int i = 0; i < 24; i++) obj[i] = 0;
            char* data;
            if (value.Length <= 7)
            {
                data = (char*)(obj + 8);
            }
            else
            {
                _heap = Marshal.AllocHGlobal((value.Length + 1) * 2);
                data = (char*)_heap;
                *(int*)(obj + 8) = value.Length;   // capacity
            }
            for (int i = 0; i < value.Length; i++) data[i] = value[i];
            data[value.Length] = '\0';
            *(IntPtr*)obj = (IntPtr)data;
            *(int*)(obj + 4) = value.Length;
        }

        public void Dispose()
        {
            if (_heap != IntPtr.Zero) { Marshal.FreeHGlobal(_heap); _heap = IntPtr.Zero; }
            if (Ptr != IntPtr.Zero) { Marshal.FreeHGlobal(Ptr); Ptr = IntPtr.Zero; }
        }
    }
}
