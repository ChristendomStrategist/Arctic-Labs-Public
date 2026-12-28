using System;
using System.Collections.Generic;
using System.Text;
using Godot;

namespace DarkestUnderworlds.Access
{
    /// <summary>
    /// The story screen: the narrative panel (paragraphs, responses, Continue), the sidebar
    /// (instructions, face picker) and the info bar (top counters, team portraits). New text
    /// is read by NarrativeWatcher; this class decides what Up and Down walk through.
    /// </summary>
    internal class PlayScreen : Screen
    {
        public PlayScreen(Node play) : base(play) { }

        public override string Name => "Story";

        protected Node NarrativePanel => Root.GetNodeOrNull("TextContainer/TopBottom/NarrativePanel");
        protected Node Sidebar => Root.GetNodeOrNull("TextContainer/SidebarContainer");
        protected Node InfoBar => Root.GetParent()?.GetNodeOrNull("InfoBar");

        public override List<Item> BuildItems()
        {
            var items = new List<Item>();
            AddMainItems(items);
            AddStoryItems(items);
            if (Sidebar != null) ItemCollector.Walk(Sidebar, items, null, true);
            AddInfoBar(items);
            return items;
        }

        protected virtual void AddMainItems(List<Item> items) { }

        protected void AddStoryItems(List<Item> items)
        {
            Node panel = NarrativePanel;
            if (panel == null || !NodeUtil.IsShown(panel, 0.01f)) return;
            int start = items.Count;
            ItemCollector.Walk(panel, items, null, true);
            for (int i = start; i < items.Count; i++)
            {
                if (items[i].Group == null) items[i].Group = "Story";
                // Earlier lines are dimmed once you respond; F5 reads only what is current.
                if (items[i].Kind == ItemKind.Text && items[i].Source is CanvasItem ci && NodeUtil.EffectiveAlpha(ci) < 0.9f)
                    items[i].SkipInReadAll = true;
            }
        }

        protected void AddInfoBar(List<Item> items)
        {
            Node bar = InfoBar;
            if (bar == null) return;
            int start = items.Count;
            ItemCollector.Walk(bar, items, null, true);
            // F5 reads the story; F2 and F3 read the bars.
            for (int i = start; i < items.Count; i++) items[i].SkipInReadAll = true;
        }

        /// <summary>The story's text is hidden only while one scene fades out and the next fades in.</summary>
        public override string EmptyText => "The scene is changing.";

        /// <summary>The game moves focus to Continue or the first response after every line; stay quiet.</summary>
        public override bool AnnounceGameFocus(Control focus) => false;

        /// <summary>
        /// Coming back from Options or a popup, the game leaves its focus on the button that opened
        /// it, so Enter would open it again instead of continuing. Give focus back to the story.
        /// </summary>
        public override void OnEnter()
        {
            Node panel = NarrativePanel;
            if (panel == null) return;
            Control focus = Controller.Owner?.GetViewport()?.GuiGetFocusOwner();
            if (focus != null && (panel.IsAncestorOf(focus) || Root.IsAncestorOf(focus))) return;
            panel.Call("focusContinue");
            focus = Controller.Owner?.GetViewport()?.GuiGetFocusOwner();
            if (focus != null && panel.IsAncestorOf(focus)) return;
            // No Continue or response: the story's own buttons (the end-of-game buttons) instead.
            foreach (Node contents in NarrativeWatcher.ContentsNodes(Root))
                foreach (Node n in NodeUtil.Descendants(contents))
                    if (n is BaseButton b && !b.Disabled && NodeUtil.IsShown(b) && ItemCollector.IsReachable(b))
                    {
                        b.GrabFocus(true);
                        return;
                    }
        }

        /// <summary>Start reading at the newest paragraph rather than the top of the history.</summary>
        public override int InitialCursor(List<Item> items)
        {
            Node last = NarrativeWatcher.LastText;
            for (int i = items.Count - 1; i >= 0; i--)
                if (items[i].Source == last || (last == null && items[i].Kind == ItemKind.Text && items[i].Group == "Story"))
                    return i;
            return -1;
        }

