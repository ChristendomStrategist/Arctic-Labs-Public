using System.Collections.Generic;
using System.Text;
using Godot;

namespace DarkestUnderworlds.Access
{
    internal sealed class MainMenuScreen : Screen
    {
        public MainMenuScreen(Node root) : base(root) { }

        public override string Name => "Main menu";

        public override List<Item> BuildItems()
        {
            var items = ItemCollector.Collect(Root);
            foreach (Item it in items)
            {
                // Continue's tooltip describes the saved game ("The Royal Seal in the Other Sun..."),
                // or says why there is nothing to continue.
                if (it.Target is Button b && b.Name == "ContinueButton")
                {
                    string save = ItemCollector.Tip(b);
                    if (save.Length > 0) it.Text = "Continue: " + save;
                }
                // The tip under the menu changes when clicked; Enter does the same here.
                if (it.Source is RichTextLabel tip && tip.Name == "Orientation")
                {
                    it.Text = TextUtil.Join(it.Text, TextUtil.EndsSentence(it.Text) ? "Press Enter for the next tip." : "press Enter for the next tip");
                    it.Activate = () =>
                    {
                        var glue = GameInfo.Glue;
                        if (glue == null) return;
                        tip.Text = glue.NextMainMenuTip();
                        Speech.Say(NodeUtil.Text(tip));
                    };
                }
            }
            return items;
        }
    }

    /// <summary>
    /// Send Feedback, which the game also opens by itself when one of its scripts fails
    /// (then with the error message at the top).
    /// </summary>
    internal sealed class BugReportScreen : Screen
    {
        public BugReportScreen(Node root) : base(root) { }

        public override string Name
        {
            get
            {
                string header = NodeUtil.Text(Root.GetNodeOrNull("%Header"));
                return string.IsNullOrEmpty(header) ? "Send feedback" : header;
            }
        }

        public override string Intro()
        {
            string bug = NodeUtil.Text(Root.GetNodeOrNull("%Bug"));
            return bug.Length > 0 ? "The game reported a problem: " + bug : null;
        }

        public override List<Item> BuildItems()
        {
            Node header = Root.GetNodeOrNull("%Header");
            return ItemCollector.Collect(Root, n => n == header);
        }

        public override string KeysHelp => "Type in the edit boxes; Send becomes available once there is a description. Escape or Cancel closes.";
    }

    /// <summary>The developers' error list, shown instead of Send Feedback when reports are off.</summary>
    internal sealed class ErrorScreen : Screen
    {
        public ErrorScreen(Node root) : base(root) { }

        public override string Name => "Error";

        public override string Intro() => NodeUtil.Text(Root.GetNodeOrNull("%Body"));
    }

    /// <summary>New Game: pick a mission and a hell (or leave them random), then Play.</summary>
    internal sealed class NewGameScreen : DialogScreen
    {
        public NewGameScreen(Node root) : base(root, "New game") { }

        public override string Intro() => TextUtil.Join("Mission: " + Selected("MissionContents"), "Hell: " + Selected("UnderworldContents"));

        private string Selected(string listName)
        {
            Node list = NodeUtil.FindByName(Root, listName);
            if (list == null) return "";
            foreach (Node item in list.GetChildren())
                if (NodeUtil.IsShown(item.GetNodeOrNull("%Selected")))
                    return NodeUtil.Text(item.GetNodeOrNull("%Label"));
            return "";
        }

        public override List<Item> BuildItems()
        {
            var items = new List<Item>();
            // The ℹ popup for a mission or hell sits on top when open (and only there).
            var boxes = new List<Node>();
            foreach (Node c in Root.GetChildren())
                if (NodeUtil.HasScript(c, "StoryInfo") && NodeUtil.IsShown(c))
                {
                    boxes.Add(c);
                    items.AddRange(ItemCollector.Collect(c));
                }
            KeepBoxOpen(items);
            foreach (Item it in base.BuildItems())
                if (!boxes.Exists(b => (it.Source ?? it.Target) is Node s && NodeUtil.Valid(s) && (s == b || b.IsAncestorOf(s))))
                    items.Add(it);
            // Replay Previous shows which mission and hell only in its tooltip.
            foreach (Item it in items)
                if (it.Target is Button b && b.Name == "PreviousButton" && !b.Disabled)
                {
                    string tip = ItemCollector.Tip(b);
                    if (tip.Length > 0) it.Text = TextUtil.Join(it.Text, tip);
                }
            return items;
        }

