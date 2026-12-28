using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Godot;
using DarkestUnderworlds.Access;

namespace DarkestUnderworlds
{
    /// <summary>
    /// Top-level per-frame driver and key handler: which screen is on top, where the reading
    /// cursor is, and keeping the cursor and the game's own focus together.
    /// </summary>
    internal static class Controller
    {
        private static Node _owner;
        private static double _clock;

        private static Screen _screen;
        private static Screen _candidate;
        private static double _candidateSince;
        private static double _screenSwitchTime = -10;

        private static List<Item> _items = new List<Item>();
        private static int _index = -1;
        private static Node _cursorSource;

        private static Control _lastFocus;
        private static Control _ownFocus;
        private static double _lastUserKey = -10;
        private static double _lastNavKey = -10;
        private static bool _interruptPending;

        private static Item _respeak;
        private static string _respeakText;
        private static double _respeakAt;

        private static string SafeSpeak(Item item)
        {
            try { return item.Speak(); }
            catch { return ""; }
        }

        public static Node Owner => _owner;
        public static Screen CurrentScreen => _screen;

        /// <summary>Seconds since the player last pressed a key.</summary>
        public static double SinceUserKey => _clock - _lastUserKey;

        /// <summary>The item under the reading cursor, or null.</summary>
        public static Item CurrentItem => _index >= 0 && _index < _items.Count ? _items[_index] : null;

        /// <summary>
        /// True once after each key the player presses: the first thing the game says in answer
        /// cuts off older speech; anything after that queues behind it.
        /// </summary>
        public static bool TakeInterrupt()
        {
            bool r = _interruptPending;
            _interruptPending = false;
            return r;
        }

        /// <summary>Put the reading cursor on something that was just read out (new story text).</summary>
        public static void NoteRead(Node source)
        {
            _cursorSource = source;
        }

        public static void Tick(Node owner, double delta)
        {
            _owner = owner;
            _clock += delta;
            DevCommands.Tick(owner, delta);
            Node root = owner.GetTree().Root;

            Announcer.Tick(root);
            DetectScreen(root);
            if (_screen != null && _screen.IsValid)
            {
                try { _screen.Tick(); } catch (Exception ex) { Log.Exception("screen tick", ex); }
            }
            NarrativeWatcher.Tick(root.GetNodeOrNull("Director/Play"), delta);
            FollowFocus(owner);
            WatchRange();
            WatchEdit();
            WatchPopup();
            if (_respeak != null && _clock >= _respeakAt)
            {
                Item it = _respeak;
                _respeak = null;
                if (it.Source is Node src && NodeUtil.Valid(src) && src.IsInsideTree() && NodeUtil.IsShown(src))
                {
                    string now = SafeSpeak(it);
                    // Tiles and situations always say what happened (selected, in play); other
                    // controls only when their words changed (checked, chosen, talking now).
                    if (it.Kind == ItemKind.Card) Speech.Say(now);
                    else if (now != _respeakText && now.Length > 0) Speech.Output(now, false);
                }
            }
        }

        // ----- screens -----

        private static void DetectScreen(Node root)
        {
            Screen s;
            try { s = ScreenDetector.Detect(root); }
            catch (Exception ex)
            {
                Log.Exception("detect", ex);
                return;
            }
            if (s == null)
            {
                _candidate = null;
                return;
            }
            if (s.Same(_screen))
            {
                _candidate = null;
                return;
            }
            if (!s.Same(_candidate))
            {
                _candidate = s;
                _candidateSince = _clock;
                return;
            }
            // A new screen must stay on top briefly, so fades and transitions do not chatter.
            if (_clock - _candidateSince < 0.15 && _screen != null && _screen.IsValid) return;
            SwitchTo(s);
        }

