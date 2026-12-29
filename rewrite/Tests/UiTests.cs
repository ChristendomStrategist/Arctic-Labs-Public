using System;
using System.Collections.Generic;
using System.Linq;
using HearthstoneAccess.Core;

namespace HearthstoneAccess.Tests
{
    // The screen parts and the speech queue (Core/KeyBinding, UiMenu, UiList, UiItem, SpeechQueue): their keys, words
    // and silences, without the game
    internal static class UiTests
    {
        private sealed class Speaker : IUiComponent { }

        private static readonly List<string> s_said = new List<string>();
        private static int s_edges;
        private static int s_frame;

        private static void Start()
        {
            s_said.Clear();
            s_edges = 0;
            UiOutput.Say = (speaker, text, interrupt) => s_said.Add(text);
            UiOutput.AtEdge = () => s_edges++;
            Keys();
        }

        // A new frame with these keys down
        private static void Keys(params KeyPress[] keys)
        {
            KeyContext.SetFrame(++s_frame, keys);
        }

        private static void Key(string combo) => Keys(KeyPress.Parse(combo));

        private static string Last => s_said.Count > 0 ? s_said[s_said.Count - 1] : null;

        private static void Eq<T>(T expected, T actual, string what = "")
        {
            if (!EqualityComparer<T>.Default.Equals(expected, actual))
            {
                throw new Exception($"{what} expected <{expected}> got <{actual}>");
            }
        }

        internal static void Bindings()
        {
            Start();
            Key("Shift+Up");
            Eq(true, KeyBinding.READ_CUR_LINE.IsPressed(), "Shift+Up reads the current line");
            Eq(false, KeyBinding.READ_PREV_LINE.IsPressed(), "Up is Up alone");
            Keys(new KeyPress("Up", command: true));
            Eq(false, KeyBinding.READ_PREV_LINE.IsPressed(), "Command+Up isn't plain Up");
            Keys(new KeyPress("Enter"), new KeyPress("Tab"));
            Eq(true, KeyBinding.CONFIRM.IsPressed() && KeyBinding.READ_NEXT_VALID_ITEM.IsPressed(), "every key of the frame counts");
            Keys(new KeyPress("F11", option: true));
            Eq(false, KeyBinding.DECREASE_GAME_SPEED.IsPressed(), "no key has Option (a Mac's own are changed before they get here)");
            Keys(new KeyPress("F14", shift: true));
            Eq(true, KeyBinding.SILENTLY_DISABLE_ACCESSIBILITY.IsPressed(), "any modifiers");
            Key("R");
            Eq(true, KeyBinding.HUB_RANKED.IsPressed(), "R");
            Key("H");
            Eq(true, KeyBinding.READ_TURN_TIME.IsPressed(), "H reads the timer");
            Eq(false, KeyBinding.END_TURN.IsPressed() || KeyBinding.FORCE_END_TURN.IsPressed(), "Reading time never ends the turn");
            Key("Shift+H");
            Eq(false, KeyBinding.READ_TURN_TIME.IsPressed(), "Only plain H reads time");
            Eq("Shift + Tab", KeyBinding.READ_PREV_VALID_ITEM.ToString());
            Eq("Ctrl + F", KeyBinding.GLOBAL_FIND.ToString());
            Eq("Ctrl + Shift + F", KeyBinding.BATTLEGROUNDS_TYPE_FILTER_PAUSE.ToString());
            Keys(new KeyPress("7"));
            Eq(7, KeyContext.NumberDown());
            Keys(new KeyPress("0"));
            Eq(10, KeyContext.NumberDown(), "0 is the tenth");
            Keys();
            Eq(true, KeyContext.NumberDown() == null);
            Eq(false, KeyBinding.HUB_RANKED.IsPressed(), "no keys this frame");
        }

