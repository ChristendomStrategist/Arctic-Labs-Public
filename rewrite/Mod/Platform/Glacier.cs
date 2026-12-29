using System;
using System.IO;
using System.Runtime.InteropServices;

namespace HearthstoneAccess.Platform
{
    // Glacier, Arctic Labs' launcher, can install and update the mod in place of the app. When it installed the mod there's a
    // note, Accessibility/glacier.txt (Glacier's installer writes it). "Check for a newer version" in the mod options then
    // opens Glacier, through its glacier://hsaccess/update link; without the note it opens the app, as always. On Windows,
    // Glacier needs no administrator prompt to open.
    internal static class Glacier
    {
        private const int KeyRead = 0x20019;

        private static readonly IntPtr ClassesRoot = new IntPtr(unchecked((int)0x80000000));

        internal static bool InstalledIt
        {
            get
            {
                try
                {
                    return File.Exists(Paths.Setting("glacier.txt"));
                }
                catch (Exception)
                {
                    return false;
                }
            }
        }

        // Opens glacier://hsaccess/<page>, such as "update". False when Glacier isn't installed (no handler for glacier links:
        // Windows would otherwise offer to look for an app in the Microsoft Store, over the game) or didn't open.
        internal static bool Open(string page)
        {
            if (!OS.IsWindows)
            {
                return OpenOnMac(page);
            }
            if (!Registered())
            {
                ModLog.Error("Glacier isn't installed: nothing opens glacier:// links");
                return false;
            }
            try
            {
                long result = ShellExecuteW(IntPtr.Zero, "open", "glacier://hsaccess/" + page, null, null, 1).ToInt64();
                if (result > 32)
                {
                    return true;
                }
                ModLog.Error($"couldn't open Glacier: ShellExecute returned {result}");
            }
            catch (Exception ex)
            {
                ModLog.Error("couldn't open Glacier: " + ex);
            }
            return false;
        }

        // The Mac opens a glacier:// link with the Glacier in either Applications folder. Checked first, because open doesn't
        // say afterwards that nothing could.
        private static bool OpenOnMac(string page)
        {
            string home = Environment.GetEnvironmentVariable("HOME") ?? "";
            if (!Directory.Exists("/Applications/Glacier.app") && !(home.Length > 0 && Directory.Exists(Path.Combine(home, "Applications/Glacier.app"))))
            {
                ModLog.Error("Glacier isn't installed: it isn't in an Applications folder");
                return false;
            }
            return MacSpeech.Spawn("/usr/bin/open", "glacier://hsaccess/" + page);
        }

        // Glacier registers glacier:// for the user who installed it (HKEY_CURRENT_USER\Software\Classes, which
        // HKEY_CLASSES_ROOT includes)
        private static bool Registered()
        {
            try
            {
                if (RegOpenKeyExW(ClassesRoot, "glacier\\shell\\open\\command", 0, KeyRead, out var key) != 0)
                {
                    return false;
                }
                RegCloseKey(key);
                return true;
            }
            catch (Exception ex)
            {
                ModLog.Error("couldn't check for Glacier: " + ex);
                return false;
            }
        }

        [DllImport("advapi32.dll", CharSet = CharSet.Unicode)]
        private static extern int RegOpenKeyExW(IntPtr key, string subKey, int options, int access, out IntPtr result);

        [DllImport("advapi32.dll")]
        private static extern int RegCloseKey(IntPtr key);

        [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr ShellExecuteW(IntPtr window, string verb, string file, string parameters, string directory, int show);
    }
}