        public override string KeysHelp => "D reads the details of a mission or hell; I opens its info box, where you can keep it from being picked at random. Play starts the game.";

        /// <summary>
        /// The game closes the info box as soon as the mission's button loses the focus, so the
        /// box's check box (Don't choose at random) is toggled here without taking the focus.
        /// </summary>
        private static void KeepBoxOpen(List<Item> items)
        {
            foreach (Item it in items)
                if (it.Kind == ItemKind.Check && it.Target is BaseButton cb)
                {
                    it.NoFocus = true;
                    it.Activate = () =>
                    {
                        if (!NodeUtil.Valid(cb) || cb.IsQueuedForDeletion()) return;
                        cb.ButtonPressed = !cb.ButtonPressed; // the game's toggled handler saves it
                        Speech.Say(it.Speak());
                    };
                }
        }

        private Node _infoBox;

        /// <summary>Read the info box when it opens, and put the cursor on it.</summary>
        public override void Tick()
        {
            Node box = null;
            foreach (Node c in Root.GetChildren())
                if (NodeUtil.HasScript(c, "StoryInfo") && !c.IsQueuedForDeletion()) box = c;
            if (box == _infoBox) return;
            _infoBox = box;
            if (box == null) return;
            var items = ItemCollector.Collect(box);
            var sb = new System.Text.StringBuilder("Info.");
            foreach (Item it in items) sb.Append(' ').Append(it.Speak()).Append('.');
            Speech.Say(sb.ToString());
            Item first = items.Find(it => it.Target != null) ?? (items.Count > 0 ? items[0] : null);
            if (first != null) Controller.NoteRead(first.Source);
        }

        /// <summary>I: the ℹ button of the mission or hell under the cursor (the game's info box).</summary>
        public override bool OnKey(KeyInfo key)
        {
            // Escape closes just the info box when one is open (the game would close New Game).
            if (key.Is(Key.Escape) && _infoBox != null && NodeUtil.Valid(_infoBox) && !_infoBox.IsQueuedForDeletion())
            {
                GameInfo.CancelPopup();
                Speech.Say("Info closed.");
                return true;
            }
            if (!key.Is(Key.I)) return false;
            Node item = Controller.CurrentItem?.Source;
            var info = item?.GetNodeOrNull<BaseButton>("%InfoButton");
            if (info == null || !NodeUtil.IsShown(info))
            {
                Speech.Say("No info for this one.");
                return true;
            }
            info.EmitSignal(BaseButton.SignalName.Pressed);
            return true;
        }
    }

    /// <summary>Help from the Options dialog: a topic list (with section headings) and the topic's text.</summary>
    internal sealed class HelpScreen : DialogScreen
    {
        public HelpScreen(Node root) : base(root, "Help") { }

        /// <summary>The Options dialog that opened Help is hidden for good; don't let it block the Underworld button.</summary>
        public override void OnEnter() => GameInfo.ReleaseHiddenOptions();

        private Node Lines => NodeUtil.FindByName(Root, "Lines");

        public override List<Item> BuildItems()
        {
            var items = base.BuildItems();
            Node lines = Lines;
            foreach (Item it in items)
            {
                // Section names are drawn as disabled topics; subtopics are indented under them.
                if (it.Kind == ItemKind.Tab && it.Target is Button b && b.Disabled)
                {
                    it.Kind = ItemKind.Text;
                    it.Text = NodeUtil.Text(b) + ", section";
                    it.Target = null;
                }
                // Page Down jumps from the topics to the chosen topic's text.
                if (lines != null && it.Source != null && lines.IsAncestorOf(it.Source)) it.Group = "Text";
                else if (it.Kind == ItemKind.Tab || it.Text.EndsWith(", section")) it.Group = "Topics";
            }
            return items;
        }

        private ulong _shownTopic;
        private bool _topicSeen;
        private ulong _readAt;

