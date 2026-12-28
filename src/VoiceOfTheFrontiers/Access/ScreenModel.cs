using System;
using System.Collections.Generic;
using System.Linq;
using VoiceOfTheFrontiers.Game;

namespace VoiceOfTheFrontiers.Access
{
    /// <summary>
    /// What the player can reach on the current screen, built fresh from each
    /// scene snapshot: which screen it is, whether a dialog is covering it, and
    /// the ordered list of controls and text lines. This is the generic reading
    /// used for every screen; screen-specific handlers adjust it afterwards.
    /// </summary>
    internal sealed class ScreenModel
    {
        public UiNode Scene;
        public UiNode Screen;        // the running screen layer (child of the scene)
        public UiNode Root;          // what is presented: the top dialog if one is up, else the screen
        public UiNode Blocker;       // the full-screen touch blocker under the top dialog, if any
        public bool IsModal => Blocker != null;
        public float DesignW, DesignH;
        public List<AccessItem> Items = new List<AccessItem>();
        public List<AccessItem> TreeItems = new List<AccessItem>();   // Items arranged as a tree, with group headings (ScreenTree)
        public bool TreeIsFlat = true;                                 // too few items to group: TreeItems is Items
        public string Title;         // the screen's heading text, if one was found
        public bool TitleIsSubject;  // the title is the name of what the screen shows (a crew member), from its rename field

        // Lines kept out of the navigable list because another item already says them
        // (combat's turn, range and reactor lines, folded into its status line), but
        // still watched, so their changes are announced.
        public List<AccessItem> Quiet = new List<AccessItem>();
        public AccessItem DefaultItem;   // where focus starts on this screen, when a layout says so

        // Combat (CombatLayout): the battle's state in words, for announcements and F5.
        public int CombatTurn = -1;
        public string CombatStatus;      // "Turn 3, range 4, 6 of 8 reactor points"
        public string CombatSummary;     // the status and both sides' main readouts
        public string GridKind;          // what the ship's card row shows: "Weapons", "Talents"
        public string CombatActor;       // crew combat: who is acting now
        public bool CombatActorOurs;

        public string ScreenClass => Screen?.Class;

        // ------------------------------------------------------------------ build

        private Rtti _rtti;
        public UiNode Cinema;        // the story / officer-bark layer when one is presenting (speaker names live there)
        public bool ShipTravelling;  // quadrant map: the ship is on its way (its tile updates on arrival)
        public bool Busy;            // the game is playing out an action and ignores touches for now

        // Text entry: the game draws the field being typed into a second time with a
        // pulsing "|" after the words. While that copy is up, keys go to the field.
        public UiNode EditCursor;
        public string EditName;      // the button that opened the field ("Search")
        public string EditText
        {
            get
            {
                string t = EditCursor?.Text?.TrimEnd();
                return t == null ? null : (t.EndsWith("|", StringComparison.Ordinal) ? t.Substring(0, t.Length - 1) : t);
            }
        }

        /// <summary>Text drawn in the field being edited (its words and the cursor copy).</summary>
        public bool InEditField(UiNode n) =>
            EditCursor != null && Math.Abs(n.WorldY - EditCursor.WorldY) < 14 && Math.Abs(n.Left - EditCursor.Left) < 30;

        public static ScreenModel Build(UiNode scene, Rtti rtti, float designW, float designH)
        {
            var m = new ScreenModel { Scene = scene, DesignW = designW, DesignH = designH, _rtti = rtti };
            if (scene == null) return m;
            m.Screen = FindScreen(scene, rtti);
            m.FindModal();
            m.Collect();
            m.FindSpeakers();
            m.Title = m.Cinema != null ? null : m.FindTitle();
            // The two combat screens have a layout of their own, made for playing turns.
            if (!CombatLayout.Arrange(m))
                m.TreeItems = ScreenTree.Build(m, m.Items, rtti, out m.TreeIsFlat);
            return m;
        }

        /// <summary>
        /// The screen (what the player would call "where I am") is the first
        /// visible layer child of the scene; later children are overlays on it,
        /// like the map's HUD, and are presented along with it.
        /// </summary>
        private static UiNode FindScreen(UiNode scene, Rtti rtti)
        {
            foreach (var c in scene.Children)
            {
                if (!c.VisibleChain || c.Class == null || c.Kind == NodeKind.Hover) continue;
                if (rtti.IsA(c.Class, "cocos2d::CCLayer")) return c;
            }
            return scene;
        }

        private bool FullScreen(UiNode n) =>
            n.WorldW >= DesignW * 0.85f && n.WorldH >= DesignH * 0.85f;

        /// <summary>
        /// A dialog is marked by a full-screen invisible menu item that swallows
        /// touches to everything under it: "block.png" under a dialog, "clear.png"
        /// under a story or officer message ("click anywhere to advance"). The last
        /// one in draw order is the top dialog; its container is what the player
        /// can use. Without one, the whole scene (screen plus overlays) is presented.
        /// </summary>
        private void FindModal()
        {
            Root = Scene;
            // Draw order of the last "busy" blocker and the last dialog: the game raises
            // its busy blocker under a dialog too (ship combat's "Take No Action?"), and
            // the dialog on top still takes clicks.
            int order = 0, busyAt = -1, dialogAt = -1;
            foreach (var n in Scene.Descendants())
            {
                order++;
                if (n.Kind != NodeKind.MenuItem || !n.VisibleChain || !FullScreen(n)) continue;
                string stem = Labels.Stem(n.Frame);
                if (stem != "block" && stem != "clear") continue;
                UiNode container = null;
                if (stem == "clear")
                    container = n.Ancestor(a => a.Class != null && _rtti.IsA(a.Class, "STCinemaBase"));
                if (container == null)
                    container = n.Ancestor(a => !(a.Class ?? "").EndsWith("CCMenu", StringComparison.Ordinal));
                if (container == null || container == Scene) continue;
                // A blocker raised inside the screen's own control layer while an
                // action plays out (crew combat) is "busy", not a dialog: that layer
                // still holds the screen's lists.
                if (stem == "block" && container.Descendants().Any(d => d.Kind == NodeKind.Table && d.VisibleChain)) { busyAt = order; continue; }
                Blocker = n;
                Root = container;
                dialogAt = order;
            }
            Busy = busyAt > dialogAt;
            if (Blocker == null) FindPanel();
            if (Root != null && Root.Class != null && _rtti.IsA(Root.Class, "STCinemaBase")) Cinema = Root;
            else if (Screen?.Class != null && _rtti.IsA(Screen.Class, "STCinemaBase")) Cinema = Screen;
            else if (Root != null && HasNameplates(Root)) Cinema = Root;   // story dialogue in a plain dialog box
        }

        /// <summary>Story dialogue shows each speaker's name on a "dialogbox" plate.</summary>
        private static bool HasNameplates(UiNode root)
        {
            foreach (var n in root.Descendants())
                if (n.Frame != null && n.Frame.StartsWith("ui_blockplayer_dialogbox", StringComparison.Ordinal) && n.Shown)
                    return true;
            return false;
        }

        // Game layers that are always-on parts of a screen, never a panel the player opened.
        private static readonly HashSet<string> HudLayers = new HashSet<string>(StringComparer.Ordinal)
        {
            "STRegionMapHud", "STRegionMapHudEverywhere", "STHudEventList", "STBarkBox",
        };

        /// <summary>
        /// A game panel opened over the screen without a touch blocker (the Star
        /// Atlas, list panels): a visible game layer (STLayer) other than the screen
        /// itself and its always-on HUD layers, with something to read in it. The
        /// last one in draw order is the panel the player is using.
        /// </summary>
        private void FindPanel()
        {
            UiNode found = null;
            foreach (var n in Scene.Descendants())
            {
                if (n == Screen || n == Scene || !n.VisibleChain || n.Class == null || n.Kind == NodeKind.Hover) continue;
                if (!_rtti.IsA(n.Class, "STLayer")) continue;
                if (HudLayers.Contains(Rtti.Short(n.Class)) || _rtti.IsA(n.Class, "STCinemaBase")) continue;
                if (!HasContent(n)) continue;
                found = n;
            }
            if (found != null) { Root = found; Panel = found; }
        }

        private static bool HasContent(UiNode n)
        {
            foreach (var d in n.Descendants())
                if (d.Shown && (d.Kind == NodeKind.MenuItem || d.Kind == NodeKind.Cell ||
                                d.Kind == NodeKind.Label && !string.IsNullOrWhiteSpace(d.Text)))
                    return true;
            return false;
        }

        /// <summary>A game panel open over the screen (no touch blocker), if any.</summary>
        public UiNode Panel;
        public bool IsPanel => Panel != null;

        // ------------------------------------------------------------------ items

        private static bool IsControlKind(NodeKind k) =>
            k == NodeKind.MenuItem || k == NodeKind.Cell || k == NodeKind.Slider || k == NodeKind.Checkbox;

        private bool OnScreen(UiNode n) =>
            n.Right > 0 && n.Left < DesignW && n.Top > 0 && n.Bottom < DesignH;

        private void Collect()
        {
            var controls = new List<UiNode>();
            var texts = new List<UiNode>();
            // On the quadrant map the map itself is read as a list of places (MapModel), not as loose labels;
            // in crew combat each fighter's stat box is read into its position (CrewCombatModel).
            _skip = MapModel.IsMapScreen(this) ? Screen : null;
            if (CrewCombatModel.IsCrewCombat(this))
                foreach (var f in CrewCombatModel.Fighters(this)) _skipNodes.Add(f);
            Gather(Root, controls, texts, false);

            var consumed = new HashSet<UiNode>();
            var items = new List<AccessItem>();
            foreach (var c in controls)
            {
                var item = MakeControl(c, consumed);
                if (item != null) items.Add(item);
            }
            items.AddRange(TooltipBoxes(texts, consumed));
            items.AddRange(Barks(texts, consumed));
            items.AddRange(ComponentSlots(consumed));
            ValuesOnButtons(items, texts, consumed);
            foreach (var t in texts)
            {
                if (consumed.Contains(t)) continue;
                string label = StripDashes(TextUtil.ForSpeech(StripCursor(t.Text)));
                // HUD text explained by a registered tooltip: "Quadrant Danger: 9". When the
                // line starts with a short name the title says in full, the title takes its
                // place: "Mass: 5820/6000" under "Ship Mass (Total/Max)" is "Ship Mass (Total/Max): 5820/6000".
                string title = Labels.Clean(t.HoverTitle);
                if (title != null && label.IndexOf(title, StringComparison.OrdinalIgnoreCase) < 0 && !TitleSaid(label, title))
                    label = TitleForLead(label, title) ?? title + ": " + label;
                items.Add(new AccessItem
                {
                    Node = t, Kind = ItemKind.Text, Label = label, Scroller = ScrollerOf(t),
                    Description = Labels.Clean(t.HoverDesc),
                });
            }
            AttachIcons(items);
            MergeCards(items);
            FoldStars(items);
            JoinHudReadouts(items);
            JoinRowValues(items);
            if (Cinema == null) JoinTerms(items);   // (a story's speaker name over its line is read by the dialogue logic)
            // Duplicate text in one spot (a typewriter keeps a copy with a blinking "_") reads once.
            items = items.Where(i => !string.IsNullOrWhiteSpace(i.Label) || i.Actionable).ToList();
            items = Dedupe(items);
            // "Click anywhere" is the way on only when the dialog offers nothing else
            // (a story line with at most "Skip all"); beside Yes / No it just closes.
            bool otherButtons = items.Any(i => i.Actionable && i.Kind != ItemKind.Continue
                                               && !(i.Label ?? "").StartsWith("Skip", StringComparison.OrdinalIgnoreCase));
            if (otherButtons)
                foreach (var c in items.Where(i => i.Kind == ItemKind.Continue)) { c.Kind = ItemKind.Button; c.Label = "Close"; c.IsCloser = true; }
            foreach (var it in items)
                it.InHud = it.Node.Ancestor(a => a.Class != null && HudLayers.Contains(Rtti.Short(a.Class))) != null;
            Items = MergePairs(Order(items));
            // (After ordering: the captions and descriptions make the columns the page is read by.)
            FoldSliderCaptions(Items);
            PageCounts(Items);
            if (EditCursor != null)
            {
                // The button that opened the field: usually drawn under it (a wide "rename" plate), else beside it on the left.
                var opener = Items.Where(i => i.Actionable && Math.Abs(i.Node.WorldY - EditCursor.WorldY) < 40 && i.Node.Left <= EditCursor.Left + 4)
                                  .OrderBy(i => Math.Abs(i.Node.WorldX - EditCursor.WorldX)).FirstOrDefault();
                EditName = opener == null ? null : Labels.Clean(opener.Node.HoverTitle) ?? opener.Label;
            }
            if (_skip != null)
            {
                int region = 5000;
                foreach (var place in MapModel.Build(this)) { place.Region = region; Items.Add(place); }
            }
            if (_skipNodes.Count > 0)
            {
                int region = 6000;
                foreach (var pos in CrewCombatModel.Build(this)) { pos.Region = region; Items.Add(pos); }
            }
            AddCombatRange();
        }

