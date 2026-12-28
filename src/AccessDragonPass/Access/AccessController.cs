using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using AccessDragonPass.Input;
using AccessDragonPass.Ui;

namespace AccessDragonPass.Access
{
    /// <summary>
    /// Owns focus and speech. Each tick it works out which screen is on top,
    /// rebuilds that screen's focus order from the snapshot, and hands keys to
    /// the screen's handler before falling back to generic navigation.
    /// </summary>
    internal sealed class AccessController
    {
        private readonly Dictionary<string, ScreenHandler> _handlers = new Dictionary<string, ScreenHandler>();
        private readonly ScreenHandler _generic = new ScreenHandler();

        private ScreenContext _ctx;
        private ScreenHandler _handler;
        private string _screenId;
        private List<Item> _items = new List<Item>();
        private int _focus = -1;
        private bool _announcePending;
        private DateTime _screenSince;
        private string _tutorial = "";
        // Hints already read out. The game re-shows an unfinished tutorial step on every
        // screen; each hint is read once per session, and H repeats the current one.
        private readonly HashSet<string> _tutorialsSpoken = new HashSet<string>();
        private string _lastIntro = "";        // what the last screen announcement said
        private string _lastPicked;            // the choice just picked: the outcome screen repeats it
        private HashSet<string> _paragraphs = new HashSet<string>();

        public ScreenContext Context => _ctx;

        /// <summary>The screen has changed and has not been announced yet.</summary>
        public bool AnnouncePending => _announcePending;
        public List<Item> Items => _items;
        public Item Focused => _focus >= 0 && _focus < _items.Count ? _items[_focus] : null;

        public AccessController()
        {
            Screens.Registry.Register(this);
        }

        public void Register(string id, ScreenHandler h) => _handlers[id] = h;

        private readonly ScreenHandler _management = new Screens.ManagementScreen();
        private readonly ScreenHandler _dialog = new Screens.DialogScreen();

        /// <summary>A registered handler, else the management frame if the screen has the left menu, else a management dialog, else generic.</summary>
        public ScreenHandler HandlerFor(ScreenContext ctx)
        {
            if (_handlers.TryGetValue(ctx.Id, out var h)) return h;
            if (Screens.ManagementScreen.IsManagement(ctx)) return _management;
            return Screens.DialogScreen.IsDialog(ctx) ? _dialog : _generic;
        }

        // ---------------- tick ----------------

        public void Tick(UiNode root)
        {
            if (root == null) return;
            var ctx = ScreenContext.From(root);
            _ctx = ctx;
            if (ctx.Id != _screenId)
            {
                Log.Info($"screen: '{_screenId}' -> '{ctx.Id}' (layers: {string.Join(", ", ctx.Layers.ConvertAll(l => ScreenContext.ScreenId(l)))})");
                _screenId = ctx.Id;
                _handler = HandlerFor(ctx);
                Advice.Reset();
                // Take the new screen's hint now, so the announcement does not repeat the old one.
                string hint = ctx.Tutorial?.Text ?? "";
                _tutorial = hint.Length > 2 ? hint : "";
                _items = SafeBuild(ctx);
                _focus = -1;
                _announcePending = true;
                _screenSince = DateTime.Now;
            }
            else
            {
                RebuildKeepingFocus(ctx);
            }

            try { _handler.Tick(ctx, this); }
            catch (Exception ex) { Log.Exception("handler tick " + _screenId, ex); }


            // Screens fill in over a frame or two; wait for content before speaking.
            if (_announcePending)
            {
                if (SafeReady(ctx) || (DateTime.Now - _screenSince).TotalMilliseconds > 800)
                {
                    _announcePending = false;
                    AnnounceScreen(true);
                    _paragraphs = Paragraphs();
                }
            }
            else
            {
                AnnounceNewParagraphs();
            }
            AnnounceTutorial(ctx);
            TrackTyping(ctx);
        }

        // ---------------- text entry ----------------

        private bool _typing;
        private Item _typingField;

        /// <summary>
        /// While a game text field is being edited the keyboard belongs to the
        /// game. Echo what is typed and read the field when editing ends.
        /// </summary>
        private void TrackTyping(ScreenContext ctx)
        {
            if (ctx.Typing != _typing)
            {
                _typing = ctx.Typing;
                WindowHook.TypingMode = _typing;
                if (_typing)
                {
                    _typingField = Focused;
                    Speech.Say(Loc.Get("typing_on"));
                }
                else
                {
                    string value = _typingField?.Node != null ? FieldValue(_typingField) : "";
                    Speech.Say(TextUtil.Join(Loc.Get("typing_off"), _typingField?.Label, value));
                }
            }
            while (WindowHook.TryDequeueTyped(out char c))
            {
                if (c == '\b') Speech.Say(Loc.Get("key_backspace"));
                else if (c == '\u007f') Speech.Say(Loc.Get("key_delete"));
                else if (c == ' ') Speech.Say(Loc.Get("key_space"));
                else Speech.Say(c.ToString());
            }
        }