        public override bool OnKey(KeyInfo key)
        {
            int n = Digit(key);
            if (n <= 0) return false;
            if (FindResponse(n) is Button b)
            {
                // Press it after this key event is finished, so the digit can never also land in
                // a text field the response opens (the name entry grabs focus immediately).
                if (!b.Disabled) b.CallDeferred(GodotObject.MethodName.EmitSignal, BaseButton.SignalName.Pressed);
                else Speech.Say(Widgets.ResponseText(b.GetParent()));
                return true;
            }
            // A response still fading in answers to its own digit shortcut.
            if (FadingResponse(n)) return false;
            Speech.Say("No response " + n + ".");
            return true;
        }

        private bool FadingResponse(int number)
        {
            foreach (Node contents in NarrativeWatcher.ContentsNodes(Root))
                foreach (Node child in contents.GetChildren())
                    if (NodeUtil.HasScript(child, "ResponseButton") && !child.IsQueuedForDeletion() &&
                        Widgets.ResponseNumber(child) == number && NodeUtil.IsShown(contents, 0.01f))
                        return true;
            return false;
        }

        private static int Digit(KeyInfo key)
        {
            if (key.Ctrl || key.Alt || key.Shift) return 0;
            if (key.Key >= Key.Key1 && key.Key <= Key.Key9) return (int)(key.Key - Key.Key0);
            if (key.Key >= Key.Kp1 && key.Key <= Key.Kp9) return (int)(key.Key - Key.Kp0);
            return 0;
        }

        protected IEnumerable<Node> Responses()
        {
            foreach (Node contents in NarrativeWatcher.ContentsNodes(Root))
            {
                if (!NodeUtil.IsShown(contents, 0.01f)) continue;
                foreach (Node child in contents.GetChildren())
                    if (NodeUtil.HasScript(child, "ResponseButton") && !child.IsQueuedForDeletion() &&
                        NodeUtil.EffectiveAlpha((CanvasItem)child) >= 0.3f)
                        yield return child;
            }
        }

        /// <summary>The story shows a response or Continue, so Enter belongs to it.</summary>
        public bool StoryWaiting()
        {
            foreach (Node _ in Responses()) return true;
            return false;
        }

        private Button FindResponse(int number)
        {
            foreach (Node r in Responses())
                if (Widgets.ResponseNumber(r) == number) return Widgets.ButtonOf(r);
            return null;
        }

        /// <summary>Enter on a line of text: continue if the game offers Continue, else explain.</summary>
        public string EnterHint()
        {
            int count = 0;
            string waiting = null;
            foreach (Node r in Responses())
            {
                Button b = Widgets.ButtonOf(r);
                // Continue, Proceed and similar buttons answer to Enter themselves, once they are
                // available (recruiting keeps Continue waiting until the team is complete). While
                // they fade in they are disabled too; that is not worth saying.
                bool enterKey = Widgets.IsContinue(r) || (b != null && b.Shortcut != null && b.Shortcut.GetAsText().Contains("Enter"));
                if (enterKey)
                {
                    if (b == null || !b.Disabled) return null;
                    if (NodeUtil.EffectiveAlpha((CanvasItem)r) > 0.98f)
                    {
                        string what = Widgets.IsContinue(r) ? "Continue" : Widgets.ResponseText(r);
                        waiting ??= what.EndsWith("unavailable") ? what : TextUtil.Join(what, "unavailable");
                    }
                    continue;
                }
                if (Widgets.ResponseNumber(r) > 0) count++;
            }
            // A recruiting interview's numbered responses come before the story's waiting Continue.
            if (count == 1) return "Choose the response with 1, or move Down to it and press Enter.";
            if (count > 1) return "Choose a response with 1 to " + count + ", or move Down to one and press Enter.";
            return waiting;
        }

        public override string KeysHelp =>
            "Up and Down read the story line by line and reach the responses, the sidebar and the bars. " +
            "Enter continues or picks the response under the cursor; 1 to 9 pick a response by number. " +
            "F6 lists the responses. D on a team portrait reads that person's profile.";
    }

    /// <summary>Recruiting: the candidate list and the interview are on the story screen.</summary>
    internal sealed class RecruitScreen : PlayScreen
    {
        public RecruitScreen(Node play) : base(play) { }

        public override string Name => "Recruiting";