        internal static void MacKeys()
        {
            // pressed, with the Mac's own layout, with the one of Windows
            foreach (var (pressed, mac, windows) in new[]
            {
                ("F", "F", "F"), ("Control+F", null, "Control+F"), ("Shift+Up", "Shift+Up", "Shift+Up"),
                ("Option+F", "Control+F", null), ("Option+Shift+F", "Control+Shift+F", null),
                ("Option+Space", "Control+Space", null), ("Option+Enter", "Control+Enter", null),
                ("Option+Shift+M", "Control+Shift+M", null), ("Control+Shift+M", null, "Control+Shift+M"),
                ("Option+C", "Control+C", null), ("Command+C", "Control+C", "Command+C"),
                ("Option+Left", "Home", null), ("Option+Right", "End", null),
                ("Option+Shift+Left", "Shift+Home", null),
                ("Option+Tab", "Control+Tab", null), ("Option+Up", "PageUp", null), ("Option+Down", "PageDown", null),
                ("Option+F11", "F11", null), ("Option+F12", "F12", null),
                // the game's, and more than one of them at once
                ("Command+F", "Command+F", "Command+F"), ("Command+Shift+C", "Command+Shift+C", "Command+Shift+C"),
                ("Command+Option+F", "Command+Option+F", null), ("Control+Option+F", null, null),
            })
            {
                foreach (var own in new[] { true, false })
                {
                    var key = KeyPress.Parse(pressed).ForLayout(own);
                    if ((own ? mac : windows) == null)
                    {
                        Eq(true, key.Code == null, pressed + " is reserved for the system");
                        continue;
                    }
                    var expected = KeyPress.Parse(own ? mac : windows);
                    string what = pressed + (own ? " on a Mac" : " with the keys of Windows");
                    Eq(expected.ToString(), new KeyPress(key.Code, key.Shift, key.Control, key.Option, key.Command).ToString(), what);
                    string name = KeyPress.Parse(pressed).ToString();
                    Eq(expected.ToString() == name ? name : $"{name} ({expected})", key.ToString(), what + ", in the log");
                }
            }

            Start();
            foreach (var own in new[] { true, false })
            {
                Keys(KeyPress.Parse("Command+R").ForLayout(own));
                Eq(false, KeyBinding.REROLL_QUEST.IsPressed() || KeyBinding.REFRESH_TAVERN.IsPressed(), "Command+R never rerolls");
                Keys(KeyPress.Parse("Command+Enter").ForLayout(own));
                Eq(false, KeyBinding.CONFIRM.IsPressed(), "Command+Enter never confirms");
                Keys(KeyPress.Parse("Command+Shift+F").ForLayout(own));
                Eq(false, KeyBinding.SEND_ALL_MINIONS_TO_FACE.IsPressed(), "Command+Shift+F never attacks");
                Keys(KeyPress.Parse("Command+1").ForLayout(own), new KeyPress("2"));
                Eq(2, KeyContext.NumberDown(), "skip Command+1 and keep the next digit");
                foreach (var pressed in new[] { "Option+Space", "Control+Space" })
                {
                    Keys(KeyPress.Parse(pressed).ForLayout(own));
                    Eq(pressed == (own ? "Option+Space" : "Control+Space"), KeyBinding.BATTLEGROUNDS_ACTIVATE_MINION.IsPressed(), pressed + " activation with selected layout");
                    Eq(false, KeyBinding.SPACE.IsPressed(), pressed + " doesn't move it");
                }
                foreach (var pressed in new[] { "Option+Enter", "Control+Enter" })
                {
                    Keys(KeyPress.Parse(pressed).ForLayout(own));
                    Eq(pressed == (own ? "Option+Enter" : "Control+Enter"), KeyBinding.BATTLEGROUNDS_ACTIVATE_MINION_ALT.IsPressed(), pressed + " activation with selected layout");
                    Eq(false, KeyBinding.CONFIRM.IsPressed(), pressed + " doesn't sell it");
                }
                Keys(KeyPress.Parse("Shift+M").ForLayout(own));
                Eq(true, KeyBinding.BATTLEGROUNDS_MARK_MINION.IsPressed(), "Shift+M marks with either layout");
                Eq(false, KeyBinding.BATTLEGROUNDS_READ_MY_STATS.IsPressed(), "marking doesn't open the leaderboard");
                Keys(KeyPress.Parse("Command+C").ForLayout(own));
                Eq(own, KeyBinding.COPY.IsPressed(), "Command+C copies with the Mac layout");
                Eq(false, KeyBinding.SEE_PLAYER_HAND.IsPressed(), "Command+C never reads the hand");
                Keys(KeyPress.Parse("Control+C").ForLayout(own));
                Eq(!own, KeyBinding.COPY.IsPressed(), "Control+C only copies with Windows keys");
                foreach (var shortcut in new[] { "F", "Shift+F", "C", "Tab", "Space", "Enter", "Up", "Down", "3", "F3", "F14", "F15" })
                {
                    var ctrl = KeyPress.Parse("Control+" + shortcut).ForLayout(own);
                    Eq(!own, KeyPress.Parse("Alt+" + shortcut).ForLayout(own).Code == null, "Alt+" + shortcut + " reserved on Windows");
                    Eq(own, ctrl.Code == null, "Control+" + shortcut + " reserved only on Mac layout");
                    Eq(true, KeyPress.Parse("Control+Option+" + shortcut).ForLayout(own).Code == null, "VoiceOver keeps " + shortcut);
                }
                Keys(KeyPress.Parse("Command+F14").ForLayout(own));
                Eq(true, KeyBinding.SILENTLY_DISABLE_ACCESSIBILITY.IsPressed(), "F14 accepts any modifiers");
            }
            Keys(KeyPress.Parse("Option+Right").ForLayout(true));
            Eq(true, KeyBinding.READ_LAST_ITEM.IsPressed(), "Option+Right is End");
            Keys(KeyPress.Parse("Option+Up").ForLayout(true));
            Eq(true, KeyBinding.READ_PREV_PAGE.IsPressed() && KeyBinding.SWITCH_TO_OPPOSING_SUMMONING_SIDE_PAGE.IsPressed(), "Option+Up is Page Up");

            // The names, as F1 says them
            KeyBinding.MacKeys = () => true;
            try
            {
                Eq("Option + Space", KeyBinding.BATTLEGROUNDS_ACTIVATE_MINION.ToString());
                Eq("Option + Return", KeyBinding.BATTLEGROUNDS_ACTIVATE_MINION_ALT.ToString());
                Eq("Option + Tab", KeyBinding.BATTLEGROUNDS_DUOS_SWITCH_TO_TEAMMATES_BOARD.ToString());
                Eq("Option + F", KeyBinding.GLOBAL_FIND.ToString());
                Eq("Option + Shift + F", KeyBinding.BATTLEGROUNDS_TYPE_FILTER_PAUSE.ToString());
                Eq("Command + C", KeyBinding.COPY.ToString());
                Eq("Option + Up Arrow", KeyBinding.READ_PREV_PAGE.ToString());
                Eq("Option + Down Arrow", KeyBinding.READ_NEXT_PAGE.ToString());
                Eq("Option + Right Arrow", KeyBinding.READ_LAST_ITEM.ToString());
                Eq("Shift + Tab", KeyBinding.READ_PREV_VALID_ITEM.ToString());
                Eq("C", KeyBinding.SEE_PLAYER_HAND.ToString());
            }
            finally
            {
                KeyBinding.MacKeys = () => false;
            }
        }