        private string FieldValue(Item field)
        {
            var node = _ctx?.Root?.Find(n => n.Addr == field.Node.Addr);
            return node?.Caption ?? "";
        }

        /// <summary>Text on the screen that is read aloud when it appears: paragraphs and whole sentences.</summary>
        private HashSet<string> Paragraphs()
        {
            var set = new HashSet<string>();
            foreach (var it in _items)
                if (it.Kind == ItemKind.Text && (IsAnnounceable(it.Label) || IsDelta(it))) set.Add(it.Label);
            return set;
        }

        /// <summary>A gain or loss the game flashes up ("Magic +10", "Mood up"): read when it appears.</summary>
        private static bool IsDelta(Item it) => it.Node != null && it.Node.Class == "CDeltaLabel";

        public static bool IsParagraph(string text) => text != null && text.Length >= 80;

        /// <summary>
        /// A paragraph, or a sentence such as a result ("Merciful Chalana Arroy
        /// cured all our sick."); not a changing number or a caption.
        /// </summary>
        public static bool IsAnnounceable(string text)
        {
            if (IsParagraph(text)) return true;
            if (text == null || text.Length < 20 || text.IndexOf(' ') < 0) return false;
            char last = text[text.Length - 1];
            return last == '.' || last == '!' || last == '?' || last == '"' || last == '”';
        }

        /// <summary>Same screen, new text (the next page of a story, a scene's outcome): read it.</summary>
        private void AnnounceNewParagraphs()
        {
            if (!_handler.AutoReadParagraphs) return;
            var now = Paragraphs();
            var fresh = new List<string>();
            bool story = false;
            foreach (var it in _items)
                if (it.Kind == ItemKind.Text && now.Contains(it.Label) && !_paragraphs.Contains(it.Label) && !fresh.Contains(it.Label))
                {
                    fresh.Add(it.Label);
                    if (it.Key != "advice" && !IsDelta(it)) story = true;
                }
            _paragraphs = now;
            fresh.RemoveAll(f => _lastIntro.Contains(f) || (_lastPicked != null && f == _lastPicked));
            if (fresh.Count == 0) return;
            if (!story)
            {
                // The game puts up an advisor's view on its own a few seconds after a scene
                // opens, and gains and losses drift in after an action. Neither may cut off
                // the text still being read: they wait their turn and leave the focus alone.
                Speech.Queue(TextUtil.Join(fresh.ToArray()));
                return;
            }
            // Focus the new story text.
            int first = _items.FindIndex(i => fresh.Contains(i.Label) && !IsDelta(i) && i.Key != "advice");
            if (first >= 0) _focus = first;
            Speech.Say(TextUtil.Join(fresh.ToArray()));
            // New advice is not a new question: only count the choices after new story text.
            if (story) SpeakChoices(false);
        }

        private void AnnounceTutorial(ScreenContext ctx)
        {
            string t = ctx.Tutorial?.Text ?? "";
            // A shrunk tutorial box shows just "?"; keep the full hint for H.
            if (t.Length <= 2 && ctx.Tutorial != null) return;
            if (t == _tutorial) return;
            _tutorial = t;
            if (t.Length > 0 && !_announcePending && _tutorialsSpoken.Add(t)) Speech.Queue(t);
        }

        public string TutorialText => _tutorial;

        private bool SafeReady(ScreenContext ctx)
        {
            try { return _handler.IsReady(ctx, _items); }
            catch (Exception ex) { Log.Exception("IsReady " + _screenId, ex); return true; }
        }

        /// <summary>A handler's content changed completely (new page, new scene): rebuild and announce it afresh.</summary>
        public void RequestAnnounce()
        {
            if (_ctx != null) _items = SafeBuild(_ctx);
            _focus = -1;
            _announcePending = true;
            _screenSince = DateTime.Now;
        }

        private List<Item> SafeBuild(ScreenContext ctx)
        {
            try { return _handler.BuildItems(ctx) ?? new List<Item>(); }
            catch (Exception ex) { Log.Exception("BuildItems " + ctx.Id, ex); return new List<Item>(); }
        }