        /// <summary>
        /// A picture with a tooltip that frames a few short values (the contact's
        /// "Effective Reputation" box: three numbers and a faction) reads as one
        /// line under the tooltip's title, not as loose numbers.
        /// </summary>
        private IEnumerable<AccessItem> TooltipBoxes(List<UiNode> texts, HashSet<UiNode> consumed)
        {
            foreach (var box in Root.Descendants())
            {
                if (string.IsNullOrWhiteSpace(box.HoverTitle) || box.WorldW < 80 || box.WorldH < 40) continue;
                // A picture (the reputation box), or a plain container one line high (a
                // crew member's job: "Engineer", its icon and "[Rank 1]").
                bool picture = box.Kind == NodeKind.Sprite && box.Shown;
                bool line = box.Kind == NodeKind.Other && box.VisibleChain && box.WorldH <= 60;
                if (!picture && !line) continue;
                var inside = texts.Where(t => !consumed.Contains(t) && t.Text != null && TextUtil.ForSpeech(t.Text).Length <= 24 && t.HoverTitle == null
                                              && Math.Abs(t.WorldX - box.WorldX) < box.WorldW / 2 && Math.Abs(t.WorldY - box.WorldY) < box.WorldH / 2)
                                  .ToList();
                if (inside.Count < 2 || line && inside.Count > 4) continue;
                inside.Sort(ReadingCompare);
                string rep = RepPhrase(box, inside, out var used);
                if (rep != null)
                {
                    foreach (var t in used) consumed.Add(t);
                    yield return new AccessItem { Node = box, Kind = ItemKind.Text, Scroller = ScrollerOf(box), Label = rep, Description = Labels.Clean(box.HoverDesc) };
                    continue;
                }
                foreach (var t in inside) consumed.Add(t);
                string title = Labels.Clean(box.HoverTitle);
                var words = inside.Select(t => TextUtil.ForSpeech(t.Text)).ToList();
                yield return new AccessItem
                {
                    Node = box, Kind = ItemKind.Text, Scroller = ScrollerOf(box),
                    // (When the first line is the title itself, "Engineer, [Rank 1]".)
                    Label = string.Equals(words[0], title, StringComparison.OrdinalIgnoreCase) ? string.Join(", ", words) : title + ": " + string.Join(", ", words),
                    Description = Labels.Clean(box.HoverDesc),
                };
            }
        }

        /// <summary>
        /// A remark from an officer or a contact (the bark box) is its line with the
        /// speaker's name drawn under it: read as one, "Apollo Essing: Fuel tanks are full."
        /// </summary>
        private IEnumerable<AccessItem> Barks(List<UiNode> texts, HashSet<UiNode> consumed)
        {
            var boxes = texts.Where(t => !consumed.Contains(t)).GroupBy(t => t.Ancestor(a => Rtti.Short(a.Class) == "STBarkBox"))
                             .Where(g => g.Key != null && g.Count() == 2).ToList();
            foreach (var g in boxes)
            {
                var name = g.FirstOrDefault(t => LooksLikeName(TextUtil.ForSpeech(t.Text)));
                var line = g.FirstOrDefault(t => t != name);
                if (name == null || line == null || name.WorldY > line.WorldY) continue;   // the name is drawn under the line
                consumed.Add(name); consumed.Add(line);
                yield return new AccessItem
                {
                    Node = line, Kind = ItemKind.Text, Scroller = ScrollerOf(line),
                    Label = TextUtil.ForSpeech(name.Text) + ": " + TextUtil.ForSpeech(StripCursor(line.Text)),
                };
            }
        }

        /// <summary>
        /// A ship's component grid: each slot is the component's picture (its mark and a
        /// lock drawn on it) over a small plate holding its name, or for a weapon the
        /// ranges it fires at. One item per slot: "Bridge, locked, mark 1".
        /// </summary>
        private IEnumerable<AccessItem> ComponentSlots(HashSet<UiNode> consumed)
        {
            foreach (var icon in _icons.ToList())
            {
                string stem = Labels.Stem(icon.Frame) ?? "";
                if (!stem.StartsWith("ship_comp_", StringComparison.Ordinal) || stem == "ship_comp_lock" || stem.StartsWith("ship_comp_over_", StringComparison.Ordinal)) continue;
                var plate = icon.Parent?.Children.FirstOrDefault(p => p.Frame == "ui_combat_rangefinder_empty.png" && p.VisibleChain
                                                                       && Math.Abs(p.WorldX - icon.WorldX) < 8 && icon.WorldY - p.WorldY > 30 && icon.WorldY - p.WorldY < 90);
                if (plate == null) continue;
                var name = plate.Children.FirstOrDefault(c => c.Kind == NodeKind.Label && c.Shown && !string.IsNullOrWhiteSpace(c.Text) && !consumed.Contains(c));
                var dots = plate.Children.Where(c => c.Kind == NodeKind.Sprite && c.Shown && c.Frame != null && RangeDot.IsMatch(c.Frame)).ToList();
                string ranges = dots.Count > 0 ? RangeProfile(dots) : null;
                string label = name == null ? null : TextUtil.ForSpeech(name.Text);
                var words = (IconWords(icon) ?? "").Split(new[] { ", " }, StringSplitOptions.RemoveEmptyEntries).ToList();
                string Cap(string w) => char.ToUpperInvariant(w[0]) + w.Substring(1);
                if (label == null && words.Count > 0) { label = Cap(words[0]); words.RemoveAt(0); }
                else
                {
                    words.RemoveAll(w => Mentions(label, w));
                    // The picture's name for it is fuller than the plate's ("Reduction": mass reduction).
                    int fuller = words.FindIndex(w => Mentions(w, label));
                    if (fuller >= 0) { label = Cap(words[fuller]); words.RemoveAt(fuller); }
                }
                if (name != null) consumed.Add(name);
                _icons.Remove(icon);
                yield return new AccessItem
                {
                    Node = icon, Kind = ItemKind.Text, Scroller = ScrollerOf(icon),
                    Label = string.Join(", ", new[] { label }.Concat(words).Concat(new[] { ranges }).Where(s => !string.IsNullOrEmpty(s))),
                };
            }
        }

        /// <summary>
        /// A contact's reputation box (ui_rep_bg): its picture reads "Personal Rep +
        /// [faction] Rep » Effective Rep", with the three numbers and the faction's name
        /// drawn over it. In words: "personal rep 10, Cadar rep 10, effective rep 11".
        /// Null for anything else.
        /// </summary>
        private static string RepPhrase(UiNode box, IEnumerable<UiNode> labels) => RepPhrase(box, labels, out _);

        private static string RepPhrase(UiNode box, IEnumerable<UiNode> labels, out List<UiNode> used)
        {
            used = null;
            if (Labels.Stem(box.Frame) != "ui_rep_bg") return null;
            var inside = labels.Where(t => t.Text != null && Math.Abs(t.WorldX - box.WorldX) < box.WorldW / 2 && Math.Abs(t.WorldY - box.WorldY) < box.WorldH / 2).ToList();
            var numbers = inside.Where(t => System.Text.RegularExpressions.Regex.IsMatch(t.Text.Trim(), @"^[-+]?\d+$")).OrderBy(t => t.WorldX).ToList();
            if (numbers.Count != 3) return null;
            // The faction's name is drawn just under the middle number.
            var mid = numbers[1];
            var faction = inside.Where(t => t.Text.Any(char.IsLetter) && Math.Abs(t.WorldX - mid.WorldX) < 20 && mid.WorldY - t.WorldY > 0 && mid.WorldY - t.WorldY < 40)
                                .OrderBy(t => mid.WorldY - t.WorldY).FirstOrDefault();
            used = new List<UiNode>(numbers);
            if (faction != null) used.Add(faction);
            string f = faction == null ? "faction" : TextUtil.ForSpeech(faction.Text);
            return $"personal rep {numbers[0].Text.Trim()}, {f} rep {numbers[1].Text.Trim()}, effective rep {numbers[2].Text.Trim()}";
        }

        /// <summary>"Apollo Essing": a few capitalised words, no sentence.</summary>
        private static bool LooksLikeName(string s)
        {
            if (s.Length < 2 || s.Length > 40 || s.IndexOfAny(new[] { '.', ',', '!', '?', ':' }) >= 0) return false;
            var words = s.Split(' ');
            return words.Length <= 4 && words.All(w => w.Length > 0 && char.IsUpper(w[0]));
        }

        /// <summary>
        /// A number drawn on a small picture button (the cargo tray's "0/50") is part
        /// of that button: "Cargo 0/50".
        /// </summary>
        private static void ValuesOnButtons(List<AccessItem> items, List<UiNode> texts, HashSet<UiNode> consumed)
        {
            foreach (var t in texts)
            {
                string s = TextUtil.ForSpeech(t.Text);
                if (consumed.Contains(t) || s.Length == 0 || s.Length > 12 || s.Any(char.IsLetter) || !s.Any(char.IsDigit)) continue;
                var on = items.Where(i => i.Kind == ItemKind.Button && i.Node.WorldW <= 300 && i.Node.WorldH <= 150
                                          && t.WorldX > i.Node.Left + 2 && t.WorldX < i.Node.Right - 2 && t.WorldY > i.Node.Bottom + 2 && t.WorldY < i.Node.Top - 2)
                              .OrderBy(i => i.Node.WorldW * i.Node.WorldH).FirstOrDefault();
                if (on == null || string.IsNullOrEmpty(on.Label)) continue;
                if (!on.Label.EndsWith(" " + s, StringComparison.Ordinal)) on.Label = on.Label + " " + s;   // (some screens draw it twice)
                consumed.Add(t);
            }
        }

        /// <summary>
        /// A card drawn as two plates, a name plate (…_header) over a status plate
        /// (…_body): the landing zone's tasks. Pressing the name opens the task's
        /// window; pressing the status does the job at once. They read as one item,
        /// the name with its status, and the status plate is pressed with shift+Enter.
        /// </summary>
        private static void MergeCards(List<AccessItem> items)
        {
            foreach (var body in items.Where(i => i.Kind == ItemKind.Button && (Labels.Stem(i.Node.Frame) ?? "").EndsWith("_body", StringComparison.Ordinal)).ToList())
            {
                string stem = Labels.Stem(body.Node.Frame);
                string header = stem.Substring(0, stem.Length - "_body".Length) + "_header";
                var head = items.FirstOrDefault(h => h != body && h.Kind == ItemKind.Button && Labels.Stem(h.Node.Frame) == header
                                                     && Math.Abs(h.Node.WorldX - body.Node.WorldX) < 8 && Math.Abs(h.Node.Bottom - body.Node.Top) < 16);
                if (head == null) continue;
                // The status in words; its picture ("refuel ok") only says the same.
                var lines = new List<UiNode>();
                CollectLabels(body.Node, lines, false, true);
                string status = lines.Count > 0 ? TextUtil.Join(Layout.Order(lines, Layout.Of).Select(l => l.Text)) : body.Label;
                head.Status = status?.TrimEnd('.', ' ');
                head.Quick = body.Node;
                head.QuickEnabled = body.Enabled;
                items.Remove(body);
            }
        }

        /// <summary>
        /// A bare number drawn at the end of a line of text on the same row (the "100%"
        /// at the end of a crew member's HP bar) belongs to that line: "HP (100/100), 100%".
        /// </summary>
        private static void JoinRowValues(List<AccessItem> items)
        {
            foreach (var v in items.Where(i => i.Kind == ItemKind.Text && i.Node?.Parent != null).ToList())
            {
                string s = v.Label ?? "";
                if (s.Length == 0 || s.Length > 10 || s.Any(char.IsLetter) || !s.Any(char.IsDigit) || Labels.Clean(v.Node.HoverTitle) != null) continue;
                bool SameRow(AccessItem o) => Math.Abs(o.Node.WorldY - v.Node.WorldY) <= 8;
                var host = items.Where(o => o != v && o.Kind == ItemKind.Text && o.Node?.Parent == v.Node.Parent && SameRow(o)
                                            && (o.Label ?? "").Count(char.IsLetter) >= 2 && o.Node.Right <= v.Node.Left && v.Node.Left - o.Node.Right <= 400)
                                .OrderByDescending(o => o.Node.Right).FirstOrDefault();
                if (host == null) continue;
                // Nothing else may stand between them on the row.
                if (items.Any(o => o != v && o != host && o.Node != null && SameRow(o) && o.Node.WorldX > host.Node.Right && o.Node.WorldX < v.Node.Left)) continue;
                host.Label = host.Label + ", " + s;
                items.Remove(v);
            }
        }

