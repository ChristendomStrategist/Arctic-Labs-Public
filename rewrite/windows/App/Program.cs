using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using System.Threading.Tasks;

// Hearthstone Maccess for Windows: the app (player request, 30 November 2026: "an interface like the Mac version").
// Up to Rewrite 0.4.1 it was called Hearthstone Access.
// InstallerMenu.cs builds the same local menu as the Mac app. Installation is done by hsa-windows.ps1 in the files
// folder next to this app (status, install, remove), run hidden; this app shows its result.
// Started with an argument by the mod options in the game or by itself:
//   phrases            the message editor, then back to the game
//   check-from-game    the update check, from the mod options
//   repair-from-game   reinstall this installed copy locally after confirmation, then restart the game
//   update [restart]   install this version (an older app downloaded it); restart: start Hearthstone again after
// Install keeps a copy of this app (with its files folder) in <Hearthstone>\Accessibility\Hearthstone Maccess app.
namespace HearthstoneAccessApp
{
    internal static partial class Program
    {
        private const string ItemInstall = "Install Hearthstone Maccess";
        private const string ItemRepair = "Repair Hearthstone Maccess";
        private const string ItemRemove = "Remove Hearthstone Maccess";
        private const string ItemPhrases = "Change what the mod says";
        private const string ItemCheck = "Check for updates";
        private const string ItemReadMe = "Read me";
        private const string ItemQuit = "Quit";

        private static string AppDir => AppDomain.CurrentDomain.BaseDirectory.TrimEnd('\\', '/');
        private static string KitDir => Directory.Exists(Path.Combine(AppDir, "files")) ? Path.Combine(AppDir, "files") : AppDir;
        private static string Script => Path.Combine(KitDir, "hsa-windows.ps1");
        private static string ReadMe => File.Exists(Path.Combine(AppDir, "README.txt")) ? Path.Combine(AppDir, "README.txt") : Path.Combine(KitDir, "README-Windows.txt");

        private static string KitLabel => "Hearthstone Maccess " + KitVersion();

        private static string s_gameFolder;

        [STAThread]
        private static void Main(string[] args)
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            try
            {
                Run(args);
            }
            catch (Exception e)
            {
                AppLog.Write("problem: " + e);
                Ui.Message("Hearthstone Maccess had a problem: " + e.Message);
            }
            AppLog.Write("closed");
        }

        private static string KitVersion()
        {
            try
            {
                return File.ReadAllText(Path.Combine(KitDir, "VERSION")).Trim();
            }
            catch
            {
                return "";
            }
        }

        private sealed class Status
        {
            public bool NotFound, ModInGame, Original, GameUpdated, Paused, PlayerHelper, SavedFiles;
            public string From, Helper, InstalledHash, KitHash, KitVersionAtOpen, GameBuild;
            public DateTime GameWriteTime;
            public bool Other, MissingFiles, ChangedTools, UnverifiedGame, MissingSafeCopy;
            public int? Skipped, Missing;
            public string InstalledVersion => VersionOf(From ?? "unknown");
            public bool DifferentBuild => Installed && KitHash != null && InstalledHash != null && KitHash != InstalledHash &&
                Updater.Number(From) != null && Updater.Number(KitVersionAtOpen) == Updater.Number(From);
            // Battle.net can temporarily restore the original while the helper and mod are installed.
            public bool Installed => ModInGame || ((Original || GameUpdated) && From != null && !Paused);
        }

        private static Status ReadStatus()
        {
            var here = GameFolderFromAppDir();
            return ParseStatus(RunScript(here == null ? "status" : $"status -GameDir \"{here}\""));
        }