        private static void SwitchTo(Screen s)
        {
            // Every event of the story gets a fresh Play screen; say so briefly.
            bool newScene = _screen != null && _screen.GetType() == typeof(PlayScreen) && s.GetType() == typeof(PlayScreen);
            Screen previous = _screen;
            try { _screen?.OnLeave(); } catch (Exception ex) { Log.Exception("OnLeave", ex); }
            _screen = s;
            _candidate = null;
            _screenSwitchTime = _clock;
            _cursorSource = null;
            _index = -1;
            try { s.OnEnter(); } catch (Exception ex) { Log.Exception("OnEnter", ex); }
            Log.Screen(s.GetType().Name + " \"" + s.Name + "\" at " + s.Root.GetPath());

            Rebuild();
            Control focus = _owner.GetViewport()?.GuiGetFocusOwner();
            _lastFocus = focus;
            int fi = focus != null ? IndexOfTarget(focus) : -1;
            int start = s.InitialCursor(_items);
            if (s is PlayScreen && start >= 0) SetCursor(start);
            else if (fi >= 0) SetCursor(fi);
            else if (_items.Count > 0) SetCursor(Math.Max(start, 0));

            string intro = null;
            try { intro = s.Intro(); } catch (Exception ex) { Log.Exception("Intro", ex); }
            string focusText = fi >= 0 && s.AnnounceGameFocus(focus) ? _items[fi].Speak() : null;
            // Between the story's own screens (story, recruiting, challenge) the new text may already
            // be playing; queue the name behind it instead of cutting it off. The story going on after
            // a challenge or recruiting (same scene) needs no announcement at all.
            bool storyFamily = previous is PlayScreen && s is PlayScreen;
            bool backToStory = storyFamily && previous.GetType() != typeof(PlayScreen) && s.GetType() == typeof(PlayScreen) &&
                               previous.Root == s.Root;
            if (!backToStory)
                Speech.Output(TextUtil.Join(newScene ? "New scene" : s.Name, intro, focusText), !storyFamily);
            _interruptPending = false;
        }

        // ----- items and cursor -----

        private static void Rebuild()
        {
            if (_screen == null || !_screen.IsValid)
            {
                _items = new List<Item>();
                _index = -1;
                return;
            }
            try { _items = _screen.BuildItems() ?? new List<Item>(); }
            catch (Exception ex)
            {
                Log.Exception("BuildItems", ex);
                _items = new List<Item>();
            }
            if (_items.Count == 0)
            {
                _index = -1;
                return;
            }
            if (_cursorSource != null)
            {
                int i = _items.FindIndex(it => it.Source == _cursorSource);
                if (i >= 0)
                {
                    _index = i;
                    return;
                }
            }
            _index = Math.Clamp(_index, 0, _items.Count - 1);
        }

        private static int IndexOfTarget(Control c)
        {
            for (int i = 0; i < _items.Count; i++)
                if (_items[i].Target == c) return i;
            // a focused control inside a composite widget (a tile's button, a portrait's button)
            for (int i = 0; i < _items.Count; i++)
                if (_items[i].Source is Node src && NodeUtil.Valid(src) && src.IsAncestorOf(c)) return i;
            return -1;
        }

        private static void SetCursor(int i, bool speak = false, bool focus = false)
        {
            if (i < 0 || i >= _items.Count) return;
            _index = i;
            Item item = _items[i];
            _cursorSource = item.Source;
            if (focus) FocusItem(item);
            ScrollIntoView(item);
            if (speak) Speech.Say(item.Speak());
        }

        private static void FocusItem(Item item)
        {
            Control t = item.Target;
            if (item.NoFocus || t == null || !NodeUtil.Valid(t) || !t.IsInsideTree() || !ItemCollector.IsReachable(t)) return;
            if (!t.HasFocus())
            {
                _ownFocus = t;
                t.GrabFocus(HideFocus());
            }
            // Godot 4.7 text fields reached from the keyboard only take typing once "editing";
            // start that right away, as a text field in a form would.
            if (t is LineEdit le && le.Editable && !le.IsEditing()) le.Edit(HideFocus());
        }

