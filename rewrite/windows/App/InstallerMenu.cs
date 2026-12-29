using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Threading.Tasks;

namespace HearthstoneAccessApp
{
    internal static partial class Program
    {
        private const string ItemUpdate = "Update Hearthstone Maccess";
        private const string ItemBuild = "Install this build";
        private const string ItemDetails = "Installation details";
        private const string ItemLogs = "Open logs";
        private static string GameFile => Path.Combine(s_gameFolder, "Hearthstone_Data", "Managed", "Assembly-CSharp.dll");

        private static int? Count(IEnumerable<string> lines, string key) =>
            int.TryParse(Value(lines, key), out var count) && count >= 0 ? count : (int?)null;

        // The short ID is only for display. Compare all bytes of the digest before choosing a repair kit.
        private static string FileHash(string path)
        {
            try
            {
                using (var stream = File.OpenRead(path))
                using (var sha = SHA256.Create())
                    return stream.Length == 0 ? null : BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", "");
            }
            catch (IOException) { return null; }
            catch (UnauthorizedAccessException) { return null; }
        }

        private static string BuildHash(string dir) => FileHash(Path.Combine(dir, "HearthstoneAccess.dll"));
        private static string BuildId(string hash) => hash?.Substring(0, 8) ?? "unknown";

        private static bool InstallerChanged()
        {
            var installed = Path.Combine(s_gameFolder, "Accessibility", "Hearthstone Maccess app");
            if (string.Equals(installed, AppDir, StringComparison.OrdinalIgnoreCase)) return false;
            if (FileHash(Path.Combine(AppDir, "Hearthstone Maccess.exe")) != FileHash(Path.Combine(installed, "Hearthstone Maccess.exe")))
                return true;
            // Compare the patcher's source ID. Rebuilding the same source can change the executable.
            return new[] { "hsa-windows.ps1", "hooks.txt", "patcher-id.txt", "phrases-catalog.json", "short-phrases.txt",
                "update-repo.txt", "Tolk.dll", "SAAPI64.dll", "nvdaControllerClient64.dll", Path.Combine("Strings", "enUS", "ACCESSIBILITY.txt") }
                .Any(file => FileHash(Path.Combine(KitDir, file)) != FileHash(Path.Combine(installed, "files", file)));
        }

        // Glacier's "player" marker disables the SYSTEM task while the user's helper stays active.
        private static bool SameHelper(Status s, string acc)
        {
            var marker = Path.Combine(acc, ".helper-disabled");
            if (!File.Exists(marker)) return !s.Paused && !s.PlayerHelper;
            try
            {
                bool player = string.Equals(File.ReadAllText(marker).Trim(), "player", StringComparison.OrdinalIgnoreCase);
                return s.PlayerHelper == player && s.Paused == !player;
            }
            catch (IOException) { return false; }
            catch (UnauthorizedAccessException) { return false; }
        }

        // The helper can finish an update while the menu, editor or a confirmation is open.
        private static bool Unchanged(Status s)
        {
            var acc = Path.Combine(s_gameFolder, "Accessibility");
            return s.From == InstalledLabel(allowFallback: true) && SameHelper(s, acc) &&
                (!s.Installed || s.InstalledHash == BuildHash(Path.Combine(acc, "HearthstoneAccess"))) &&
                s.KitVersionAtOpen == KitVersion() && s.KitHash == BuildHash(KitDir) &&
                File.Exists(GameFile) && s.GameWriteTime == File.GetLastWriteTimeUtc(GameFile);
        }

        private static bool StillCurrent(Status s)
        {
            if (s.PlayerHelper)
            {
                Ui.Message("Glacier manages the background helper. Make installation changes in Glacier.");
                return false;
            }
            if (Unchanged(s)) return true;
            Ui.Message("The game or mod files changed. Check the refreshed menu and choose again.");
            return false;
        }

        private static string Describe(Status s)
        {
            if (s.Other) return "Another version of Hearthstone Access is in the game. See Read me.";
            if (!s.Installed) return s.GameUpdated ? "The game file is unfamiliar. Check Installation details." :
                $"Install Hearthstone Maccess {s.KitVersionAtOpen}, an unofficial screen reader mod.";
            string version = $"Hearthstone Maccess {s.InstalledVersion}, build {BuildId(s.InstalledHash)}. ";
            if (s.MissingFiles || s.InstalledHash == null) return version + "Files are missing. Choose Repair.";
            if (s.GameUpdated || s.UnverifiedGame) return version + "The game file changed. Choose Repair.";
            if (s.Original) return version + "The mod is inactive. If the helper doesn't restore it, choose Repair.";
            if (s.Missing > 0 || s.Skipped > 0) return version + "Some features may be unavailable. Check for updates.";
            if (s.Paused || s.MissingSafeCopy || s.Helper == "not set up" || s.Helper == "Disabled") return version + "The background helper needs repair.";
            if (!s.Missing.HasValue || !s.Skipped.HasValue) return version + "Installed. Compatibility is unknown.";
            if (s.Helper != "Running" && s.Helper != "Ready") return version + "Files match. Helper status unknown.";
            return version + "Installed. File checks passed.";
        }