        private static Status ParseStatus(ScriptResult result)
        {
            var lines = result.Lines;
            var status = new Status
            {
                NotFound = lines.Any(l => l.StartsWith("Not done: Hearthstone wasn't found")),
                ModInGame = lines.Contains("Hearthstone Maccess is installed in the game."),
                Original = lines.Contains("The game file is the original (no mod)."),
                GameUpdated = lines.Any(l => l.StartsWith("The game file isn't one this script knows")),
                Paused = lines.Any(l => l.StartsWith("The helper is paused")),
                PlayerHelper = Value(lines, "Background helper: ")?.EndsWith("(runs as you)") == true,
                SavedFiles = lines.Contains("Saved Maccess files remain."),
                From = Value(lines, "Helper installs: "),
                Other = lines.Any(l => l.StartsWith("Another version of Hearthstone Access")),
                UnverifiedGame = lines.Contains("Game file differs from helper copy."),
                Helper = Value(lines, "Background helper: ")?.Split('(')[0].TrimEnd(),
                MissingFiles = lines.Contains("Mod files: incomplete"),
                MissingSafeCopy = lines.Any(l => l.StartsWith("Safe copy: none")),
                GameBuild = Value(lines, "Hearthstone build: "),
                Skipped = Count(lines, "Hooks skipped: "),
                Missing = Count(lines, "Missing game references: "),
            };
            s_gameFolder = Value(lines, "Hearthstone folder: ") ?? s_gameFolder;
            AppLog.UseGameFolder(s_gameFolder);
            if (!status.NotFound && (result.ExitCode != 0 || Value(lines, "Hearthstone folder: ") == null))
                throw new InvalidOperationException("Couldn't check the Hearthstone installation. " +
                    (lines.LastOrDefault(l => l.StartsWith("Not done: ")) ?? "Please open the installer from a fully extracted download."));
            if (!status.NotFound)
            {
                status.GameWriteTime = File.GetLastWriteTimeUtc(GameFile);
                status.KitVersionAtOpen = KitVersion();
                status.KitHash = BuildHash(KitDir);
                status.From = status.From ?? InstalledLabel(allowFallback: true);
                if (status.Installed)
                {
                    var acc = Path.Combine(s_gameFolder, "Accessibility");
                    status.MissingFiles |= !File.Exists(Path.Combine(acc, "mod", "Assembly-CSharp.dll"));
                    status.InstalledHash = BuildHash(Path.Combine(acc, "HearthstoneAccess"));
                    status.ChangedTools = status.KitHash != null && status.KitHash == status.InstalledHash && InstallerChanged();
                }
            }
            return status;
        }

        // This copy was installed in <Hearthstone>\Accessibility\Hearthstone Maccess app: the Hearthstone folder without
        // asking the script
        private static string GameFolderFromAppDir()
        {
            var accessibility = Path.GetDirectoryName(AppDir);
            if (accessibility != null && Path.GetFileName(accessibility).Equals("Accessibility", StringComparison.OrdinalIgnoreCase))
            {
                return Path.GetDirectoryName(accessibility);
            }
            return null;
        }

        // What's installed, without asking the script: "Hearthstone Maccess 37.2", or "Hearthstone Access Rewrite 0.4.1",
        // the name up to that version. Null when it isn't known.
        private static string InstalledLabel(bool allowFallback = false)
        {
            var folder = s_gameFolder ?? GameFolderFromAppDir() ?? Environment.GetEnvironmentVariable("HSA_GAME_FOLDER");
            var file = string.IsNullOrEmpty(folder) ? null : Path.Combine(folder, "Accessibility", "mod", "installed-from.txt");
            try
            {
                if (file == null) return null;
                var label = File.Exists(file) ? File.ReadLines(file).FirstOrDefault()?.Trim() : null;
                if (!string.IsNullOrEmpty(label)) return label;
                if (!allowFallback) return null;
                var version = Path.Combine(folder, "Accessibility", "HearthstoneAccess", "VERSION");
                if (File.Exists(version) && File.Exists(Path.Combine(folder, "Accessibility", "mod", "Assembly-CSharp.dll")) &&
                    Version.TryParse(File.ReadAllText(version).Trim(), out var v)) return "Hearthstone Maccess " + v;
                return null;
            }
            catch
            {
                return null;
            }
        }

