using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using VoiceOfTheFrontiers.Game;

namespace VoiceOfTheFrontiers.Access
{
    /// <summary>
    /// Arranges a busy screen's items into a tree, the way the game groups them:
    /// each game container (the tasks panel, the HUD, the event log, a list) is a
    /// group, and a long column is split into sections at its headings (the
    /// larger-font lines such as "Attributes" or "Skills"). Wrappers holding a
    /// single thing are skipped, one- and two-item groups are dissolved into
    /// their parent, and a container holding most of the screen is opened up so
    /// its parts sit at the top. Small screens (dialogs) stay a flat list.
    ///
    /// The result is the items in tree order with a Group item before each
    /// group's contents; Parent / Children / Depth describe the nesting.
    /// </summary>
    internal static class ScreenTree
    {
        /// <summary>Screens with at most this many items are left flat.</summary>
        public const int FlatLimit = 14;

        private const int MaxGroupDepth = 3;

        private sealed class TNode
        {
            public UiNode Container;              // the game node this group stands for
            public AccessItem Owner;              // an item with items inside it (a list row)
            public string Name, Key, Description;
            public bool StartOpen;
            public bool Keep;                     // never dissolved (lists, synthetic groups, sections)
            public List<AccessItem> MoreHeads;    // a heading drawn in two parts: the parts after the first
            public bool NoSections;               // rows laid out across column containers: read row by row, no heading sections
            public AccessItem HeadItem;           // the first line that became this group's name: put back if the group is dissolved
            public bool Summarized;               // named only by listing what it holds (no heading found)
            public bool NamedForContent;          // named by what it holds ("World", "Tasks")

            /// <summary>What this group holds once it is dissolved: its heading line (if it took one as its name), then its contents.</summary>
            public IEnumerable<object> Spill() => HeadItem == null ? Kids : new object[] { HeadItem }.Concat(Kids);
            public readonly List<object> Kids = new List<object>();   // TNode or AccessItem

            public IEnumerable<AccessItem> Leaves()
            {
                if (Owner != null) yield return Owner;
                foreach (var k in Kids)
                {
                    if (k is AccessItem a) yield return a;
                    else foreach (var l in ((TNode)k).Leaves()) yield return l;
                }
            }
        }

        private static readonly HashSet<string> Warned = new HashSet<string>();

        public static List<AccessItem> Build(ScreenModel m, List<AccessItem> items, Rtti rtti, out bool flat)
        {
            flat = true;
            Absorbed.Clear();
            foreach (var it in items) { it.Parent = null; it.Children = null; it.Depth = 0; }
            if (items.Count <= FlatLimit || m.Scene == null) return items;

            var root = new TNode { Container = m.Scene };
            var byNode = new Dictionary<UiNode, TNode>();
            byNode[m.Scene] = root;

            // Items whose node contains another item's node own those items (a list row and its star button).
            var itemByNode = new Dictionary<UiNode, AccessItem>();
            foreach (var it in items) if (it.Node != null && !itemByNode.ContainsKey(it.Node)) itemByNode[it.Node] = it;
            var owners = new HashSet<AccessItem>();
            foreach (var it in items)
                for (var p = it.Node?.Parent; p != null; p = p.Parent)
                    if (itemByNode.TryGetValue(p, out var o) && o != it) { owners.Add(o); break; }

            var synthetic = new Dictionary<int, TNode>();
            foreach (var it in items)
            {
                // The map's places and crew combat's positions are lists the model made; they are one group each.
                if (it.Region == 5000 || it.Region == 6000)
                {
                    if (!synthetic.TryGetValue(it.Region, out var g))
                    {
                        g = new TNode { Name = it.Region == 5000 ? "Places" : "Crew positions", Key = "syn:" + it.Region, StartOpen = true, Keep = true };
                        synthetic[it.Region] = g;
                        root.Kids.Add(g);
                    }
                    g.Kids.Add(it);
                    continue;
                }
                var parent = ParentFor(it, root, byNode, itemByNode, owners, m);
                if (owners.Contains(it))
                {
                    var own = GetOwnerNode(it, byNode, parent);
                    if (!parent.Kids.Contains(own)) parent.Kids.Add(own);
                }
                else parent.Kids.Add(it);
            }

            var order = new Dictionary<AccessItem, int>();
            for (int i = 0; i < items.Count; i++) order[items[i]] = i;
            Compress(root, m, rtti);
            RejoinRows(root, order);
            OpenUpDominant(root);
            // A dialog the game raises inside the HUD (the Warnings list) is laid out like the HUD: no heading sections.
            bool inHud = m.Root != null && (IsHud(m.Root) || m.Root.Ancestor(IsHud) != null);
            if (!inHud) Sections(root, m.Title);
            OpenUpSectionHolders(root);
            Name(root, m, rtti);
            PullContacts(root);
            LiftMenus(root);
            LoneKids(root);
            LimitDepth(root, 0);

            // A "tree" whose top level is still just a few loose items is a flat list after all.
            if (!root.Kids.Any(k => k is TNode t && (t.Kids.Count > 0))) return items;

            var result = new List<AccessItem>(items.Count + 16);
            Emit(root, null, -1, result);
            // Nor may anything be listed twice (a bug in the rules above would make focus loop).
            var seen = new HashSet<AccessItem>();
            var twice = result.Where(a => !seen.Add(a)).ToList();
            if (twice.Count > 0)
            {
                string warning = "tree: listed twice, dropped: " + string.Join(" | ", twice.Select(x => x.Label));
                if (Warned.Count > 200) Warned.Clear();
                if (Warned.Add(warning)) Log.Warn(warning);
                var kept = new HashSet<AccessItem>();
                result = result.Where(a => kept.Add(a)).ToList();
                foreach (var g in result.Where(a => a.Children != null)) g.Children = g.Children.Distinct().ToList();
            }
            // Nothing may be lost to the grouping: anything the rules above dropped
            // (a bug) is still listed, at the top level.
            var placed = new HashSet<AccessItem>(result);
            var missing = items.Where(it => !placed.Contains(it) && !Named(it) && !Absorbed.Contains(it)).ToList();
            if (missing.Count > 0)
            {
                string warning = $"tree: {missing.Count} item(s) not placed, listed at the top: " + string.Join(" | ", missing.Select(x => x.Label));
                if (Warned.Count > 200) Warned.Clear();
                if (Warned.Add(warning)) Log.Warn(warning);   // once, not on every read of the same screen
                foreach (var it in missing) { it.Parent = null; it.Depth = 0; result.Add(it); }
            }
            flat = false;
            return result;

            // Headings that became a group's name are not missing: the group says them.
            bool Named(AccessItem it) => it.Kind == ItemKind.Text && !string.IsNullOrEmpty(it.Label) && result.Any(g => g.Kind == ItemKind.Group && g.Label != null
                                                                                  && g.Label.IndexOf(it.Label, StringComparison.OrdinalIgnoreCase) >= 0);
        }

