using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

// Updates of the mod itself, as the Mac app does them (app/src/update.sh): the latest release on the project's GitHub
// page (update-repo.txt in the files folder), Hearthstone-Maccess-for-Windows.zip checked against SHA256SUMS.txt,
// unpacked in the temporary folder; the new app then installs itself. Nothing about the player is sent. A file named
// no-update-check in the Accessibility folder turns this off. (Versions up to Rewrite 0.4.1 update from
// Hearthstone-Access-for-Windows.zip: build-windows.sh makes both.)
namespace HearthstoneAccessApp
{
    internal sealed class Release
    {
        public string Version;          // "37.2"
        public bool Newer;
        public bool Available => Newer && Assets.ContainsKey(Updater.Asset) && Assets.ContainsKey(Updater.Sums);
        public string Notes = "";
        public string Page = "";
        public Dictionary<string, string> Assets = new Dictionary<string, string>();
    }

    internal static class Updater
    {
        internal const string Asset = "Hearthstone-Maccess-for-Windows.zip";
        internal const string Sums = "SHA256SUMS.txt";

        internal static string Repo(string kitDir)
        {
            try
            {
                var repo = File.ReadAllText(Path.Combine(kitDir, "update-repo.txt")).Trim();
                return Regex.IsMatch(repo, @"^[A-Za-z0-9._-]+/[A-Za-z0-9._-]+$") ? repo : null;
            }
            catch
            {
                return null;
            }
        }

        // Why checks are off, or null when they're on
        internal static string OffReason(string kitDir, string gameFolder)
        {
            if (Repo(kitDir) == null) return "This copy of Hearthstone Maccess can't check for a newer version: it was built without a release page.";
            if (gameFolder != null && File.Exists(Path.Combine(gameFolder, "Accessibility", "no-update-check")))
                return "Checking for a newer version is turned off (the file no-update-check in the Accessibility folder).";
            return null;
        }

        // The number in "v37.2", "Hearthstone Maccess 37.2" or "Hearthstone Access Rewrite 0.4.1"
        internal static Version Number(string label)
        {
            var m = Regex.Match(label ?? "", @"\d+(\.\d+)+");
            return m.Success && System.Version.TryParse(m.Value, out var result) ? result : null;
        }

        // The current 37.2 supersedes the first three patches. Keep actual
        // labels and download URLs intact and apply this only to ordering.
        internal static bool IsNewer(Version candidate, Version current)
        {
            if (candidate == null) return false;
            if (current == null) return true;
            var renamed = new Version(37, 2);
            bool EarlierPatch(Version v) => v.Major == 37 && v.Minor == 2 &&
                v.Build >= 1 && v.Build <= 3 && v.Revision == -1;
            if (candidate == renamed && EarlierPatch(current)) return true;
            if (current == renamed && EarlierPatch(candidate)) return false;
            return candidate > current;
        }

        // Don't hold up the local installer for a long offline check. Keep longer limits for downloads.
        private sealed class TimedClient : WebClient
        {
            public bool Checking;
            protected override WebRequest GetWebRequest(Uri address)
            {
                var request = base.GetWebRequest(address);
                request.Timeout = Checking ? 6000 : 30000;
                if (request is HttpWebRequest http)
                {
                    http.ReadWriteTimeout = Checking ? 6000 : 60000;
                }
                return request;
            }
        }

        private static WebClient Client(bool api)
        {
            ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
            var client = new TimedClient { Checking = api, Encoding = System.Text.Encoding.UTF8 };
            client.Headers[HttpRequestHeader.UserAgent] = "HearthstoneAccess";
            if (api) client.Headers[HttpRequestHeader.Accept] = "application/vnd.github+json";
            return client;
        }