        // The version in a label, as it's said: "37.2", "Rewrite 0.4.1"
        private static string VersionOf(string label) => Regex.Replace(label, "^Hearthstone (Maccess|Access) ", "");

        private static void Run(string[] args)
        {
            if (!File.Exists(Script))
            {
                Ui.Message("Hearthstone Maccess's files are missing. Unzip the whole download again, then open Hearthstone Maccess from the unzipped folder.");
                return;
            }
            var command = args.Length > 0 ? args[0] : "";
            AppLog.UseGameFolder(GameFolderFromAppDir() ?? Environment.GetEnvironmentVariable("HSA_GAME_FOLDER"));
            AppLog.Write($"started {KitLabel} from {AppDir}{(args.Length > 0 ? " with " + string.Join(" ", args) : "")}");

            if (command == "phrases")
            {
                s_gameFolder = GameFolderFromAppDir() ?? ReadGameFolder();
                if (s_gameFolder != null)
                {
                    new PhraseEditor(s_gameFolder, KitDir).Run();
                }
                BackToGame();
                return;
            }

            if (command == "update")
            {
                // The game folder of the app that downloaded this version, which may be one that only that copy knows
                var from = Environment.GetEnvironmentVariable("HSA_GAME_FOLDER");
                if (!string.IsNullOrEmpty(from) && File.Exists(Path.Combine(from, "Hearthstone_Data", "Managed", "Assembly-CSharp.dll")))
                {
                    s_gameFolder = from;
                }
                bool restart = args.Length > 1 && args[1] == "restart";
                // "fresh": a first install, from an older download that found this newer version
                bool fresh = args.Length > 1 && args[1] == "fresh";
                var result = fresh ? InstallNow(false, updating: false) : InstallNow(true, updating: true);
                if (restart && result)
                {
                    StartGame();
                }
                return;
            }

            if (command == "check-from-game" || command == "repair-from-game")
            {
                // Both commands use the same quit request. Keep a second F3 dialog from racing the first.
                using (var active = new System.Threading.Mutex(false, @"Local\HearthstoneMaccessFromGame", out bool first))
                {
                    if (!first) AppLog.Write("another check or repair is open");
                    else if (command == "repair-from-game") RepairFromGame();
                    else CheckFromGame();
                }
                return;
            }

            ShowInstaller();
        }

        // This app has a newer version than the one installed
        private static bool UpdateHere(Status status)
        {
            if (status.From == null) return false;
            var mine = Updater.Number(status.KitVersionAtOpen);
            var installed = Updater.Number(status.From);
            return installed != null && Updater.IsNewer(mine, installed);
        }

        // The installed version is newer than this app's
        private static bool OlderThanInstalled(Status status)
        {
            if (status.From == null) return false;
            var mine = Updater.Number(status.KitVersionAtOpen);
            var installed = Updater.Number(status.From);
            return mine != null && Updater.IsNewer(installed, mine);
        }

        private static string Offer(Release release, string installedLabel)
        {
            var notes = release.Notes != "" ? "\n\nWhat's new:\n" + release.Notes : "";
            return $"Hearthstone Maccess {release.Version} is available. You have {VersionOf(installedLabel ?? KitLabel)}.{notes}";
        }

        private static string ReadGameFolder()
        {
            var status = Ui.Wait("Checking Hearthstone Maccess", ReadStatus);
            if (status.NotFound)
            {
                Ui.Message("Hearthstone wasn't found. Install it with Battle.net first, then open Hearthstone Maccess again.");
                return null;
            }
            return s_gameFolder;
        }

        // ---------- installing and removing ----------