        // ------------------------------------------------------------------ building

        /// <summary>The group an item goes in: the chain of game containers above it, created as needed.</summary>
        private static TNode ParentFor(AccessItem it, TNode root, Dictionary<UiNode, TNode> byNode,
                                       Dictionary<UiNode, AccessItem> itemByNode, HashSet<AccessItem> owners, ScreenModel m)
        {
            var n = it.Node;
            if (n == null || n == m.Scene || n == m.Screen || n == m.Root) return root;
            var chain = new List<UiNode>();
            // From the presented root down: a dialog the game hangs off the HUD layer is still its own screen.
            for (var p = n.Parent; p != null && p != m.Scene && p != m.Root; p = p.Parent) chain.Add(p);
            chain.Reverse();
            TNode cur = root;
            foreach (var c in chain)
            {
                if (itemByNode.TryGetValue(c, out var owner) && owners.Contains(owner))
                {
                    cur = GetOwnerNode(owner, byNode, cur);
                    continue;
                }
                // A grid row (crew cards three to a row) is not a group: its cards belong to the list.
                if (c.Kind == NodeKind.Cell && !itemByNode.ContainsKey(c)) continue;
                if (!byNode.TryGetValue(c, out var t))
                {
                    t = new TNode { Container = c, Key = "g:" + c.Addr.ToString("X8") };
                    // Lists and the game's named panels (the HUD, the event log) are always groups of their own.
                    if (c.Kind == NodeKind.Table || ContainerNames.ContainsKey(Rtti.Short(c.Class) ?? "")) t.Keep = true;
                    byNode[c] = t;
                    cur.Kids.Add(t);
                }
                cur = t;
            }
            return cur;
        }

        private static TNode GetOwnerNode(AccessItem owner, Dictionary<UiNode, TNode> byNode, TNode parent)
        {
            if (byNode.TryGetValue(owner.Node, out var t)) return t;
            t = new TNode { Container = owner.Node, Owner = owner, Key = "i:" + owner.Node.Addr.ToString("X8"), Keep = true };
            byNode[owner.Node] = t;
            return t;
        }

        /// <summary>Skip one-thing wrappers; dissolve groups too small to be worth opening.</summary>
        private static void Compress(TNode t, ScreenModel m, Rtti rtti)
        {
            foreach (var k in t.Kids.OfType<TNode>()) Compress(k, m, rtti);
            var kids = new List<object>();
            foreach (var k0 in t.Kids)
            {
                object k = k0;
                if (k is TNode g0 && g0.Owner == null)
                {
                    var g = Collapse(g0);
                    k = g;
                    if (g.Kids.Count == 0) continue;
                    bool tiny = g.Kids.Count == 1 && g.Name == null
                                || !g.Keep && g.Kids.Count <= 2
                                || !g.Keep && g.Kids.Count <= 3 && g.Kids.All(x => x is AccessItem a && a.Kind == ItemKind.Text)
                                || !g.Keep && IsLine(g);
                    if (tiny) { kids.AddRange(g.Kids); continue; }
                }
                kids.Add(k);
            }
            t.Kids.Clear();
            t.Kids.AddRange(kids);
        }

        /// <summary>
        /// A few items on one row with a line of text among them (minus, "20% Volume",
        /// plus) are a single line of the screen, not a group. A row of buttons
        /// alone is a menu bar and stays a group.
        /// </summary>
        private static bool IsLine(TNode g)
        {
            if (g.Kids.Count > 4 || !g.Kids.All(x => x is AccessItem)) return false;
            var items = g.Kids.Cast<AccessItem>().ToList();
            if (!items.Any(a => a.Kind == ItemKind.Text) || items.Any(a => a.Node == null)) return false;
            if (items.Count(a => a.Node.Kind == NodeKind.Sprite) >= 2) return false;   // a row of pictures (component slots) is a row, not a line
            float y = items[0].Node.WorldY;
            return items.All(a => Math.Abs(a.Node.WorldY - y) < 20);
        }