        /// <summary>Grab focus the way the game does: drawn only when the game shows focus.</summary>
        private static bool HideFocus()
        {
            Node ui = _owner?.GetNodeOrNull("/root/UI");
            return ui == null || NodeUtil.GetBool(ui, "hideFocusOnGrab");
        }

        private static void ScrollIntoView(Item item)
        {
            if (item.Source is not Control c || !NodeUtil.Valid(c)) return;
            for (Node p = c.GetParent(); p != null; p = p.GetParent())
            {
                if (p is ScrollContainer sc)
                {
                    try { sc.EnsureControlVisible(c); } catch { }
                    return;
                }
            }
        }

        private static void Move(int delta)
        {
            Rebuild();
            if (_items.Count == 0)
            {
                Speech.Say(_screen?.EmptyText ?? "Nothing to read here.");
                return;
            }
            int i = _index < 0 ? (delta > 0 ? 0 : _items.Count - 1) : _index + delta;
            i = Math.Clamp(i, 0, _items.Count - 1);
            SetCursor(i, true, true);
        }

        private static void MoveTo(int i)
        {
            Rebuild();
            if (_items.Count == 0) return;
            SetCursor(Math.Clamp(i, 0, _items.Count - 1), true, true);
        }

        private static void JumpGroup(int dir)
        {
            Rebuild();
            if (_items.Count == 0) return;
            int cur = Math.Max(_index, 0);
            string group = _items[cur].Group;
            int i = cur;
            while (true)
            {
                i += dir;
                if (i < 0 || i >= _items.Count)
                {
                    Speech.Say(dir > 0 ? "Last section." : "First section.");
                    return;
                }
                if (_items[i].Group != group) break;
            }
            // land on the first item of the section when going back
            if (dir < 0)
            {
                string g = _items[i].Group;
                while (i > 0 && _items[i - 1].Group == g) i--;
            }
            SetCursor(i, false, true);
            Item it = _items[i];
            Speech.Say(TextUtil.Join(it.Group, it.Speak()));
        }

        // ----- focus following -----

        private static void FollowFocus(Node owner)
        {
            Control f = owner.GetViewport()?.GuiGetFocusOwner();
            if (f == _lastFocus) return;
            _lastFocus = f;
            if (f == null) return;
            if (f == _ownFocus)
            {
                _ownFocus = null;
                return;
            }
            _ownFocus = null;
            Log.Debug("focus -> " + f.GetPath());
            if (_candidate != null) return; // a new screen is about to be announced with its focus
            Rebuild();
            int i = IndexOfTarget(f);
            if (i >= 0)
            {
                _index = i;
                _cursorSource = _items[i].Source;
            }
            // Focus given to a control outside this screen (a dialog closing hands it back to the
            // story) belongs to the screen that is about to appear; that screen will say it.
            else if (_screen != null && !NodeUtil.IsAncestorOf(_screen.Root, f))
            {
                return;
            }
            // Only the game's own navigation keys (Tab, Left, Right...) move focus on purpose;
            // Enter and digits make the game rebuild its buttons and focus the new ones.
            bool byUser = _clock - _lastNavKey < 0.6;
            if (_clock - _screenSwitchTime < 0.3) return;
            if (byUser || _screen == null || _screen.AnnounceGameFocus(f))
                Speech.Say(i >= 0 ? _items[i].Speak() : Describe(f));
        }

        private static Control _edit;
        private static string _editText = "";
        private static int _editCaret;
        private static int _editLine;