        // Only the copy kept with this game can repair it from F3. A locked editor can leave that
        // copy one release behind, even when two releases had the same printed version.
        private static bool RepairReady(string version)
        {
            var folder = s_gameFolder;
            if (folder == null || !Version.TryParse(version, out _)) return false;
            var accessibility = Path.Combine(folder, "Accessibility");
            var installedApp = Path.Combine(accessibility, "Hearthstone Maccess app", "Hearthstone Maccess.exe");
            if (!string.Equals(Application.ExecutablePath, installedApp, StringComparison.OrdinalIgnoreCase) ||
                !File.Exists(Path.Combine(folder, "Hearthstone_Data", "Managed", "Assembly-CSharp.dll")) ||
                File.Exists(Path.Combine(accessibility, ".helper-disabled")) ||
                !Directory.Exists(Path.Combine(AppDir, "files")) ||
                KitVersion() != version || InstalledLabel() != "Hearthstone Maccess " + version)
                return false;

            var mod = Path.Combine(accessibility, "HearthstoneAccess");
            try
            {
                var kit = KitDir;
                foreach (var file in new[] { "hsa-windows.ps1", "hsa-patcher.exe", "hooks.txt", "Tolk.dll",
                    "nvdaControllerClient64.dll", "SAAPI64.dll", Path.Combine("Strings", "enUS", "ACCESSIBILITY.txt") })
                {
                    if (new FileInfo(Path.Combine(kit, file)).Length == 0) return false;
                }
                if (File.ReadAllText(Path.Combine(mod, "VERSION")).Trim() != version) return false;
                var bundled = File.ReadAllBytes(Path.Combine(kit, "HearthstoneAccess.dll"));
                return bundled.Length > 0 && bundled.SequenceEqual(File.ReadAllBytes(Path.Combine(mod, "HearthstoneAccess.dll")));
            }
            catch (IOException) { return false; }
            catch (UnauthorizedAccessException) { return false; }
        }

        private static void RepairFromGame()
        {
            s_gameFolder = GameFolderFromAppDir();
            var version = KitVersion();
            const string mismatch = "The app couldn't verify a matching copy of Hearthstone Maccess. Close the message editor and try again. If this continues, use the installer from your download.";
            try
            {
                if (!GameRunning()) return;
                if (!RepairReady(version))
                {
                    Ui.Message(mismatch);
                    return;
                }
                if (File.Exists(Path.Combine(s_gameFolder, "Accessibility", ".quit-game-request")))
                {
                    Ui.Message("Hearthstone has already been asked to close. Wait for it to finish and try again.");
                    return;
                }
                // Ui.Ask focuses the first button. Enter, Escape and closing the window all cancel.
                if (Ui.Ask($"Repair Hearthstone Maccess {version}?\n\nThis closes Hearthstone, reinstalls the same version from this computer and starts Hearthstone again. Your settings are kept.",
                    "Cancel", "Repair") != "Repair") return;
                if (!RepairReady(version))
                {
                    Ui.Message(mismatch);
                    return;
                }
                if (!Ui.Wait("Closing Hearthstone for repair", QuitForRepair))
                {
                    Ui.Message("Hearthstone didn't close for repair. Return to the main menu, leave any queue and try again.");
                    return;
                }
                if (!RepairReady(version))
                {
                    Ui.Message(mismatch);
                    return;
                }
                if (InstallNow(wasInstalled: true, updating: false, repairFromGame: true) && !GameRunning())
                {
                    StartGame();
                }
            }
            finally
            {
                if (GameRunning()) BackToGame();
            }
        }

