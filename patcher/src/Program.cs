using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace BuckshotAccessPatcher;

static class Program
{
    [DllImport("kernel32.dll")]
    private static extern bool AttachConsole(int dwProcessId);
    private const int ATTACH_PARENT_PROCESS = -1;

    // Crash log written next to the exe (and to the Desktop / TEMP as fallbacks) so
    // a tester can send us the exact reason instead of just "it crashed".
    private static void LogCrash(Exception ex)
    {
        string body = "Buckshot Accessibility Patcher crash\r\n" +
                      DateTime.Now + "\r\n\r\n" + ex + "\r\n";
        foreach (var dir in new[]
        {
            AppDomain.CurrentDomain.BaseDirectory,
            Environment.GetFolderPath(Environment.SpecialFolder.Desktop),
            Path.GetTempPath(),
        })
        {
            try
            {
                File.WriteAllText(Path.Combine(dir, "BuckshotPatcher_crash.txt"), body);
                break;
            }
            catch { }
        }
        try
        {
            MessageBox.Show("The patcher hit an error and has to close. A file named " +
                "'BuckshotPatcher_crash.txt' was saved next to the patcher (and on your Desktop) — " +
                "please send it to the developer.\r\n\r\nError: " + ex.Message,
                "Patcher error", MessageBoxButtons.OK, MessageBoxIcon.None);
        }
        catch { }
    }

    [STAThread]
    static void Main(string[] args)
    {
        // Hidden command-line mode for testing the full patch flow without the GUI:
        //   BuckshotAccessPatcher.exe --patch "C:\path\to\Buckshot Roulette_windows"
        if (args.Length >= 2 && (args[0] == "--patch" || args[0] == "--unmodify"))
        {
            AttachConsole(ATTACH_PARENT_PROCESS);
            try
            {
                if (args[0] == "--patch")
                    MainForm.PatchCore(args[1], s => Console.WriteLine("[status] " + s));
                else
                    MainForm.UnmodCore(args[1]);
                Console.WriteLine(args[0] == "--patch" ? "PATCH OK" : "UNMOD OK");
                Environment.Exit(0);
            }
            catch (Exception ex)
            {
                Console.WriteLine("FAILED: " + ex);
                Environment.Exit(1);
            }
        }

        AppDomain.CurrentDomain.UnhandledException += (_, e) =>
        {
            if (e.ExceptionObject is Exception ex) LogCrash(ex);
        };
        Application.ThreadException += (_, e) => LogCrash(e.Exception);
        Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);

        try
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new MainForm());
        }
        catch (Exception ex)
        {
            LogCrash(ex);
        }
    }
}