        private Node Recruiting => Root.GetNodeOrNull("Recruiting");

        protected override void AddMainItems(List<Item> items)
        {
            Node r = Recruiting;
            if (r != null) ItemCollector.Walk(r, items, null, true);
        }

        public override string Intro() => "Pick candidates to talk to. D on a candidate reads what you know about them.";

        private string _lastTraits;

        /// <summary>The candidate panel's profile changes when you pick someone or learn more traits.</summary>
        public override void Tick()
        {
            Node traits = Recruiting?.GetNodeOrNull("%Traits");
            if (traits == null) return;
            string t = NodeUtil.Text(traits);
            if (t == _lastTraits) return;
            bool first = _lastTraits == null;
            _lastTraits = t;
            if (first || t.Length == 0) return;
            if (t == TextUtil.ForSpeech(GameInfo.Tr("R-noCandidate"))) return;
            Speech.Output(t, false);
        }
    }

    /// <summary>A challenge: situations, tiles and bags over the story screen.</summary>
    internal sealed class ChallengeScreen : PlayScreen
    {
        private readonly Node _cardGame;

        public ChallengeScreen(Node play, Node cardGame) : base(play)
        {
            _cardGame = cardGame;
        }

        public Node CardGame => _cardGame;

        public override string Name
        {
            get
            {
                string caption = NodeUtil.Text(_cardGame?.GetNodeOrNull("%Caption"));
                return string.IsNullOrEmpty(caption) ? "Challenge" : "Challenge: " + caption;
            }
        }

        public override string Intro() => ChallengeText.Score();

        protected override void AddMainItems(List<Item> items)
        {
            if (_cardGame == null || !NodeUtil.Valid(_cardGame)) return;
            ChallengeText.AddItems(_cardGame, items);
        }

        // H, T and S are the game's own keys for drawing from the Hero, Team and Story bags,
        // so the mod's summaries use Shift with those letters and plain letters elsewhere.
        public override bool OnKey(KeyInfo key)
        {
            if (base.OnKey(key)) return true;
            if (key.Is(Key.R))
            {
                ChallengeText.OpenReview(_cardGame);
                return true;
            }
            if (key.Is(Key.S, shift: true))
            {
                Speech.Say(ChallengeText.Situations(_cardGame));
                return true;
            }
            if (key.Is(Key.T, shift: true))
            {
                Speech.Say(ChallengeText.Hand(_cardGame));
                return true;
            }
            if (key.Is(Key.B))
            {
                Speech.Say(ChallengeText.Bags(_cardGame));
                return true;
            }
            if (key.Is(Key.W))
            {
                Speech.Say(ChallengeText.Score());
                return true;
            }
            if (key.Is(Key.U))
            {
                ChallengeText.UseInsight(_cardGame);
                return true;
            }
            return false;
        }

        /// <summary>
        /// Enter on the game's notes ("Draw a tile", "Play an action tile to a situation") or other
        /// text goes to what comes next: a bag to draw from, else a tile, else a situation.
        /// </summary>
        public override bool ActivateText(Item item)
        {
            if (_cardGame == null || !NodeUtil.Valid(_cardGame) || NodeUtil.GetBool(_cardGame, "challengeIsOver")) return false;
            if (StoryWaiting()) return false;
            TextureButton openBag = null;
            foreach (TextureButton bag in ChallengeText.BagButtons(_cardGame))
                if (!bag.Disabled)
                {
                    openBag = bag;
                    break;
                }
            // A tile or situation that cannot be pressed now (its button is hidden): while
            // drawing, the bags come first; otherwise it says why ("can't be chosen now").
            if (item.Kind == ItemKind.Card)
            {
                if (openBag == null || !Controller.MoveCursorTo(openBag, "Draw tiles first.")) Speech.Say(item.Speak());
                return true;
            }
            if (openBag != null && Controller.MoveCursorTo(openBag)) return true;
            bool tileSelected = false;
            Node firstTile = null;
            foreach (Node tile in ChallengeText.HandSprites(_cardGame))
            {
                var d = Cards.State(tile);
                if (d == null || d.ContainsKey("disabled")) continue;
                if (d.ContainsKey("selected")) tileSelected = true;
                firstTile ??= tile;
            }
            if (tileSelected)
            {
                foreach (Node s in ChallengeText.SituationSprites(_cardGame))
                    if (Controller.MoveCursorTo(s)) return true;
            }
            return firstTile != null && Controller.MoveCursorTo(firstTile);
        }