        private static string Details(Status s)
        {
            string installed = s.Installed ? $"{s.InstalledVersion}, build {BuildId(s.InstalledHash)}" : "None";
            string game = s.ModInGame ? "Mod present" : s.Original ? "Original" : s.Other ? "Another mod" : "Unknown";
            string helper = s.Paused ? "Paused" : s.Helper ?? "Unknown";
            var lines = new List<string> {
                Describe(s), "", "Hearthstone version: " + (s.GameBuild ?? "Unknown"), "Installed version: " + installed,
                $"This installer: {s.KitVersionAtOpen}, build {BuildId(s.KitHash)}",
                "Game file: " + game, "Background helper: " + helper,
                "Update checks: " + (Updater.OffReason(KitDir, s_gameFolder) ?? "On")
            };
            if (s.Installed)
            {
                if (s.ChangedTools) lines.Add("The mod build matches, but the installer files differ.");
                lines.Add("Hooks skipped: " + (s.Skipped?.ToString() ?? "Unknown"));
                lines.Add("Missing game references: " + (s.Missing?.ToString() ?? "Unknown"));
            }
            lines.Add("Hearthstone folder: " + s_gameFolder);
            return string.Join(Environment.NewLine, lines);
        }

        private static Release Fetch(string have)
        {
            try { return Updater.Fetch(Updater.Repo(KitDir), have); }
            catch (Exception e) { AppLog.Write("online check failed: " + e.Message); return null; }
        }

        private static string[] MenuItems(Status s, bool onlineUpdate)
        {
            var items = new List<string>();
            if (!s.Installed) items.Add(ItemInstall);
            if (s.Installed && (onlineUpdate || UpdateHere(s))) items.Add(ItemUpdate);
            if (s.Installed)
            {
                items.Add(ItemRepair);
                if (s.DifferentBuild) items.Add(ItemBuild);
            }
            items.Add(ItemCheck);
            if (s.Installed) items.Add(ItemPhrases);
            items.Add(ItemDetails);
            items.Add(ItemLogs);
            items.Add(ItemReadMe);
            if (s.Installed || (s.Original && s.SavedFiles)) items.Add(ItemRemove);
            items.Add(ItemQuit);
            return items.ToArray();
        }

        private static void ShowInstaller()
        {
            var status = Ui.Wait("Checking local files", ReadStatus);
            if (status.NotFound)
            {
                Ui.Message("Hearthstone wasn't found. Install it with Battle.net first, then open Hearthstone Maccess again.");
                return;
            }

            // Opening the menu never waits for the network. A first installation still offers a newer
            // download when the player selects Install, even if the initial check is finishing.
            Task<Release> check = null;
            string selected = null;
            while (true)
            {
                if (selected != null && !Unchanged(status))
                {
                    status = Ui.Wait("Checking local files", ReadStatus);
                    if (status.NotFound) { Ui.Message("Hearthstone could not be found."); return; }
                    check = null;
                }
                string have = status.Installed ? status.From ?? KitLabel : KitLabel;
                bool localUpdate = status.Installed && UpdateHere(status);
                if (check == null && !localUpdate && Updater.OffReason(KitDir, s_gameFolder) == null)
                    check = Task.Run(() => Fetch(have));
                var release = check?.IsCompleted == true ? check.Result : null;
                if (localUpdate && release?.Available == true && Updater.IsNewer(Updater.Number(release.Version), Updater.Number(KitLabel)))
                    localUpdate = false;
                var items = MenuItems(status, release?.Available == true);
                var description = Describe(status);
                if (localUpdate) description += $" Version {KitVersion()} is available here.";
                else if (status.Installed && OlderThanInstalled(status)) description += " This installer is older.";
                else if (status.DifferentBuild) description += $" This installer has build {BuildId(status.KitHash)}.";
                else if (status.ChangedTools) description += " The mod build matches, but the installer files differ.";
                if (!localUpdate && release?.Available == true) description += $" Version {release.Version} is available.";
                selected = Ui.Choose(items, description, "Continue", "Close", Array.IndexOf(items, selected),
                    status.Installed && release == null ? check : null, ItemUpdate);
                switch (selected)
                {
                    case ItemInstall:
                        if (check != null)
                        {
                            release = check.IsCompleted ? check.Result : Ui.Wait("Checking for updates", () => check.Result);
                            if (release?.Available == true)
                            {
                                var answer = Ui.Ask(Offer(release, KitLabel) + "\n\nInstall the newer version instead?",
                                    "Download newer", "Install this version", "Cancel");
                                if (answer == "Download newer")
                                {
                                    if (DownloadAndUpdate(release, false, fresh: true, expected: status)) return;
                                    break;
                                }
                                if (answer != "Install this version") break;
                            }
                        }
                        if (Ui.Ask($"Install {KitLabel}?\n\nQuit Hearthstone first. A background helper keeps the mod installed when Battle.net checks the game files.\n\nThis unofficial version is not supported by Blizzard or the Hearthstone Access team.",
                            "Install", "Cancel") == "Install" && InstallNow(false, false, expected: status)) return;
                        break;
                    case ItemRepair:
                        if (RepairInstalled(status)) return;
                        break;
                    case ItemBuild:
                        if (Ui.Ask($"Replace build {BuildId(status.InstalledHash)} with build {BuildId(status.KitHash)} of {KitLabel}? Your settings are kept.",
                            "Cancel", ItemBuild) == ItemBuild && InstallNow(true, true, expected: status)) return;
                        break;
                    case ItemUpdate:
                        if (localUpdate)
                        {
                            if (Ui.Ask($"Update Hearthstone Maccess {status.InstalledVersion} to {KitVersion()}? Your settings are kept.",
                                "Cancel", "Update") == "Update" && InstallNow(true, true, expected: status)) return;
                        }
                        else if (OfferDownload(check.Result, have, status)) return;
                        break;
                    case ItemCheck:
                        var off = Updater.OffReason(KitDir, s_gameFolder);
                        if (off != null) { Ui.Message(off); break; }
                        if (check == null || check.IsCompleted) check = Task.Run(() => Fetch(have));
                        release = Ui.Wait("Checking for updates", () => check.Result);
                        if (release == null) Ui.Message("Couldn't check for updates. Check your internet connection and try again.");
                        else if (!release.Newer) Ui.Message($"No newer release is available. The latest release is {release.Version}.");
                        else if (!release.Available) Ui.Message($"Version {release.Version} does not have a Windows download yet.");
                        else if (OfferDownload(release, have, status)) return;
                        break;
                    case ItemRemove:
                        if (Remove(status)) return;
                        break;
                    case ItemPhrases:
                        new PhraseEditor(s_gameFolder, KitDir).Run();
                        break;
                    case ItemDetails:
                        Ui.Document(ItemDetails, Details(status));
                        break;
                    case ItemLogs:
                        OpenLogs();
                        break;
                    case ItemReadMe:
                        Ui.ReadFile(ItemReadMe, ReadMe);
                        break;
                    default:
                        return;
                }
            }
        }

