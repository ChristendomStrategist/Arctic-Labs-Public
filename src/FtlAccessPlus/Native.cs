using System;
using System.Runtime.InteropServices;
using System.Text;

namespace FtlAccessPlus
{
    internal static class Native
    {
        public const uint MEM_COMMIT = 0x1000;
        public const uint MEM_RESERVE = 0x2000;
        public const uint PAGE_EXECUTE_READWRITE = 0x40;

        public const int VK_SHIFT = 0x10;
        public const int VK_CONTROL = 0x11;
        public const int VK_MENU = 0x12;
        public const int VK_LWIN = 0x5B;
        public const int VK_RWIN = 0x5C;

        [DllImport("kernel32", SetLastError = true)]
        public static extern IntPtr VirtualAlloc(IntPtr address, UIntPtr size, uint allocationType, uint protect);

        [DllImport("kernel32", SetLastError = true)]
        public static extern bool VirtualProtect(IntPtr address, UIntPtr size, uint newProtect, out uint oldProtect);

        [DllImport("kernel32")]
        public static extern IntPtr GetCurrentProcess();

        [DllImport("kernel32")]
        public static extern bool FlushInstructionCache(IntPtr process, IntPtr address, UIntPtr size);

        [DllImport("kernel32", CharSet = CharSet.Unicode)]
        public static extern IntPtr GetModuleHandleW(string name);

        [DllImport("kernel32", CharSet = CharSet.Unicode)]
        public static extern uint GetModuleFileNameW(IntPtr module, StringBuilder buffer, uint size);

        [DllImport("kernel32")]
        public static extern uint GetCurrentThreadId();

        [DllImport("user32")]
        public static extern short GetAsyncKeyState(int vk);

        public static bool KeyDown(int vk) => (GetAsyncKeyState(vk) & 0x8000) != 0;

        public static string ModulePath(IntPtr module)
        {
            var sb = new StringBuilder(1024);
            uint n = GetModuleFileNameW(module, sb, (uint)sb.Capacity);
            return n == 0 ? null : sb.ToString(0, (int)n);
        }
    }
}