        private static bool InstallNow(bool wasInstalled, bool updating, bool repairFromGame = false, string repairKit = null, Status expected = null)
        {
            if (repairFromGame && GameRunning())
            {
                Ui.Message("Hearthstone reopened. Repair was canceled.");
                return false;
            }
            if (!repairFromGame && !EnsureGameClosed()) return false;
            if (expected != null && !StillCurrent(expected)) return false;
            // The update from the mod's old name says the new one
            bool renamed = updating && (InstalledLabel() ?? "").StartsWith("Hearthstone Access");
            var what = updating ? "Updating Hearthstone Maccess" : wasInstalled ? "Repairing Hearthstone Maccess" : "Installing Hearthstone Maccess";
            var command = s_gameFolder != null ? $"install -GameDir \"{s_gameFolder}\"" : "install";
            var result = Ui.Wait(what, report => RunScript(command, report, repairKit));
            var done = result.Lines.LastOrDefault(l => l.StartsWith("Done: "));
            if (result.ExitCode == 0 && done != null)
            {
                var message = renamed ? $"The mod is updated and has a new name: Hearthstone Maccess, version {KitVersion()}."
                    : updating ? $"Hearthstone Maccess {KitVersion()}, build {BuildId(BuildHash(KitDir))}, is installed."
                    : done.Substring("Done: ".Length);
                if (repairKit != null)
                    message = $"Hearthstone Maccess build {BuildId(BuildHash(repairKit))} is repaired.";
                if (repairFromGame)
                {
                    message = "Hearthstone Maccess is repaired. Hearthstone will start again when you close this message.";
                }
                if (wasInstalled && done.Contains("game hooks don't match"))
                    message += "\n\nSome game hooks don't match this version of Hearthstone, so some things may not be read.";
                foreach (var warning in result.Lines.Where(l => l.StartsWith("Close the previous Maccess app") || l.StartsWith("Compatibility: ")))
                    message += "\n\n" + warning;
                Ui.Message(message);
                return true;
            }
            ShowFailure(result, updating ? "Hearthstone Maccess couldn't be updated" : wasInstalled ? "Hearthstone Maccess couldn't be repaired" : "Hearthstone Maccess couldn't be installed");
            return false;
        }

        private const string KeepSettings = "Uninstall and keep settings";
        private const string CompleteRemoval = "Complete uninstall";

        private static string RemovalCommand(string choice, string confirmation)
        {
            if (choice == KeepSettings) return "remove";
            if (choice == CompleteRemoval && confirmation == CompleteRemoval) return "remove-complete";
            return null;
        }

        private static bool Remove(Status expected)
        {
            if (expected.PlayerHelper)
            {
                Ui.Message("Glacier manages the background helper. Uninstall Hearthstone Maccess in Glacier.");
                return false;
            }
            bool savedOnly = !expected.Installed && expected.SavedFiles;
            var answer = savedOnly
                ? Ui.Ask("Hearthstone is already restored. Complete uninstall deletes the remaining Maccess files and saved settings.", "Cancel", CompleteRemoval)
                : Ui.Ask("Both choices restore Hearthstone and remove the mod and its background helper. Keep settings to reuse your preferences and wording when you reinstall.",
                    "Cancel", KeepSettings, CompleteRemoval);
            var confirmation = answer == CompleteRemoval
                ? Ui.Ask("Permanently delete this installation's settings, personal wording, saved phrase sets, logs, backup files and installed app? This cannot be undone.", "Cancel", CompleteRemoval)
                : null;
            string command = RemovalCommand(answer, confirmation);
            if (command == null || !EnsureGameClosed() || !StillCurrent(expected))
            {
                return false;
            }
            // The script can remove app.log. Neither the result nor the last window closing should recreate it.
            if (answer == CompleteRemoval) AppLog.Stop();
            var arguments = $"{command} -GameDir \"{s_gameFolder}\"";
            if (savedOnly) arguments += " -SavedOnly";
            if (answer == CompleteRemoval && GameFolderFromAppDir() != null)
            {
                // Windows locks a running executable. Finish in the same installer script after this copy exits.
                var info = InstallerProcess(Script, $"{arguments} -FinishAfterApp {Process.GetCurrentProcess().Id}", s_gameFolder);
                using (Process.Start(info)) { }
                return true;
            }
            var result = Ui.Wait("Removing Hearthstone Maccess", progress => RunScript(arguments, progress));
            if (result.ExitCode == 0 && result.Lines.Any(l => l.StartsWith("Done:")))
            {
                Ui.Message(Value(result.Lines, "Done: "));
                return true;
            }
            else
            {
                ShowFailure(result, "Hearthstone Maccess couldn't be removed");
                return false;
            }
        }

