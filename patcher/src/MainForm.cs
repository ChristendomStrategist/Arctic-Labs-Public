using System;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Forms;

namespace BuckshotAccessPatcher;

// Accessible, SELF-CONTAINED installer for the Buckshot Roulette accessibility mod.
//
// It rebuilds the player's OWN game executable: backs up their unmodified exe, uses
// the bundled GodotPCKExplorer to swap the mod's ~30 changed scripts into the game's
// PCK and re-embed it, then drops the screen-reader libraries next to the game. The
// "Unmodify" button restores the backup. All heavy work runs on a BACKGROUND thread
// so the window never freezes, with status announced through UI Automation for NVDA.
public class MainForm : Form
{
    [DllImport("user32.dll")]
    private static extern void NotifyWinEvent(uint eventType, IntPtr hwnd, int idObject, int idChild);
    private const uint EVENT_OBJECT_NAMECHANGE = 0x800C;
    private const int OBJID_CLIENT = -4;

    private TextBox folderBox = null!;
    private Button patchBtn = null!;
    private Button unmodBtn = null!;
    private Label status = null!;

    private const string GameExe = "Buckshot Roulette.exe";
    private const string BackupName = "Buckshot Roulette.vanilla.bak";
    private const string PckVersion = "2.4.1.1";

    private static readonly string[] ModFiles =
        { "Tolk.dll", "nvdaControllerClient64.dll", "SAAPI64.dll",
          "prism_gdextension.dll", "prism.gdextension", "override.cfg" };
    private static readonly string[] RemoveOnUnmod =
        { "Tolk.dll", "nvdaControllerClient64.dll", "SAAPI64.dll",
          "prism_gdextension.dll", "prism.gdextension", "override.cfg", "prism.dll" };

    public MainForm()
    {
        Text = "Buckshot Roulette Accessibility Patcher";
        Size = new System.Drawing.Size(660, 460);
        StartPosition = FormStartPosition.CenterScreen;
        BuildUi();

        string? found = AutoDetect();
        if (found != null)
        {
            folderBox.Text = found;
            SetStatus("Found Buckshot Roulette. Press Patch to install accessibility, or Unmodify to restore the original.");
        }
        else
        {
            SetStatus("Could not find Buckshot Roulette automatically. Press Browse and choose the folder " +
                      "that contains 'Buckshot Roulette.exe'.");
        }
    }

    private void BuildUi()
    {
        var lbl = new Label { Text = "Buckshot Roulette folder:", AutoSize = true, Left = 12, Top = 15 };
        folderBox = new TextBox { Left = 12, Top = 38, Width = 500, ReadOnly = true, TabStop = false,
                                  AccessibleName = "Buckshot Roulette folder" };
        var browse = new Button { Text = "&Browse...", Left = 520, Top = 36, Width = 112, Height = 26,
                                  AccessibleName = "Browse for the Buckshot Roulette folder" };
        browse.Click += (_, _) => Browse();
        patchBtn = new Button { Text = "&Patch (install accessibility)", Left = 12, Top = 78, Width = 300, Height = 38,
                                AccessibleName = "Patch, install accessibility" };
        patchBtn.Click += (_, _) => DoPatch();
        unmodBtn = new Button { Text = "&Unmodify (restore original)", Left = 320, Top = 78, Width = 300, Height = 38,
                                AccessibleName = "Unmodify, restore the original game" };
        unmodBtn.Click += (_, _) => DoUnmodify();
        var exit = new Button { Text = "E&xit", Left = 12, Top = 122, Width = 100, Height = 30 };
        exit.Click += (_, _) => Close();
        status = new Label { Left = 12, Top = 162, Width = 632, Height = 250,
                             AccessibleName = "Status", AccessibleRole = AccessibleRole.StaticText };

        Controls.AddRange(new Control[] { lbl, folderBox, browse, patchBtn, unmodBtn, exit, status });
        AcceptButton = patchBtn;
    }

    // UI-thread status update (announced to screen readers via UIA name-change).
    private void SetStatus(string msg)
    {
        status.Text = msg;
        if (IsHandleCreated)
            NotifyWinEvent(EVENT_OBJECT_NAMECHANGE, status.Handle, OBJID_CLIENT, 0);
    }

    // Thread-safe status: marshal to the UI thread when called from the worker.
    private void Status(string msg)
    {
        if (InvokeRequired) { try { BeginInvoke(new Action(() => SetStatus(msg))); } catch { } }
        else SetStatus(msg);
    }

