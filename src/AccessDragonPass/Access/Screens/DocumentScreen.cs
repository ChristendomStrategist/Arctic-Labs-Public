using System.Collections.Generic;
using AccessDragonPass.Game;
using AccessDragonPass.Input;
using AccessDragonPass.Ui;

namespace AccessDragonPass.Access.Screens
{
    /// <summary>
    /// The manual, myths and other HTML pages. The game shows them in an
    /// embedded browser; we learn the page from <see cref="WebViewHook"/> and
    /// read the same file from disk, one block per stop.
    /// </summary>
    internal sealed class DocumentScreen : ScreenHandler
    {
        private readonly string _fallbackTitle;
        private HtmlDoc _doc;
        private readonly Stack<string> _history = new Stack<string>();
        private string _gameUrl;

        public DocumentScreen(string fallbackTitle) { _fallbackTitle = fallbackTitle; }

        public override string Title(ScreenContext ctx) => _doc?.Title ?? _fallbackTitle;

        public override string Intro(ScreenContext ctx)
        {
            if (_doc == null) return Loc.Get("doc_missing");
            var first = _doc.Blocks.Find(b => !b.IsHeading || b.Level > 1);
            return first?.Text ?? "";
        }

        public override void Tick(ScreenContext ctx, AccessController ac)
        {
            _ac = ac;
            string url = WebViewHook.TakeNewUrl();
            if (url == null && _doc == null) url = WebViewHook.LastUrl;
            if (url == null || url == _gameUrl) return;
            _gameUrl = url;
            _history.Clear();
            Open(HtmlDoc.UrlToPath(url), ac);
        }

        public override bool IsReady(ScreenContext ctx, List<Item> items) => _doc != null;

        public override bool AutoReadParagraphs => false;

        /// <summary>A page is not a question: number keys and choice counts do not apply.</summary>
        public override List<Item> Choices(ScreenContext ctx, List<Item> items) => new List<Item>();

        /// <summary>Start on the paragraph the intro just read, so Down continues from there.</summary>
        public override int InitialFocus(ScreenContext ctx, List<Item> items)
        {
            string intro = Intro(ctx);
            return items.FindIndex(i => i.Label == intro);
        }

        private void Open(string path, AccessController ac)
        {
            var doc = HtmlDoc.Load(path);
            Log.Info($"document: {path} -> {(doc == null ? "missing" : doc.Blocks.Count + " blocks")}");
            if (doc == null) return;
            _doc = doc;
            ac.RequestAnnounce();
        }

        public override List<Item> BuildItems(ScreenContext ctx)
        {
            var items = new List<Item>();
            if (_doc != null)
            {
                int n = 0;
                foreach (var b in _doc.Blocks)
                {
                    items.Add(new Item
                    {
                        Kind = b.IsHeading ? ItemKind.Heading : ItemKind.Text,
                        Label = b.Text,
                        Key = "doc" + n++,
                        Node = ctx.Active,
                    });
                    foreach (var l in b.Links)
                    {
                        string target = l.Href;
                        items.Add(new Item
                        {
                            Kind = ItemKind.Link,
                            Label = l.Text,
                            Key = "link" + n++,
                            Node = ctx.Active,
                            Activate = () => FollowLink(target),
                        });
                    }
                }
            }
            // The game's own buttons (page turning, contents, close) go last.
            foreach (var it in ItemBuilder.Build(ctx.Active))
                if (it.Actionable) items.Add(it);
            return items;
        }

        private AccessController _ac;

        private void FollowLink(string path)
        {
            if (_doc != null) _history.Push(_doc.Path);
            Open(path, _ac);
        }

        public override bool HandleKey(ScreenContext ctx, AccessController ac, KeyPress key)
        {
            _ac = ac;
            if (key.IsCtrl(0x28)) { JumpHeading(ac, +1); return true; }   // Ctrl+Down
            if (key.IsCtrl(0x26)) { JumpHeading(ac, -1); return true; }   // Ctrl+Up
            if (key.Is(0x08))                                               // Backspace
            {
                if (_history.Count == 0) Speech.Say(Loc.Get("doc_no_back"));
                else Open(_history.Pop(), ac);
                return true;
            }
            return false;
        }

        private static void JumpHeading(AccessController ac, int dir)
        {
            var items = ac.Items;
            int start = items.IndexOf(ac.Focused);
            for (int i = start + dir; i >= 0 && i < items.Count; i += dir)
                if (items[i].Kind == ItemKind.Heading) { ac.SetFocusIndex(i); return; }
            Speech.Say(Loc.Get("doc_no_heading"));
        }

        public override string ReadAll(ScreenContext ctx, List<Item> items)
        {
            if (_doc == null) return base.ReadAll(ctx, items);
            var parts = new List<string>();
            foreach (var b in _doc.Blocks) parts.Add(b.Text);
            return TextUtil.Join(parts.ToArray());
        }

        public override string Help(ScreenContext ctx) => Loc.Get("doc_help");

        public override UiNode BackButton(ScreenContext ctx) => base.BackButton(ctx) ?? ctx.Find("ManualCloseMyth") ?? ctx.Find("MythCloseMyth");
    }
}