        /// <summary>
        /// A short name with what it means written right under it, starting at the same
        /// place (a trait: "Rash" over "+15% All Damage, ..."), reads as one line:
        /// "Rash: +15% All Damage, ...". Headings (a bigger font) are left to the tree.
        /// </summary>
        private static void JoinTerms(List<AccessItem> items)
        {
            foreach (var name in items.Where(i => i.Kind == ItemKind.Text && i.Node?.Kind == NodeKind.Label).ToList())
            {
                string s = name.Label ?? "";
                if (s.Length == 0 || s.Length > 24 || s.Split(' ').Length > 3 || !s.Any(char.IsLetter) || s.Any(char.IsDigit)
                    || s.IndexOfAny(new[] { ':', '(', ',', '.', '[' }) >= 0 || name.Node.WorldH >= 23 || !items.Contains(name)) continue;
                var meaning = items.FirstOrDefault(o => o != name && o.Kind == ItemKind.Text && o.Node?.Kind == NodeKind.Label && o.Node.Parent == name.Node.Parent
                                                        && Math.Abs(o.Node.Left - name.Node.Left) <= 4
                                                        && o.Node.Top <= name.Node.Bottom + 10 && o.Node.Top >= name.Node.Bottom - 10
                                                        && (o.Label ?? "").Length >= Math.Max(20, s.Length * 2));
                if (meaning == null) continue;
                name.Label = s + ": " + meaning.Label;
                if (name.Description == null) name.Description = meaning.Description;
                items.Remove(meaning);
            }
        }

        private readonly Dictionary<AccessItem, UiNode> _sliderCaptions = new Dictionary<AccessItem, UiNode>();

        /// <summary>
        /// A slider's caption ("Strength 8") says what the slider says; the paragraph
        /// between the caption and the slider explains it. Both belong to the slider:
        /// "Strength, slider, 8", described as "Strength is the measure of ...".
        /// </summary>
        private void FoldSliderCaptions(List<AccessItem> items)
        {
            foreach (var kv in _sliderCaptions)
            {
                var slider = kv.Key.Node; var cap = kv.Value;
                if (!items.Contains(kv.Key)) continue;
                items.RemoveAll(i => i.Kind == ItemKind.Text && i.Node == cap);
                var about = items.FirstOrDefault(i => i.Kind == ItemKind.Text && i.Node != null && i.Node.WorldY < cap.WorldY && i.Node.WorldY > slider.WorldY
                                                      && Math.Abs(i.Node.WorldX - slider.WorldX) <= Math.Max(slider.WorldW, 300) && (i.Label ?? "").Length >= 40);
                if (about == null) continue;
                if (kv.Key.Description == null) kv.Key.Description = about.Label;
                items.Remove(about);
            }
        }

        private static readonly System.Text.RegularExpressions.Regex PageCount =
            new System.Text.RegularExpressions.Regex(@"^(\d+)\s*/\s*(\d+)$");

        /// <summary>
        /// Page Up / Page Down under a card list, with the page count drawn between
        /// them ("1/1"). With one page they do nothing and are left out; otherwise
        /// the count reads "Page 1 of 2".
        /// </summary>
        private static void PageCounts(List<AccessItem> items)
        {
            var up = items.FirstOrDefault(i => i.Kind == ItemKind.Button && string.Equals(i.Label, "Page Up", StringComparison.OrdinalIgnoreCase));
            var down = items.FirstOrDefault(i => i.Kind == ItemKind.Button && string.Equals(i.Label, "Page Down", StringComparison.OrdinalIgnoreCase));
            if (up == null || down == null) return;
            float Dist(UiNode a, UiNode b) => (float)Math.Sqrt((a.WorldX - b.WorldX) * (a.WorldX - b.WorldX) + (a.WorldY - b.WorldY) * (a.WorldY - b.WorldY));
            var count = items.Where(i => i.Kind == ItemKind.Text && i.Node != null && PageCount.IsMatch((i.Label ?? "").Trim()))
                             .OrderBy(i => Dist(i.Node, up.Node) + Dist(i.Node, down.Node)).FirstOrDefault();
            if (count == null || Dist(count.Node, up.Node) + Dist(count.Node, down.Node) > 400) return;
            var m = PageCount.Match(count.Label.Trim());
            int page = int.Parse(m.Groups[1].Value), pages = int.Parse(m.Groups[2].Value);
            if (pages <= 1) { items.Remove(up); items.Remove(down); items.Remove(count); }
            else count.Label = $"Page {page} of {pages}";
        }

        private static bool IsStar(AccessItem i)
        {
            string stem = Labels.Stem(i.Node?.Frame) ?? "";
            return i.Kind == ItemKind.Button && (stem == "star" || stem.StartsWith("star_", StringComparison.Ordinal));
        }

        /// <summary>
        /// The bookmark star on a list row or crew card belongs to the row: the row
        /// says "blue star" when it is starred (nothing when not), and shift+Enter
        /// changes the star. A star that is not on a row (the zone's) stays a button.
        /// </summary>
        private static void FoldStars(List<AccessItem> items)
        {
            var byNode = new Dictionary<UiNode, AccessItem>();
            foreach (var i in items) if (i.Node != null && !byNode.ContainsKey(i.Node)) byNode[i.Node] = i;
            AccessItem RowOf(AccessItem star)
            {
                for (var p = star.Node.Parent; p != null; p = p.Parent)
                    if (byNode.TryGetValue(p, out var o) && o != star && o.Kind == ItemKind.Cell) return o;
                return null;
            }
            var stars = items.Where(IsStar).Select(s => (star: s, row: RowOf(s))).Where(x => x.row != null).ToList();
            foreach (var (star, row) in stars)
            {
                // (A Star Atlas row holds two zones, each with its star: those stay buttons of the row.)
                if (row.Quick != null || stars.Count(x => x.row == row) != 1) continue;
                string stem = Labels.Stem(star.Node.Frame);
                row.Quick = star.Node;
                row.QuickIsStar = true;
                row.QuickEnabled = star.Enabled;
                row.Status = stem == "star" ? null : stem.Substring(5) + " star";
                items.Remove(star);
            }
        }

        // The HUD's health readouts are drawn at the end of their bars, away from the
        // name they belong to: "120 HP" is the captain's, "1950 Hull" the ship's.
        private static readonly (string unit, string owner)[] HudReadouts = { ("HP", "Captain"), ("Hull", "Ship") };

        private static void JoinHudReadouts(List<AccessItem> items)
        {
            foreach (var (unit, owner) in HudReadouts)
            {
                var value = items.FirstOrDefault(i => i.Kind == ItemKind.Text && Labels.Clean(i.Node.HoverTitle) == null
                                                      && System.Text.RegularExpressions.Regex.IsMatch(i.Label ?? "", @"^[\d,.]+ " + unit + "$"));
                if (value == null) continue;
                var name = items.FirstOrDefault(i => i.Kind == ItemKind.Text && i.Node.Parent == value.Node.Parent
                                                     && string.Equals(Labels.Clean(i.Node.HoverTitle), owner, StringComparison.OrdinalIgnoreCase));
                if (name == null) continue;
                name.Label = name.Label + ", " + value.Label;
                items.Remove(value);
            }
        }