        // The script's "Not done: ..." reason, with a way to the log
        private static void ShowFailure(ScriptResult result, string heading)
        {
            var reason = result.Lines.LastOrDefault(l => l.StartsWith("Not done: "));
            var text = reason != null
                ? $"{heading}: {reason.Substring("Not done: ".Length)}"
                : $"{heading}. {string.Join(" ", result.Lines.Where(l => l.Trim() != "").Reverse().Take(3).Reverse())}".Trim();
            var log = s_gameFolder != null ? Path.Combine(s_gameFolder, "Accessibility", "HearthstoneAccess", "install.log") : null;
            if (log != null && File.Exists(log))
            {
                if (Ui.Ask(text, "OK", "Open Log") == "Open Log")
                {
                    Open("notepad.exe", log);
                }
            }
            else
            {
                Ui.Message(text);
            }
        }

        private static bool EnsureGameClosed()
        {
            while (GameRunning())
            {
                if (Ui.Ask("Hearthstone is running. Quit Hearthstone, then choose Try Again.", "Try Again", "Cancel") != "Try Again")
                {
                    return false;
                }
            }
            return true;
        }

        private static bool GameRunning() => Process.GetProcessesByName("Hearthstone").Length > 0;

        // ---------- updates of the mod ----------

        // From the mod options in the game: Hearthstone is running
        private static void CheckFromGame()
        {
            s_gameFolder = GameFolderFromAppDir() ?? s_gameFolder;
            var installed = InstalledLabel();
            var off = Updater.OffReason(KitDir, s_gameFolder);
            if (off != null)
            {
                Ui.Message(off);
                BackToGame();
                return;
            }
            Release release = null;
            try
            {
                release = Ui.Wait("Checking for a newer version", () => Updater.Fetch(Updater.Repo(KitDir), installed ?? KitLabel));
            }
            catch
            {
            }
            var have = VersionOf(installed ?? KitLabel);
            if (release == null)
            {
                Ui.Message("Couldn't check for a newer version. Check your internet connection and try again.");
            }
            else if (!release.Newer)
            {
                Ui.Message($"You have the newest version of Hearthstone Maccess ({have}).");
            }
            else if (!release.Available)
            {
                Ui.Message($"Version {release.Version} does not have a Windows download yet.");
            }
            else if (Ui.Ask(Offer(release, installed) + "\n\nUpdate now? It downloads the update, closes Hearthstone, installs it and starts Hearthstone again. It takes a minute or two.", "Not Now", "Update") == "Update")
            {
                DownloadAndUpdate(release, true);
                if (GameRunning()) BackToGame();
                return;
            }
            BackToGame();
        }

        // Downloads the release, then the new app installs it (it's the one with the new files). fromGame: Hearthstone
        // is closed once the download is ready and started again after.
        private static bool DownloadAndUpdate(Release release, bool fromGame, bool fresh = false, Status expected = null)
        {
            string exe;
            try
            {
                exe = Ui.Wait($"Downloading Hearthstone Maccess {release.Version}", progress => Updater.Download(release, progress));
            }
            catch (Exception e)
            {
                Ui.Message($"Couldn't download Hearthstone Maccess {release.Version}. {e.Message} Check your internet connection and try again, or download it from the project's release page: {release.Page}");
                return false;
            }
            if (fromGame)
            {
                if (!Ui.Wait("Closing Hearthstone to install the update", QuitGame))
                {
                    Ui.Message("Hearthstone didn't close, so the update isn't installed yet. Quit Hearthstone, then open the Hearthstone Maccess app and choose Update.");
                    return false;
                }
            }
            else if (!EnsureGameClosed())
            {
                return false;
            }
            if (expected != null && !StillCurrent(expected)) return false;
            try
            {
                AppLog.Write($"starting the new app to install it: {exe}");
                var info = new ProcessStartInfo(exe, fromGame ? "update restart" : fresh ? "update fresh" : "update") { UseShellExecute = false, WorkingDirectory = Path.GetDirectoryName(exe) };
                // The new app runs from the download folder: tell it where the game is, so its log goes to app.log
                // next to this one (13 December 2026: its steps were missing from the log)
                var gameFolder = s_gameFolder ?? GameFolderFromAppDir();
                if (gameFolder != null) info.EnvironmentVariables["HSA_GAME_FOLDER"] = gameFolder;
                Process.Start(info);
                return true;
            }
            catch (Exception e)
            {
                Ui.Message($"Couldn't open the new Hearthstone Maccess app: {e.Message}");
                return false;
            }
        }