        /// <summary>A topic chosen with Enter replaces the text beside the list; read it, as it appears.</summary>
        public override void Tick()
        {
            Node lines = Lines;
            Node first = null;
            if (lines != null)
                foreach (Node c in lines.GetChildren())
                    if (!c.IsQueuedForDeletion())
                    {
                        first = c;
                        break;
                    }
            ulong id = first?.GetInstanceId() ?? 0;
            if (id != _shownTopic)
            {
                _shownTopic = id;
                if (first == null) return;
                // The topic shown when Help opens is not read; later ones are, after the tab's own "selected".
                if (_topicSeen) _readAt = Time.GetTicksMsec() + 150;
                _topicSeen = true;
                return;
            }
            if (_readAt == 0 || Time.GetTicksMsec() < _readAt) return;
            _readAt = 0;
            var sb = new System.Text.StringBuilder();
            foreach (Item it in ItemCollector.Collect(lines))
            {
                string s = it.Speak();
                if (s.Length == 0) continue;
                if (sb.Length > 0) sb.Append(' ');
                sb.Append(s);
                if (!TextUtil.EndsSentence(s)) sb.Append('.');
            }
            if (sb.Length > 0 && Settings.AutoRead) Speech.Output(sb.ToString(), false);
        }

        public override string KeysHelp =>
            "Up and Down move through the topics and then the text of the chosen topic; Enter shows a topic and reads it. " +
            "Page Down jumps to the text, Page Up back to the topics. Escape closes.";
    }

    /// <summary>
    /// The small popups over the story (Inventory, a team member, the Underworld). The game closes
    /// them with a click outside; Escape does that here (in the game it would open Options instead).
    /// </summary>
    internal abstract class PopupScreen : Screen
    {
        protected PopupScreen(Node root) : base(root) { }

        public override bool OnKey(KeyInfo key)
        {
            if (key.Is(Key.Escape))
            {
                GameInfo.CancelPopup();
                return true;
            }
            return false;
        }

        /// <summary>The popup's text (not its buttons), read when it opens.</summary>
        protected string TextOfItems()
        {
            var sb = new StringBuilder();
            foreach (Item it in BuildItems())
            {
                if (it.Target != null) continue;
                string s = it.Speak();
                if (string.Equals(s, Name, System.StringComparison.OrdinalIgnoreCase)) continue;
                if (sb.Length > 0) sb.Append(". ");
                sb.Append(s);
            }
            return sb.ToString();
        }

        public override string KeysHelp => "Escape closes this.";
    }

    internal sealed class InventoryScreen : PopupScreen
    {
        public InventoryScreen(Node root) : base(root) { }

        public override string Name => "Inventory";

        public override string Intro() => TextOfItems();
    }

    internal sealed class PersonScreen : PopupScreen
    {
        public PersonScreen(Node root) : base(root) { }

        public override string Name
        {
            get
            {
                string n = NodeUtil.Text(Root.GetNodeOrNull("%Name"));
                return string.IsNullOrEmpty(n) ? "Person" : n;
            }
        }

        public override List<Item> BuildItems()
        {
            Node nameLabel = Root.GetNodeOrNull("%Name");
            return ItemCollector.Collect(Root, n => n == nameLabel);
        }

        /// <summary>When the story asks you to pick someone, the panel has a Choose button.</summary>
        public override string Intro()
        {
            Node choose = Root.GetNodeOrNull("%ChooseContainer");
            string text = TextOfItems();
            return choose != null && NodeUtil.IsShown(choose, 0.01f) ? TextUtil.Join(text, "Choose button available") : text;
        }
    }

    /// <summary>The Underworld popup: Map, Mission and The Story So Far tabs.</summary>
    internal sealed class UnderworldScreen : PopupScreen
    {
        public UnderworldScreen(Node root) : base(root) { }

        public override string Name => "Underworld";

        /// <summary>
        /// The Map tab is a drawing: place names scattered over a picture. Read it instead as the
        /// route, in order, with where you have been and where you are.
        /// </summary>
        public override List<Item> BuildItems()
        {
            Node map = NodeUtil.FindByName(Root, "Map");
            Node questMap = map == null ? null : NodeUtil.FindByName(map, "QuestMap");
            if (questMap == null || !NodeUtil.IsShown(map)) return ItemCollector.Collect(Root);
            var items = new List<Item>();
            foreach (string stop in MapText.Route(questMap))
                items.Add(new Item { Kind = ItemKind.Text, Text = stop, Source = null, Group = "Map" });
            // the tabs, without the map's scattered labels
            ItemCollector.Walk(Root.GetNodeOrNull("TopButtons") ?? Root, items, null, true);
            return items;
        }

