using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;

namespace AccessDragonPass.Access
{
    /// <summary>
    /// A game HTML page (manual chapter, myth, help) split into readable
    /// blocks. The game's pages are simple: headings, paragraphs, a few lists
    /// and tables, and links to sibling files.
    /// </summary>
    internal sealed class HtmlDoc
    {
        internal sealed class Link
        {
            public string Text;
            public string Href;     // absolute file path, or null for external links
        }

        internal sealed class Block
        {
            public int Level;       // 1..6 for headings, 0 for body text
            public string Text;
            public readonly List<Link> Links = new List<Link>();
            public bool IsHeading => Level > 0;
        }

        public string Path;
        public string Title;
        public readonly List<Block> Blocks = new List<Block>();

        private static readonly Regex Tag = new Regex(@"<(/?)([a-zA-Z0-9]+)([^>]*)>", RegexOptions.Compiled);
        private static readonly Regex Href = new Regex("href\\s*=\\s*\"([^\"]*)\"", RegexOptions.Compiled | RegexOptions.IgnoreCase);
        private static readonly Regex Space = new Regex(@"\s+", RegexOptions.Compiled);

        public static HtmlDoc Load(string path)
        {
            if (path == null || !File.Exists(path)) return null;
            var doc = new HtmlDoc { Path = path };
            doc.Parse(File.ReadAllText(path, Encoding.UTF8));
            return doc;
        }

        /// <summary>Turn a web-view URL ("file://C:/.../Clan.html#x") into a local file path.</summary>
        public static string UrlToPath(string url)
        {
            if (string.IsNullOrEmpty(url)) return null;
            string s = url;
            int hash = s.IndexOf('#');
            if (hash >= 0) s = s.Substring(0, hash);
            if (s.StartsWith("file://", StringComparison.OrdinalIgnoreCase)) s = s.Substring(7);
            s = Uri.UnescapeDataString(s);
            // Marmalade drives: ram://, rom:// and raw:// all resolve to the game's data folder.
            foreach (string drive in new[] { "ram://", "rom://", "raw://", "rst://" })
                if (s.StartsWith(drive, StringComparison.OrdinalIgnoreCase))
                    s = System.IO.Path.Combine(Entry.GameDir, s.Substring(drive.Length).TrimStart('/'));
            s = s.Replace('/', '\\');
            while (s.StartsWith("\\") && s.Length > 2 && s[2] == ':') s = s.Substring(1);
            return s;
        }

        private void Parse(string html)
        {
            int bodyAt = html.IndexOf("<body", StringComparison.OrdinalIgnoreCase);
            var titleMatch = Regex.Match(html, "<title>(.*?)</title>", RegexOptions.IgnoreCase | RegexOptions.Singleline);
            if (titleMatch.Success) Title = Clean(titleMatch.Groups[1].Value);
            if (bodyAt >= 0) html = html.Substring(bodyAt);
            html = Regex.Replace(html, "<(script|style)[^>]*>.*?</\\1>", "", RegexOptions.IgnoreCase | RegexOptions.Singleline);

            var text = new StringBuilder();
            Block current = new Block();
            Link openLink = null;
            var linkText = new StringBuilder();
            int pos = 0;

            void Flush()
            {
                string t = Clean(text.ToString());
                text.Clear();
                if (t.Length > 0)
                {
                    current.Text = t;
                    Blocks.Add(current);
                }
                current = new Block();
            }

            foreach (Match m in Tag.Matches(html))
            {
                string between = html.Substring(pos, m.Index - pos);
                text.Append(between);
                if (openLink != null) linkText.Append(between);
                pos = m.Index + m.Length;

                bool closing = m.Groups[1].Value == "/";
                string name = m.Groups[2].Value.ToLowerInvariant();
                switch (name)
                {
                    case "h1": case "h2": case "h3": case "h4": case "h5": case "h6":
                        Flush();
                        if (!closing) current.Level = name[1] - '0';
                        break;
                    case "p": case "div": case "li": case "tr": case "blockquote": case "dd": case "dt":
                        Flush();
                        if (!closing && name == "li") text.Append("• ");
                        break;
                    case "br":
                        text.Append(' ');
                        break;
                    case "td": case "th":
                        if (!closing) text.Append(' ');
                        break;
                    case "a":
                        if (!closing)
                        {
                            var h = Href.Match(m.Groups[3].Value);
                            openLink = new Link { Href = h.Success ? Resolve(h.Groups[1].Value) : null };
                            linkText.Clear();
                        }
                        else if (openLink != null)
                        {
                            openLink.Text = Clean(linkText.ToString());
                            if (openLink.Text.Length > 0 && openLink.Href != null) current.Links.Add(openLink);
                            openLink = null;
                        }
                        break;
                }
            }
            text.Append(html.Substring(pos));
            Flush();
            if (Title == null)
            {
                var h1 = Blocks.Find(b => b.Level == 1);
                Title = h1?.Text ?? System.IO.Path.GetFileNameWithoutExtension(Path);
            }
        }

        private string Resolve(string href)
        {
            if (string.IsNullOrEmpty(href) || href.StartsWith("#")) return null;
            if (href.StartsWith("http", StringComparison.OrdinalIgnoreCase) || href.StartsWith("mailto", StringComparison.OrdinalIgnoreCase)) return null;
            int hash = href.IndexOf('#');
            if (hash >= 0) href = href.Substring(0, hash);
            if (href.StartsWith("file://", StringComparison.OrdinalIgnoreCase)) return UrlToPath(href);
            try { return System.IO.Path.GetFullPath(System.IO.Path.Combine(System.IO.Path.GetDirectoryName(Path), Uri.UnescapeDataString(href))); }
            catch { return null; }
        }

        private static string Clean(string s) => Space.Replace(WebUtility.HtmlDecode(Tag.Replace(s, " ")), " ").Trim();
    }
}