        internal static void Sliders()
        {
            Start();
            int volume = 5;
            var menu = new UiMenu(new Speaker(), "Sound", () => s_said.Add("closed"));
            menu.AddOption("First", () => { });
            menu.AddSlider(() => $"Volume {volume}", "Left and right change it", steps =>
            {
                volume = Math.Max(0, Math.Min(10, volume + steps));
                s_said.Add($"now {volume}");
            });
            menu.StartReading();
            Key("Down");
            menu.HandlePopupInput();
            Eq("Volume 5 2 of 2", Last);
            Key("Right");
            Eq(false, menu.HandlePopupInput(), "closed, it doesn't move");
            Eq(5, volume);
            Key("Enter");
            menu.HandlePopupInput();
            Eq("Left and right change it", Last);
            Eq("Left and right change it", menu.GetHelp());
            foreach (var (key, then) in new[] { ("Right", 6), ("Left", 5), ("End", 10), ("Right", 10), ("Home", 0), ("Left", 0), ("Right", 1) })
            {
                Key(key);
                Eq(true, menu.HandlePopupInput(), key);
                Eq($"now {then}", Last, key);
            }
            int said = s_said.Count;
            foreach (var other in new[] { "Up", "Down", "Tab", "Space", "A" })
            {
                Key(other);
                Eq(false, menu.HandlePopupInput(), other + " while it's open");
            }
            Eq(said, s_said.Count, "and nothing is said");
            Key("Backspace");
            menu.HandlePopupInput();
            Eq("Volume 1 2 of 2", Last, "done: its item again, not out of the menu");
            Eq(true, menu.GetHelp() != "Left and right change it");
            Key("Up");
            menu.HandlePopupInput();
            Eq("First 1 of 2", Last);
            Key("Down");
            menu.HandlePopupInput();
            Key("Enter");
            menu.HandlePopupInput();
            Key("Enter");
            menu.HandlePopupInput();
            Eq("Volume 1 2 of 2", Last, "Enter is done with it too");
            Eq(false, menu.CloseSlider(), "none is open");
            Key("Enter");
            menu.HandlePopupInput();
            Eq(true, menu.CloseSlider());
            Key("Enter");
            menu.HandlePopupInput();
            menu.Clear();
            Eq(false, menu.CloseSlider(), "a menu made again has none open");
            Key("Backspace");
            menu.HandlePopupInput();
            Eq("closed", Last);
        }