        public override string KeysHelp => "The Map tab lists the route in order. Enter on Mission or The Story So Far shows that tab. Escape closes.";

        public override string Intro() => PageText();

        private string _page;

        /// <summary>Read the new tab's content when the player switches tabs.</summary>
        public override void Tick()
        {
            string page = VisiblePage();
            if (_page != null && page != _page) Speech.Output(PageText(), false);
            _page = page;
        }

        private string VisiblePage()
        {
            foreach (string name in new[] { "Map", "Mission", "Synopsis" })
                if (NodeUtil.IsShown(NodeUtil.FindByName(Root, name))) return name;
            return "";
        }

        private string PageText()
        {
            switch (VisiblePage())
            {
                case "Map":
                    Node questMap = NodeUtil.FindByName(Root, "QuestMap");
                    return questMap == null ? "" : string.Join(". ", MapText.Route(questMap));
                case "Mission":
                    return NodeUtil.Text(NodeUtil.FindByName(Root, "MissionText"));
                case "Synopsis":
                    return NodeUtil.Text(NodeUtil.FindByName(Root, "SynopsisText"));
            }
            return "";
        }
    }

    /// <summary>Between events the game zooms out to the map and walks the team to the next place.</summary>
    internal sealed class TravelScreen : Screen
    {
        public TravelScreen(Node root) : base(root) { }

        public override string Name
        {
            get
            {
                // The destination is the current beat; many beats are unnamed points on the way.
                string place = MapText.CurrentPlace();
                if (string.IsNullOrEmpty(place)) return "Traveling";
                return place.StartsWith("near ") ? "Traveling to a place " + place : "Traveling to " + place;
            }
        }

        /// <summary>Where the team is going, then the route as the Underworld's Map tab lists it.</summary>
        public override List<Item> BuildItems()
        {
            var items = new List<Item> { new Item { Kind = ItemKind.Text, Text = Name, Source = Root, Group = "Destination" } };
            Node questMap = Root.GetNodeOrNull("QuestMap");
            if (questMap != null)
                foreach (string stop in MapText.Route(questMap))
                    items.Add(new Item { Kind = ItemKind.Text, Text = stop, Group = "Route" });
            return items;
        }

        public override string KeysHelp => "Up and Down read where the team is going and the route so far; the story goes on by itself.";
    }

    internal sealed class CardReviewScreen : Screen
    {
        private readonly Node _cardGame;

        public CardReviewScreen(Node root, Node cardGame) : base(root)
        {
            _cardGame = cardGame;
        }

        public override string Name => "Previous plays";

        public override List<Item> BuildItems()
        {
            var items = new List<Item>();
            foreach (Node n in Root.GetChildren())
            {
                var d = Cards.State(n);
                if (d == null) continue;
                Node sprite = n;
                items.Add(new Item
                {
                    Kind = ItemKind.Text,
                    Source = n,
                    Live = () => ReviewText(sprite),
                });
            }
            return items;
        }

        private static string ReviewText(Node sprite)
        {
            var d = Cards.State(sprite);
            if (d == null) return "";
            bool lost = d.ContainsKey("mechanics") && d["mechanics"].AsString() == "l";
            string title = d.ContainsKey("title") ? TextUtil.ForSpeech(d["title"].AsString()) : "";
            string action = d.ContainsKey("flavor") ? TextUtil.ForSpeech(d["flavor"].AsString()) : "";
            string who = "";
            if (d.ContainsKey("actor"))
            {
                int a = d["actor"].AsInt32();
                if (a > 0) who = GameInfo.PersonName(GameInfo.TeamMember(a));
            }
            // "Tamar is a Natural Leader" already says who played it.
            if (who.Length > 0 && action.IndexOf(who, System.StringComparison.OrdinalIgnoreCase) >= 0) who = "";
            return TextUtil.Join(lost ? "Lost" : "Won", title, action.Length > 0 ? "with " + action : "", who);
        }

        public override string Intro() => TextUtil.Count(BuildItems().Count, "play") + ". Escape closes.";

        public override bool OnKey(KeyInfo key)
        {
            if (key.Is(Key.Escape) || key.Is(Key.R))
            {
                ChallengeText.CloseReview(Root);
                return true;
            }
            return false;
        }
    }
}