        /// <summary>
        /// Echo typing and caret moves in the game's text fields (the name entry, the feedback
        /// form's boxes): the letter typed, the letter deleted, the letter the caret moves onto.
        /// </summary>
        private static void WatchEdit()
        {
            string t;
            int caret, line = 0;
            switch (_lastFocus)
            {
                case LineEdit le when NodeUtil.Valid(le):
                    t = le.Text ?? "";
                    caret = le.CaretColumn;
                    break;
                case TextEdit te when NodeUtil.Valid(te):
                    t = te.Text ?? "";
                    caret = CaretIndex(te);
                    line = te.GetCaretLine();
                    break;
                default:
                    _edit = null;
                    return;
            }
            if (_lastFocus != _edit)
            {
                _edit = _lastFocus;
                _editText = t;
                _editCaret = caret;
                _editLine = line;
                return;
            }
            if (t != _editText)
            {
                string said = EditChange(_editText, t);
                _editText = t;
                _editCaret = caret;
                _editLine = line;
                Speech.Echo(said);
            }
            else if (line != _editLine && _lastFocus is TextEdit box)
            {
                // Up or Down to another line of a multi-line box: read that line.
                _editCaret = caret;
                _editLine = line;
                string text = box.GetLine(line);
                Speech.Echo(string.IsNullOrWhiteSpace(text) ? "blank" : text);
            }
            else if (caret != _editCaret)
            {
                _editCaret = caret;
                Speech.Echo(caret >= t.Length ? "end" : t[caret] == '\n' ? "new line" : CharName(t[caret]));
            }
        }

        /// <summary>A TextEdit caret (line, column) as an index into its text.</summary>
        private static int CaretIndex(TextEdit te)
        {
            int line = te.GetCaretLine(), column = te.GetCaretColumn();
            int index = 0;
            for (int i = 0; i < line && i < te.GetLineCount(); i++) index += te.GetLine(i).Length + 1;
            return index + column;
        }

        private static string EditChange(string old, string now)
        {
            // One letter typed or deleted, anywhere in the text: say that letter.
            if (now.Length == old.Length + 1)
            {
                int i = FirstDifference(old, now);
                if (string.CompareOrdinal(now.Remove(i, 1), old) == 0) return CharName(now[i]);
            }
            if (now.Length + 1 == old.Length)
            {
                int i = FirstDifference(now, old);
                if (string.CompareOrdinal(old.Remove(i, 1), now) == 0) return CharName(old[i]);
            }
            return now.Length == 0 ? "blank" : now;
        }

        private static int FirstDifference(string shorter, string longer)
        {
            int i = 0;
            while (i < shorter.Length && shorter[i] == longer[i]) i++;
            return i;
        }

        private static string CharName(char c) => c == ' ' ? "space" : c == '\n' ? "new line" : c.ToString();

        private static Control _watchedControl;
        private static string _watchedState;

        /// <summary>
        /// Speak the new state when the game changes the focused control in answer to a key:
        /// a slider moved with Left/Right, a check box or radio button toggled with Enter or Space,
        /// a menu choice made.
        /// </summary>
        private static void WatchRange()
        {
            Control c = _lastFocus;
            if (c == null || !NodeUtil.Valid(c))
            {
                _watchedControl = null;
                return;
            }
            string state = StateOf(c);
            if (c != _watchedControl)
            {
                _watchedControl = c;
                _watchedState = state;
                return;
            }
            if (state == null || state == _watchedState) return;
            _watchedState = state;
            Speech.Say(state);
        }

        private static string StateOf(Control c)
        {
            switch (c)
            {
                case Godot.Range r:
                    return Item.FormatValue(r);
                case OptionButton ob:
                    return ob.Selected >= 0 ? ob.GetItemText(ob.Selected) : "";
                case BaseButton b when b.ToggleMode:
                    if (b.ButtonGroup != null) return b.ButtonPressed ? "selected" : "not selected";
                    return b.ButtonPressed ? "checked" : "not checked";
                default:
                    return null;
            }
        }

        public static string Describe(Control c)
        {
            Item it = ItemCollector.ControlItem(c);
            return it.Speak();
        }

        private static PopupMenu _popup;
        private static int _popupItem;