    private void UiInvoke(Action a)
    {
        if (InvokeRequired) { try { BeginInvoke(a); } catch { } }
        else a();
    }

    private static bool IsGameFolder(string dir) =>
        !string.IsNullOrEmpty(dir) && File.Exists(Path.Combine(dir, GameExe));

    private static string? AutoDetect()
    {
        string[] roots =
        {
            @"C:\Program Files (x86)\Steam", @"C:\Program Files\Steam",
            @"D:\Steam", @"D:\SteamLibrary", @"E:\Steam", @"E:\SteamLibrary", @"C:\SteamLibrary",
        };
        foreach (var r in roots)
        {
            var p = Path.Combine(r, "steamapps", "common", "Buckshot Roulette", "Buckshot Roulette_windows");
            if (IsGameFolder(p)) return p;
        }
        try
        {
            string vdf = @"C:\Program Files (x86)\Steam\steamapps\libraryfolders.vdf";
            if (File.Exists(vdf))
            {
                foreach (var line in File.ReadAllLines(vdf))
                {
                    var m = Regex.Match(line, "\"path\"\\s*\"(.+?)\"");
                    if (!m.Success) continue;
                    var lib = m.Groups[1].Value.Replace(@"\\", @"\");
                    var p = Path.Combine(lib, "steamapps", "common", "Buckshot Roulette", "Buckshot Roulette_windows");
                    if (IsGameFolder(p)) return p;
                }
            }
        }
        catch { }
        return null;
    }

    private void Browse()
    {
        using var d = new FolderBrowserDialog
        {
            Description = "Select the folder that contains 'Buckshot Roulette.exe' (usually 'Buckshot Roulette_windows').",
            ShowNewFolderButton = false,
        };
        if (d.ShowDialog(this) != DialogResult.OK) return;
        if (IsGameFolder(d.SelectedPath))
        {
            folderBox.Text = d.SelectedPath;
            SetStatus("Folder set. Press Patch to install accessibility, or Unmodify to restore the original.");
        }
        else
        {
            MessageBox.Show(this, "That folder does not contain 'Buckshot Roulette.exe'. Pick the folder " +
                "named 'Buckshot Roulette_windows'.", "Invalid folder",
                MessageBoxButtons.OK, MessageBoxIcon.None);
        }
    }

    private static void WriteResource(string resName, string destPath)
    {
        using Stream? s = Assembly.GetExecutingAssembly().GetManifestResourceStream(resName);
        if (s == null) throw new FileNotFoundException("Embedded file missing: " + resName);
        using FileStream f = File.Create(destPath);
        s.CopyTo(f);
    }

    // Run the bundled GodotPCKExplorer, draining BOTH pipes asynchronously. It prints a
    // line per file (thousands), so reading one stream synchronously while the other
    // fills its buffer deadlocks the child forever — that was the original "hung at
    // backing up game files" bug. Returns the exit code and the combined output.
    private static int RunPck(string pckExe, string args, string workDir, out string log)
    {
        var psi = new ProcessStartInfo
        {
            FileName = pckExe, Arguments = args,
            UseShellExecute = false, CreateNoWindow = true, WorkingDirectory = workDir,
            RedirectStandardError = true, RedirectStandardOutput = true,
        };
        var buf = new StringBuilder();
        using var p = Process.Start(psi)!;
        p.OutputDataReceived += (_, e) => { if (e.Data != null) lock (buf) buf.AppendLine(e.Data); };
        p.ErrorDataReceived += (_, e) => { if (e.Data != null) lock (buf) buf.AppendLine(e.Data); };
        p.BeginOutputReadLine();
        p.BeginErrorReadLine();
        p.WaitForExit();
        lock (buf) log = buf.ToString();
        return p.ExitCode;
    }

    // Last ~800 chars of a tool log, for surfacing failures to the user.
    private static string Tail(string log)
    {
        if (string.IsNullOrWhiteSpace(log)) return "";
        var t = log.Trim();
        if (t.Length > 800) t = t.Substring(t.Length - 800);
        return "\r\n\r\n" + t;
    }

    private void Busy(bool busy)
    {
        UiInvoke(() => { patchBtn.Enabled = !busy; unmodBtn.Enabled = !busy; });
    }

    private void DoPatch()
    {
        string dir = folderBox.Text;
        if (!IsGameFolder(dir))
        {
            MessageBox.Show(this, "Set the Buckshot Roulette folder first (Browse).", "Error",
                MessageBoxButtons.OK, MessageBoxIcon.None);
            return;
        }
        Busy(true);
        SetStatus("Starting. Please wait — do not close this window.");
        var t = new Thread(() => PatchWorker(dir)) { IsBackground = true };
        t.Start();
    }

    // Runs on a BACKGROUND thread. No UI calls except via Status()/UiInvoke().
    private void PatchWorker(string dir)
    {
        try
        {
            PatchCore(dir, Status);
            UiInvoke(() =>
            {
                SetStatus("Done. Buckshot Roulette is now accessible. Make sure your screen reader is running, then " +
                          "launch the game from Steam. To undo, run this patcher again and press Unmodify.");
                MessageBox.Show(this, "Buckshot Roulette is now accessible!\r\n\r\nMake sure NVDA (or your screen " +
                    "reader) is running, then launch from Steam.\r\n\r\nTo undo later, run this patcher and press Unmodify.",
                    "Success", MessageBoxButtons.OK, MessageBoxIcon.None);
                Busy(false);
            });
        }
        catch (Exception ex)
        {
            UiInvoke(() =>
            {
                SetStatus("Patch failed. " + ex.Message);
                MessageBox.Show(this, "Couldn't finish patching:\r\n\r\n" + ex.Message + "\r\n\r\nMake sure the game " +
                    "is closed and is the normal Steam version, then try again.",
                    "Patch failed", MessageBoxButtons.OK, MessageBoxIcon.None);
                Busy(false);
            });
        }
    }

    // The actual patch — pure logic, no UI. Reports progress through `status` and
    // THROWS on failure. Shared by the GUI worker and the hidden "--patch" CLI mode
    // (used to test the full flow from the command line). Static so both can call it.
    public static void PatchCore(string dir, Action<string> status)
    {
        string exe = Path.Combine(dir, GameExe);
        string backup = Path.Combine(dir, BackupName);
        // Do ALL heavy work on the game's OWN drive (it already holds the 800 MB game,
        // so there is room) — NOT %TEMP%, which is usually on a small/full C:. The
        // backup is made by RENAMING the exe (instant, no extra space), so we only need
        // room for one extra ~800 MB rebuild file.
        string workDir = Path.Combine(dir, ".bsr_patch_tmp");

        try
        {
            // Need ~1.2 GB free on the game drive (the transient rebuild file + margin).
            try
            {
                var drive = new DriveInfo(Path.GetPathRoot(Path.GetFullPath(exe))!);
                if (drive.AvailableFreeSpace < 1_200_000_000L)
                    throw new Exception("Not enough free space on the game's drive. About 1.2 gigabytes are " +
                        "needed to rebuild the game. Free up some space and try again.");
            }
            catch (Exception ex) when (ex.Message.StartsWith("Not enough")) { throw; }
            catch { /* DriveInfo not available — proceed and let the rebuild surface any space error */ }

            status("Preparing the patch files...");
            if (Directory.Exists(workDir)) Directory.Delete(workDir, true);
            Directory.CreateDirectory(workDir);
            // One compressed payload holds the rebuild tool (pckexplorer.exe), the mod
            // scripts (folder "m") and the screen-reader DLLs. We do NOT ship the 57 MB
            // engine stub — it is derived from the player's own game below, which keeps
            // this patcher ~8 MB instead of ~75 MB.
            string payloadZip = Path.Combine(workDir, "payload.zip");
            WriteResource("payload.zip", payloadZip);
            ZipFile.ExtractToDirectory(payloadZip, workDir);

            string pck = Path.Combine(workDir, "pckexplorer.exe");
            string scriptsDir = Path.Combine(workDir, "m");
            string stub = Path.Combine(workDir, "stub.exe");   // becomes the modded exe
            if (!File.Exists(pck))
                throw new Exception("The patcher download is incomplete (rebuild tool missing). Please re-download it.");
            if (!Directory.Exists(scriptsDir))
                throw new Exception("The patcher download is incomplete (mod scripts missing). Please re-download it.");

            // Always rebuild from the clean original: the backup if we have one, else the
            // current exe (first patch). The backup is finalised by rename further down.
            string source = File.Exists(backup) ? backup : exe;

            // 1) Derive the engine stub from the player's OWN game. It is byte-identical to
            //    the engine we would otherwise ship, so deriving it here both shrinks the
            //    patcher and guarantees the stub matches their exact game build.
            status("Reading your game files (step 1 of 2)...");
            int sc = RunPck(pck, $"-s \"{source}\" \"{stub}\"", workDir, out string log1);
            if (sc != 0 || !File.Exists(stub) || new FileInfo(stub).Length < 10_000_000)
                throw new Exception("Could not read the game files (code " + sc + "). Make sure the game is fully " +
                    "closed and is the normal Steam version." + Tail(log1));
            // Drop the large split-out PCK; -pce reads the game's files from `source`.
            try { string sp = Path.Combine(workDir, "stub.pck"); if (File.Exists(sp)) File.Delete(sp); } catch { }

            // 2) Swap the mod scripts into the original PCK and embed it into the stub, so
            //    the stub becomes the full modded game executable.
            status("Rebuilding the game with accessibility (step 2 of 2). This is the slow part — please keep waiting.");
            int pc = RunPck(pck, $"-pce \"{source}\" \"{scriptsDir}\" \"{stub}\" {PckVersion}", workDir, out string log2);
            if (pc != 0 || !File.Exists(stub) || new FileInfo(stub).Length < 100_000_000)
                throw new Exception("The game rebuild step failed (code " + pc + "). Make sure the game is fully " +
                    "closed and there is enough free disk space." + Tail(log2));

            status("Installing the accessibility files...");
            // Preserve the original: first patch renames the exe to the backup; a later
            // re-patch deletes the (already-modded) exe since the backup is the original.
            if (!File.Exists(backup)) File.Move(exe, backup);
            else File.Delete(exe);
            File.Move(stub, exe);     // same drive -> instant
            foreach (var f in ModFiles)
            {
                string srcF = Path.Combine(workDir, f);
                if (File.Exists(srcF)) File.Copy(srcF, Path.Combine(dir, f), true);
            }
            status("Done.");
        }
        finally
        {
            try { if (Directory.Exists(workDir)) Directory.Delete(workDir, true); } catch { }
        }
    }

    private void DoUnmodify()
    {
        string dir = folderBox.Text;
        string backup = Path.Combine(dir, BackupName);
        if (!IsGameFolder(dir))
        {
            MessageBox.Show(this, "Set the Buckshot Roulette folder first (Browse).", "Error",
                MessageBoxButtons.OK, MessageBoxIcon.None);
            return;
        }
        if (!File.Exists(backup))
        {
            MessageBox.Show(this, "No backup of the original game was found, so there is nothing to restore here.\r\n\r\n" +
                "If the game is modded and you want the original back, use Steam: right-click Buckshot Roulette, " +
                "Properties, Installed Files, Verify integrity of game files.",
                "Nothing to restore", MessageBoxButtons.OK, MessageBoxIcon.None);
            return;
        }
        Busy(true);
        SetStatus("Restoring the original game, please wait — do not close this window.");
        var t = new Thread(() => UnmodWorker(dir)) { IsBackground = true };
        t.Start();
    }

    // Restore the original game and remove the mod files. Static so the CLI can test it.
    public static void UnmodCore(string dir)
    {
        string exe = Path.Combine(dir, GameExe);
        string backup = Path.Combine(dir, BackupName);
        File.Copy(backup, exe, true);
        foreach (var f in RemoveOnUnmod)
        {
            try { string p = Path.Combine(dir, f); if (File.Exists(p)) File.Delete(p); } catch { }
        }
        try { File.Delete(backup); } catch { }
    }

    private void UnmodWorker(string dir)
    {
        try
        {
            UnmodCore(dir);
            UiInvoke(() =>
            {
                SetStatus("Done. The original, unmodified Buckshot Roulette has been restored.");
                MessageBox.Show(this, "The original Buckshot Roulette has been restored. The accessibility mod is removed.",
                    "Restored", MessageBoxButtons.OK, MessageBoxIcon.None);
                Busy(false);
            });
        }
        catch (Exception ex)
        {
            UiInvoke(() =>
            {
                SetStatus("Error: " + ex.Message);
                MessageBox.Show(this, "Could not restore the original:\r\n" + ex.Message + "\r\n\r\nMake sure the game " +
                    "is closed. You can also restore it with Steam: Verify integrity of game files.",
                    "Error", MessageBoxButtons.OK, MessageBoxIcon.None);
                Busy(false);
            });
        }
    }
}