        /// <summary>New snapshot, same screen: keep the focus on the same element if it still exists.</summary>
        public void RebuildKeepingFocus(ScreenContext ctx)
        {
            string key = Focused?.Key;
            string label = Focused?.Label;
            _items = SafeBuild(ctx);
            if (key == null) return;
            int idx = _items.FindIndex(i => i.Key == key);
            if (idx < 0 && label != null) idx = _items.FindIndex(i => i.Label == label);
            if (idx >= 0) _focus = idx;
            else if (_focus >= _items.Count) _focus = _items.Count - 1;
        }

        public void Rebuild() { if (_ctx != null) RebuildKeepingFocus(_ctx); }

        /// <summary>
        /// After the mod itself changed something on screen (pressed an
        /// advisor, ticked a box) and already said the result: take the new
        /// state as the baseline so the change is not announced twice.
        /// </summary>
        public void AfterGameAction()
        {
            var root = ModThread.Screen;
            if (root == null) return;
            _ctx = ScreenContext.From(root);
            RebuildKeepingFocus(_ctx);
            _paragraphs = Paragraphs();
        }

        // ---------------- speech helpers ----------------

        public void AnnounceScreen(bool auto)
        {
            if (_ctx == null) return;
            string title = SafeString(() => _handler.Title(_ctx));
            string intro = SafeString(() => _handler.Intro(_ctx));
            _lastIntro = intro;
            if (_focus < 0)
            {
                int wanted = -1;
                try { wanted = _handler.InitialFocus(_ctx, _items); } catch (Exception ex) { Log.Exception("InitialFocus", ex); }
                _focus = wanted >= 0 && wanted < _items.Count ? wanted : FirstFocus();
            }
            string focus = Focused != null && !(intro.Length > 0 && Focused.Kind == ItemKind.Text && intro.Contains(Focused.Label))
                ? Focused.Spoken() : "";
            // Gains and losses already on show ("Farmer Morale up") belong with the text that caused them.
            var deltas = new List<string>();
            foreach (var it in _items)
                if (IsDelta(it) && !intro.Contains(it.Label) && it != Focused) deltas.Add(it.Label);
            Speech.Say(TextUtil.Join(title, intro, TextUtil.Join(deltas.ToArray()), focus));
            SpeakChoices(false);
            if (auto && _tutorial.Length > 0 && _tutorialsSpoken.Add(_tutorial)) Speech.Queue(_tutorial);
        }

        private int FirstFocus()
        {
            int p = _items.FindIndex(x => x.Kind == ItemKind.Text && IsParagraph(x.Label));
            if (p >= 0) return p;
            int i = _items.FindIndex(x => x.Actionable);
            return i >= 0 ? i : (_items.Count > 0 ? 0 : -1);
        }

        private static string SafeString(Func<string> f)
        {
            try { return f() ?? ""; }
            catch (Exception ex) { Log.Exception("handler text", ex); return ""; }
        }

        public void SpeakFocus()
        {
            var it = Focused;
            Speech.Say(it == null ? Loc.Get("nothing") : it.Spoken());
        }

        /// <summary>Move focus to the element (by address), e.g. after a screen-specific jump.</summary>
        public bool FocusNode(UiNode n, bool speak = true)
        {
            int i = _items.FindIndex(x => x.Node == n || x.Node.Addr == n.Addr);
            if (i < 0) return false;
            _focus = i;
            if (speak) SpeakFocus();
            return true;
        }

        public void SetFocusIndex(int i, bool speak = true)
        {
            if (_items.Count == 0) { if (speak) Speech.Say(Loc.Get("nothing")); return; }
            _focus = Math.Max(0, Math.Min(_items.Count - 1, i));
            if (speak) SpeakFocus();
        }

        // ---------------- keys ----------------

        public void HandleKey(KeyPress key)
        {
            if (_ctx == null) return;
            try
            {
                if (HandleGlobal(key)) return;
                if (_handler.HandleKey(_ctx, this, key)) return;
                HandleNavigation(key);
            }
            catch (Exception ex)
            {
                Log.Exception("HandleKey " + key, ex);
            }
        }