        /// <summary>
        /// A drop-down list (the screen resolution) opens in a window of its own: its keys go
        /// straight to it and never reach the mod. Read the entry the game highlights as it moves.
        /// </summary>
        private static void WatchPopup()
        {
            OptionButton ob = (CurrentItem?.Target as OptionButton) ?? (_lastFocus as OptionButton);
            PopupMenu pm = ob != null && NodeUtil.Valid(ob) ? ob.GetPopup() : null;
            if (pm == null || !pm.Visible)
            {
                _popup = null;
                return;
            }
            int i = pm.GetFocusedItem();
            if (pm != _popup)
            {
                _popup = pm;
                _popupItem = i;
                Speech.Say(TextUtil.Join("list", PopupEntry(pm, i), "Up and Down choose, Enter selects, Escape closes"));
                return;
            }
            if (i == _popupItem || i < 0) return;
            _popupItem = i;
            Speech.Say(PopupEntry(pm, i));
        }

        private static string PopupEntry(PopupMenu pm, int i)
        {
            int count = pm.ItemCount;
            if (i < 0 || i >= count) return TextUtil.Count(count, "entry", "entries");
            return TextUtil.Join(pm.GetItemText(i), pm.IsItemChecked(i) ? "selected" : "", (i + 1) + " of " + count);
        }

        // ----- keys -----

        /// <summary>
        /// Enter or Space already went to a focused, enabled button (which presses it on release);
        /// don't let the same key also trigger another button's shortcut.
        /// </summary>
        public static bool SwallowShortcut(InputEvent e)
        {
            if (e is not InputEventKey k || !k.Pressed || k.Echo) return false;
            if (!e.IsAction("ui_accept", true)) return false;
            Control focus = _owner?.GetViewport()?.GuiGetFocusOwner();
            if (focus is not BaseButton b || b.Disabled || !b.IsVisibleInTree()) return false;
            // A button whose own shortcut is this key (Continue, Proceed) is pressed by that shortcut.
            if (b.Shortcut != null && b.Shortcut.MatchesEvent(e)) return false;
            Log.Debug("swallowed shortcut for focused " + b.GetPath());
            return true;
        }

        public static bool OnInput(InputEvent e)
        {
            if (e is not InputEventKey k || !k.Pressed) return false;
            Key keycode = k.Keycode != Key.None ? k.Keycode : k.PhysicalKeycode;
            if (keycode == Key.Shift || keycode == Key.Ctrl || keycode == Key.Alt || keycode == Key.Meta) return false;
            var key = new KeyInfo { Key = keycode, Ctrl = k.CtrlPressed, Shift = k.ShiftPressed, Alt = k.AltPressed, Echo = k.Echo };
            _lastUserKey = _clock;
            _interruptPending = true;
            if (keycode == Key.Tab || keycode == Key.Left || keycode == Key.Right) _lastNavKey = _clock;
            Log.Key((k.Echo ? "(repeat) " : "") + k.AsTextKeycode());

            Control focus = _owner?.GetViewport()?.GuiGetFocusOwner();
            bool editing = focus is LineEdit || focus is TextEdit;

            if (focus is LineEdit field && field.Editable)
            {
                // Typing into a field that has stopped editing (after Enter) starts it again,
                // so the letter lands in the field instead of vanishing.
                bool typing = (k.Unicode != 0 && !key.Ctrl && !key.Alt) || keycode == Key.Backspace || keycode == Key.Delete;
                if (typing && !field.IsEditing()) field.Edit(HideFocus());
                if ((keycode == Key.Enter || keycode == Key.KpEnter) && field.IsEditing())
                    Speech.Say(TextUtil.Join(string.IsNullOrEmpty(field.Text) ? "blank" : field.Text, "done"));
            }

            if (HandleGlobal(key)) return true;
            if (_screen != null && _screen.IsValid && (!editing || key.Key >= Key.F1 && key.Key <= Key.F12))
            {
                try
                {
                    if (_screen.OnKey(key)) return true;
                }
                catch (Exception ex) { Log.Exception("screen key", ex); }
            }
            return HandleNavigation(key, editing);
        }

