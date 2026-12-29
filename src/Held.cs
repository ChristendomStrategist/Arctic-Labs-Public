using System;
using System.Runtime.InteropServices;
using UnityEngine;

namespace TypeToContinueAccess
{
    /// <summary>
    /// A held key repeats about thirty times a second and NVDA stops talking at every repeat. The
    /// helper (HeldKeys) and the NVDA add-on (nvda-addon\) each end that. With neither, a line said while a walking key is down
    /// cannot be heard, so it is said again as soon as the key is let go.
    /// </summary>
    internal static class Held
    {
        [DllImport("kernel32", CharSet = CharSet.Unicode, SetLastError = true)] private static extern IntPtr OpenMutexW(uint access, bool inherit, string name);
        [DllImport("kernel32")] private static extern bool CloseHandle(IntPtr h);

        private static readonly KeyCode[] Walking = { KeyCode.W, KeyCode.A, KeyCode.S, KeyCode.D, KeyCode.UpArrow, KeyCode.DownArrow, KeyCode.LeftArrow, KeyCode.RightArrow };
        private static string again;

        /// <summary>The add-on keeps a named mark open for as long as it runs; one this program may not open is there all the same.</summary>
        public static bool AddOn
        {
            get
            {
                IntPtr h = OpenMutexW(0x00100000, false, "TypeToContinueAccess.NVDA");
                if (h == IntPtr.Zero) return Marshal.GetLastWin32Error() == 5;
                CloseHandle(h);
                return true;
            }
        }

        public static bool Down() { foreach (var k in Walking) if (Input.GetKey(k)) return true; return false; }

        /// <summary>Says a line that must not be missed.</summary>
        public static void Say(string text)
        {
            Speech.Say(text);
            again = Down() && !HeldKeys.Working && !AddOn ? text : null;
        }

        /// <summary>A line that follows one that must not be missed.</summary>
        public static void Queue(string text)
        {
            Speech.Queue(text);
            if (again != null) again += ". " + text;
        }

        /// <summary>The player has gone on: the line is old.</summary>
        public static void Forget() { again = null; }

        public static void Tick()
        {
            if (again == null || Down()) return;
            string s = again;
            again = null;
            Speech.Say(s);
        }
    }
}