        internal static void Menu()
        {
            Start();
            string ran = null;
            bool back = false;
            int count = 2;
            var menu = new UiMenu(new Speaker(), "Main menu", () => back = true);
            menu.AddOption(KeyBinding.HUB_RANKED, "Play ranked", () => ran = "ranked");
            menu.AddOption(() => $"Open packs {count}", () => ran = "packs");
            menu.AddOption("Journal", () => ran = "journal", () => ran = "landed");
            Key("Enter");
            menu.HandlePopupInput();
            Eq(null, ran, "Enter does nothing until the menu is read");
            menu.StartReading();
            Eq("Main menu|Play ranked 1 of 3", string.Join("|", s_said));
            Key("Up");
            menu.HandlePopupInput();
            Eq(1, s_edges, "the top is silent");
            Eq("Play ranked 1 of 3", Last);
            Key("Tab");
            menu.HandlePopupInput();
            Eq("Open packs 2 2 of 3", Last, "Tab is Down, texts asked for each time");
            count = 3;
            Key("Shift+Up");
            menu.HandlePopupInput();
            Eq("Open packs 3 2 of 3", Last);
            Key("End");
            menu.HandlePopupInput();
            Eq("landed", ran, "an item's own action when it's read");
            int said = s_said.Count;
            Key("Down");
            menu.HandlePopupInput();
            Eq(said, s_said.Count, "the bottom is silent");
            Key("Enter");
            menu.HandlePopupInput();
            Eq("journal", ran);
            Key("R");
            menu.HandlePopupInput();
            Eq("ranked", ran, "its own key");
            Key("Backspace");
            Eq(true, menu.HandlePopupInput());
            Eq(true, back);
            Key("Space");
            Eq(false, menu.HandlePopupInput(), "Space isn't Enter here");

            var emotes = new UiMenu(new Speaker(), "Emotes", null, canConfirmWithSpace: true);
            emotes.AddOption("Hello", () => ran = "hello");
            emotes.StartReading(false);
            Key("Space");
            emotes.HandlePopupInput();
            Eq("hello", ran, "Space chooses when asked");

            var options = new UiMenu(new Speaker(), "Options", null, globalMenu: true);
            options.AddOption("One", () => ran = "one");
            options.AddOption("Two", () => ran = "two");
            options.StartReading();
            foreach (var modifier in new[] { "", "Shift+" }) // with Shift too, as build 54's options had it
            {
                Key(modifier + "End");
                Eq(true, options.HandlePopupInput(), modifier + "End in the options");
                Eq("Two 2 of 2", Last);
                Key(modifier + "Home");
                Eq(true, options.HandlePopupInput(), modifier + "Home in the options");
                Eq("One 1 of 2", Last);
            }
            Key("End");
            options.HandlePopupInput();
            Key("Enter");
            options.HandlePopupInput();
            Eq("two", ran);

            Key("B");
            Eq(false, options.HandlePopupInput(), "letters do nothing in other menus");

            var empty = new UiMenu(new Speaker(), "Empty", null);
            empty.StartReading();
            Eq("No items", Last);
            Eq("No items. Press Backspace to go back", empty.GetHelp());
        }

        private sealed class Card : UiItem
        {
            private readonly string[] m_text;
            internal Card(params string[] text) : base(new Speaker())
            {
                m_text = text;
            }
            internal string[][] Pages = new string[0][];
            internal override List<string> GetLines() => new List<string>(m_text);
            internal int PageRequests;
            internal override IEnumerable<List<string>> GetPages()
            {
                PageRequests++;
                return Pages.Select(page => new List<string>(page));
            }
        }