        private bool HandleGlobal(KeyPress key)
        {
            switch (key.Vk)
            {
                case 0x7B when key.NoMods: // F12
                    Settings.Verbose = !Settings.Verbose;
                    Speech.Say(Loc.Get(Settings.Verbose ? "verbose_on" : "verbose_off"));
                    return true;
                case 0x44 when key.Ctrl && key.Shift: // Ctrl+Shift+D
                    DumpScreen();
                    Speech.Say(Loc.Get("dumped"));
                    return true;
                case 0x70 when key.Shift && !key.Ctrl: // Shift+F1
                    Speech.Say(Help.For(_ctx, _handler));
                    return true;
                case 0x52 when key.Ctrl && !key.Shift: // Ctrl+R
                    AnnounceScreen(false);
                    return true;
                case 0x72 when key.NoMods: // F3
                    Advice.SpeakNext(_ctx);
                    AfterGameAction();
                    return true;
                case 0x72 when key.IsShift(0x72): // Shift+F3
                    Advice.SpeakAll(_ctx);
                    AfterGameAction();
                    return true;
                case 0x72 when key.IsCtrl(0x72): // Ctrl+F3
                    Advice.SpeakProfile(_ctx);
                    AfterGameAction();
                    return true;
                case 0x75 when key.NoMods: // F6
                    SpeakChoices(true);
                    return true;
                case 0x48 when key.NoMods: // H
                    Speech.Say(_tutorial.Length > 0 ? _tutorial : Loc.Get("no_tutorial"));
                    return true;
                case 0x74 when key.NoMods: // F5
                {
                    string all = SafeString(() => _handler.ReadAll(_ctx, _items));
                    Speech.Say(all.Length > 0 ? all : Loc.Get("nothing"));
                    return true;
                }
            }
            return false;
        }

        /// <summary>F / Shift+F: change the first list filter on screen, wherever the focus is.</summary>
        private bool StepFilter(int dir)
        {
            var filter = _items.Find(i => i.Node != null && i.Node.Class == "ListFilter" && i.Adjust != null);
            if (filter == null) return false;
            filter.Adjust(dir);
            AfterGameAction();
            return true;
        }

        public List<Item> CurrentChoices()
        {
            try { return _handler.Choices(_ctx, _items) ?? new List<Item>(); }
            catch (Exception ex) { Log.Exception("Choices " + _screenId, ex); return new List<Item>(); }
        }

        /// <summary>F6: the choices with their numbers. After a new question, only their count.</summary>
        public void SpeakChoices(bool full)
        {
            var choices = CurrentChoices();
            if (choices.Count == 0) { if (full) Speech.Say(Loc.Get("no_choices")); return; }
            if (!full)
            {
                // A lone button after a text is "continue", not a question.
                if (choices.Count > 1) Speech.Queue(Loc.Get("n_choices", choices.Count));
                return;
            }
            var parts = new List<string>();
            for (int i = 0; i < choices.Count; i++) parts.Add((i + 1) + ": " + choices[i].Label);
            Speech.Say(TextUtil.Join(parts.ToArray()));
        }

        public bool PickChoice(int n)
        {
            var choices = CurrentChoices();
            if (n < 1 || n > choices.Count) return false;
            var it = choices[n - 1];
            FocusNode(it.Node, speak: false);
            Speech.Say(it.Label);
            _lastPicked = TextUtil.ForSpeech(it.Node?.Caption ?? it.Label);
            Activate(it);
            return true;
        }

        private void HandleNavigation(KeyPress key)
        {
            if (Focused?.Adjust != null && key.NoMods)
            {
                int step = 0;
                switch (key.Vk)
                {
                    case 0x27: step = +1; break;                                         // Right
                    case 0x25: step = -1; break;                                         // Left
                    case 0x21 when Focused.Kind == ItemKind.Slider: step = +10; break;   // Page Up
                    case 0x22 when Focused.Kind == ItemKind.Slider: step = -10; break;   // Page Down
                    case 0x24 when Focused.Node?.Class == "CIwUISlider": step = int.MinValue; break; // Home
                    case 0x23 when Focused.Node?.Class == "CIwUISlider": step = int.MaxValue; break; // End
                }
                if (step != 0)
                {
                    Focused.Adjust(step);
                    AfterGameAction();
                    return;
                }
            }
            if ((key.Is(0x46) || key.IsShift(0x46)) && StepFilter(key.Shift ? -1 : +1)) return;   // F / Shift+F
            if (key.NoMods && key.Digit > 0)
            {
                if (!PickChoice(key.Digit)) Speech.Say(Loc.Get("no_choice_n", key.Digit));
                return;
            }
            switch (key.Vk)
            {
                case 0x28 when key.NoMods: Move(+1, false); break;          // Down
                case 0x26 when key.NoMods: Move(-1, false); break;          // Up
                case 0x09 when key.NoMods: Move(+1, true); break;           // Tab
                case 0x09 when key.IsShift(0x09): Move(-1, true); break;    // Shift+Tab
                case 0x24 when key.NoMods: SetFocusIndex(0); break;          // Home
                case 0x23 when key.NoMods: SetFocusIndex(_items.Count - 1); break; // End
                case 0x0D when key.NoMods:                                   // Enter
                case 0x20 when key.NoMods:                                   // Space
                    Activate(Focused);
                    break;
                case 0x1B when key.NoMods:                                   // Escape
                {
                    var back = _handler.BackButton(_ctx);
                    if (back != null) Actions.Click(back);
                    else Speech.Say(Loc.Get("no_back"));
                    break;
                }
                case 0x44 when key.NoMods:                                   // D
                {
                    var it = Focused;
                    Speech.Say(it?.Detail ?? Loc.Get("no_detail"));
                    break;
                }
                default:
                    if (key.NoMods && key.Vk >= 0x41 && key.Vk <= 0x5A) JumpToLetter((char)key.Vk);
                    break;
            }
        }