        /// <summary>
        /// A group that only wraps another group is one group: a plain wrapper gives
        /// way to what it wraps; a named panel (the HUD) keeps its name and takes the
        /// wrapped layer's contents.
        /// </summary>
        private static TNode Collapse(TNode g)
        {
            while (g.Owner == null && g.Kids.Count == 1 && g.Kids[0] is TNode inner && inner.Owner == null)
            {
                if (!g.Keep || inner.Container?.Kind == NodeKind.Table) { g = inner; continue; }
                g.Kids.Clear();
                g.Kids.AddRange(inner.Kids);
                if (g.Name == null) g.Name = inner.Name;
            }
            return g;
        }

        /// <summary>
        /// Some screens lay out rows (priority A: Edit, Move, Lock, its value) but
        /// build them a column at a time: every Edit button in one container, every
        /// Lock in another. Groups whose items sit on the same three or more rows are
        /// such column slices: they are dissolved and their items put back in reading
        /// order, row by row, as the flat list reads them.
        /// </summary>
        private static void RejoinRows(TNode t, Dictionary<AccessItem, int> order)
        {
            foreach (var k in t.Kids.OfType<TNode>()) RejoinRows(k, order);
            // Candidates: plain groups (however nested) of at least three things, holding no list or named panel.
            bool Plain(TNode g) => g.Owner == null && !g.Keep && g.Kids.OfType<TNode>().All(Plain);
            var cols = t.Kids.OfType<TNode>().Where(g => Plain(g) && g.Leaves().Count(a => a.Node != null) >= 3).ToList();
            if (cols.Count == 0) return;
            List<(float lo, float hi)> Rows(TNode g) => g.Leaves().Where(a => a.Node != null).Select(a => (a.Node.Bottom, a.Node.Top)).ToList();
            bool Meets((float lo, float hi) p, (float lo, float hi) q) => p.lo <= q.hi + 12 && q.lo <= p.hi + 12;
            bool Aligned(TNode a, TNode b)
            {
                var ya = Rows(a); var yb = Rows(b);
                if (ya.Select(y => (int)Math.Round((y.lo + y.hi) / 40f)).Distinct().Count() < 3) return false;   // one row: a menu bar
                if (yb.Select(y => (int)Math.Round((y.lo + y.hi) / 40f)).Distinct().Count() < 3) return false;
                int hitA = ya.Count(y => yb.Any(z => Meets(y, z)));
                int hitB = yb.Count(y => ya.Any(z => Meets(y, z)));
                return hitA * 10 >= ya.Count * 8 && hitB * 10 >= yb.Count * 8;
            }
            var slices = new HashSet<TNode>();
            for (int i = 0; i < cols.Count; i++)
                for (int j = i + 1; j < cols.Count; j++)
                    if (Aligned(cols[i], cols[j])) { slices.Add(cols[i]); slices.Add(cols[j]); }
            // A small group whose items alternate with loose lines here (three "Change"
            // buttons, each above the setting it changes) is a column slice too.
            var loose = t.Kids.OfType<AccessItem>().Select(a => order.TryGetValue(a, out int i) ? i : -1).Where(i => i >= 0).ToList();
            foreach (var g in cols)
            {
                var idx = g.Leaves().Select(a => order.TryGetValue(a, out int i) ? i : -1).Where(i => i >= 0).ToList();
                if (idx.Count == 0 || idx.Count > 6) continue;
                int lo = idx.Min(), hi = idx.Max();
                if (loose.Count(i => i > lo && i < hi) >= 2) slices.Add(g);
            }
            if (slices.Count == 0) return;
            var kids = new List<object>();
            foreach (var k in t.Kids)
                if (k is TNode g && slices.Contains(g)) kids.AddRange(g.Leaves()); else kids.Add(k);
            int First(object k) => k is AccessItem a ? (order.TryGetValue(a, out int i) ? i : int.MaxValue)
                                                     : ((TNode)k).Leaves().Select(l => order.TryGetValue(l, out int i) ? i : int.MaxValue).DefaultIfEmpty(int.MaxValue).Min();
            t.Kids.Clear();
            t.Kids.AddRange(kids.OrderBy(First));
            t.NoSections = true;
        }

        /// <summary>A container holding most of what the screen shows is the screen itself: its parts go to the top.</summary>
        private static void OpenUpDominant(TNode root)
        {
            for (int guard = 0; guard < 6; guard++)
            {
                int total = root.Leaves().Count();
                var big = root.Kids.OfType<TNode>().FirstOrDefault(g => g.Owner == null && !g.Keep && g.Leaves().Count() * 10 >= total * 6);
                if (big == null) return;
                int at = root.Kids.IndexOf(big);
                root.Kids.RemoveAt(at);
                root.Kids.InsertRange(at, big.Kids);
            }
        }

        private static void LimitDepth(TNode t, int depth)
        {
            var kids = new List<object>();
            foreach (var k in t.Kids)
            {
                if (k is TNode g)
                {
                    LimitDepth(g, depth + 1);
                    if (g.Owner == null && !g.Keep && depth + 1 >= MaxGroupDepth) { kids.AddRange(g.Spill()); continue; }
                }
                kids.Add(k);
            }
            t.Kids.Clear();
            t.Kids.AddRange(kids);
        }