        internal static void Letters()
        {
            Start();
            string ran = null;
            var menu = new UiMenu(new Speaker(), "Voices", null, globalMenu: true) { LettersFindItems = true };
            menu.AddOption("Default voice", () => ran = "default");
            menu.AddOption("Alex", () => ran = "Alex");
            menu.AddOption(() => "Samantha", () => ran = "Samantha");
            menu.AddOption("Sandy", () => ran = "Sandy");
            menu.AddOption("daniel", () => ran = "daniel");
            menu.StartReading();
            Key("S");
            Eq(true, menu.HandlePopupInput());
            Eq("Samantha 3 of 5", Last);
            menu.HandlePopupInput();
            Eq("Sandy 4 of 5", Last, "the next one");
            menu.HandlePopupInput();
            Eq("Samantha 3 of 5", Last, "round to the first");
            Key("D");
            menu.HandlePopupInput();
            Eq("daniel 5 of 5", Last, "small letters too");
            Key("Enter");
            menu.HandlePopupInput();
            Eq("daniel", ran);
            int said = s_said.Count;
            foreach (var key in new[] { "Q", "Shift+S", "Control+S", "5", "Semicolon" })
            {
                Key(key);
                Eq(false, menu.HandlePopupInput(), key);
            }
            Eq(said, s_said.Count, "nothing said for a letter no name starts with, or another key");
            Eq(true, menu.GetHelp().EndsWith("Press a letter to go to the next one that starts with it"), menu.GetHelp());

            // In a list the name can be elsewhere in what's said, and accents don't matter
            var friends = new List<Card> { new Card("Amber", "In a game"), new Card("Offline, blue"), new Card("Offline, \u00c9toile"), new Card("Emerald"), new Card("") };
            var names = new Dictionary<Card, string> { [friends[0]] = "Amber", [friends[1]] = "blue", [friends[2]] = "\u00c9toile", [friends[3]] = "Emerald", [friends[4]] = null };
            var list = new UiList<Card>(new Speaker(), friends) { NameOf = friend => names[friend] };
            var read = new List<Card>();
            list.onReadItem = read.Add;
            Key("B");
            Eq(false, list.HandlePopupInput(), "not before it's read");
            list.StartReading();
            Eq(true, list.HandlePopupInput());
            Eq("Offline, blue 2 of 5", Last);
            Key("E");
            list.HandlePopupInput();
            Eq("Offline, \u00c9toile 3 of 5", Last);
            list.HandlePopupInput();
            Eq("Emerald 4 of 5", Last);
            list.HandlePopupInput();
            Eq("Offline, \u00c9toile 3 of 5", Last, "round to the first");
            Eq(5, read.Count, "the screen hears of each");
            Key("Right");
            list.HandlePopupInput();
            Eq("Emerald 4 of 5", Last, "the arrows go on from there");
            Key("A");
            list.HandlePopupInput();
            Key("Down");
            list.HandlePopupInput();
            Eq("In a game", Last);
            Key("A");
            list.HandlePopupInput();
            Eq("Amber 1 of 5", Last, "the only one: itself again");
            said = s_said.Count;
            foreach (var key in new[] { "Q", "Shift+E", "Control+E", "3" })
            {
                Key(key);
                Eq(false, list.HandlePopupInput(), key);
            }
            Eq(said, s_said.Count);
            Eq(true, list.GetHelp(true).EndsWith("Press a letter to go to the next one that starts with it"), list.GetHelp(true));
            list.NameOf = null;
            Key("E");
            Eq(false, list.HandlePopupInput(), "letters do nothing in other lists");
            Eq(false, list.GetHelp(true).Contains("letter"));
        }

        internal static void Question()
        {
            Start();
            var menu = new UiMenu(new Speaker(), "Pay 100 gold?", null) { IsQuestion = true };
            menu.AddOption("Confirm", () => { });
            menu.AddOption("Cancel", () => { });
            menu.StartReading();
            s_said.Clear();
            Key("Up");
            Eq(true, menu.HandlePopupInput());
            Eq("Pay 100 gold?|Confirm 1 of 2", string.Join("|", s_said), "Up at the top says the question again");
            Eq(0, s_edges);
            Key("Shift+Tab");
            menu.HandlePopupInput();
            Eq(4, s_said.Count, "and so does Shift+Tab");
            s_said.Clear();
            Key("Down");
            menu.HandlePopupInput();
            Key("Up");
            menu.HandlePopupInput();
            Eq("Cancel 2 of 2|Confirm 1 of 2", string.Join("|", s_said), "but not from the second answer");
            Eq(true, menu.GetHelp().EndsWith("Press the up arrow at the top to hear the message again"), menu.GetHelp());
        }