        private static bool HandleNavigation(KeyInfo key, bool editing)
        {
            if (key.Ctrl || key.Alt) return false;
            switch (key.Key)
            {
                // In a box of several lines, Up and Down move between its lines until the first
                // or last line, then leave it like any other item.
                case Key.Up when !key.Shift && CanMoveInText(-1):
                case Key.Down when !key.Shift && CanMoveInText(1):
                    return false;
                case Key.Up when !key.Shift:
                    Move(-1);
                    return true;
                case Key.Down when !key.Shift:
                    Move(1);
                    return true;
                case Key.Home when !editing && !key.Shift:
                    MoveTo(0);
                    return true;
                case Key.End when !editing && !key.Shift:
                    MoveTo(int.MaxValue);
                    return true;
                case Key.Pageup:
                    JumpGroup(-1);
                    return true;
                case Key.Pagedown:
                    JumpGroup(1);
                    return true;
                case Key.Enter:
                case Key.KpEnter:
                case Key.Space when !editing:
                    return Activate();
                case Key.D when !editing && key.Plain:
                    ReadDetail();
                    return true;
            }
            return false;
        }

        private static bool CanMoveInText(int dir)
        {
            if (_owner?.GetViewport()?.GuiGetFocusOwner() is not TextEdit te || !NodeUtil.Valid(te)) return false;
            int line = te.GetCaretLine();
            return dir < 0 ? line > 0 : line < te.GetLineCount() - 1;
        }

        /// <summary>
        /// Enter/Space on the cursor item. Controls are left to the game (after making sure the
        /// cursor's control has the focus) so they behave exactly as the game intends.
        /// </summary>
        private static bool Activate()
        {
            Rebuild();
            if (_index < 0 || _index >= _items.Count) return false;
            Item item = _items[_index];
            // A button that cannot be pressed now (a disabled one often cannot even take focus).
            if (item.Target is BaseButton off && NodeUtil.Valid(off) && off.Disabled)
            {
                string said = item.Speak();
                Speech.Say(said.Contains("unavailable") ? said : TextUtil.Join(said, "unavailable"));
                return true;
            }
            if (item.NoFocus && item.Activate != null)
            {
                item.Activate();
                return true;
            }
            if (item.Target != null && NodeUtil.Valid(item.Target) && ItemCollector.IsReachable(item.Target))
            {
                // Enter on a text field that is not being edited starts editing (and must not
                // reach the field, which would take it as "done").
                if (item.Target is LineEdit le && le.Editable && !(le.HasFocus() && le.IsEditing()))
                {
                    if (!le.HasFocus())
                    {
                        _ownFocus = le;
                        le.GrabFocus(HideFocus());
                    }
                    le.Edit(HideFocus());
                    Speech.Say(TextUtil.Join("editing", string.IsNullOrEmpty(le.Text) ? "blank" : le.Text));
                    return true;
                }
                FocusItem(item);
                // Many controls change state when pressed (a tile selected, a pronoun or face
                // chosen, a candidate now talking); say the new state if it changed. Toggles,
                // sliders and menus are already followed by the focused-control watcher.
                if (item.Kind == ItemKind.Button || item.Kind == ItemKind.Card || item.Kind == ItemKind.Person)
                {
                    _respeak = item;
                    _respeakText = SafeSpeak(item);
                    _respeakAt = _clock + 0.3;
                }
                return false;
            }
            if (item.Activate != null)
            {
                item.Activate();
                return true;
            }
            try
            {
                if (_screen != null && _screen.IsValid && _screen.ActivateText(item)) return true;
            }
            catch (Exception ex) { Log.Exception("ActivateText", ex); }
            if (_screen is PlayScreen ps)
            {
                string hint = ps.EnterHint();
                if (hint != null)
                {
                    Speech.Say(hint);
                    return true;
                }
            }
            // Nothing under the cursor answers to Enter. The key may still reach the story's own
            // Enter shortcut (Continue, Proceed), but never the button the cursor passed over
            // earlier and that still has the game's focus (the Underworld button).
            ReleaseStrayFocus(item);
            if (_screen is PlayScreen story && story.StoryWaiting()) return false;
            Speech.Say("Nothing to press here.");
            return true;
        }