        private static readonly System.Text.RegularExpressions.Regex CloseTo =
            new System.Text.RegularExpressions.Regex(@"(?:Close|decrease|reduce) range to (\d)", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        private static readonly System.Text.RegularExpressions.Regex OpenTo =
            new System.Text.RegularExpressions.Regex(@"(?:Open|increase|extend) range to (\d)", System.Text.RegularExpressions.RegexOptions.IgnoreCase);

        /// <summary>
        /// Ship combat shows the range between the ships only as their distance on
        /// the battle grid; the move buttons' tooltips state it ("Close range to 4"
        /// means we are at 5). Put it in words at the top of the screen.
        /// </summary>
        private void AddCombatRange()
        {
            if (Screen?.Class == null || !Screen.Class.StartsWith("STCombat", StringComparison.Ordinal) || Items.Count == 0) return;
            int range = -1;
            foreach (var it in Items)
            {
                if (it.Description == null) continue;
                var m = CloseTo.Match(it.Description);
                if (m.Success) { range = int.Parse(m.Groups[1].Value) + 1; break; }
                m = OpenTo.Match(it.Description);
                if (m.Success) { range = int.Parse(m.Groups[1].Value) - 1; break; }
            }
            if (range < 1) return;
            Items.Insert(0, new AccessItem { Node = Screen, Kind = ItemKind.Text, Label = "Range " + range, Region = Items[0].Region });
        }

        private UiNode _skip;
        private readonly HashSet<UiNode> _skipNodes = new HashSet<UiNode>();

        /// <summary>Walk the presented subtree collecting visible controls and text, not descending into tooltips.</summary>
        private void Gather(UiNode n, List<UiNode> controls, List<UiNode> texts, bool insideScroller, bool insideControl = false)
        {
            if (!n.VisibleChain || n.Kind == NodeKind.Hover || n == _skip || _skipNodes.Contains(n)) return;
            if (n.Kind == NodeKind.Label && n.Text != null && n.Text.Length < 200 && n.Text.TrimEnd().EndsWith("|", StringComparison.Ordinal))
            {
                EditCursor = n;   // the cursor copy fades in and out, so it counts whatever its opacity
                return;
            }
            if (n.Opacity <= 8 && (n.Kind == NodeKind.Label || n.Kind == NodeKind.MenuItem)) return;
            bool scroller = insideScroller || n.Kind == NodeKind.Table || n.Kind == NodeKind.Scroll;

            if (n.Kind == NodeKind.Cell && GridCards(n) is List<UiNode> cards)
            {
                // A grid row (crew cards three to a row): each card is its own item.
                for (int i = 0; i < cards.Count; i++) { _gridCards[cards[i]] = i; controls.Add(cards[i]); }
                insideControl = true;
            }
            else if (IsControlKind(n.Kind))
            {
                // Stacked alternative buttons (Draw Card / Repeat / Start Fight in one spot):
                // the game shows the live one by fading the others' caption images out.
                if (n.Kind == NodeKind.MenuItem && CaptionFaded(n)) return;
                bool sized = n.WorldW >= 2 && n.WorldH >= 2 || n.Kind == NodeKind.Cell;
                bool isBlock = Labels.Stem(n.Frame) == "block";   // touch blockers are never controls
                if (sized && (insideScroller || OnScreen(n)) && !isBlock)
                    controls.Add(n);
                insideControl = true;
            }
            else if (n.Kind == NodeKind.Label)
            {
                if (!string.IsNullOrWhiteSpace(n.Text) && (insideScroller || OnScreen(n) || n.WorldW < 1))
                    texts.Add(n);
                return;
            }
            else if (n.Kind == NodeKind.Sprite && !insideControl && n.Shown && Icons.Describe(n.Frame) != null
                     && (insideScroller || OnScreen(n)))
            {
                // A standalone information icon; its own icon children (price markers) belong to it.
                _icons.Add(n);
                return;
            }
            foreach (var c in n.Children) Gather(c, controls, texts, scroller, insideControl);
        }

        private readonly List<UiNode> _icons = new List<UiNode>();
        private readonly Dictionary<UiNode, int> _gridCards = new Dictionary<UiNode, int>();

        /// <summary>
        /// The cards of a grid row: a table row whose direct children are two or
        /// more side-by-side containers that each hold text (STEGridView rows).
        /// Returns null for an ordinary row.
        /// </summary>
        private List<UiNode> GridCards(UiNode cell)
        {
            var cards = cell.Children.Where(k => k.VisibleChain && k.Kind == NodeKind.Other
                                                 && k.Descendants().Any(d => d.Shown && (d.Kind == NodeKind.Label && !string.IsNullOrWhiteSpace(d.Text)
                                                                                         || d.Kind == NodeKind.Sprite && Icons.Describe(d.Frame) != null)))
                                     .ToList();
            if (cards.Count < 2) return null;
            // Side by side, not stacked: distinct horizontal positions.
            if (cards.Select(k => (int)Math.Round(CardBox(k).WorldX / 20f)).Distinct().Count() < cards.Count) return null;
            return cards.OrderBy(k => CardBox(k).WorldX).ToList();
        }

        /// <summary>
        /// The row the game has selected (the template to launch, the system in the
        /// Star Atlas) shows a second, larger plate behind it; other rows keep it hidden.
        /// </summary>
        private static bool RowHighlighted(UiNode cell)
        {
            var plates = cell.Children.Where(k => Rtti.Short(k.Class) == "CCScale9Sprite").ToList();
            if (plates.Count < 2) return false;
            float Area(UiNode n) => n.WorldW * n.WorldH;
            var biggest = plates.OrderByDescending(Area).First();
            return biggest.VisibleChain && plates.Any(p => p != biggest && Area(biggest) > Area(p) * 1.1f);
        }

        /// <summary>A button whose caption images (btn_text_*) are all faded out is not the live one.</summary>
        private static bool CaptionFaded(UiNode item)
        {
            bool any = false;
            foreach (var d in item.Descendants())
            {
                if (d == item || d.Frame == null || !d.VisibleChain || !d.Frame.StartsWith("btn_text_", StringComparison.Ordinal)) continue;
                any = true;
                if (d.Opacity > 8) return false;
            }
            return any;
        }

        /// <summary>A card container has no size of its own; its first sized child is its face.</summary>
        public static UiNode CardBox(UiNode card) =>
            card.Children.FirstOrDefault(c => c.WorldW > 1 && c.WorldH > 1 && c.VisibleChain) ?? card;

        /// <summary>An icon and the icons drawn on it, as words: "commodity 1, price level 6".</summary>
        private static string IconWords(UiNode icon)
        {
            var parts = new List<string>();
            foreach (var d in icon.Descendants())
            {
                if (d.Kind != NodeKind.Sprite || !d.Shown) continue;
                string w = Icons.Describe(d.Frame);
                if (w != null && !parts.Contains(w)) parts.Add(w);
            }
            return parts.Count == 0 ? null : string.Join(", ", parts);
        }

        /// <summary>
        /// Put each standalone icon where a sighted player would read it: after
        /// the text line on its row in the same container ("Sells: ..."), else on
        /// the control it is drawn over (the HUD warning strip), else on its own.
        /// </summary>
        private void AttachIcons(List<AccessItem> items)
        {
            var extra = new Dictionary<AccessItem, List<(float x, string w)>>();
            foreach (var icon in _icons)
            {
                string words = IconWords(icon);
                if (words == null) continue;
                float cy = icon.WorldY, cx = icon.WorldX;
                bool SameRow(UiNode t) => Math.Abs(t.WorldY - cy) <= Math.Max(24f, Math.Max(t.WorldH, icon.WorldH) / 2f);

                AccessItem host = items.Where(i => i.Kind == ItemKind.Text && i.Node.Parent == icon.Parent && SameRow(i.Node))
                                       .OrderBy(i => Math.Abs(i.Node.WorldX - cx)).FirstOrDefault();
                if (host == null)
                    host = items.Where(i => i.Actionable && i.Kind != ItemKind.Continue && i.Kind != ItemKind.Cell
                                            && cx >= i.Node.Left && cx <= i.Node.Right && cy >= i.Node.Bottom && cy <= i.Node.Top)
                                .OrderBy(i => i.Node.WorldW * i.Node.WorldH).FirstOrDefault();
                if (host == null)
                    host = items.Where(i => i.Kind == ItemKind.Text && SameRow(i.Node) && Math.Abs(i.Node.WorldX - cx) < 260)
                                .OrderBy(i => Math.Abs(i.Node.WorldX - cx)).FirstOrDefault();
                // A name written just above the icon (a quadrant's name over its faction banner).
                if (host == null)
                    host = items.Where(i => i.Kind == ItemKind.Text && i.Node.WorldY > cy && i.Node.WorldY - cy <= 45 && Math.Abs(i.Node.WorldX - cx) < 70)
                                .OrderBy(i => i.Node.WorldY - cy).FirstOrDefault();
                if (host == null)
                {
                    items.Add(new AccessItem { Node = icon, Kind = ItemKind.Text, Label = words, Scroller = ScrollerOf(icon) });
                    continue;
                }
                LearnTalent(icon, host);
                int banner = Icons.BannerNumber(icon.Frame);
                if (banner >= 0 && host.Kind == ItemKind.Text && FactionName.IsMatch(host.Label ?? ""))
                    GameNames.LearnFaction(banner, host.Label);
                if (host.Kind == ItemKind.Text && Mentions(host.Label, words)) continue;
                if (Restates(words, host.Label)) continue;
                // An effect's picture under a button titled "Active Effects" (crew combat): the
                // effect's real name is the button's tooltip text, not the picture's file name
                // (verified: the flashingsteel picture's tooltip says "Raining Steel").
                if (host.Actionable && words.EndsWith(" talent", StringComparison.Ordinal) && host.Description != null
                    && host.Description.Length <= 40 && host.Description.IndexOf('.') < 0)
                {
                    words = host.Description;
                    host.Description = null;
                }
                if (!extra.TryGetValue(host, out var list)) extra[host] = list = new List<(float, string)>();
                list.Add((cx, words));
            }
            foreach (var kv in extra)
                kv.Key.Label = WithIcons(kv.Key.Label, kv.Value.OrderBy(p => p.x).Select(p => p.w));
        }

        /// <summary>A contact's connection line says "Supports" / "Opposes"; its good / bad influence picture only repeats it.</summary>
        private static bool Restates(string iconWords, string line)
        {
            if (line == null) return false;
            if (iconWords == "influence") return System.Text.RegularExpressions.Regex.IsMatch(line, @"^(Supports|Supported by)\b");
            if (iconWords == "influence bad") return System.Text.RegularExpressions.Regex.IsMatch(line, @"^(Opposes|Opposed by)\b");
            return false;
        }

        private static readonly System.Text.RegularExpressions.Regex TalentLine =
            new System.Text.RegularExpressions.Regex(@"^(?:.*?:\s*)?(.+?) Talent\b", System.Text.RegularExpressions.RegexOptions.IgnoreCase);

        /// <summary>"Sharp Steering Talent" beside a talent_pilot_sharpsteering picture names that picture.</summary>
        private static void LearnTalent(UiNode icon, AccessItem host)
        {
            if (icon.Frame == null || host.Kind != ItemKind.Text || host.Node.Text == null) return;
            string stem = System.Text.RegularExpressions.Regex.Replace(Labels.Stem(icon.Frame), "_(small|full)$", "");
            if (!stem.StartsWith("talent_", StringComparison.Ordinal) || stem.StartsWith("talent_skill_", StringComparison.Ordinal)) return;
            // "Navigator Talent: Read Charts" (job, then the talent's name) or "Sharp Steering Talent".
            string text = TextUtil.ForSpeech(host.Node.Text);
            var named = System.Text.RegularExpressions.Regex.Match(text, @"^.+? Talent:\s*(.+)$");
            string name = named.Success ? named.Groups[1].Value : null;
            if (name == null)
            {
                var m = TalentLine.Match(text);
                if (m.Success) name = m.Groups[1].Value;
            }
            if (name != null && name.Length <= 40) GameNames.LearnTalent(stem, name);
        }

        /// <summary>
        /// "Size:" and "Large" drawn as two labels on one row read as one line,
        /// "Size: Large". Only a label ending in a colon takes the next one.
        /// </summary>
        private static List<AccessItem> MergePairs(List<AccessItem> items)
        {
            var result = new List<AccessItem>();
            for (int i = 0; i < items.Count; i++)
            {
                var it = items[i];
                // A lone number (a slot's "3") belongs with the text in its box: "3: Egwene Schnur".
                if (it.Kind == ItemKind.Text && i + 1 < items.Count && System.Text.RegularExpressions.Regex.IsMatch(it.Label ?? "", @"^\d{1,2}$"))
                {
                    var next = items[i + 1];
                    if (next.Kind == ItemKind.Text && next.Node.Parent != null && SmallBox(it.Node, next.Node)
                        && (next.Node.Parent == it.Node.Parent || next.Node.Parent == it.Node.Parent?.Parent || next.Node.Parent?.Parent == it.Node.Parent))
                    {
                        it.Label = it.Label + ": " + next.Label;
                        result.Add(it);
                        i++;
                        continue;
                    }
                }
                // ... also when the number is drawn below the text.
                if (it.Kind == ItemKind.Text && i + 1 < items.Count && items[i + 1].Kind == ItemKind.Text
                    && System.Text.RegularExpressions.Regex.IsMatch(items[i + 1].Label ?? "", @"^\d{1,2}$"))
                {
                    var num = items[i + 1];
                    if (num.Node.Parent != null && SmallBox(it.Node, num.Node)
                        && (num.Node.Parent == it.Node.Parent || num.Node.Parent == it.Node.Parent?.Parent || num.Node.Parent?.Parent == it.Node.Parent))
                    {
                        it.Label = num.Label + ": " + it.Label;
                        result.Add(it);
                        i++;
                        continue;
                    }
                }
                if (it.Kind == ItemKind.Text && i + 1 < items.Count && it.Label.TrimEnd().EndsWith(":", StringComparison.Ordinal))
                {
                    var next = items[i + 1];
                    if (next.Kind == ItemKind.Text && next.Region == it.Region && next.Scroller == it.Scroller
                        && Math.Abs(next.Node.WorldY - it.Node.WorldY) <= 14 && next.Node.Left >= it.Node.Left)
                    {
                        it.Label = it.Label.TrimEnd() + " " + next.Label;
                        result.Add(it);
                        i++;
                        continue;
                    }
                }
                result.Add(it);
            }
            return result;
        }

        /// <summary>A number and a line close together, as in a crew slot's box ("3" over its name), not across a whole panel.</summary>
        private static bool SmallBox(UiNode a, UiNode b) =>
            Math.Abs(a.WorldX - b.WorldX) < 200 && Math.Abs(a.WorldY - b.WorldY) < 60;

        private static string StripCursor(string s)
        {
            if (s == null) return s;
            s = s.TrimEnd();
            return s.EndsWith("_", StringComparison.Ordinal) ? s.Substring(0, s.Length - 1) : s;
        }

        private static UiNode ScrollerOf(UiNode n) => n.Ancestor(a => a.Kind == NodeKind.Table || a.Kind == NodeKind.Scroll);

        private AccessItem MakeControl(UiNode c, HashSet<UiNode> consumed)
        {
            var item = new AccessItem { Node = c, Scroller = ScrollerOf(c) };
            if (_gridCards.TryGetValue(c, out int col))
            {
                item.Kind = ItemKind.Cell;
                item.Table = c.Ancestor(a => a.Kind == NodeKind.Table);
                item.Label = TextOf(c, consumed, stopAtControls: true);
                item.RowIdx = c.Parent?.CellIdx ?? -1;
                item.GridCol = col;
                return item;
            }
            switch (c.Kind)
            {
                case NodeKind.Cell:
                    item.Kind = ItemKind.Cell;
                    item.Table = c.Ancestor(a => a.Kind == NodeKind.Table);
                    item.Label = TextOf(c, consumed, stopAtControls: true);
                    item.RowIdx = c.CellIdx;
                    item.IsSelected = RowHighlighted(c);
                    return item;

                case NodeKind.Slider:
                    item.Kind = ItemKind.Slider;
                    item.Label = SliderCaption(c, out var caption) ?? NearbyText(c, consumed);
                    if (caption != null) _sliderCaptions[item] = caption;
                    return item;

                case NodeKind.Checkbox:
                    // The STECheckbox node holds a menu item; that inner item is reported instead.
                    return null;
            }

            // Menu item.
            if (c.Ancestor(a => a.Kind == NodeKind.MenuItem) != null) return null;   // images nested in a button
            item.Enabled = c.Enabled;
            string stem = Labels.Stem(c.Frame) ?? "";
            string title = Labels.Clean(c.HoverTitle);
            string inner = TextOf(c, consumed, false, out bool iconsOnly);
            if (title == null && iconsOnly && !string.IsNullOrEmpty(inner))
            {
                // An icon button with its caption drawn beside it: "New Ship" + the icon's "needs rank".
                string near = NearbyText(c, consumed);
                if (near != null) inner = TextUtil.Join(near, Residual(inner, near));
            }
            item.Description = Labels.Clean(c.HoverDesc);
            if (item.Description != null && title != null && string.Equals(item.Description, title, StringComparison.OrdinalIgnoreCase))
                item.Description = null;

            // A decorative plate behind a row of buttons (main_menu_trio_bg) is not a control.
            if (title == null && string.IsNullOrEmpty(inner) && (stem.EndsWith("_bg", StringComparison.Ordinal) || Decorative.Contains(stem)) && CaptionOf(c) == null) return null;
            if (stem == "clear" && FullScreen(c))
            {
                item.Kind = ItemKind.Continue;
                item.Label = "Continue";
                return item;
            }
            if (stem == "star" || stem.StartsWith("star_", StringComparison.Ordinal))
            {
                // The "star this item" marker on list rows: star_disabled when unmarked, star_<colour> when marked.
                item.Kind = ItemKind.Button;
                item.Label = stem == "star" ? "Star, not starred" : "Star, " + stem.Substring(5) + " star";
                return item;
            }
            if (title != null && (stem == "btn_rename" || string.Equals(title, "Search", StringComparison.OrdinalIgnoreCase)))
            {
                // A text field: a wide plate that starts typing when pressed, with the
                // current words (or a hint such as "enter search term") drawn on it.
                // Once a search is set the plate is redrawn as a nine-slice image with
                // no frame name, so the tooltip title identifies it too.
                var shown = Root.Descendants().Where(n => n.Kind == NodeKind.Label && n.Shown && !string.IsNullOrWhiteSpace(n.Text) && !consumed.Contains(n)
                                                          && !n.Text.TrimEnd().EndsWith("|", StringComparison.Ordinal)
                                                          && Math.Abs(n.WorldX - c.WorldX) < c.WorldW / 2 && Math.Abs(n.WorldY - c.WorldY) < c.WorldH / 2)
                                              .OrderBy(n => n.WorldX).ToList();
                foreach (var n in shown) consumed.Add(n);
                item.Kind = ItemKind.Edit;
                string words = TextUtil.ForSpeech(TextUtil.Join(shown.Select(n => n.Text)));
                item.Label = TextUtil.Join(title + ":", string.IsNullOrEmpty(words) ? "blank" : words);
                return item;
            }
            if (stem.StartsWith("textarea", StringComparison.Ordinal) && title == null && (string.IsNullOrEmpty(inner) || iconsOnly))
            {
                // A text plate that can be clicked (a priority's summary box): it is
                // named by the words drawn on it, which are separate labels on top.
                var on = Root.Descendants().Where(n => n.Kind == NodeKind.Label && n.Shown && !string.IsNullOrWhiteSpace(n.Text) && !consumed.Contains(n)
                                                       && Math.Abs(n.WorldX - c.WorldX) < c.WorldW / 2 && Math.Abs(n.WorldY - c.WorldY) < c.WorldH / 2)
                                           .ToList();
                on.Sort(ReadingCompare);
                foreach (var n in on) consumed.Add(n);
                item.Kind = ItemKind.Button;
                string words = TextUtil.Join(on.Select(n => n.Text));
                item.Label = TextUtil.Join(string.IsNullOrEmpty(words) ? "Details" : words, iconsOnly ? inner : null);
                return item;
            }
            if (stem.StartsWith("btn_options_minus", StringComparison.Ordinal) || stem.StartsWith("btn_options_plus", StringComparison.Ordinal))
            {
                // A minus / plus pair around a value ("20% Volume"): say the value and the direction.
                item.Kind = ItemKind.Button;
                bool plus = stem.StartsWith("btn_options_plus", StringComparison.Ordinal);
                string what = title ?? BetweenPair(c, plus ? "btn_options_minus" : "btn_options_plus");
                item.Label = TextUtil.Join(what, plus ? "increase" : "decrease");
                return item;
            }
            if (stem.StartsWith("btn_skin_switch", StringComparison.Ordinal))
            {
                // Paired arrows (previous / next) that change what a slot or a
                // portrait shows. Say which way, and for what.
                item.Kind = ItemKind.Button;
                var pair = c.Parent?.Children.Where(k => k.Kind == NodeKind.MenuItem && k.VisibleChain && Labels.Stem(k.Frame) == stem).ToList();
                bool left = pair != null && pair.Count == 2 ? c.WorldX < pair.First(k => k != c).WorldX : true;
                string what = title ?? SlotCaption(c);
                item.Label = TextUtil.Join(what, left ? "previous" : "next");
                return item;
            }
            if (stem.Contains("checked"))
            {
                // btn_option_checked / btn_option_unchecked(_system)
                item.Kind = ItemKind.Checkbox;
                item.Checked = !stem.Contains("unchecked");
            }
            else if (stem.StartsWith("btn_table", StringComparison.Ordinal) && (stem.Contains("_sort") || stem.Contains("_filter")) && title == null && string.IsNullOrEmpty(inner))
            {
                // Column sort / filter buttons sit beside a header image: "Sort by price".
                item.Kind = ItemKind.Button;
                string header = ColumnHeaderNear(c);
                bool sort = stem.Contains("_sort");
                item.Label = (sort ? "Sort" : "Filter") + (header != null ? " by " + header : "");
                if (sort && (c.Frame ?? "").Contains("_highlight")) item.Label += ", current sort";
                if (sort && stem.Contains("flipped")) item.Label += ", reversed";
                if (!sort && (stem.EndsWith("_on", StringComparison.Ordinal) || stem.Contains("filter_on"))) item.Label += ", on";
                return item;
            }
            else if (stem.StartsWith("btn_tab_", StringComparison.Ordinal) || stem.StartsWith("ui_table6_tab_", StringComparison.Ordinal))
            {
                item.Kind = ItemKind.Tab;
                item.IsSelected = Labels.FrameSaysSelected(c.Frame) || (c.Frame ?? "").Contains("_highlight");
            }
            else item.Kind = ItemKind.Button;

            // An image button showing only a number ("$405" on the purchase button): say what it is too.
            if (title == null && !string.IsNullOrEmpty(inner) && inner.Count(char.IsLetter) < 3)
                inner = TextUtil.Join(CaptionOf(c) ?? Labels.FromFrame(c.Frame), inner);
            item.Label = title ?? (string.IsNullOrEmpty(inner) ? null : inner) ?? CaptionOf(c);
            if (item.Label == null)
            {
                string near = NearbyText(c, consumed);
                string fromFrame = Labels.FromFrame(c.Frame);
                // A number beside an image button (the price by the purchase button): "Purchase. $405".
                if (near != null && fromFrame != null && near.Count(char.IsLetter) < 3) item.Label = TextUtil.Join(fromFrame, near);
                else item.Label = near ?? fromFrame;
                // A plain panel-shaped touch area with no name, text or image is not a control a player uses.
                if (item.Label == null && c.Frame == null) return null;
            }
            else if (title != null && !string.IsNullOrEmpty(inner) && !string.Equals(inner, title, StringComparison.OrdinalIgnoreCase))
            {
                // A button showing live text (a count, a price) under a fixed tooltip title;
                // when the text already starts with the title (a contact's name), just the text.
                // A caption that is a short form of the title keeps only what it adds:
                // "Spice Hall (13)" under "Spice Hall Leave" is "Spice Hall Leave (13)".
                string extra = inner.StartsWith(title, StringComparison.OrdinalIgnoreCase) ? null : CaptionBeyond(inner, title);
                item.Label = inner.StartsWith(title, StringComparison.OrdinalIgnoreCase) ? inner
                           : extra != null ? (extra.Length == 0 ? title : title + " " + extra)
                           : TextUtil.Join(title, inner);
            }
            // A checkbox's caption is usually a separate label beside it.
            if (item.Kind == ItemKind.Checkbox && title == null && string.IsNullOrEmpty(inner))
                item.Label = NearbyText(c, consumed) ?? item.Label;
            // One with no caption at the head of a list of ticked rows ticks them all.
            if (item.Kind == ItemKind.Checkbox && item.Label == "Checkbox" && HeadsList(c))
                item.Label = "Select all";
            if (item.Kind == ItemKind.Checkbox && title != null)
                ConsumeMatching(c, title, consumed);
            return item;
        }

        /// <summary>
        /// What a caption says beyond its tooltip title, when every word of it is in
        /// the title: "(13)" for "Spice Hall (13)" under "Spice Hall Leave", "" for
        /// "Pay Wages" under "Pay Crew Wages". Null when the caption has words of its own.
        /// </summary>
        private static string CaptionBeyond(string caption, string title)
        {
            string Word(string w) => new string(w.Where(char.IsLetter).ToArray()).ToLowerInvariant();
            var have = new HashSet<string>(title.Split(new[] { ' ', '-', '/' }, StringSplitOptions.RemoveEmptyEntries).Select(Word).Where(w => w.Length > 0));
            var rest = new List<string>();
            int said = 0;
            foreach (string w in caption.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries))
            {
                string bare = Word(w);
                if (bare.Length == 0) { rest.Add(w); continue; }   // a number, "(13)"
                if (!have.Contains(bare)) return null;
                said++;
            }
            return said == 0 ? null : string.Join(" ", rest);
        }