        public override string KeysHelp =>
            "Up and Down walk through the score, the situations, your tiles, the bags and the story. " +
            "Enter on the game's note (\"Draw a tile\") goes to a bag, or to a tile once your hand is full. " +
            "H, T and S draw from the Hero, Team and Story bags, as in the game; Enter on a bag draws too. " +
            "Enter on a tile selects it, then Enter on a situation plays it (or the other way round). " +
            "U uses an Insight to show the odds. Shift+S reads the situations, Shift+T your tiles, B the bags, " +
            "W the score, R reviews previous plays.";

        // ----- what changed on the board -----

        /// <summary>Tiles or situations on the board: every id shown so far, and last look's titles.</summary>
        private sealed class BoardWatch
        {
            public HashSet<long> Seen;
            public Dictionary<long, string> Present = new Dictionary<long, string>();
        }

        private readonly BoardWatch _hand = new BoardWatch(), _situations = new BoardWatch();
        private readonly Dictionary<long, gih.Card> _cards = new Dictionary<long, gih.Card>();
        private HashSet<long> _storyBag;
        private HashSet<long> _teamBag;
        private int _winsShown = -1, _lossesShown = -1;
        private bool _overSaid;

        public override void Tick()
        {
            base.Tick();
            if (_cardGame == null || !NodeUtil.Valid(_cardGame)) return;
            bool over = NodeUtil.GetBool(_cardGame, "challengeIsOver");
            SnapshotCards();
            WatchCards(ChallengeText.HandSprites(_cardGame), _hand, "Drew", "Drew", "Discarded", over);
            WatchCards(ChallengeText.SituationSprites(_cardGame), _situations, "Situation", "New situation", "Situation removed", over);
            WatchStoryBag();
            WatchTeamBag();
            WatchScore();
            if (!_overSaid && over)
            {
                _overSaid = true;
                var c = ChallengeText.Current;
                bool won = c != null && c.result == gih.Challenge.Result.Success;
                Speech.Output(won ? "Challenge won!" : "Challenge lost.", false);
            }
        }

        /// <summary>The model's tiles in hand and situations, to tell a tile played from one discarded.</summary>
        private void SnapshotCards()
        {
            var c = ChallengeText.Current;
            if (c == null) return;
            try
            {
                if (c.hand != null) foreach (var card in c.hand) _cards[card.cid] = card;
                if (c.situation != null) foreach (var card in c.situation) if (card != null) _cards[card.cid] = card;
            }
            catch { }
        }

        /// <summary>
        /// Say what appeared (firstVerb for the opening deal) and what went away without being
        /// played: a hand discarded, a person's tiles gone with them, a situation removed.
        /// </summary>
        private void WatchCards(List<Node> sprites, BoardWatch w, string firstVerb, string laterVerb, string goneVerb, bool over)
        {
            bool first = w.Seen == null;
            string verb = !first && w.Seen.Count == 0 ? firstVerb : laterVerb;
            var now = new Dictionary<long, string>();
            var fresh = new List<Node>();
            foreach (Node s in sprites)
            {
                var d = Cards.State(s);
                if (d == null || !d.ContainsKey("id")) continue;
                long id = d["id"].AsInt64();
                now[id] = d.ContainsKey("title") ? TextUtil.ForSpeech(d["title"].AsString()) : "";
                if (first) continue;
                // Seen before means shown again (after a popup), not new.
                if (w.Seen.Add(id)) fresh.Add(s);
            }
            if (first) w.Seen = new HashSet<long>(now.Keys);
            else
            {
                foreach (Node s in fresh)
                    Speech.Output(verb + ": " + Cards.CardText(s, false), false);
                if (!over)
                    foreach (var kv in w.Present)
                        if (!now.ContainsKey(kv.Key) && GoneUnplayed(kv.Key) && kv.Value.Length > 0)
                            Speech.Output(goneVerb + ": " + kv.Value, false);
            }
            w.Present = now;
        }