        /// <summary>
        /// A long run of lines with headings in a larger font (a stats column):
        /// each heading starts a section holding what follows it.
        /// </summary>
        private static void Sections(TNode t, string title)
        {
            foreach (var k in t.Kids.OfType<TNode>()) Sections(k, title);
            if (t.Owner != null || t.Kids.Count < 5 || t.NoSections) return;
            // The HUD is a dashboard, not a column: its bigger labels (the captain's name) head nothing.
            if (t.Container != null && ContainerNames.ContainsKey(Rtti.Short(t.Container.Class) ?? "")) return;
            // The body font is measured over everything in the group (the values may sit a level down, between their buttons).
            float body = BodyLineHeight(t.Leaves());
            if (body <= 0) return;
            bool IsHeading(object o) => o is AccessItem a && LooksLikeHeading(a, body)
                && !string.Equals(a.Label, title, StringComparison.OrdinalIgnoreCase);   // the screen's own title heads the screen, not a section
            // One big line alone (a contact's name, a panel's title) heads nothing: sections come in twos or more.
            int headings = t.Kids.Count(IsHeading);
            if (headings < 2 || headings * 2 > t.Kids.Count) return;

            var kids = new List<object>();
            TNode section = null, prev = null;
            foreach (var k in t.Kids)
            {
                if (IsHeading(k))
                {
                    var h = (AccessItem)k;
                    var lastHead = section?.MoreHeads?.LastOrDefault()?.Node ?? section?.Container;
                    if (section != null && section.Kids.Count == 1 && Math.Abs(h.Node.WorldY - section.Container.WorldY) < 8
                        && h.Node.Left - lastHead.Right < 60)
                    {
                        // A heading drawn in two parts on one row ("Pilot" and "[Rank 1]") is one heading.
                        section.Name += ", " + h.Label;
                        (section.MoreHeads = section.MoreHeads ?? new List<AccessItem>()).Add(h);
                        continue;
                    }
                    prev = section;
                    section = new TNode { Container = h.Node, Name = h.Label, Description = h.Description, Key = "s:" + h.Node.Addr.ToString("X8"), Keep = true };
                    section.Kids.Add(h);   // kept as the first line until naming takes it as the name
                    kids.Add(section);
                    continue;
                }
                // A panel of its own that starts with a heading of the same kind (the next conflict,
                // drawn in a box of its own) is the section's peer, not part of it.
                if (section != null && k is TNode peer && peer.Owner == null && peer.Kids.FirstOrDefault() is AccessItem ph && IsHeading(ph))
                {
                    section = null;
                    kids.Add(k);
                    continue;
                }
                // A heading owns what is drawn under it: a line wholly above it that is read after it,
                // on a row of the section before (its right-hand column), belongs to that section.
                if (section != null && prev != null && k is AccessItem above && above.Node != null && above.Node.Bottom > section.Container.Top + 2
                    && prev.Kids.OfType<AccessItem>().Any(p => p.Node != null && Math.Abs(p.Node.WorldY - above.Node.WorldY) <= 10))
                {
                    prev.Kids.Add(k);
                    continue;
                }
                if (section != null) section.Kids.Add(k); else kids.Add(k);
            }
            // The dialog's own closing buttons (Save, Close) come after the last section, not in it.
            // Nor does anything else drawn away from its column that falls after it in reading
            // order (a name field at the foot of the page); a group there (the screen's
            // navigation menu, lifted to the top later) is looked past.
            if (kids.Count > 0 && kids[kids.Count - 1] is TNode last && IsSection(last))
            {
                int at = kids.IndexOf(last) + 1;
                for (int j = last.Kids.Count - 1; j >= 1; j--)
                {
                    var tail = last.Kids[j];
                    if (tail is TNode g)
                    {
                        if (!g.Leaves().All(a => OutsideColumn(a.Node, g, last))) continue;
                    }
                    else
                    {
                        var end = (AccessItem)tail;
                        if (!(end.IsCloser || Closing.Contains(end.Label ?? "") || OutsideColumn(end.Node, end, last) || ActionAfterText(end, last))) break;
                    }
                    last.Kids.RemoveAt(j);
                    kids.Insert(at, tail);
                }
            }
            // A heading with nothing under it stays a plain line; a heading that is only
            // the caption of the one control under it (a slider's) is not a section.
            for (int i = 0; i < kids.Count; i++)
                if (kids[i] is TNode s && s.Name != null && s.Key.StartsWith("s:", StringComparison.Ordinal))
                {
                    s.Kids.RemoveAt(0);
                    if (s.Kids.Count == 0)
                    {
                        // Nothing under it: the heading (every part of it) goes back as plain lines.
                        kids[i] = t.Kids.OfType<AccessItem>().First(a => a.Node == s.Container);
                        if (s.MoreHeads != null) { kids.InsertRange(i + 1, s.MoreHeads); i += s.MoreHeads.Count; }
                    }
                    else if (s.Kids.Count <= 2 && s.Kids.Any(x => x is AccessItem a && string.Equals(a.Label, s.Name, StringComparison.OrdinalIgnoreCase)))
                    {
                        kids.RemoveAt(i);
                        kids.InsertRange(i, s.Kids);
                        i += s.Kids.Count - 1;
                    }
                    else s.HeadItem = t.Kids.OfType<AccessItem>().First(a => a.Node == s.Container);   // put back if the section is dissolved
                }
            t.Kids.Clear();
            t.Kids.AddRange(kids);
        }

