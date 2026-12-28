using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

// Usage: LoaderTest.exe <folder with WINMM.dll and FtlAccessPlus\> <FtlAccess.dll copy> <Targets.g.cs>
internal static unsafe class Program
{
    [DllImport("kernel32", CharSet = CharSet.Unicode, SetLastError = true)] static extern IntPtr LoadLibraryW(string path);
    [DllImport("kernel32", CharSet = CharSet.Unicode, SetLastError = true)] static extern IntPtr LoadLibraryExW(string path, IntPtr file, uint flags);
    [DllImport("kernel32", CharSet = CharSet.Ansi)] static extern IntPtr GetProcAddress(IntPtr module, string name);
    [DllImport("kernel32", CharSet = CharSet.Unicode)] static extern bool GetModuleHandleExW(uint flags, IntPtr address, out IntPtr module);
    [DllImport("kernel32", CharSet = CharSet.Unicode)] static extern uint GetModuleFileNameW(IntPtr module, StringBuilder sb, uint size);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate uint TimeGetTime();

    static int _failures;

    static void Check(bool ok, string what)
    {
        Console.WriteLine((ok ? "PASS " : "FAIL ") + what);
        if (!ok) _failures++;
    }

    static string ModuleOf(IntPtr address)
    {
        if (!GetModuleHandleExW(0x4 | 0x2, address, out IntPtr m)) return null;   // FROM_ADDRESS | UNCHANGED_REFCOUNT
        var sb = new StringBuilder(1024);
        GetModuleFileNameW(m, sb, 1024);
        return sb.ToString();
    }

    // A 32-bit process gets SysWOW64\winmm.dll, but the loader keeps the System32 name it was asked for.
    static bool IsSystemWinmm(string path) =>
        path != null && (path.EndsWith(@"\System32\winmm.dll", StringComparison.OrdinalIgnoreCase) ||
                         path.EndsWith(@"\SysWOW64\winmm.dll", StringComparison.OrdinalIgnoreCase));

    static string WaitFor(string file, string text, int ms)
    {
        for (int t = 0; t < ms; t += 100)
        {
            try
            {
                if (File.Exists(file))
                {
                    string s;
                    using (var f = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                    using (var r = new StreamReader(f)) s = r.ReadToEnd();
                    if (s.Contains(text)) return s;
                }
            }
            catch (IOException) { }
            Thread.Sleep(100);
        }
        return File.Exists(file) ? File.ReadAllText(file) : "";
    }

    static int Main(string[] args)
    {
        string dir = Path.GetFullPath(args[0]);
        string ftlAccess = Path.GetFullPath(args[1]);
        string targets = File.ReadAllText(args[2]);
        string log = Path.Combine(dir, "FtlAccessPlus", "FtlAccessPlus.log");
        if (File.Exists(log)) File.Delete(log);

        // 1. The proxy loads and forwards to the real winmm.
        IntPtr proxy = LoadLibraryW(Path.Combine(dir, "WINMM.dll"));
        Check(proxy != IntPtr.Zero, "WINMM.dll proxy loads");
        if (proxy == IntPtr.Zero) return 1;
        IntPtr tgt = GetProcAddress(proxy, "timeGetTime");
        string owner = ModuleOf(tgt) ?? "";
        Check(tgt != IntPtr.Zero && IsSystemWinmm(owner), "timeGetTime forwards to the system winmm (" + owner + ")");
        uint now = ((TimeGetTime)Marshal.GetDelegateForFunctionPointer(tgt, typeof(TimeGetTime)))();
        Check(now != 0, "forwarded timeGetTime runs (" + now + ")");
        IntPtr ps = GetProcAddress(proxy, "PlaySoundW");
        Check(ps != IntPtr.Zero && IsSystemWinmm(ModuleOf(ps)), "PlaySoundW forwards too");

        // 2. Its thread boots the add-on.
        string s = WaitFor(log, "starting", 15000);
        Check(s.Contains("starting"), "FtlAccess Plus starts from the proxy's thread");

        // 3. A copy of FtlAccess.dll, mapped (relocated) but not run: the add-on finds it and patches.
        IntPtr ftl = LoadLibraryExW(ftlAccess, IntPtr.Zero, 0x1);   // DONT_RESOLVE_DLL_REFERENCES
        Check(ftl != IntPtr.Zero, "FtlAccess.dll copy mapped at 0x" + ftl.ToInt32().ToString("X8"));
        s = WaitFor(log, "ready", 20000);
        Console.WriteLine("---- FtlAccessPlus.log ----");
        Console.Write(s);
        Console.WriteLine("---------------------------");
        Check(s.Contains("ready"), "add-on reports ready");
        Check(!s.Contains("ERROR") && !s.Contains("WARN"), "no errors or warnings in its log");

        foreach (Match m in Regex.Matches(targets, @"HookSite\(""(\w+)"", 0x([0-9A-F]+)"))
        {
            string name = m.Groups[1].Value;
            if (name == "HudAfterLoop") continue;   // test mode only
            byte* p = (byte*)(ftl + Convert.ToInt32(m.Groups[2].Value, 16));
            IntPtr dest = (IntPtr)((int)p + 5 + *(int*)(p + 1));
            string where = ModuleOf(dest);
            Check(p[0] == 0xE9 && where == null, name + " now jumps to a managed thunk (" + (where ?? "outside modules") + ")");
        }
        // 1.0.1 dropped the reachable-beacon rewrite: StarMapHandler::MoveImportant's
        // test must be as FtlAccess ships it.
        byte[] moveImportant = { 0x80, 0x7C, 0x30, 0xFF, 0x00, 0x75, 0x12, 0x80, 0x7C, 0x30, 0xFE, 0x00,
                                 0x75, 0x0B, 0x80, 0x3C, 0x30, 0x00, 0x74, 0xCA, 0x0F, 0x1F, 0x44, 0x00, 0x00 };
        byte* q = (byte*)(ftl + 0x090357);
        Check(moveImportant.Select((b, i) => q[i] == b).All(x => x), "MoveImportant is left as FtlAccess ships it");

        // 4. The letter matcher, through reflection on the loaded add-on.
        var asm = AppDomain.CurrentDomain.GetAssemblies().FirstOrDefault(a => a.GetName().Name == "FtlAccessPlus");
        var starts = asm?.GetType("FtlAccessPlus.LetterNav").GetMethod("StartsWith", BindingFlags.Static | BindingFlags.NonPublic);
        Func<string, char, bool> sw = (t, c) => (bool)starts.Invoke(null, new object[] { t, c });
        Check(starts != null, "LetterNav.StartsWith found");
        if (starts != null)
        {
            Check(sw("Continue, 1 of 5", 'c'), "\"Continue, 1 of 5\" starts with c");
            Check(!sw("Continue, 1 of 5", 'o'), "... and not with o");
            Check(sw("2. Accept the offer", 'a'), "\"2. Accept the offer\" starts with a");
            Check(sw("  Épée", 'e'), "\"Épée\" starts with e");
            Check(!sw("123", 'a'), "\"123\" starts with no letter");
        }

        Console.WriteLine(_failures == 0 ? "ALL PASSED" : _failures + " FAILED");
        return _failures == 0 ? 0 : 1;
    }
}