        internal static void ListAndLines()
        {
            Start();
            var cards = new List<Card> { new Card("Fireball", "4 mana", "Deal 6 damage"), new Card("Frostbolt"), new Card("Yeti") };
            var list = new UiList<Card>(new Speaker(), cards);
            string read = null;
            list.onReadItem = c => read = c.GetLine(0);
            list.StartReading();
            Eq("Fireball 1 of 3", Last);
            Eq("Fireball", read);
            Key("Down");
            list.HandlePopupInput();
            Eq("4 mana", Last, "its lines");
            Key("Shift+Down");
            list.HandlePopupInput();
            Eq("4 mana|Deal 6 damage", s_said[s_said.Count - 2] + "|" + Last, "everything from there");
            Key("Down");
            list.HandlePopupInput();
            Eq(1, s_edges, "past the last line is silent");
            Key("Left");
            list.HandlePopupInput();
            Eq(2, s_edges, "past the first item is silent");
            Key("Shift+Tab");
            list.HandlePopupInput();
            Eq("Yeti 3 of 3", Last, "Shift+Tab goes round");
            Key("Right");
            list.HandlePopupInput();
            Eq("Yeti 3 of 3", Last, "Right doesn't");
            Key("Home");
            list.HandlePopupInput();
            Eq("Fireball 1 of 3", Last);
            Key("Up");
            list.HandlePopupInput();
            Eq("Fireball 1 of 3", Last, "the first line is the item itself, already said");

            bool tabbed = false;
            list.TabAction = () => tabbed = true;
            Key("Tab");
            list.HandlePopupInput();
            Eq(true, tabbed, "the screen's own Tab");
            Eq("Fireball 1 of 3", Last, "and the list stays put");
            Key("Right");
            list.HandlePopupInput();
            Eq("Frostbolt 2 of 3", Last);

            var none = new UiList<Card>(new Speaker(), new List<Card>(), "No cards match");
            none.StartReading();
            Key("Right");
            none.HandlePopupInput();
            Eq("No cards match|No cards match", s_said[s_said.Count - 2] + "|" + Last, "its own words for nothing");

            var colossal = new Card("Hydra", "8 mana") { Pages = new[] { new[] { "Head", "Tail" } } };
            int finished = 0;
            colossal.RegisterFinishReadListener(() => finished++);
            Key("PageDown");
            colossal.HandlePopupInput();
            Eq("Head", Last, "the second page");
            Key("Down");
            colossal.HandlePopupInput();
            Key("Up");
            colossal.HandlePopupInput();
            Key("Down");
            colossal.HandlePopupInput();
            Eq(1, finished, "the last line's action runs once");
            Key("PageUp");
            colossal.HandlePopupInput();
            Eq("Hydra", Last);

            // Several cards go with it, and one of them turns out to have nothing to read
            var titan = new Card("Eonar", "10 mana") { Pages = new[] { new[] { "Growth", "Draw" }, new string[0], new[] { "Harvest", "Heal" }, new[] { "Flourish" } } };
            string After(string key)
            {
                Key(key);
                titan.HandlePopupInput();
                return Last;
            }
            Eq("10 mana|Growth|Draw|Harvest", string.Join("|", "1234".Select(_ => After("Down"))), "Down goes on through the pages");
            Eq("Harvest", After("Up") == "Draw" ? After("PageDown") : Last, "the next page from the middle of one");
            Eq("Flourish|Flourish", After("PageDown") + "|" + After("PageDown"), "the last page stays");
            Eq("Harvest|Growth|Eonar|Eonar", string.Join("|", "1234".Select(_ => After("PageUp"))), "and back to the card");
            Eq("Eonar", titan.GetLine(0));
            Eq(2, titan.GetLines().Count, "its own lines are only its own");
            var plain = new Card("Yeti", "4 mana");
            Key("PageDown");
            Eq(false, plain.HandlePopupInput(), "Page Down is free on a card with nothing beside it");
        }

        private sealed class LiveItem : UiTextLines
        {
            internal LiveItem(List<string> lines) : base(new Speaker(), lines) { }
            internal override bool RefreshOnRepeat => true;
            internal int Reads;

            internal override List<string> GetLines()
            {
                Reads++;
                return base.GetLines();
            }
        }

        internal static void ChangingItems()
        {
            Start();
            var empty = new Card();
            foreach (var key in new[] { "Down", "Shift+Up", "Shift+Down", "End", "Up" })
            {
                Key(key);
                empty.HandlePopupInput();
            }
            Eq(0, s_said.Count, "an empty item stays silent");
            Eq("", new Card(null, "detail").GetLine(0));
            var item = new Card("Main") { Pages = new[] { new[] { "Related" } } };
            Eq("Main", item.GetLine(0));
            Eq(0, item.PageRequests, "moving to a card doesn't render the related ones");
            Eq("Related", item.GetLine(1));
            Key("PageDown");
            item.HandlePopupInput();
            Eq("Related", Last);
            item.Pages = new string[0][];
            Eq("Main", item.GetLine(0));
            Key("Shift+Up");
            item.HandlePopupInput();
            Eq("Main", Last, "the page disappeared");
            var changed = new UiTextLines(new Speaker(), new List<string> { "A", "B" }, 10);
            changed.ReadLine();
            Eq("B", Last, "restored position past the end");

            var lines = new List<string> { "Name", "Solos", "Busy" };
            var live = new LiveItem(lines);
            live.ReadNextLine();
            lines[1] = "Duos";
            Key("Shift+Up");
            live.HandlePopupInput();
            Eq("Duos", Last, "repeat refreshes the selected line");
            lines[1] = "Solos";
            lines[2] = "Away";
            Key("Shift+Down");
            live.HandlePopupInput();
            Eq("Solos|Away", string.Join("|", s_said.TakeLast(2)), "read from the same position");
            Eq(3, live.Reads, "one refresh per key");
            lines.RemoveRange(1, 2);
            lines[0] = "You";
            Key("Shift+Up");
            live.HandlePopupInput();
            Eq("You", Last, "repeat clamps to the last remaining line");

            var card = new Card("Name", "Detail");
            card.ReadNextLine();
            card.HandlePopupInput();
            Key("Shift+Down");
            card.HandlePopupInput();
            Eq(1, card.PageRequests, "repeating card details keeps the cached pages");
        }