        // Items the tree reads as part of another (a heading joined to its one line).
        private static readonly HashSet<AccessItem> Absorbed = new HashSet<AccessItem>();

        /// <summary>
        /// A group named by its heading that holds a single thing is not worth opening:
        /// over one line it reads as one line ("Effects Summary: +5% All Accuracy, ..."),
        /// over one control or group the heading goes back to being a plain line before it.
        /// </summary>
        private static void LoneKids(TNode t)
        {
            foreach (var k in t.Kids.OfType<TNode>()) LoneKids(k);
            for (int i = 0; i < t.Kids.Count; i++)
            {
                if (!(t.Kids[i] is TNode g) || g.Owner != null || g.Kids.Count != 1 || g.HeadItem == null || g.Container?.Kind == NodeKind.Table) continue;
                if (g.Kids[0] is AccessItem line && line.Kind == ItemKind.Text)
                {
                    var joined = line.WithLabel(g.Name.TrimEnd(':', ' ') + ": " + line.Label);
                    if (joined.Description == null) joined.Description = g.Description;
                    t.Kids[i] = joined;
                    Absorbed.Add(line); Absorbed.Add(g.HeadItem);
                    if (g.MoreHeads != null) Absorbed.UnionWith(g.MoreHeads);
                }
                else
                {
                    var spill = g.Spill().ToList();
                    if (g.MoreHeads != null) spill.InsertRange(1, g.MoreHeads);
                    t.Kids.RemoveAt(i);
                    t.Kids.InsertRange(i, spill);
                    i += spill.Count - 1;
                }
            }
        }

        private static readonly HashSet<string> Closing = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "Save", "Close", "Cancel", "Back", "Done", "OK", "Accept", "Confirm", "Continue", "Reset", "Exit without Saving",
        };

        /// <summary>A button after a section of nothing but text ("Select Difficulty" below the Rewards) is the screen's action.</summary>
        private static bool ActionAfterText(AccessItem end, TNode section) =>
            end.Actionable && section.Kids.TakeWhile(k => k != end).Skip(1).All(k => k is AccessItem a && a.Kind == ItemKind.Text);

        /// <summary>
        /// An item drawn to the side of a section's column (a dialog button below both
        /// columns) is not part of it. The column is what comes before <paramref name="kid"/>
        /// (the item, or the group holding it) in the section.
        /// </summary>
        private static bool OutsideColumn(UiNode end, object kid, TNode section)
        {
            var rest = section.Kids.TakeWhile(k => k != kid).OfType<AccessItem>().Where(a => a.Node != null).ToList();
            if (rest.Count < 2 || end == null) return false;
            float l = rest.Min(a => a.Node.Left), r = rest.Max(a => a.Node.Right);
            if (end.WorldX < l || end.WorldX > r) return true;
            // Clear of the column the heading and its first line make: several strays at the
            // bottom of a page (a name field, the XP line) otherwise widen the column for each other.
            float hl = Math.Min(rest[0].Node.Left, rest[1].Node.Left), hr = Math.Max(rest[0].Node.Right, rest[1].Node.Right);
            return end.Right < hl - 20 || end.Left > hr + 20;
        }

        /// <summary>
        /// The height of one line of a label: a label holding three lines ("8 Strength /
        /// 8 Quickness / 20 Fortitude") is three body lines, not one tall one.
        /// </summary>
        private static float LineHeight(AccessItem a)
        {
            if (a.Node == null) return 0;
            int lines = (a.Node.Text ?? "").Split('\n').Count(l => l.Trim().Length > 0);
            return a.Node.WorldH / Math.Max(1, lines);
        }

        /// <summary>
        /// The body text's line height in a group (0 when there is too little text to
        /// tell): the smaller of the most common line height and the one carrying the
        /// most characters, so a column of many short headings over a few long lines
        /// (a template summary), and a few headings over as few values (Options), both
        /// measure the body. Wrapped paragraphs, one tall "line", are left out.
        /// </summary>
        private static float BodyLineHeight(IEnumerable<AccessItem> leaves)
        {
            var texts = leaves.Where(a => a.Kind == ItemKind.Text && a.Node != null && a.Node.WorldH > 4).ToList();
            if (texts.Count < 4) return 0;
            var single = texts.Where(a => Lines(a) == 1 && (a.Node.Text ?? "").Trim().Length >= 8).Select(a => a.Node.WorldH).ToList();
            float shortest = single.Count > 0 ? single.Min() : 0;
            var measured = texts.Where(a => !(Lines(a) == 1 && shortest > 0 && a.Node.WorldH >= shortest * 2))
                                .Select(a => (h: (int)Math.Round(LineHeight(a) / 2f) * 2, chars: (a.Node.Text ?? "").Trim().Length)).ToList();
            if (measured.Count < 3) return 0;
            int byCount = measured.GroupBy(x => x.h).OrderByDescending(g => g.Count()).ThenBy(g => g.Key).First().Key;
            int byChars = measured.GroupBy(x => x.h).OrderByDescending(g => g.Sum(x => x.chars)).ThenBy(g => g.Key).First().Key;
            return Math.Min(byCount, byChars);
        }