        // Picture "buttons" that do nothing when pressed: the plate under the credits and
        // cargo readouts on the crew pages. Their numbers read as text.
        private static readonly HashSet<string> Decorative = new HashSet<string>(StringComparer.Ordinal) { "main_hud_credit_tray" };

        /// <summary>Is this control just above a list, within its width (a column header)?</summary>
        private bool HeadsList(UiNode c) =>
            Root.Descendants().Any(t => t.Kind == NodeKind.Table && t.VisibleChain && c.WorldX >= t.Left && c.WorldX <= t.Right
                                        && c.WorldY >= t.Top - 10 && c.WorldY <= t.Top + 90);

        private static readonly Dictionary<string, string> HeaderWords = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            { "ui_exchange_header_resource", "resource" }, { "ui_exchange_header_price", "price" },
            { "ui_exchange_header_ppu", "price per unit" }, { "ui_exchange_header_global", "galactic price" },
            { "ui_exchange_header_legal", "legality" }, { "ui_exchange_header_highdemand", "demand" },
            { "ui_datalist_header_origin", "origin" }, { "ui_datalist_header_conflict", "conflict" },
        };

        /// <summary>The column header image nearest a sort / filter button on its row.</summary>
        private string ColumnHeaderNear(UiNode button)
        {
            string best = null; float bestD = 160;
            foreach (var n in Root.Descendants())
            {
                if (n.Kind != NodeKind.Sprite || n.Frame == null || !n.Shown) continue;
                if (!HeaderWords.TryGetValue(Labels.Stem(n.Frame), out string w)) continue;
                if (Math.Abs(n.WorldY - button.WorldY) > 30) continue;
                float d = Math.Abs(n.WorldX - button.WorldX);
                if (d < bestD) { bestD = d; best = w; }
            }
            return best;
        }

        /// <summary>
        /// A generic button's caption is often a separate image drawn on it
        /// ("btn_text_navigate"): name the button by that image if it has one.
        /// </summary>
        private static string CaptionOf(UiNode menuItem)
        {
            foreach (var d in menuItem.Descendants())
            {
                if (d == menuItem || d.Frame == null || !d.VisibleChain) continue;
                if (d.Frame.StartsWith("btn_text_", StringComparison.OrdinalIgnoreCase))
                    return Labels.FromFrame(d.Frame);
            }
            return null;
        }

        /// <summary>
        /// Text inside a control — its labels and information icons — in layout
        /// order (a two-column list row reads column by column). Marks the labels
        /// used so they are not listed again.
        /// </summary>
        private string TextOf(UiNode control, HashSet<UiNode> consumed, bool stopAtControls) =>
            TextOf(control, consumed, stopAtControls, out _);