        public void Move(int dir, bool actionableOnly)
        {
            if (_items.Count == 0) { Speech.Say(Loc.Get("nothing")); return; }
            int i = _focus;
            for (int step = 0; step < _items.Count; step++)
            {
                i += dir;
                if (i < 0 || i >= _items.Count)
                {
                    if (!actionableOnly) { Speech.Say(Loc.Get(dir > 0 ? "bottom" : "top") + " " + (Focused?.Spoken() ?? "")); return; }
                    i = dir > 0 ? 0 : _items.Count - 1; // Tab wraps
                }
                if (!actionableOnly || _items[i].Actionable)
                {
                    _focus = i;
                    SpeakFocus();
                    return;
                }
            }
            Speech.Say(Loc.Get("no_actions"));
        }

        public void Activate(Item it)
        {
            if (it == null) { Speech.Say(Loc.Get("nothing")); return; }
            if (!it.Actionable) { Speech.Say(it.Label); return; }
            Log.Info("activate: " + it.Spoken());
            if (it.Node != null && !it.Node.Enabled) { Speech.Say(TextUtil.Join(it.Label, Loc.Get("unavailable"))); return; }
            it.Activate?.Invoke();
            // A toggle stays on screen: say its new state as soon as the game has applied it.
            if (it.Kind == ItemKind.Toggle)
            {
                // The game may hide and rebuild the boxes as it answers (the Magic screen does
                // while it shows a refusal): wait until the box is back before reading it.
                string key = it.Key;
                var before = _paragraphs;
                for (int attempt = 0; attempt < 5; attempt++)
                {
                    System.Threading.Thread.Sleep(attempt == 0 ? 120 : 100);
                    ModThread.SnapshotNow();
                    AfterGameAction();
                    int i = _items.FindIndex(x => x.Key == key);
                    if (i >= 0) { _focus = i; break; }
                }
                SpeakFocus();
                // A message the change brought up (the game refusing it, say) follows the new state.
                var fresh = new List<string>();
                foreach (var t in _paragraphs) if (!before.Contains(t)) fresh.Add(t);
                if (fresh.Count > 0) Speech.Queue(TextUtil.Join(fresh.ToArray()));
            }
            else if (it.Kind == ItemKind.Row)
            {
                // Say the row's new state; any details it brought up are read as new text on the next tick.
                var root = ModThread.SnapshotNow();
                if (root != null) { _ctx = ScreenContext.From(root); RebuildKeepingFocus(_ctx); }
                SpeakFocus();
            }
        }

        private void JumpToLetter(char c)
        {
            if (_items.Count == 0) return;
            for (int step = 1; step <= _items.Count; step++)
            {
                int i = (_focus + step) % _items.Count;
                var it = _items[i];
                if (it.Actionable && !string.IsNullOrEmpty(it.Label) && char.ToUpperInvariant(it.Label[0]) == c)
                {
                    _focus = i;
                    SpeakFocus();
                    return;
                }
            }
        }

        public void DumpScreen(string file = "AccessDragonPass.dump.txt")
        {
            var sb = new StringBuilder();
            sb.Append("screen ").Append(_screenId).Append('\n');
            for (int i = 0; i < _items.Count; i++)
                sb.Append(i == _focus ? "> " : "  ").Append(_items[i].Kind).Append(": ").Append(_items[i].Spoken()).Append('\n');
            sb.Append('\n');
            _ctx?.Root?.Dump(sb);
            File.WriteAllText(Path.Combine(Entry.GameDir, file), sb.ToString(), Encoding.UTF8);
        }
    }
}