        // Only the mod can accept a repair request. It can refuse if a queue or match has started.
        // Publish the whole request at once, since an empty file asks for an unconditional update quit.
        private static bool QuitForRepair()
        {
            if (!GameRunning()) return false;
            var request = Path.Combine(s_gameFolder, "Accessibility", ".quit-game-request");
            var temp = request + "." + Guid.NewGuid().ToString("N");
            bool published = false;
            try
            {
                File.WriteAllText(temp, "repair");
                File.Move(temp, request);
                published = true;
                return WaitForGameToClose(15);
            }
            catch (Exception e)
            {
                AppLog.Write("couldn't request a repair: " + e.Message);
                return false;
            }
            finally
            {
                try
                {
                    if (!published) File.Delete(temp);
                    else if (File.Exists(request) && File.ReadAllText(request) == "repair") File.Delete(request);
                }
                catch (Exception e) { AppLog.Write("couldn't clear the repair request: " + e.Message); }
            }
        }

        // Asks Hearthstone to close, as closing its window does; if it's still there after 10 seconds, ends it (the
        // player chose Update, and the game keeps nothing on this PC that ending it loses: a match in progress
        // reconnects). True once it's gone. (Player, 14 December 2026: "the game doesn't close properly"; the 13
        // December log: 31 seconds of asking, then "Hearthstone didn't close".)
        private static bool QuitGame()
        {
            AppLog.Write("asking Hearthstone to close");
            // The mod closes the game its own way when it sees this file (checked once a second), as on the Mac
            string request = null;
            var gameFolder = s_gameFolder ?? GameFolderFromAppDir();
            if (gameFolder != null)
            {
                try
                {
                    request = Path.Combine(gameFolder, "Accessibility", ".quit-game-request");
                    File.WriteAllText(request, "");
                }
                catch (Exception e)
                {
                    AppLog.Write("couldn't leave the quit request: " + e.Message);
                    request = null;
                }
            }
            foreach (var p in Process.GetProcessesByName("Hearthstone"))
            {
                try { p.CloseMainWindow(); } catch { }
            }
            bool closed = WaitForGameToClose(10);
            if (request != null) { try { File.Delete(request); } catch { } }
            if (closed) return true;
            AppLog.Write("Hearthstone didn't close in 10 seconds; ending it");
            foreach (var p in Process.GetProcessesByName("Hearthstone"))
            {
                try { p.Kill(); } catch (Exception e) { AppLog.Write("couldn't end Hearthstone: " + e.Message); }
            }
            if (WaitForGameToClose(15)) return true;
            AppLog.Write("Hearthstone is still running");
            return false;
        }

        private static bool WaitForGameToClose(int seconds)
        {
            for (int i = 0; i < seconds * 4; i++)
            {
                if (!GameRunning()) return true;
                System.Threading.Thread.Sleep(250);
            }
            return !GameRunning();
        }