        private string TextOf(UiNode control, HashSet<UiNode> consumed, bool stopAtControls, out bool iconsOnly)
        {
            var labels = new List<UiNode>();
            CollectLabels(control, labels, stopAtControls, true);
            foreach (var l in labels) consumed.Add(l);
            // A reputation box on the row reads as one phrase, where its first number stood.
            var said = new Dictionary<UiNode, string>();
            var repBox = control.Descendants().FirstOrDefault(d => d.Kind == NodeKind.Sprite && d.Shown && Labels.Stem(d.Frame) == "ui_rep_bg");
            if (repBox != null && RepPhrase(repBox, labels, out var used) is string rep)
            {
                said[used[0]] = rep;   // the personal rep, leftmost on the numbers' row
                labels.RemoveAll(t => t != used[0] && used.Contains(t));
            }
            string Spoken(UiNode l) => said.TryGetValue(l, out string s) ? s : StripCursor(l.Text);
            var icons = IconsIn(control, stopAtControls);
            string ranges = RangeProfile(icons);
            iconsOnly = labels.Count == 0 && icons.Count > 0;
            if (icons.Count == 0)
            {
                // (A crew talent's only icons are its slot stars: its name, then where it reaches.)
                var lines = Layout.Order(labels, Layout.Of).Select(Spoken).ToList();
                if (ranges != null) lines.Insert(Math.Min(1, lines.Count), ranges);
                return TextUtil.Join(lines);
            }
            if (ranges != null && labels.All(l => TextUtil.ForSpeech(l.Text).Length <= 4))
            {
                // A weapon card: the weapon, its state ("firing", "out of range", "20% damaged"),
                // then the ranges it fires at. A ship talent card the same way, with
                // its count ("x1") after its name. (Verified live: a weapon's check mark
                // is "will fire"; its highlight is only the card the game is showing.)
                var byLayout = Layout.Order(icons, Layout.Of);
                bool weapon = byLayout.Any(i => i.Frame.StartsWith("ship_comp_weapon", StringComparison.Ordinal));
                var words = byLayout.Where(i => i.Frame.StartsWith("ship_comp_", StringComparison.Ordinal))
                                   .Concat(byLayout.Where(i => !i.Frame.StartsWith("ship_comp_", StringComparison.Ordinal)))
                                   .Select(i => IconWords(i)).Where(w => w != null).Distinct().ToList();
                var states = words.Where(w => CardStates.Contains(w)).ToList();
                var names = words.Where(w => !CardStates.Contains(w)).ToList();
                if (weapon)
                {
                    states.Remove("selected");
                    int k = states.IndexOf("checked");
                    if (k >= 0) states[k] = "firing";
                }
                else if (states.Contains("selected")) states.Remove("checked");
                if (CardDamage(control) is string damage) states.Add(damage);
                var head = names.Take(1).Concat(labels.Select(l => TextUtil.ForSpeech(l.Text))).Concat(names.Skip(1)).Concat(states).Where(w => w.Length > 0).ToList();
                if (!weapon && labels.Any(l => System.Text.RegularExpressions.Regex.IsMatch(TextUtil.ForSpeech(l.Text), @"^x\d+$")))
                    ranges = ranges.Replace("fires at", "usable at").Replace("cannot fire", "cannot be used");
                return TextUtil.Join(string.Join(", ", head), ranges);
            }

            // Text in layout order; each icon read after the nearest line in its own column.
            var all = new List<UiNode>(labels); all.AddRange(icons);
            var region = new Dictionary<UiNode, int>();
            var ordered = Layout.Order(all, Layout.Of, (n, r) => region[n] = r);
            var textOrder = ordered.Where(n => n.Kind == NodeKind.Label).ToList();
            var after = new Dictionary<UiNode, List<string>>();
            var leading = new List<string>();
            foreach (var icon in ordered.Where(n => n.Kind != NodeKind.Label))
            {
                string w = IconWords(icon);
                if (w == null) continue;
                var same = textOrder.Where(t => region[t] == region[icon]).ToList();
                var pool = same.Count > 0 ? same : textOrder;
                var host = pool.OrderBy(t => Math.Abs(t.WorldY - icon.WorldY) + 0.25f * Math.Abs(t.WorldX - icon.WorldX)).FirstOrDefault();
                if (host == null) { leading.Add(w); continue; }
                if (Mentions(host.Text, w)) continue;
                // An icon that names what a line of the row already names ("Luxury Rations").
                if (textOrder.Any(t => t.Text != null && t.Text.IndexOf(w, StringComparison.OrdinalIgnoreCase) >= 0)) continue;
                if (!after.TryGetValue(host, out var list)) after[host] = list = new List<string>();
                list.Add(w);
            }
            LearnFactionFromRow(textOrder, icons);
            LearnCommodityFromRow(textOrder, icons);
            var parts = new List<string>();
            if (leading.Count > 0) parts.Add(string.Join(", ", leading));
            foreach (var t in textOrder)
            {
                string s = Spoken(t);
                if (after.TryGetValue(t, out var ws)) s = WithIcons(s, ws);
                parts.Add(s);
                // The ranges right after the first line (the weapon's or talent's name).
                if (ranges != null && t == textOrder[0]) { parts.Add(ranges); ranges = null; }
            }
            if (ranges != null) parts.Add(ranges);
            return TextUtil.Join(parts);
        }

        private static readonly HashSet<string> CardStates = new HashSet<string>(StringComparer.Ordinal) { "selected", "checked", "out of range" };

        /// <summary>
        /// A damaged component: the red overlay over its picture covers the damaged
        /// share (verified: "10-20% damage" drew it 20 of 100 high). "20% damaged".
        /// </summary>
        private static string CardDamage(UiNode card)
        {
            var overlay = card.Descendants().FirstOrDefault(d => d.Frame == "ship_comp_damage_overlay.png" && d.Shown && d.WorldH > 0.5f);
            if (overlay == null) return null;
            var pic = overlay.Parent?.Children.FirstOrDefault(c => c.Frame != null && c.Frame.StartsWith("ship_comp_", StringComparison.Ordinal)
                                                                   && c.Frame != overlay.Frame && c.WorldH > 10);
            float full = pic?.WorldH ?? 100f;
            int pct = (int)Math.Round(Math.Min(1f, overlay.WorldH / full) * 100);
            return pct <= 0 ? null : pct >= 100 ? "destroyed" : pct + "% damaged";
        }

        private static readonly System.Text.RegularExpressions.Regex RepLine =
            new System.Text.RegularExpressions.Regex(@"^[-+]?\d+ Rep\b");
        private static readonly System.Text.RegularExpressions.Regex FactionName =
            new System.Text.RegularExpressions.Regex(@"^(House \S.*|\S.* Syndicate|Independents?|Zealots)$");

        /// <summary>
        /// Faction banners are numbered pictures. A row that shows one banner, a
        /// name and then an "N Rep" line (Faction Politics) names that banner.
        /// </summary>
        private static void LearnFactionFromRow(List<UiNode> textOrder, List<UiNode> icons)
        {
            var banners = icons.Select(i => Icons.BannerNumber(i.Frame)).Where(b => b >= 0).Distinct().ToList();
            if (banners.Count != 1) return;
            for (int i = 0; i + 1 < textOrder.Count; i++)
            {
                string name = TextUtil.ForSpeech(textOrder[i].Text);
                if (RepLine.IsMatch(TextUtil.ForSpeech(textOrder[i + 1].Text)) && name.Length >= 3 && name.Length <= 40)
                {
                    GameNames.LearnFaction(banners[0], name);
                    return;
                }
            }
        }

        private static readonly System.Text.RegularExpressions.Regex ResourceFrame =
            new System.Text.RegularExpressions.Regex(@"^icon_resource_(\d+)\.png$");

        /// <summary>
        /// Commodities are numbered pictures too. A list row (the Exchange, the
        /// cargo hold) that shows exactly one commodity icon and starts with a
        /// name names that commodity.
        /// </summary>
        private static void LearnCommodityFromRow(List<UiNode> textOrder, List<UiNode> icons)
        {
            var res = icons.Select(i => i.Frame == null ? null : ResourceFrame.Match(i.Frame)).Where(m => m != null && m.Success)
                           .Select(m => int.Parse(m.Groups[1].Value)).Distinct().ToList();
            if (res.Count != 1 || textOrder.Count == 0) return;
            // The name is the text nearest the icon on its right.
            var icon = icons.First(i => i.Frame != null && ResourceFrame.IsMatch(i.Frame));
            // (Quantity badges like "1 unit" sit on the icon too: a name starts with a letter.)
            var name = textOrder.Where(t => t.WorldX > icon.WorldX && Math.Abs(t.WorldY - icon.WorldY) < 30
                                            && t.Text != null && t.Text.TrimStart().Length > 0 && char.IsLetter(t.Text.TrimStart()[0]))
                                .OrderBy(t => t.WorldX - icon.WorldX).FirstOrDefault();
            if (name == null) return;
            string n = TextUtil.ForSpeech(name.Text);
            if (n.Length < 2 || n.Length > 32 || !n.Any(char.IsLetter) || n.Contains("$")) return;
            GameNames.LearnCommodity(res[0], n);
        }

        private static readonly System.Text.RegularExpressions.Regex LeadName =
            new System.Text.RegularExpressions.Regex(@"^([A-Za-z][A-Za-z .'-]{0,30}?)(?::\s*|\s+(?=\())(.+)$");