        internal static void RebuiltMenus()
        {
            Start();
            string ran = null;
            var menu = new UiMenu(new Speaker(), "", null);
            menu.AddOption(KeyBinding.HUB_RANKED, "Old", () => ran = "old");
            menu.StartReading();
            menu.Clear();
            menu.SetIndex(5);
            menu.AddOption("First", () => ran = "first");
            menu.AddOption("Last", () => ran = "last");
            menu.StartReading();
            Eq("Last 2 of 2", Last);
            Key("R");
            Eq(false, menu.HandlePopupInput(), "removed option no longer has a shortcut");
            Eq(null, ran);
            Key("Enter");
            menu.HandlePopupInput();
            Eq("last", ran);
            menu.SetIndex(-1);
            menu.ContinueSilently();
            menu.HandlePopupInput();
            Eq("first", ran);
            var cards = new List<Card> { new Card("First"), new Card("Last") };
            var list = new UiList<Card>(new Speaker(), cards, "Empty");
            list.StartReadingReverse();
            cards.Clear();
            list.StartReading();
            Eq(false, list.IsReading());
            list.TabAction = () => ran = "tab";
            list.ShiftTabAction = () => ran = "reverse";
            list.SetGoBackAction(() => ran = "back");
            int before = s_said.Count;
            foreach (var (key, expected) in new[] { ("Tab", "tab"), ("Shift+Tab", "reverse"), ("Backspace", "back") })
            {
                Key(key);
                Eq(true, list.HandlePopupInput());
                Eq(expected, ran);
            }
            Eq(before, s_said.Count, "no extra empty message after moving away");
        }

        // The main menu when something is on offer only after it was made
        internal static void KeepPlace()
        {
            Start();
            UiMenu Menu(params string[] items)
            {
                var made = new UiMenu(new Speaker(), "", null);
                foreach (var item in items) made.AddOption(item, () => { });
                return made;
            }
            string After(UiMenu before, params string[] items)
            {
                var made = Menu(items);
                made.KeepPlace(before);
                int said = s_said.Count;
                made.ContinueSilently();
                Eq(said, s_said.Count, "nothing said by itself");
                Key("Shift+Up");
                made.HandlePopupInput();
                return Last;
            }
            var menu = Menu("Play", "Shop", "Help");
            menu.SetIndex(1);
            menu.StartReading();
            Eq("Shop 3 of 4", After(menu, "Play", "Arena", "Shop", "Help"), "an item came above it");
            Eq("Shop 1 of 2", After(menu, "Shop", "Help"), "one above it went");
            Eq("Help 2 of 2", After(menu, "Play", "Help"), "it went itself");
            Eq("Play 1 of 1", After(menu, "Play"), "and it was the last");
            Eq("Shop 2 of 3", After(menu, "Shop", "Shop", "Help"), "two with its name");
            Eq("Play 1 of 2", After(Menu(), "Play", "Shop"), "nothing before");
            Eq("Play 1 of 2", After(null, "Play", "Shop"), "no menu before");
        }

        internal static void StopSpeech()
        {
            Start();
            var queue = new SpeechQueue
            {
                Frame = () => s_frame,
                Output = (text, interrupt) => { s_said.Add(text); return true; }
            };
            queue.OutputText("First line");
            queue.OutputText("Waiting line");
            queue.Tick(false);
            queue.OutputText("Just queued");
            queue.InterruptTexts();
            Eq(0, queue.Waiting);
            queue.Tick(false);
            queue.OutputText("Next reply");
            queue.Tick(false);
            Eq("First line|Next reply", string.Join("|", s_said));
        }