        private static void ReleaseStrayFocus(Item item)
        {
            Viewport vp = _owner?.GetViewport();
            Control focus = vp?.GuiGetFocusOwner();
            if (focus == null || focus == item.Target) return;
            if (item.Source is Node src && NodeUtil.Valid(src) && src.IsAncestorOf(focus)) return;
            Log.Debug("released stray focus " + focus.GetPath());
            vp.GuiReleaseFocus();
        }

        /// <summary>Put the reading cursor on the item made from this node, focus it and say it.</summary>
        public static bool MoveCursorTo(Node source, string before = null)
        {
            Rebuild();
            int i = _items.FindIndex(it => it.Source == source);
            if (i < 0) return false;
            SetCursor(i, false, true);
            Speech.Say(TextUtil.Join(before, _items[i].Speak()));
            return true;
        }

        private static void ReadDetail()
        {
            Rebuild();
            if (_index < 0 || _index >= _items.Count)
            {
                Speech.Say("Nothing selected.");
                return;
            }
            Item item = _items[_index];
            string d = null;
            try { d = item.Detail?.Invoke(); } catch (Exception ex) { Log.Exception("Detail", ex); }
            Speech.Say(string.IsNullOrWhiteSpace(d) ? "No more detail." : d);
        }

        private static bool HandleGlobal(KeyInfo key)
        {
            switch (key.Key)
            {
                case Key.F1:
                    Speech.Say(KeysHelp());
                    return true;
                case Key.F2 when key.Plain:
                    Speech.Say(GameInfo.Resources());
                    return true;
                case Key.F3 when key.Plain:
                    Speech.Say(GameInfo.TeamSummary());
                    return true;
                case Key.F4 when key.Plain:
                    Speech.Say(MissionText());
                    return true;
                case Key.F4 when key.Shift:
                    Speech.Say(SynopsisText());
                    return true;
                case Key.F5 when key.Plain:
                    Speech.Say(ReadAll());
                    return true;
                case Key.F6 when key.Plain:
                {
                    Node play = _owner.GetNodeOrNull("/root/Director/Play");
                    string c = play == null ? "" : NarrativeWatcher.ChoicesText(play);
                    Speech.Say(string.IsNullOrEmpty(c) ? "No responses right now." : c);
                    return true;
                }
                case Key.F7 when key.Plain:
                    Speech.Review(-1);
                    return true;
                case Key.F7 when key.Shift:
                    Speech.Review(1);
                    return true;
                case Key.F9 when key.Plain:
                    Settings.AutoRead = !Settings.AutoRead;
                    Settings.Save();
                    Speech.Say(Settings.AutoRead ? "Story read automatically." : "Story not read automatically; use Up and Down.");
                    return true;
                case Key.F9 when key.Shift:
                    Settings.ReadTips = !Settings.ReadTips;
                    Settings.Save();
                    Speech.Say(Settings.ReadTips ? "Tips read aloud." : "Tips not read; Control+H reads the current tip.");
                    return true;
                case Key.F12 when key.Plain:
                    Settings.Verbose = !Settings.Verbose;
                    Log.Verbose = Settings.Verbose;
                    Settings.Save();
                    Speech.Say(Settings.Verbose ? "Debug log on." : "Debug log off.");
                    return true;
                case Key.R when key.Ctrl && !key.Shift:
                    Speech.Say(_screen?.Name ?? "No screen.");
                    return true;
                case Key.I when key.Ctrl:
                    Speech.Say(InventoryText());
                    return true;
                case Key.H when key.Ctrl && !key.Shift:
                    Speech.Say(string.IsNullOrEmpty(Announcer.CurrentTip) ? "No tip." : "Tip: " + Announcer.CurrentTip);
                    return true;
                case Key.H when key.Ctrl && key.Shift:
                    if (!Announcer.CloseTip()) Speech.Say("No tip is showing.");
                    return true;
                case Key.Key1 when key.Ctrl:
                case Key.Key2 when key.Ctrl:
                case Key.Key3 when key.Ctrl:
                case Key.Key4 when key.Ctrl:
                case Key.Key5 when key.Ctrl:
                {
                    int slot = (int)(key.Key - Key.Key0);
                    if (slot > 1 && GameInfo.Solo)
                    {
                        Speech.Say("Your team is not with you now.");
                        return true;
                    }
                    var p = GameInfo.TeamMember(slot);
                    Speech.Say(p == null ? (slot == 5 ? "No escort." : "No one in that place yet.") : GameInfo.PersonProfile(p));
                    return true;
                }
            }
            return false;
        }