        /// <summary>
        /// "Ship Mass (Total/Max): 5820/6000" for the line "Mass: 5820/6000" under that
        /// title; "Pilot (Crew/Ship): (30/24), 125%" for "Pilot (30/24), 125%". Null when
        /// the line does not start with words of the title.
        /// </summary>
        private static string TitleForLead(string line, string title)
        {
            var m = LeadName.Match(line);
            if (!m.Success) return null;
            string Bare(string w) => new string(w.Where(char.IsLetter).ToArray()).ToLowerInvariant();
            var have = title.Split(new[] { ' ', '(', ')', '/', '[', ']', '+', '-' }, StringSplitOptions.RemoveEmptyEntries).Select(Bare).Where(w => w.Length > 0).ToList();
            var lead = m.Groups[1].Value.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries).Select(Bare).Where(w => w.Length > 0).ToList();
            bool Said(string w) => have.Any(h => h == w || Math.Min(h.Length, w.Length) >= 5 && (h.StartsWith(w, StringComparison.Ordinal) || w.StartsWith(h, StringComparison.Ordinal)));
            if (lead.Count == 0 || !lead.All(Said)) return null;
            return title + ": " + m.Groups[2].Value.Trim();
        }

        /// <summary>"- Large -" is the caption "Large".</summary>
        private static string StripDashes(string s)
        {
            var m = System.Text.RegularExpressions.Regex.Match(s ?? "", @"^[-–—]+\s*(.*?[A-Za-z].*?)\s*[-–—]+$");
            return m.Success ? m.Groups[1].Value : s;
        }

        /// <summary>"8 Strength" already says "Strength Attribute"; "9" does not say "Quadrant Danger".</summary>
        private static bool TitleSaid(string text, string title)
        {
            var words = title.Split(new[] { ' ', ':', '-' }, StringSplitOptions.RemoveEmptyEntries)
                             .Where(w => w.Length >= 3 && !TitleNoise.Contains(w)).ToList();
            return words.Count > 0 && words.All(w => text.IndexOf(w, StringComparison.OrdinalIgnoreCase) >= 0);
        }

        private static readonly HashSet<string> TitleNoise = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            { "attribute", "attributes", "skill", "skills", "stat", "stats", "the", "and", "level" };

        private static readonly HashSet<string> GenericWords = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            { "skill", "check", "failed", "icon", "event", "prop", "the", "of", "and", "level", "contact" };

        /// <summary>
        /// Does the text already say what the icon says? ("7 Exploration" vs. an
        /// "explorer" icon, "Navigator Talent" vs. a "navigation check" icon.)
        /// </summary>
        private static bool Mentions(string text, string iconWords)
        {
            if (string.IsNullOrEmpty(text) || string.IsNullOrEmpty(iconWords)) return false;
            string t = new string(text.Where(char.IsLetter).ToArray()).ToLowerInvariant();
            var all = iconWords.Split(new[] { ' ', ',', '-' }, StringSplitOptions.RemoveEmptyEntries)
                               .Select(w => new string(w.Where(char.IsLetter).ToArray()).ToLowerInvariant())
                               .Where(w => w.Length >= 4).ToList();
            var words = all.Where(w => !GenericWords.Contains(w)).ToList();
            if (words.Count == 0) words = all;   // only generic words ("contact"): they must be said themselves
            if (words.Count == 0) return false;
            return words.All(w => t.Contains(w.Length > 5 ? w.Substring(0, 5) : w));
        }

        /// <summary>Append icon words to a line: "Sells: X, Y", or "(visited)" after a sentence.</summary>
        private static string WithIcons(string line, IEnumerable<string> words)
        {
            string w = string.Join(", ", words);
            if (string.IsNullOrEmpty(w)) return line;
            if (string.IsNullOrEmpty(line)) return w;
            string trimmed = line.TrimEnd();
            if (trimmed.EndsWith(":", StringComparison.Ordinal)) return trimmed + " " + w;
            if (trimmed.EndsWith(".", StringComparison.Ordinal) || trimmed.EndsWith("!", StringComparison.Ordinal) || trimmed.EndsWith("?", StringComparison.Ordinal))
                return trimmed + " (" + w + ")";
            return trimmed + ": " + w;
        }

        private static readonly System.Text.RegularExpressions.Regex RangeDot =
            new System.Text.RegularExpressions.Regex(@"^ui_combat_rangefinder_ship_(red|orange|gray|blue)\.png$");

        /// <summary>
        /// A weapon's range stars (ui_combat_rangefinder_ship_*), left to right for
        /// ranges 5 down to 1 (verified: a torpedo with its stars on the left "can
        /// only be fired between Range 4 and 5"): red is the optimal range, orange
        /// ranges it can still fire at, gray ranges it cannot. The dots are removed
        /// from <paramref name="icons"/>.
        /// </summary>
        private static string RangeProfile(List<UiNode> icons)
        {
            string crew = CrewRangeProfile(icons);
            if (crew != null) return crew;
            var dots = icons.Where(i => i.Frame != null && RangeDot.IsMatch(i.Frame)).OrderBy(i => i.WorldX).ToList();
            if (dots.Count == 0) return null;
            icons.RemoveAll(i => dots.Contains(i));
            var optimal = new List<int>(); var usable = new List<int>();
            for (int i = 0; i < dots.Count; i++)
            {
                int range = dots.Count - i;
                string c = RangeDot.Match(dots[i].Frame).Groups[1].Value;
                if (c == "red") { optimal.Add(range); usable.Add(range); }
                else if (c == "orange" || c == "blue") usable.Add(range);
            }
            optimal.Sort(); usable.Sort();
            if (usable.Count == 0) return "cannot fire at any range";
            string span = Span(usable);
            if (optimal.Count == 0) return "fires at " + span;
            return optimal.SequenceEqual(usable) ? $"fires at {span}, all optimal" : $"optimal {Span(optimal)}, fires at {span}";
        }

        /// <summary>"range 5", "ranges 2 to 4", "ranges 1, 3 and 5".</summary>
        private static string Span(List<int> r) =>
            r.Count == 1 ? "range " + r[0]
            : r.Count > 2 && r.Last() - r.First() == r.Count - 1 ? $"ranges {r.First()} to {r.Last()}"
            : "ranges " + string.Join(", ", r.Take(r.Count - 1)) + " and " + r.Last();

        private static readonly System.Text.RegularExpressions.Regex CrewDot =
            new System.Text.RegularExpressions.Regex(@"^ui_combat_rangefinder_(gray|blue|red|green|aoe|crew_x)\.png$");

        /// <summary>
        /// A crew-combat talent's eight stars: left four are our slots 4 to 1,
        /// right four the enemy's slots 1 to 4. Blue: slots the fighter can use it
        /// from; red: enemy slots it hits; green: our slots it can target.
        /// </summary>
        private static string CrewRangeProfile(List<UiNode> icons)
        {
            // (Seen live: a talent hides the stars it does not use, and an area attack adds
            // an "aoe" bar under the slots it hits together. The card holds all eight stars.)
            const string AoeFrame = "ui_combat_rangefinder_aoe.png";
            var shown = icons.Where(i => i.Frame != null && CrewDot.IsMatch(i.Frame)).ToList();
            if (shown.Count == 0) return null;
            var dots = shown[0].Parent?.Children.Where(c => c.Frame != null && c.Frame != AoeFrame && CrewDot.IsMatch(c.Frame))
                                .OrderBy(c => c.WorldX).ToList();
            if (dots == null || dots.Count != 8) return null;
            icons.RemoveAll(i => shown.Contains(i));
            var aoe = shown.FirstOrDefault(i => i.Frame == AoeFrame);
            var from = new List<int>(); var hits = new List<int>(); var allies = new List<int>();
            for (int i = 0; i < 8; i++)
            {
                if (!dots[i].Shown) continue;
                string c = CrewDot.Match(dots[i].Frame).Groups[1].Value;
                int slot = i < 4 ? 4 - i : i - 3;
                bool ours = i < 4;
                if (c == "blue" && ours) from.Add(slot);
                else if (c == "green" && ours) allies.Add(slot);
                else if ((c == "red" || c == "aoe") && !ours) hits.Add(slot);
                else if (c == "green" && !ours) hits.Add(slot);
            }
            string Slots(List<int> l) { l.Sort(); return "slot" + Span(l).Substring(5); }   // "slot 2", "slots 1 to 3", "slots 1 and 4"
            // Only our side lit, nothing else (Skip): nothing to choose, nothing to say.
            if (from.Count == 0 && hits.Count == 0) return null;
            var parts = new List<string>();
            if (from.Count > 0) parts.Add("use from " + Slots(from));
            if (hits.Count > 0) parts.Add("hits enemy " + Slots(hits) + (aoe != null && hits.Count > 1 ? " at once" : ""));
            if (allies.Count > 0) parts.Add("targets our " + Slots(allies));
            return parts.Count == 0 ? null : string.Join(", ", parts);
        }

        /// <summary>Information icons inside a control (not its own button images, not inside nested controls).</summary>
        private static List<UiNode> IconsIn(UiNode control, bool stopAtControls)
        {
            var found = new List<UiNode>();
            void Walk(UiNode n, bool root)
            {
                if (!n.VisibleChain || n.Kind == NodeKind.Hover || n.Kind == NodeKind.Label) return;
                if (!root && IsControlKind(n.Kind) && stopAtControls) return;
                if (!root && n.Kind == NodeKind.Sprite && n.Shown && (Icons.Describe(n.Frame) != null || n.Frame != null && (RangeDot.IsMatch(n.Frame) || CrewDot.IsMatch(n.Frame)))
                    && n.Addr != control.NormalImage && n.Addr != control.DisabledImage
                    && !(control.Kind == NodeKind.MenuItem && n.Parent == control))
                {
                    found.Add(n);
                    return;   // its own child icons are described with it
                }
                foreach (var c in n.Children) Walk(c, false);
            }
            Walk(control, true);
            return found;
        }

        private static void CollectLabels(UiNode n, List<UiNode> into, bool stopAtControls, bool isRoot)
        {
            if (!n.VisibleChain || n.Kind == NodeKind.Hover) return;
            if (!isRoot && stopAtControls && IsControlKind(n.Kind)) return;
            if (n.Kind == NodeKind.Label)
            {
                if (n.Opacity > 8 && !string.IsNullOrWhiteSpace(n.Text)) into.Add(n);
                return;
            }
            foreach (var c in n.Children) CollectLabels(c, into, stopAtControls, false);
        }

        /// <summary>
        /// Caption for an image button with no tooltip and no text of its own: the
        /// text in the small container (row) that holds the button's menu, if that
        /// container is not the whole screen.
        /// </summary>
        private string NearbyText(UiNode control, HashSet<UiNode> consumed)
        {
            var menu = control.Parent;
            var row = menu?.Parent;
            if (row == null || row == Root || row == Screen || row == Scene) return null;
            if (FullScreen(row) && row.Kind != NodeKind.Checkbox) return null;
            var labels = new List<UiNode>();
            CollectLabels(row, labels, true, true);
            labels.RemoveAll(l => consumed.Contains(l));
            if (labels.Count == 0) return null;
            int buttons = row.Descendants().Count(d => d.Kind == NodeKind.MenuItem && d.VisibleChain);
            if (buttons > 1)
            {
                // Several captioned buttons share the row: this button's caption is the nearest one.
                var best = labels.OrderBy(l => Math.Abs(l.WorldX - control.WorldX) + Math.Abs(l.WorldY - control.WorldY)).First();
                if (Math.Abs(best.WorldX - control.WorldX) + Math.Abs(best.WorldY - control.WorldY) > 160) return null;
                consumed.Add(best);
                return TextUtil.ForSpeech(best.Text);
            }
            if (labels.Count > 4) return null;
            labels.Sort(ReadingCompare);
            foreach (var l in labels) consumed.Add(l);
            return TextUtil.Join(labels.Select(l => l.Text));
        }

        /// <summary>
        /// A slider's caption: the short line of text just above it ("PURCHASE",
        /// "Strength 8"), passing over a long description in between. A value the
        /// caption repeats at its end ("Strength 8") is dropped: the slider says it.
        /// </summary>
        private string SliderCaption(UiNode slider, out UiNode pick)
        {
            UiNode best = null, nearest = null; float bestD = 150, nearestD = 90;
            foreach (var n in Root.Descendants())
            {
                if (n.Kind != NodeKind.Label || !n.Shown || string.IsNullOrWhiteSpace(n.Text)) continue;
                float dy = n.WorldY - slider.WorldY;
                if (dy <= 0 || Math.Abs(n.WorldX - slider.WorldX) > Math.Max(slider.WorldW, 300)) continue;
                if (dy < nearestD) { nearestD = dy; nearest = n; }
                if (TextUtil.ForSpeech(n.Text).Length <= 30 && dy < bestD) { bestD = dy; best = n; }
            }
            pick = best ?? nearest;
            if (pick == null) return null;
            string caption = TextUtil.ForSpeech(pick.Text);
            var m = System.Text.RegularExpressions.Regex.Match(caption, @"^(.*\D)\s+(\d+(?:\.\d+)?)$");
            if (m.Success && m.Groups[1].Value.Trim().Length >= 3
                && Math.Abs(double.Parse(m.Groups[2].Value, System.Globalization.CultureInfo.InvariantCulture) - slider.SliderValue) < 1.01)
                caption = m.Groups[1].Value.Trim();
            return caption;
        }

        /// <summary>
        /// The text drawn between a button and its partner on the same row (the
        /// value between a minus and a plus), without claiming it.
        /// </summary>
        private string BetweenPair(UiNode button, string partnerStemPrefix)
        {
            UiNode partner = null;
            foreach (var n in Root.Descendants())
                if (n.Kind == NodeKind.MenuItem && n.VisibleChain && n != button && Math.Abs(n.WorldY - button.WorldY) < 20
                    && Labels.Stem(n.Frame)?.StartsWith(partnerStemPrefix, StringComparison.Ordinal) == true
                    && (partner == null || Math.Abs(n.WorldX - button.WorldX) < Math.Abs(partner.WorldX - button.WorldX)))
                    partner = n;
            if (partner == null) return null;
            float lo = Math.Min(button.WorldX, partner.WorldX), hi = Math.Max(button.WorldX, partner.WorldX);
            var between = Root.Descendants().Where(n => n.Kind == NodeKind.Label && n.Shown && !string.IsNullOrWhiteSpace(n.Text)
                                                        && n.WorldX > lo && n.WorldX < hi && Math.Abs(n.WorldY - button.WorldY) < 25)
                                            .OrderBy(n => n.WorldX).Select(n => n.Text);
            string s = TextUtil.Join(between);
            if (s.Length == 0) return null;
            // The caption of the toggle that starts the row names what the value is for ("Music On" → "Music").
            string name = Root.Descendants().Where(n => n.Kind == NodeKind.Label && n.Shown && !string.IsNullOrWhiteSpace(n.Text)
                                                       && n.WorldX < lo - 40 && Math.Abs(n.WorldY - button.WorldY) < 25)
                                            .OrderByDescending(n => n.WorldX).Select(n => n.Text).FirstOrDefault();
            if (!string.IsNullOrEmpty(name))
            {
                foreach (var suffix in new[] { " On", " Off", " on", " off" })
                    if (name.EndsWith(suffix, StringComparison.Ordinal)) { name = name.Substring(0, name.Length - suffix.Length); break; }
                int colon = name.IndexOf(':');
                if (colon > 0) name = name.Substring(0, colon);
                s = name.Trim() + " " + s;
            }
            return s;
        }

        /// <summary>
        /// What a pair of arrows changes: the text of the small container that holds
        /// them (a crew slot: its number and who is in it), without claiming it.
        /// </summary>
        private string SlotCaption(UiNode arrow)
        {
            var box = arrow.Parent?.Parent;
            if (box == null || box == Root || box == Screen || FullScreen(box)) return null;
            var labels = new List<UiNode>();
            CollectLabels(box, labels, true, true);
            if (labels.Count == 0) return null;
            var num = labels.FirstOrDefault(l => System.Text.RegularExpressions.Regex.IsMatch(l.Text.Trim(), @"^\d{1,2}$"));
            var name = labels.FirstOrDefault(l => l != num && l.Text.Any(char.IsLetter));
            string n = num != null ? "Slot " + num.Text.Trim() : null;
            return TextUtil.Join(n, name == null ? null : TextUtil.ForSpeech(name.Text));
        }

        /// <summary>The words of <paramref name="iconWords"/> that <paramref name="caption"/> does not already say.</summary>
        private static string Residual(string iconWords, string caption)
        {
            var have = new HashSet<string>(caption.ToLowerInvariant().Split(new[] { ' ', ',', '.' }, StringSplitOptions.RemoveEmptyEntries));
            var rest = iconWords.Split(new[] { ' ', ',' }, StringSplitOptions.RemoveEmptyEntries).Where(w => !have.Contains(w.ToLowerInvariant())).ToList();
            return rest.Count == 0 ? null : string.Join(" ", rest);
        }

        private void ConsumeMatching(UiNode control, string title, HashSet<UiNode> consumed)
        {
            var row = control.Parent?.Parent;
            if (row == null || row == Root) row = Root;
            foreach (var n in row.Descendants())
                if (n.Kind == NodeKind.Label && n.Text != null && string.Equals(TextUtil.ForSpeech(n.Text), title, StringComparison.OrdinalIgnoreCase))
                    consumed.Add(n);
        }

        private static List<AccessItem> Dedupe(List<AccessItem> items)
        {
            var result = new List<AccessItem>();
            foreach (var it in items)
            {
                if (it.Kind == ItemKind.Text && result.Any(o => o.Kind == ItemKind.Text && o.Label == it.Label
                        && Math.Abs(o.Node.WorldY - it.Node.WorldY) < 30 && Math.Abs(o.Node.WorldX - it.Node.WorldX) < 60))
                    continue;
                // A caption drawn at both ends of a row ("Large" left and right of the component
                // slots) reads once, at the left.
                if (it.Kind == ItemKind.Text && it.Node.Kind == NodeKind.Label && (it.Label ?? "").Length <= 20 && (it.Label ?? "").Any(char.IsLetter))
                {
                    int twin = result.FindIndex(o => o.Kind == ItemKind.Text && o.Node.Kind == NodeKind.Label && o.Label == it.Label && o.Node.Parent == it.Node.Parent
                                                     && Math.Abs(o.Node.WorldY - it.Node.WorldY) < 4 && Math.Abs(o.Node.WorldX - it.Node.WorldX) >= 300);
                    if (twin >= 0)
                    {
                        if (it.Node.WorldX < result[twin].Node.WorldX) result[twin] = it;
                        continue;
                    }
                }
                // The same picture button drawn twice in one place (two layers each with the
                // cargo tray): one button, the one that says more.
                if (it.Kind == ItemKind.Button && it.Node.Frame != null)
                {
                    int twin = result.FindIndex(o => o.Kind == ItemKind.Button && o.Node.Frame == it.Node.Frame
                                                     && Math.Abs(o.Node.WorldX - it.Node.WorldX) < 2 && Math.Abs(o.Node.WorldY - it.Node.WorldY) < 2
                                                     && Math.Abs(o.Node.WorldW - it.Node.WorldW) < 2 && Math.Abs(o.Node.WorldH - it.Node.WorldH) < 2);
                    if (twin >= 0)
                    {
                        if ((it.Label ?? "").Length > (result[twin].Label ?? "").Length) result[twin] = it;
                        continue;
                    }
                }
                result.Add(it);
            }
            return result;
        }

        // ------------------------------------------------------------------ order

        private static int RowKey(UiNode n) => (int)Math.Round(n.Top / 12.0);

        private static int ReadingCompare(UiNode a, UiNode b)
        {
            int dy = RowKey(b).CompareTo(RowKey(a));
            return dy != 0 ? dy : a.Left.CompareTo(b.Left);
        }

        /// <summary>A rectangle to lay out: one item, or a whole list kept together.</summary>
        private sealed class Block
        {
            public float L, R, T, B;
            public List<AccessItem> Items = new List<AccessItem>();
            public bool IsList;
            public int Region;
        }

        /// <summary>
        /// Reading order by recursive XY-cut: split the items at the widest empty
        /// horizontal or vertical gap and recurse, so side-by-side panels are read
        /// one panel at a time instead of interleaved line by line. Lists (table
        /// and scroll views) are kept together as one block in row order.
        /// </summary>
        private List<AccessItem> Order(List<AccessItem> items)
        {
            var blocks = new List<Block>();
            var byScroller = new Dictionary<UiNode, Block>();
            // "Click anywhere to continue" covers the whole screen; it reads last.
            var continues = items.Where(i => i.Kind == ItemKind.Continue || i.IsCloser).ToList();
            foreach (var it in items)
            {
                if (it.Kind == ItemKind.Continue || it.IsCloser) continue;
                var sc = OutermostScroller(it.Node);
                var group = sc ?? GroupOf(it.Node);
                if (group != null)
                {
                    var box = Layout.Of(it.Node);
                    if (!byScroller.TryGetValue(group, out var blk))
                    {
                        blk = sc != null
                            ? new Block { L = sc.Left, R = sc.Right, T = sc.Top, B = sc.Bottom, IsList = true }
                            : new Block { L = box.L, R = box.R, T = box.T, B = box.B, IsList = true };
                        byScroller[group] = blk;
                        blocks.Add(blk);
                    }
                    else if (sc == null)
                    {
                        // A layer's box is the whole screen; its block is the area its items cover.
                        blk.L = Math.Min(blk.L, box.L); blk.R = Math.Max(blk.R, box.R);
                        blk.T = Math.Max(blk.T, box.T); blk.B = Math.Min(blk.B, box.B);
                    }
                    blk.Items.Add(it);
                }
                else
                {
                    var n = it.Node;
                    float w = Math.Max(n.WorldW, 1), h = Math.Max(n.WorldH, 1);
                    blocks.Add(new Block { L = n.WorldX - w / 2, R = n.WorldX + w / 2, T = n.WorldY + h / 2, B = n.WorldY - h / 2, Items = { it } });
                }
            }
            foreach (var kv in byScroller)
            {
                var blk = kv.Value;
                if (kv.Key.Kind != NodeKind.Table)
                {
                    // A scrolling panel of text and buttons: laid out like the screen.
                    blk.Items = Layout.Order(blk.Items, it => Layout.Of(it.Node));
                    continue;
                }
                // Rows in row order; within a row the row itself first, then the buttons on it.
                blk.Items.Sort((a, b) =>
                {
                    int ia = CellIndex(a), ib = CellIndex(b);
                    if (ia != ib) return ia.CompareTo(ib);
                    // Grid rows: card by card, left to right, each card's buttons after it.
                    float xa = CardX(a), xb = CardX(b);
                    if (Math.Abs(xa - xb) > 1) return xa.CompareTo(xb);
                    bool ca = a.Kind == ItemKind.Cell, cb = b.Kind == ItemKind.Cell;
                    if (ca != cb) return ca ? -1 : 1;
                    return ReadingCompare(a.Node, b.Node);
                });
            }
            // Lay the blocks out; each list is its own region (Tab stops), other
            // items take the column / panel region the layout gives them.
            var result = new List<AccessItem>();
            int listRegion = 1000;
            var ordered = Layout.Order(blocks, b => new Box(b.L, b.R, b.T, b.B), (b, r) => b.Region = b.IsList ? ++listRegion : r);
            foreach (var b in ordered)
                foreach (var it in b.Items) { it.Region = b.Region; result.Add(it); }
            foreach (var c in continues) { c.Region = ++listRegion; result.Add(c); }
            return result;
        }

        /// <summary>
        /// The game layer an item belongs to (the event log, a HUD strip, a stats
        /// panel), below what is presented: its items read together as one block.
        /// </summary>
        private UiNode GroupOf(UiNode n)
        {
            for (var p = n.Parent; p != null && p != Root && p != Screen && p != Scene; p = p.Parent)
                if (p.Class != null && (_rtti.IsA(p.Class, "STLayer") || _rtti.IsA(p.Class, "STELinearLayer")))
                    return p;
            return null;
        }

        private static UiNode OutermostScroller(UiNode n)
        {
            UiNode found = null;
            for (var p = n.Parent; p != null; p = p.Parent)
                if (p.Kind == NodeKind.Table || p.Kind == NodeKind.Scroll) found = p;
            return found;
        }

        /// <summary>The x of the grid card an item is on (0 for ordinary rows).</summary>
        private float CardX(AccessItem it)
        {
            for (var p = it.Node; p != null; p = p.Parent)
                if (_gridCards.ContainsKey(p)) return CardBox(p).WorldX;
            return 0;
        }

        private static int CellIndex(AccessItem it)
        {
            for (var p = it.Node; p != null; p = p.Parent)
                if (p.Kind == NodeKind.Cell) return p.CellIdx;
            return -1;
        }

        // ------------------------------------------------------------------ title

        /// <summary>The heading: short text in the top band of the presented area, roughly centred.</summary>
        private string FindTitle()
        {
            if (Items.Count == 0) return null;
            // A screen about one named thing (a crew member, the ship) shows the name
            // only in its rename field: "Rename Character: Elizabeth Bear".
            var rename = Items.FirstOrDefault(i => i.Kind == ItemKind.Edit
                                                   && (i.Node.HoverTitle ?? "").StartsWith("Rename", StringComparison.OrdinalIgnoreCase));
            int colon = rename?.Label?.IndexOf(": ", StringComparison.Ordinal) ?? -1;
            if (colon > 0 && !IsModal) { TitleIsSubject = true; return rename.Label.Substring(colon + 2); }
            if (IsPanel)
            {
                // A panel's heading is its top-most short line outside any list.
                var head = Items.Where(i => i.Kind == ItemKind.Text && i.Scroller == null && i.Label.Length <= 80
                                            && i.Label.Count(char.IsLetter) >= 3)
                                .OrderByDescending(i => i.Node.Top).FirstOrDefault();
                return head?.Label;
            }
            float top = DesignH, cx = DesignW / 2, halfW = DesignW / 2;
            if (IsModal)
            {
                var sized = Items.Where(i => i.Node.WorldW > 0).ToList();
                if (sized.Count == 0) return null;
                top = sized.Max(i => i.Node.Top);
                float l = sized.Min(i => i.Node.Left), r = sized.Max(i => i.Node.Right);
                cx = (l + r) / 2; halfW = Math.Max(1, (r - l) / 2);
            }
            // Among short lines in the top band, the one nearest the centre line wins
            // (the location name on the map HUD, a dialog's heading).
            AccessItem best = null;
            float bestScore = float.MaxValue;
            foreach (var it in Items)
            {
                if (it.Kind != ItemKind.Text || it.Scroller != null || it.Node.Text == null) continue;
                if (it.Label.Length > 80 || it.Node.Text.Count(char.IsLetter) < 3) continue;
                if (it.Node.Top < top - DesignH * 0.12f) continue;
                float dx = Math.Abs(it.Node.WorldX - cx);
                if (dx > halfW * 0.4f) continue;
                float score = dx + (top - it.Node.Top) * 2f;
                if (score < bestScore) { bestScore = score; best = it; }
            }
            // The heading's own words, without a tooltip prefix ("Heybern", not "System Name: Heybern").
            return best == null ? null : TextUtil.ForSpeech(StripCursor(best.Node.Text));
        }

        // ------------------------------------------------------------------ story dialogue

        /// <summary>Name labels of the people talking in a story / officer message (not lines of dialogue).</summary>
        public readonly HashSet<UiNode> SpeakerLabels = new HashSet<UiNode>();

        private UiNode _leftSpeaker, _rightSpeaker;
        private float? _arrowX;

        private void FindSpeakers()
        {
            if (Cinema == null) return;
            foreach (var n in Cinema.Descendants())
            {
                if (!n.Shown) continue;
                if (n.Frame != null && n.Frame.StartsWith("ui_blockplayer_arrow", StringComparison.Ordinal)) _arrowX = n.WorldX;
                if (n.Kind != NodeKind.Label || string.IsNullOrWhiteSpace(n.Text) || n.Parent == null) continue;
                bool nameplate = n.Parent.Children.Any(s => s.Frame == "ui_blockplayer_dialogbox.png" && s.Shown);
                if (!nameplate) continue;
                SpeakerLabels.Add(n);
                if (n.WorldX < DesignW / 2) _leftSpeaker = n; else _rightSpeaker = n;
            }
        }

        /// <summary>Who is speaking now: the side the dialogue arrow points to, else the only visible name.</summary>
        public string CurrentSpeaker()
        {
            if (Cinema == null) return null;
            UiNode who = null;
            if (_arrowX.HasValue) who = _arrowX.Value < DesignW / 2 ? _leftSpeaker : _rightSpeaker;
            else if (_leftSpeaker != null && _rightSpeaker == null) who = _leftSpeaker;
            else if (_rightSpeaker != null && _leftSpeaker == null) who = _rightSpeaker;
            return who == null ? null : TextUtil.ForSpeech(who.Text);
        }

        // ------------------------------------------------------------------ helpers

        /// <summary>All standalone text lines on the presented area, in order (speaker name plates excluded).</summary>
        public IEnumerable<AccessItem> TextItems => Items.Concat(Quiet).Where(i => i.Kind == ItemKind.Text && !i.LiveQuiet && !SpeakerLabels.Contains(i.Node));
    }
}