        /// <summary>Left the hand or the situations in the model, and was not played.</summary>
        private bool GoneUnplayed(long id)
        {
            var c = ChallengeText.Current;
            if (c == null || !_cards.TryGetValue(id, out gih.Card card)) return false;
            try
            {
                // "played" is only set once the dice are resolved; a tile being played is already
                // out of the hand, moved onto its situation's place, and in play.
                if (card.played) return false;
                if (card.currentZone == gih.Challenge.Zone.Situation) return false;
                if (c.cardsInPlay != null && c.cardsInPlay.Contains(card)) return false;
                if (c.hand != null && c.hand.Contains(card)) return false;
                if (c.situation != null && Array.IndexOf(c.situation, card) >= 0) return false;
                return true;
            }
            catch { return false; }
        }

        /// <summary>
        /// A story tile flies into the Story bag as a tile you can read; say which. It is the one
        /// tile on the board that is not among your drawn tiles (those are in the "Cards" group).
        /// </summary>
        private void WatchStoryBag()
        {
            bool first = _storyBag == null;
            _storyBag ??= new HashSet<long>();
            foreach (Node n in _cardGame.GetChildren())
            {
                if (!NodeUtil.HasScript(n, "CardSprite") || n.IsQueuedForDeletion() || n.IsInGroup("Cards")) continue;
                var d = Cards.State(n);
                if (d == null || !d.ContainsKey("id")) continue;
                int z = d.ContainsKey("z") ? d["z"].AsInt32() : 0;
                if (z == Cards.ZoneHand || z == Cards.ZoneSituation) continue;
                if (_storyBag.Add(d["id"].AsInt64()) && !first)
                    Speech.Output("Added to the Story bag: " + Cards.CardText(n, false), false);
            }
        }

        /// <summary>Someone's tile added to the Team bag (a person coming back) flies from their portrait.</summary>
        private void WatchTeamBag()
        {
            var c = ChallengeText.Current;
            if (c?.teamDeck == null) return;
            var now = new HashSet<long>();
            var added = new List<gih.Card>();
            try
            {
                foreach (var card in c.teamDeck)
                {
                    now.Add(card.cid);
                    if (_teamBag != null && !_teamBag.Contains(card.cid)) added.Add(card);
                }
            }
            catch { return; }
            _teamBag = now;
            foreach (var card in added)
            {
                string who = GameInfo.PersonName(card.actor);
                Speech.Output(who.Length > 0 ? "Added to the Team bag: a tile for " + who : "A tile is added to the Team bag.", false);
            }
        }

        /// <summary>
        /// The challenge already counts a win or loss that the score boxes have not shown yet
        /// (the tile is still flying there). The story's responses wait for it.
        /// </summary>
        public bool ScoreCatchingUp
        {
            get
            {
                var c = ChallengeText.Current;
                if (c == null || _winsShown < 0 || _lossesShown < 0) return false;
                if (c.wins > _winsShown || c.losses > _lossesShown) return true;
                // Decided, but "Challenge won/lost" not said yet.
                return c.result != gih.Challenge.Result.Unknown && !_overSaid;
            }
        }

        /// <summary>Wins and losses as the score boxes show them, after their animation.</summary>
        private void WatchScore()
        {
            int wins = NodeUtil.GetInt(_cardGame.GetNodeOrNull("%Wins"), "filled", -1);
            int losses = NodeUtil.GetInt(_cardGame.GetNodeOrNull("%Losses"), "filled", -1);
            if (_winsShown >= 0 && wins > _winsShown) Speech.Output(TextUtil.Join("Win", ChallengeText.Dice(), ChallengeText.Score()), false);
            if (_lossesShown >= 0 && losses > _lossesShown) Speech.Output(TextUtil.Join("Loss", ChallengeText.Dice(), ChallengeText.Score()), false);
            if (_winsShown >= 0 && wins >= 0 && wins < _winsShown) Speech.Output("A win is taken back. " + ChallengeText.Score(), false);
            if (_lossesShown >= 0 && losses >= 0 && losses < _lossesShown) Speech.Output("A loss is taken back. " + ChallengeText.Score(), false);
            _winsShown = wins;
            _lossesShown = losses;
        }
    }
}