        // Starts Hearthstone through Battle.net, as pressing Play does (so it signs in)
        private static void StartGame()
        {
            var candidates = new[]
            {
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "Battle.net", "Battle.net.exe"),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "Battle.net", "Battle.net.exe"),
            };
            try
            {
                var bnet = candidates.FirstOrDefault(File.Exists);
                if (bnet != null) Process.Start(bnet, "--exec=\"launch WTCG\"");
                else Process.Start("battlenet://WTCG");
            }
            catch
            {
                Ui.Message("Start Hearthstone from Battle.net as usual.");
            }
        }

        [DllImport("user32.dll")]
        private static extern bool SetForegroundWindow(IntPtr window);

        // Back to the game, when it's running (after the editor or a check opened from the mod options)
        private static void BackToGame()
        {
            try
            {
                var game = Process.GetProcessesByName("Hearthstone").FirstOrDefault();
                if (game != null && game.MainWindowHandle != IntPtr.Zero) SetForegroundWindow(game.MainWindowHandle);
            }
            catch
            {
            }
        }

        // ---------- the script ----------

        private sealed class ScriptResult
        {
            public int ExitCode;
            public List<string> Lines = new List<string>();
        }

        private static async Task<List<string>> ReadOutput(StreamReader reader, Action<string> report)
        {
            var lines = new List<string>();
            string line;
            while ((line = await reader.ReadLineAsync().ConfigureAwait(false)) != null)
            {
                if (line.StartsWith("Progress: ")) report?.Invoke(line.Substring("Progress: ".Length));
                if (line.Length > 0) lines.Add(line.TrimEnd());
            }
            return lines;
        }

        private static ProcessStartInfo InstallerProcess(string script, string command, string workingDirectory)
        {
            var system = Environment.GetFolderPath(Environment.SpecialFolder.System);
            var powershell = Path.Combine(system, @"WindowsPowerShell\v1.0\powershell.exe");
            if (!File.Exists(powershell))
            {
                powershell = "powershell.exe";
            }
            return new ProcessStartInfo(powershell, $"-NoProfile -NonInteractive -ExecutionPolicy Bypass -File \"{script}\" {command}")
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                WorkingDirectory = workingDirectory,
            };
        }

        private static ScriptResult RunScript(string command, Action<string> report = null, string kit = null)
        {
            kit = kit ?? KitDir;
            var info = InstallerProcess(Path.Combine(kit, "hsa-windows.ps1"), command, kit);
            info.RedirectStandardOutput = true;
            info.RedirectStandardError = true;
            var result = new ScriptResult();
            AppLog.Write($"running hsa-windows.ps1 {command} from {kit}");
            using (var process = Process.Start(info))
            {
                var output = ReadOutput(process.StandardOutput, report);
                var errors = process.StandardError.ReadToEndAsync();
                // 15 minutes at most: a script that never ends mustn't leave the app waiting for good
                if (!process.WaitForExit(15 * 60 * 1000))
                {
                    AppLog.Write($"hsa-windows.ps1 {command} didn't finish in 15 minutes; stopped");
                    try { process.Kill(); } catch { }
                    result.ExitCode = 1;
                    result.Lines.Add("Not done: it didn't finish within 15 minutes, so it was stopped.");
                    return result;
                }
                result.ExitCode = process.ExitCode;
                // The output ends when the script does, unless something it started keeps it open: wait 10 seconds at most
                if (output.Wait(10000)) result.Lines.AddRange(output.Result);
                if (errors.Wait(10000)) result.Lines.AddRange(Split(errors.Result));
            }
            AppLog.Write($"hsa-windows.ps1 {command} finished (exit {result.ExitCode}): {string.Join(" | ", result.Lines)}");
            return result;
        }

        private static IEnumerable<string> Split(string text) =>
            (text ?? "").Replace("\r", "").Split('\n').Select(l => l.TrimEnd()).Where(l => l.Length > 0);

        private static string Value(IEnumerable<string> lines, string prefix)
        {
            var line = lines.FirstOrDefault(l => l.StartsWith(prefix));
            return line == null ? null : line.Substring(prefix.Length).Trim();
        }

        private static void Open(string program, string file)
        {
            try
            {
                Process.Start(program, "\"" + file + "\"");
            }
            catch (Exception e)
            {
                Ui.Message($"Couldn't open {file}: {e.Message}");
            }
        }
    }
}