        private static string ReadAll()
        {
            Rebuild();
            if (_items.Count == 0) return _screen?.Name ?? "Nothing to read.";
            var sb = new StringBuilder();
            foreach (Item it in _items)
            {
                if (it.SkipInReadAll) continue;
                string s = it.Speak();
                if (string.IsNullOrWhiteSpace(s)) continue;
                if (sb.Length > 0) sb.Append(sb[sb.Length - 1] == '.' ? " " : ". ");
                sb.Append(s);
            }
            return sb.ToString();
        }

        private static string MissionText()
        {
            var glue = GameInfo.Glue;
            if (gih.Game.current == null || glue == null) return "No game in progress.";
            return TextUtil.ForSpeech(glue.MissionText());
        }

        private static string SynopsisText()
        {
            var glue = GameInfo.Glue;
            if (gih.Game.current == null || glue == null) return "No game in progress.";
            return TextUtil.ForSpeech(glue.SynopsisText());
        }

        private static string InventoryText()
        {
            var g = gih.Game.current;
            if (g == null) return "No game in progress.";
            string body = TextUtil.ForSpeech(g.InventoryText((gih.InventoryElement)2));
            string concerns = TextUtil.ForSpeech(g.InventoryText((gih.InventoryElement)4));
            string cards = TextUtil.ForSpeech(g.InventoryText((gih.InventoryElement)6));
            return TextUtil.Join(
                string.IsNullOrEmpty(body) ? "Inventory empty" : "Inventory: " + body,
                string.IsNullOrEmpty(concerns) ? "" : "Concerns: " + concerns,
                string.IsNullOrEmpty(cards) ? "" : "Story tiles: " + cards);
        }

        private static string KeysHelp()
        {
            var sb = new StringBuilder();
            if (_screen?.KeysHelp != null) sb.Append(_screen.KeysHelp).Append(' ');
            sb.Append("Up and Down move through everything on the screen; Page Up and Page Down jump between sections; Home and End go to the ends. ");
            sb.Append("Tab moves between controls. Enter or Space presses; Escape closes or goes back. ");
            sb.Append("D reads more about the item. Control+H repeats the last tip, Control+Shift+H closes it. ");
            sb.Append("F2 resources, F3 your team, Control+1 to 5 one person's profile, Control+I inventory, ");
            sb.Append("F4 the mission, Shift+F4 the story so far, F5 reads the whole screen, F6 lists the responses, ");
            sb.Append("F7 steps back through what was said, Shift+F7 forward. ");
            sb.Append("F9 turns automatic reading on or off, Shift+F9 tips, Control+R repeats the screen name.");
            return sb.ToString();
        }

        public static List<Item> CurrentItemsForAudit()
        {
            Rebuild();
            return new List<Item>(_items);
        }

        /// <summary>The items of the current screen as the player hears them, for the items test command.</summary>
        public static string DescribeItems()
        {
            Rebuild();
            var sb = new StringBuilder();
            sb.Append("# screen: ").Append(_screen?.GetType().Name).Append(" \"").Append(_screen?.Name).Append("\"\n");
            for (int i = 0; i < _items.Count; i++)
            {
                Item it = _items[i];
                sb.Append(i == _index ? "> " : "  ").Append(it.Kind).Append(" [").Append(it.Group ?? "").Append("] ")
                  .Append(it.Speak());
                if (it.Target != null) sb.Append("   {").Append(it.Target.GetPath()).Append('}');
                sb.Append('\n');
            }
            return sb.ToString();
        }
    }
}