        // The latest release, or null when GitHub couldn't be reached
        internal static Release Fetch(string repo, string haveLabel)
        {
            string json;
            AppLog.Write($"asking GitHub for the latest release of {repo}");
            using (var client = Client(true))
            {
                json = client.DownloadString($"https://api.github.com/repos/{repo}/releases/latest");
            }
            var release = new JavaScriptSerializer { MaxJsonLength = int.MaxValue }.Deserialize<Dictionary<string, object>>(json);
            if (release == null || (release.TryGetValue("draft", out var d) && d is bool draft && draft) ||
                (release.TryGetValue("prerelease", out var p) && p is bool pre && pre))
            {
                return null;
            }
            var latest = Number(release.TryGetValue("tag_name", out var tag) ? tag as string : null);
            if (latest == null) return null;
            var have = Number(haveLabel);
            var result = new Release
            {
                Version = latest.ToString(),
                Newer = IsNewer(latest, have),
                Page = release.TryGetValue("html_url", out var page) ? page as string ?? "" : "",
            };
            // Only files on the release's own page, under the name the project has on GitHub now (it may have been
            // renamed since this copy was built; GitHub answers for the old name too)
            var own = Regex.Match(result.Page, @"^(https://github\.com/[^/]+/[^/]+/releases/)tag/");
            if (!own.Success) return null;
            var prefix = own.Groups[1].Value + "download/";
            if (release.TryGetValue("assets", out var assets) && assets is System.Collections.IEnumerable list)
            {
                foreach (var item in list.OfType<Dictionary<string, object>>())
                {
                    var name = item.TryGetValue("name", out var n) ? n as string : null;
                    var url = item.TryGetValue("browser_download_url", out var u) ? u as string : null;
                    if (name != null && url != null && url.StartsWith(prefix) && Regex.IsMatch(name, @"^[A-Za-z0-9._-]+$"))
                    {
                        result.Assets[name] = url;
                    }
                }
            }
            // The notes, for a dialog: the "What's new" section when there is one, without Markdown marks
            var body = ((release.TryGetValue("body", out var b) ? b as string : null) ?? "").Replace("\r", "");
            var section = Regex.Match(body, @"^#+\s*What.s new[^\n]*\n([\s\S]*?)(?=^#+\s|\z)", RegexOptions.Multiline | RegexOptions.IgnoreCase);
            if (section.Success) body = section.Groups[1].Value;
            body = Regex.Replace(body, @"^#+\s*", "", RegexOptions.Multiline);
            body = Regex.Replace(body, @"\*\*|__|`", "");
            body = Regex.Replace(body, @"\[([^\]]*)\]\([^)]*\)", "$1");
            body = Regex.Replace(body, @"\n{3,}", "\n\n").Trim();
            if (body.Length > 700) body = Regex.Replace(body.Substring(0, 700), @"\s+\S*$", "") + " …";
            result.Notes = body;
            AppLog.Write($"latest release {result.Version} ({(result.Newer ? "newer than" : "not newer than")} {haveLabel}); files: {string.Join(", ", result.Assets.Keys)}");
            return result;
        }

        // Downloads and checks the Windows zip and unpacks it. Returns the new app's exe, or throws with a reason.
        internal static string Download(Release release, Action<string> report)
        {
            if (!release.Assets.TryGetValue(Asset, out var url) || !release.Assets.TryGetValue(Sums, out var sumsUrl))
            {
                throw new Exception($"Version {release.Version} has no Windows download yet.");
            }
            var folder = Path.Combine(Path.GetTempPath(), "Hearthstone Maccess update", release.Version);
            try
            {
                if (Directory.Exists(folder)) Directory.Delete(folder, true);
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                // The app from an earlier download is still open in it
                folder += " " + Guid.NewGuid().ToString("N").Substring(0, 8);
            }
            Directory.CreateDirectory(folder);
            var zip = Path.Combine(folder, Asset);
            string sums;
            using (var client = Client(false))
            {
                AppLog.Write("downloading " + sumsUrl);
                sums = client.DownloadString(sumsUrl);
                AppLog.Write("downloading " + url);
                client.DownloadFile(url, zip);
                AppLog.Write($"downloaded {new FileInfo(zip).Length} bytes");
            }
            report("Verifying the download.");
            string expected = null;
            foreach (var line in sums.Replace("\r", "").Split('\n'))
            {
                var f = Regex.Split(line.Trim(), @"\s+");
                if (f.Length >= 2 && f[1].TrimStart('*') == Asset) expected = f[0].ToLowerInvariant();
            }
            string actual;
            using (var sha = SHA256.Create())
            using (var stream = File.OpenRead(zip))
            {
                actual = string.Concat(sha.ComputeHash(stream).Select(x => x.ToString("x2")));
            }
            if (expected == null || expected != actual)
            {
                throw new Exception("The download doesn't match its checksum, so it wasn't used.");
            }
            report("Unpacking the update.");
            var unpacked = Path.Combine(folder, "unpacked");
            ZipFile.ExtractToDirectory(zip, unpacked);
            AppLog.Write("checksum matches; unpacked in " + unpacked);
            var exe = Directory.GetFiles(unpacked, "Hearthstone Maccess.exe", SearchOption.AllDirectories).FirstOrDefault();
            if (exe == null || !File.Exists(Path.Combine(Path.GetDirectoryName(exe), "files", "hsa-windows.ps1")))
            {
                throw new Exception("The download doesn't hold the Hearthstone Maccess app.");
            }
            return exe;
        }
    }
}