        private static int Lines(AccessItem a) => Math.Max(1, (a.Node?.Text ?? "").Split('\n').Count(l => l.Trim().Length > 0));

        /// <summary>A short single line in a clearly larger font than the body text: a heading.</summary>
        private static bool LooksLikeHeading(AccessItem a, float body)
        {
            if (a.Kind != ItemKind.Text || a.Node == null) return false;
            string label = a.Label ?? "";
            if (label.Length > 40 || label.Count(char.IsLetter) < 3) return false;
            if ((a.Node.Text ?? "").Split('\n').Count(l => l.Trim().Length > 0) > 1) return false;
            float h = LineHeight(a);
            return h >= body * 1.15f && h <= body * 1.9f;
        }

        private static bool IsHud(UiNode n) => n.Class != null && ContainerNames.ContainsKey(Rtti.Short(n.Class) ?? "");

        private static bool IsListHolder(TNode g) =>
            g.Kids.Count(k => k is TNode l && l.Container?.Kind == NodeKind.Table) == 1
            && g.Kids.Count(k => k is AccessItem) <= 4 && g.Kids.All(k => k is AccessItem || k is TNode l && l.Container?.Kind == NodeKind.Table);

        private static bool IsSection(object o) => o is TNode t && t.Key != null && t.Key.StartsWith("s:", StringComparison.Ordinal);

        /// <summary>
        /// A panel that is nothing but headed sections (the Star Atlas details, a
        /// crew member's stat column) is opened up: its sections, named by their
        /// headings, stand in its place.
        /// </summary>
        private static void OpenUpSectionHolders(TNode t)
        {
            foreach (var k in t.Kids.OfType<TNode>()) OpenUpSectionHolders(k);
            var kids = new List<object>();
            foreach (var k in t.Kids)
            {
                if (k is TNode g && g.Owner == null && !IsSection(g) && g.Container?.Kind != NodeKind.Table
                    && g.Kids.Count(IsSection) >= 2 && g.Kids.Count(x => !IsSection(x)) <= 1)
                    kids.AddRange(g.Kids);
                else kids.Add(k);
            }
            t.Kids.Clear();
            t.Kids.AddRange(kids);
        }

        // ------------------------------------------------------------------ names