        private static bool OfferDownload(Release release, string have, Status status) =>
            Ui.Ask(Offer(release, have) + "\n\nDownload and install it now? Hearthstone must be closed.", "Not now", "Update") == "Update" &&
            DownloadAndUpdate(release, false, fresh: !status.Installed, expected: status);

        private static void OpenLogs()
        {
            var folder = Path.Combine(s_gameFolder, "Accessibility", "HearthstoneAccess");
            var files = new Dictionary<string, string> {
                { "App log", AppLog.FileName },
                { "Installation log", Path.Combine(folder, "install.log") },
                { "Helper log", Path.Combine(folder, "helper.log") },
                { "Mod log", Path.Combine(folder, "HearthstoneAccess.log") }
            };
            var choices = files.Where(f => File.Exists(f.Value)).Select(f => f.Key).ToArray();
            if (choices.Length == 0) { Ui.Message("No logs are available yet."); return; }
            var choice = Ui.Choose(choices, "Open a log", "Open", "Back");
            if (choice != null) Ui.ReadFile(choice, files[choice]);
        }

        // Repair means the installed build even when the player opened a different download.
        private static bool RepairInstalled(Status status)
        {
            if (!EnsureGameClosed()) return false;
            var acc = Path.Combine(s_gameFolder, "Accessibility");
            if (!StillCurrent(status)) return false;
            var kit = KitDir;
            if (status.DifferentBuild || UpdateHere(status) || OlderThanInstalled(status))
            {
                kit = Path.Combine(acc, "Hearthstone Maccess app", "files");
                // Use only the matching copy whose tools agree with the helper's protected kit.
                var safe = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "Hearthstone Access", "kit");
                foreach (string tool in new[] { "hsa-windows.ps1", "hsa-patcher.exe" })
                {
                    var expected = FileHash(Path.Combine(safe, tool));
                    if (expected == null || FileHash(Path.Combine(kit, tool)) != expected)
                    {
                        Ui.Message("Couldn't verify the installed repair tools. Open the installer that matches the installed build.");
                        return false;
                    }
                }
            }
            var repairHash = BuildHash(kit);
            if (repairHash == null || !File.Exists(Path.Combine(kit, "VERSION")) ||
                File.ReadAllText(Path.Combine(kit, "VERSION")).Trim() != status.InstalledVersion ||
                (status.InstalledHash != null && repairHash != status.InstalledHash))
            {
                Ui.Message("Couldn't verify the installed build. Use a matching download to repair it.");
                return false;
            }
            if (status.InstalledHash == null &&
                Ui.Ask($"The installed mod file is missing or unreadable. Repair with version {status.InstalledVersion}, build {BuildId(repairHash)}? Your settings are kept.",
                    "Cancel", "Repair") != "Repair") return false;
            if (kit == KitDir && status.ChangedTools &&
                Ui.Ask($"Repair keeps mod build {BuildId(status.InstalledHash)} and replaces the installer files with this copy. Continue?",
                    "Cancel", "Repair") != "Repair") return false;
            return InstallNow(true, false, repairKit: kit, expected: status);
        }
    }
}