        internal static void InterruptReading()
        {
            Start();
            var queue = new SpeechQueue
            {
                Frame = () => s_frame,
                Output = (text, interrupt) => { s_said.Add(text); return true; }
            };
            queue.BeginReadToEnd();
            queue.OutputText("First");
            queue.OutputText("Stale");
            queue.OutputText("Also stale");
            queue.Tick(false);
            Key("Right");
            queue.OutputText("New card");
            queue.Tick(true);
            Eq("First|New card", string.Join("|", s_said));
            Eq(0, queue.Waiting);
            queue.OutputText("Rewards");
            queue.OutputText("First pack");
            queue.Tick(false);
            Key("Down");
            queue.Tick(true);
            Eq("First pack", Last, "a prompt and its first item stay together");
            queue.OutputTextImmediately("Echo");
            Key("A");
            queue.Tick(true);
            Eq("Echo", Last, "a key event just before the frame boundary still speaks");
            queue.BeginReadToEnd();
            queue.OutputText("Start");
            queue.OutputText("Discard this");
            queue.OutputNarration("Welcome to the tutorial");
            queue.Tick(false);
            Key("Right");
            queue.Tick(true);
            Eq("Welcome to the tutorial", Last);
            queue.OutputText("Previous selection");
            Key("Right");
            queue.OutputText("Current selection");
            queue.Tick(true);
            queue.Tick(false);
            Eq("Welcome to the tutorial", s_said[s_said.Count - 2]);
            Eq("Current selection", Last, "a key's answer doesn't wait for the tutorial line it cut");
            Eq(0, queue.Waiting);
            queue.Tick(false);
            queue.OutputNarration("The first of the tutorial's lines");
            queue.OutputNarration("The second of the tutorial's lines");
            queue.Tick(false);
            queue.Tick(false);
            Key("Right");
            queue.OutputText("Answer");
            queue.Tick(true);
            queue.Tick(false);
            Eq("The second of the tutorial's lines", Last, "the next tutorial line is still said, in its turn");
            Eq(1, queue.Waiting);
        }

        internal static void Queue()
        {
            Start();
            float now = 0f;
            int frame = 0;
            var said = new List<string>();
            var ended = new List<string>();
            var queue = new SpeechQueue
            {
                Output = (text, interrupt) =>
                {
                    said.Add((interrupt ? "!" : "") + text);
                    return text.Length > 0;
                },
                CharsPerSecond = () => 10,
                Now = () => now,
                Frame = () => frame,
                Shorten = (text, previous) => previous == "A attacked B" ? "Both died" : null,
            };
            void Next(bool key = false)
            {
                frame++;
                now += 0.1f;
                queue.Tick(key);
            }

            // Menus: one line a frame, nothing waits
            queue.OutputText("Main menu");
            queue.OutputText("Play 1 of 3");
            Next();
            Eq("Main menu", string.Join("|", said));
            Next();
            Eq("Main menu|Play 1 of 3", string.Join("|", said));
            Eq(false, queue.Playing);

            // Narration: the game waits for whole seconds of characters (24 characters at 10 a second: 2 seconds)
            said.Clear();
            queue.OutputTextAndWait("You draw Shadow Word: Pa", () => ended.Add("started"), () => ended.Add("1"));
            queue.OutputTextAndWait("A attacked B", null, () => ended.Add("2"));
            queue.OutputTextAndWait("A died and B died", null, () => ended.Add("3"));
            Next();
            Eq("started", string.Join("|", ended), "the game still waits");
            for (int i = 0; i < 19; i++)
            {
                Next();
            }
            Eq("started", string.Join("|", ended), "still within its two seconds");
            Next();
            Eq("started|1", string.Join("|", ended));
            Next();
            Eq("A attacked B", said[said.Count - 1], "the next one a frame later");
            for (int i = 0; i < 12; i++)
            {
                Next();
            }
            Eq("Both died", said[said.Count - 1], "shortened with the line before it");

            // A key skips what's waiting, but not its own answer
            queue.OutputTextAndWait("Long line of narration here", null, () => ended.Add("4"));
            queue.OutputTextAndWait("Another one", null, () => ended.Add("5"));
            Next();
            ended.Clear();
            said.Clear();
            frame++;
            queue.OutputText("Your hand: 5 cards");
            queue.Tick(true);
            Next();
            Next();
            Eq("4|5", string.Join("|", ended), "the game goes on at once");
            Eq("Your hand: 5 cards", string.Join("|", said), "the key's answer is heard, the skipped lines aren't");

            // The tutorial's lines stay, and full speed never waits
            queue.OutputTextAndWait("Long line of narration here");
            queue.OutputNarration("Welcome to Hearthstone");
            Next();
            said.Clear();
            Next(key: true);
            Next();
            Eq("Welcome to Hearthstone", string.Join("|", said), "a key doesn't lose the tutorial's line");
            queue.CharsPerSecond = () => 1000;
            for (int i = 0; i < 40; i++)
            {
                Next();
            }
            ended.Clear();
            queue.OutputTextAndWait("Full speed: the game never waits", null, () => ended.Add("fast"));
            Next();
            Eq("fast", string.Join("|", ended));
            Eq(false, queue.Playing);

            // Cutting in: what's waiting is skipped and the new text says so
            queue.CharsPerSecond = () => 10;
            queue.OutputTextAndWait("Something being narrated", null, () => ended.Add("cut"));
            queue.OutputText("Waiting");
            Next();
            said.Clear();
            queue.OutputTextImmediately("Your turn");
            Next();
            Next();
            Eq("!Your turn", string.Join("|", said));
            Eq("fast|cut", string.Join("|", ended));
        }
    }
}