        private static readonly Dictionary<string, string> ContainerNames = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            { "STHudEventList", "Recent events" },
            { "STRegionMapHud", "Status" },
            { "STRegionMapHudEverywhere", "Status" },
        };

        // A group is named after what it holds when it has no heading: the first
        // rule whose button or line it contains wins.
        private static readonly (string name, Func<string, bool> has)[] ContentNames =
        {
            ("Main menu", l => l == "New Game" || l == "Load Game"),
            ("Community links", l => l == "Reddit" || l == "Discord" || l == "Facebook"),
            ("Library and help", l => l == "Library" || l == "Wiki"),
            ("Tasks", l => l.StartsWith("Refuel Tanks") || l.StartsWith("Heal Wounds") || l.StartsWith("Pay Crew Wages") || l.StartsWith("All Tasks")),
            ("Starport", l => l.StartsWith("Exchange") || l.StartsWith("Upgrade Ship") || l.StartsWith("Buy cargo")),
            ("Ship menu", l => l == "Current Missions" || l == "Star Atlas" || l == "Crew Manifest" || l == "Known Contacts"),
            ("Navigation", l => l == "Return to Quadrant" || l == "Ship Status" || l == "Back"),
            ("Operations", l => l == "Defensive Patrol" || l == "Piracy" || l == "Covert Operations"),
            ("Pages", l => l == "Previous" || l == "Next"),
            ("Exchange pages", l => l == "Purchase Cargo" || l == "Market Demand" || l == "Sell Cargo"),
            ("List tools", l => l.StartsWith("Sort") || l.StartsWith("Filter") || l == "Actions"),
            ("World", l => Regex.IsMatch(l, @"^\d+ (Economy|Population|Starport|Military) \(")),
            ("Components", l => l.StartsWith("Slots (Operational/Total)")),
            ("Ship stats", l => l.StartsWith("Ship Mass (Total/Max)")),
        };

        private static void Name(TNode t, ScreenModel m, Rtti rtti)
        {
            foreach (var k in t.Kids.OfType<TNode>()) Name(k, m, rtti);
            // Two groups side by side that hold the same kind of thing (the HUD's two
            // halves of the ship menu) read as one.
            for (int i = 0; i < t.Kids.Count; i++)
            {
                if (!(t.Kids[i] is TNode a) || a.Owner != null || a.Name == null || a.Key == null || a.Key.StartsWith("s:", StringComparison.Ordinal)) continue;
                for (int j = i + 1; j < t.Kids.Count; j++)
                    if (t.Kids[j] is TNode b && b.Owner == null && b.Name == a.Name && b.Key != null && !b.Key.StartsWith("s:", StringComparison.Ordinal))
                    {
                        a.Kids.AddRange(b.Kids);
                        t.Kids.RemoveAt(j--);
                    }
            }
            if (t.Owner == null && t.Name == null && !(t.Container == m.Scene && t.Key == null)) NameSelf(t);
            // The group's own caption ("Starport" over the starport buttons) is its name, not an item in it.
            if (t.Name != null && t.Kids.Count > 2)
                t.Kids.RemoveAll(x => x is AccessItem a && a.Kind == ItemKind.Text && string.Equals((a.Label ?? "").Trim(), t.Name, StringComparison.OrdinalIgnoreCase));
            // A group with no heading of its own takes a short caption line drawn just above it ("ALERT LIST").
            for (int i = 1; i < t.Kids.Count; i++)
                if (t.Kids[i] is TNode g && g.Summarized && t.Kids[i - 1] is AccessItem cap && cap.Kind == ItemKind.Text && cap.Node != null
                    && (cap.Label ?? "").Length <= 30 && cap.Label.Split(' ').Length <= 5 && cap.Label.Count(char.IsLetter) >= 3)
                {
                    var first = g.Leaves().FirstOrDefault(a => a.Node != null);
                    float dy = first == null ? -1 : cap.Node.WorldY - first.Node.WorldY;
                    if (dy <= 0 || dy > 100) continue;
                    g.Name = cap.Label; g.Description = cap.Description; g.HeadItem = cap; g.Summarized = false;
                    t.Kids.RemoveAt(i - 1);
                    i--;
                }
            // One named for what it holds keeps that name and adds the caption: the zone's
            // stats under its owner's name are "World: Independent".
            for (int i = 1; i < t.Kids.Count; i++)
                if (t.Kids[i] is TNode g && g.NamedForContent && g.HeadItem == null && t.Kids[i - 1] is AccessItem cap && cap.Kind == ItemKind.Text && cap.Node != null
                    && (cap.Label ?? "").Length <= 30 && cap.Label.Split(' ').Length <= 4 && cap.Label.Count(char.IsLetter) >= 3)
                {
                    var first = g.Leaves().FirstOrDefault(a => a.Node != null);
                    float dy = first == null ? -1 : cap.Node.WorldY - first.Node.WorldY;
                    if (dy <= 0 || dy > 60 || Math.Abs(cap.Node.WorldX - first.Node.WorldX) > 150) continue;
                    g.Name = g.Name + ": " + cap.Label; g.HeadItem = cap;
                    t.Kids.RemoveAt(i - 1);
                    i--;
                }
            // A group left with two things once its heading became its name is not worth opening;
            // nor is a list's own wrapper, holding the list and a few buttons for it (New, Delete, Copy).
            for (int i = 0; i < t.Kids.Count; i++)
                if (t.Kids[i] is TNode small && small.Owner == null && !small.Keep && !IsSection(small)
                    && (small.Kids.Count <= 2 || IsListHolder(small) || small.Summarized && small.Kids.Count <= 3))
                {
                    var spill = small.Spill().ToList();
                    t.Kids.RemoveAt(i);
                    t.Kids.InsertRange(i, spill);
                    i += spill.Count - 1;
                }
            // A named panel inside another of the same name (the map's two HUD layers) is one panel.
            if (t.Name != null)
                for (int i = 0; i < t.Kids.Count; i++)
                    if (t.Kids[i] is TNode g && g.Owner == null && g.Name == t.Name && !IsSection(g))
                    {
                        t.Kids.RemoveAt(i);
                        t.Kids.InsertRange(i, g.Kids);
                        i += g.Kids.Count - 1;
                    }
        }

        private static void NameSelf(TNode t)
        {
            string cls = Rtti.Short(t.Container?.Class);
            if (cls != null && ContainerNames.TryGetValue(cls, out string n)) { t.Name = n; return; }
            if (t.Container != null && t.Container.Kind == NodeKind.Table)
            {
                t.Name = "List";
                return;
            }
            if (t.Leaves().All(a => a.Kind == ItemKind.Tab)) { t.Name = "Tabs"; return; }
            // Only what the group itself holds counts (a panel that happens to contain the HUD is not the ship menu).
            var labels = t.Kids.OfType<AccessItem>().Select(a => (a.Label ?? "").Trim()).Where(l => l.Length > 0).ToList();
            foreach (var (name, has) in ContentNames)
                if (labels.Any(l => has(l))) { t.Name = name; t.NamedForContent = true; return; }

            // A row of pictures with one caption of text ("Medium" beside the component slots) is named by it.
            var pictures = t.Kids.OfType<AccessItem>().Count(a => a.Node?.Kind == NodeKind.Sprite);
            var captions = t.Kids.OfType<AccessItem>().Where(a => a.Kind == ItemKind.Text && a.Node?.Kind == NodeKind.Label).ToList();
            if (pictures >= 2 && captions.Count == 1 && t.Kids.Count == pictures + 1 && (captions[0].Label ?? "").Split(' ').Length <= 3)
            {
                t.Name = captions[0].Label;
                t.HeadItem = captions[0];
                t.Kids.Remove(captions[0]);
                return;
            }
            // A short first line in a larger font than the rest of the group is its heading
            // (a line of data such as "5 Tactics 9 Intimidate" is not, however short).
            if (t.Kids.Count >= 3 && t.Kids[0] is AccessItem first && first.Kind == ItemKind.Text
                && (first.Label ?? "").Length <= 40 && first.Label.Split(' ').Length <= 6 && first.Label.Count(char.IsLetter) >= 3
                && HeadsGroup(first, t))
            {
                t.Name = first.Label;
                t.Description = first.Description;
                t.HeadItem = first;
                t.Kids.RemoveAt(0);
                return;
            }
            t.Name = Summary(t.Kids);
            t.Summarized = true;
        }

        /// <summary>
        /// The people you can talk to in a landing zone (portrait plates) are a group
        /// of their own at the top, not part of whatever panel draws them.
        /// </summary>
        private static void PullContacts(TNode root)
        {
            for (int i = 0; i < root.Kids.Count; i++)
            {
                if (!(root.Kids[i] is TNode top) || top.Owner != null) continue;
                var found = new List<AccessItem>();
                Take(top, found);
                if (found.Count == 0) continue;
                if (found.Count == 1) { root.Kids.Insert(i + 1, found[0]); return; }
                var g = new TNode { Name = "Contacts", Key = "syn:contacts", Keep = true };
                g.Kids.AddRange(found);
                root.Kids.Insert(i + 1, g);
                return;
            }

            void Take(TNode t, List<AccessItem> into)
            {
                for (int j = 0; j < t.Kids.Count; j++)
                {
                    if (t.Kids[j] is TNode sub && sub.Owner == null) { Take(sub, into); continue; }
                    if (t.Kids[j] is AccessItem a && a.Actionable && (a.Node?.Frame ?? "").StartsWith("ui_bark_contact", StringComparison.Ordinal))
                    {
                        into.Add(a);
                        t.Kids.RemoveAt(j--);
                    }
                }
            }
        }

        // Menus that are on every screen are reached from the top, not from inside the status bar.
        private static readonly HashSet<string> TopMenus = new HashSet<string> { "Ship menu", "Navigation", "Starport" };

        private static void LiftMenus(TNode root)
        {
            for (int i = 0; i < root.Kids.Count; i++)
            {
                if (!(root.Kids[i] is TNode top) || top.Owner != null) continue;
                var lifted = top.Kids.OfType<TNode>().Where(g => g.Owner == null && g.Name != null && TopMenus.Contains(g.Name)).ToList();
                if (lifted.Count == 0 || lifted.Count == top.Kids.Count) continue;
                foreach (var g in lifted) top.Kids.Remove(g);
                root.Kids.InsertRange(i + 1, lifted);
                i += lifted.Count;
            }
        }

        /// <summary>Is <paramref name="first"/> set larger than every other line in <paramref name="t"/>?</summary>
        private static bool HeadsGroup(AccessItem first, TNode t)
        {
            // (A paragraph the game wraps by width has no line breaks to count: it would measure as one tall line.)
            var others = t.Leaves().Where(a => a != first && a.Kind == ItemKind.Text && a.Node != null && a.Node.WorldH > 4 && (a.Label ?? "").Length < 70).ToList();
            float h = LineHeight(first);
            if (others.Count == 0) return true;   // a caption over buttons
            return others.All(o => h >= LineHeight(o) * 1.15f || LineHeight(o) > h * 2.5f);   // (a long wrapped paragraph measures as one tall line)
        }

        /// <summary>"Refuel Tanks, Heal Wounds, and 4 more": the first things a group holds.</summary>
        private static string Summary(List<object> kids)
        {
            var names = new List<string>();
            foreach (var k in kids)
            {
                string l = k is AccessItem a ? a.Label : ((TNode)k).Name ?? ((TNode)k).Owner?.Label;
                if (string.IsNullOrWhiteSpace(l)) continue;
                names.Add(Short(l));
                if (names.Count == 2) break;
            }
            if (names.Count == 0) return "Group";
            int more = kids.Count - names.Count;
            return more > 0 ? $"{string.Join(", ", names)}, and {more} more" : string.Join(", ", names);
        }

        /// <summary>The start of a long label: up to its first sentence or four words.</summary>
        private static string Short(string s)
        {
            s = s.Trim();
            int cut = s.IndexOfAny(new[] { '.', ':', ';' });
            if (cut > 0) s = s.Substring(0, cut);
            var words = s.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            return words.Length <= 4 ? s : string.Join(" ", words.Take(4));
        }

        // ------------------------------------------------------------------ output

        private static void Emit(TNode t, AccessItem parent, int depth, List<AccessItem> into)
        {
            foreach (var k in t.Kids)
            {
                if (k is AccessItem a)
                {
                    a.Parent = parent;
                    a.Depth = depth + 1;
                    into.Add(a);
                    parent?.Children.Add(a);
                    continue;
                }
                var g = (TNode)k;
                AccessItem head;
                if (g.Owner != null)
                {
                    head = g.Owner;
                    head.GroupKey = g.Key;
                }
                else
                {
                    var firstLeaf = g.Leaves().FirstOrDefault();
                    head = new AccessItem
                    {
                        Kind = ItemKind.Group,
                        Label = g.Name ?? "Group",
                        Description = g.Description,
                        Node = g.Container ?? firstLeaf?.Node,
                        Region = firstLeaf?.Region ?? 0,
                        Scroller = firstLeaf?.Scroller,
                        GroupKey = g.Key ?? "g:" + g.Name,
                        StartOpen = g.StartOpen,
                    };
                }
                head.Parent = parent;
                head.Depth = depth + 1;
                head.Children = new List<AccessItem>();
                into.Add(head);
                parent?.Children.Add(head);
                Emit(g, head, depth + 1, into);
            }
        }
    }
}
