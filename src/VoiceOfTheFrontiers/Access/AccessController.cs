using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using VoiceOfTheFrontiers.Game;
using VoiceOfTheFrontiers.Input;

namespace VoiceOfTheFrontiers.Access
{
    /// <summary>
    /// The accessibility brain: tracks which screen and dialog are showing, keeps
    /// the ordered list of focusable items, moves a focus cursor with the
    /// keyboard, speaks what is focused, announces text that appears on its own
    /// (story lines, results, notifications), and activates a control by posting
    /// a click at its centre.
    /// </summary>
    internal sealed class AccessController
    {
        private readonly GameProcess _gp;
        private readonly Rtti _rtti;
        private readonly SceneReader _reader;
        private readonly GameWindow _window;
        private readonly Stopwatch _clock = Stopwatch.StartNew();

        private ScreenModel _model = new ScreenModel();
        private List<AccessItem> _items = new List<AccessItem>();
        private int _focus = -1;
        private string _focusKey;
        private string _focusKeyBeforeDialog;

        // Screen / dialog identity. A change is announced once the new content settles.
        private string _screenKey;
        private uint _rootAddr;
        private string _pendingKey;
        private long _pendingSince;
        private int _pendingCount = -1;
        private string _pendingTitle;

        private string _lastSpoken = "";
        private long _activatedAt = -10000;

        // Live text: text that appears or changes while a screen stays up.
        private readonly Dictionary<uint, string> _knownText = new Dictionary<uint, string>();   // each text node's last announced (or absorbed) words
        private readonly Dictionary<uint, (string text, long since)> _pendingText = new Dictionary<uint, (string, long)>();
        private const int SettleMs = 350;

        public ScreenModel Model => _model;

        private readonly ListScroller _scroller;
        private readonly MapNavigator _mapNav;

        public AccessController(GameProcess gp, Rtti rtti, SceneReader reader, GameWindow window)
        {
            _gp = gp; _rtti = rtti; _reader = reader; _window = window;
            _scroller = new ListScroller(reader, window);
            _mapNav = new MapNavigator(reader, window);
        }

        /// <summary>Re-read the scene now (after scrolling), keeping focus and not announcing what scrolled in.</summary>
        private void Refresh()
        {
            var scene = _reader.ReadScene();
            var model = ScreenModel.Build(scene, _rtti, _reader.DesignW, _reader.DesignH);
            Adopt(model, keepFocus: true);
            foreach (var t in _model.TextItems) _knownText[t.Node.Addr] = t.Label;
            // The game reuses a row's node for the row scrolling in: new words there are not a result.
            foreach (var c in _model.Items.Where(i => i.Kind == ItemKind.Cell && i.Node != null)) _rowText[c.Node.Addr] = c.Label;
        }

        private long Now => _clock.ElapsedMilliseconds;

        /// <summary>Which keys the mod claims from the game (only while the game is foreground).</summary>
        public bool ShouldCapture(KeyPress k)
        {
            if (k.Alt) return false;
            if (k.Ctrl) return (k.Vk == Vks.Home || k.Vk == Vks.End) && !_editing   // first / last of the whole tree
                               || k.Vk == Vks.Enter && _shipCombat && !k.Shift;    // end the turn
            // A letter moves to the next item starting with it; shift and a letter is the
            // game's own shortcut. Backspace goes back. Both belong to a text entry while
            // one is open (or about to open), and to the game while it waits for a key to bind.
            if (Vks.IsLetter(k.Vk) || k.Vk == Vks.Back)
                return !k.Shift && !_editing && !EditHeld && !_binding;
            switch (k.Vk)
            {
                case Vks.Tab:
                    return true;
                case Vks.F6:
                    return !k.Shift;
                case Vks.Multiply:
                    return _treeActive && !_editing;
                case Vks.Eight:
                    return k.Shift && _treeActive && !_editing;   // shift+8 is "*" on the main keys: open every group here
                case Vks.Enter:
                    return !_editing;   // Enter finishes the game's text entry; shift+Enter is a card's quick action
                case Vks.Up: case Vks.Down: case Vks.Left: case Vks.Right:
                case Vks.Home: case Vks.End: case Vks.PageUp: case Vks.PageDown:
                    return !k.Shift && !_editing;
                case Vks.F1: case Vks.F2: case Vks.F3: case Vks.F4: case Vks.F5: case Vks.F12:
                    return !k.Shift;
            }
            return false;
        }

        // ------------------------------------------------------------------ tick

        /// <summary>Called every loop with the freshly read scene (may be null while loading).</summary>
        public void Tick(UiNode scene)
        {
            var model = ScreenModel.Build(scene, _rtti, _reader.DesignW, _reader.DesignH);
            string key = model.Screen == null ? null : $"{model.Screen.Class}@{model.Screen.Addr:X8}";
            uint root = model.Root?.Addr ?? 0;
            string full = key + "/" + root.ToString("X8");
            _binding = model.TextItems.Any(t => (t.Label ?? "").IndexOf(BindPrompt, StringComparison.OrdinalIgnoreCase) >= 0);

            if (key == null) { _model = model; _items = model.Items; _treeActive = false; return; }

            bool changed = key != _screenKey || root != _rootAddr;
            if (changed)
            {
                // Let the new screen settle: it must have something to read, and
                // hold the same item count for one tick (or 600 ms) before it is
                // announced, so fades and build-up animations are not read half-made.
                // (The same heading too: a heading typing itself out was read as "Ship combat. Tur".)
                if (full != _pendingKey) { _pendingKey = full; _pendingSince = Now; _pendingCount = -1; _pendingTitle = null; }
                bool settled = model.Items.Count > 0 &&
                               (model.Items.Count == _pendingCount && model.Title == _pendingTitle || Now - _pendingSince >= 600);
                _pendingCount = model.Items.Count;
                _pendingTitle = model.Title;
                // A battle is read once it is laid out (seen live: crew combat opened with its
                // fighters not yet drawn, and focus went to the talents' Page Up).
                string cls = Rtti.Short(model.Screen.Class);
                if (settled && (cls == "STCombatCrew" || cls == "STCombatShip") && !model.IsModal && model.CombatStatus == null && Now - _pendingSince < 4000)
                    settled = false;
                // Back from a window opened over the screen: the screen's controls fade
                // back in, so wait (briefly) for the one that opened it, and return there.
                if (settled && key == _screenKey && !model.IsModal && !model.IsPanel && (_model.IsModal || _model.IsPanel)
                    && _focusKeyBeforeDialog != null && Now - _pendingSince < 1500 && !HasItem(model, _focusKeyBeforeDialog))
                    settled = false;
                if (!settled)
                {
                    // Keep navigating the old items meanwhile (if the old screen is gone they are simply stale).
                    return;
                }
                bool screenChanged = key != _screenKey;
                bool wasOverlay = _model.IsModal || _model.IsPanel;
                bool isOverlay = model.IsModal || model.IsPanel;
                bool overlayClosed = !screenChanged && !isOverlay && wasOverlay;
                if (!screenChanged && isOverlay && !wasOverlay) _focusKeyBeforeDialog = _focusKey;
                if (overlayClosed) _focusKey = _focusKeyBeforeDialog;
                if (screenChanged && _model.Screen != null && !_model.IsModal && !_model.IsPanel && _focusKey != null)
                    _screenFocus[Rtti.Short(_model.Screen.Class) ?? ""] = (LabelOfKey(_focusKey), Now);
                if (screenChanged) ResetTree();
                _screenKey = key;
                _rootAddr = root;
                _pendingKey = null;
                Adopt(model, keepFocus: overlayClosed);
                if (screenChanged && !isOverlay) RestoreScreenFocus();
                _shownBefore = new HashSet<uint>(_knownText.Keys);   // what was already on screen, for the dialog's announcement
                ResetLiveText();
                _lastTurn = _model.CombatTurn;
                _lastGridKind = _model.GridKind;
                _sayFocusAt = 0;
                if (screenChanged) AnnounceScreen();
                else if (model.IsModal) AnnounceDialog();
                else if (model.IsPanel) AnnouncePanel();
                else AnnounceReturn();
                UpdateEditing();
                return;
            }

            string subject = _model.TitleIsSubject ? _model.Title : null;
            Adopt(model, keepFocus: true);
            if (subject != null && _model.TitleIsSubject && _model.Title != subject && !_editing)
            {
                // Previous / Next on a detail screen: the whole page now shows someone
                // else. Say who; the page's lines are read by arrowing or F3, not as news.
                Log.Info("subject changed: " + _model.Title);
                Queue(_model.Title);
                _graceUntil = Now + GraceMs;
            }
            UpdateEditing();
            UpdateCombatFlow();
            UpdateLiveText();
            UpdateFighters();
            UpdateRowFeedback();
            CheckTravel();
            if (_sayFocusAt > 0 && Now >= _sayFocusAt)
            {
                _sayFocusAt = 0;
                Queue(FocusText(false));
            }
        }

        // ------------------------------------------------------------------ combat flow

        private int _lastTurn = -1;
        private string _lastGridKind;
        private long _sayFocusAt;
        // End Turn pressed, and the next turn starting: the game clears the weapons it
        // fired, which is not news ("3 no longer selected").
        private long _endTurnAt = -100000, _turnStartedAt = -100000;

        /// <summary>
        /// Ship combat: each new turn starts again on the first weapon in range (the
        /// screen's default item), said after the turn's news; the card row switching
        /// between weapons and talents (Choose Talent) moves to its first card.
        /// </summary>
        private void UpdateCombatFlow()
        {
            if (_model.CombatTurn > 0 && CombatLayout.IsShipCombat(_model))
            {
                if (_lastTurn > 0 && _model.CombatTurn > _lastTurn) _turnStartedAt = Now;
                if (_lastTurn > 0 && _model.CombatTurn > _lastTurn && !_editing)
                {
                    int d = DefaultFocus();
                    if (d >= 0)
                    {
                        SetFocus(d);
                        if (_treeActive) _lastDepth = _items[d].Depth;
                        _sayFocusAt = Now + SettleMs + 450;   // after the turn's results and readouts
                    }
                }
                _lastTurn = _model.CombatTurn;
            }
            string kind = _model.GridKind;
            if (kind != null && _lastGridKind != null && kind != _lastGridKind)
            {
                Log.Info($"card row now shows {kind}");
                // The whole row is new: not a result to read row by row, nor "the list now has".
                _rowText.Clear();
                _tableRows.Clear();
                // Only when the player's order switched it (Choose Talent, Fire Weapons). The game
                // also switches back to the weapons as a turn starts; the turn's start says that.
                if (Now - _activatedAt > 2500 || _activatedAt == _endTurnAt) { _lastGridKind = kind; return; }
                int i = _items.FindIndex(x => x.Kind == ItemKind.Cell && x.Enabled);
                if (i < 0) i = _items.FindIndex(x => x.Kind == ItemKind.Cell);
                if (i >= 0)
                {
                    SetFocus(i);
                    Say(kind + ". " + FocusText(false));
                }
            }
            if (kind != null) _lastGridKind = kind;
        }

        // Travel is a right-click on the map, which the game only honours with its
        // "Right Click Navigates" option on. If the ship has not moved and nothing
        // opened a few seconds after setting a course, say so rather than stay silent.
        private (long at, int col, int row)? _travel;

        private void CheckTravel()
        {
            if (_travel == null) return;
            var t = _travel.Value;
            if (!MapModel.IsMapScreen(_model) || _model.ShipTravelling || _model.Screen.ShipCol != t.col || _model.Screen.ShipRow != t.row) { _travel = null; return; }
            if (Now - t.at < 3000) return;
            _travel = null;
            Log.Warn("travel: the ship did not move after the right-click");
            Queue("The ship has not moved. If this keeps happening, turn on Right Click Navigates in the game's Options.");
        }

        // ------------------------------------------------------------------ text entry

        // The game's text entries (Star Atlas search, names) take ordinary key
        // presses. While one is active Enter belongs to it, and what is typed is
        // echoed here, because NVDA only echoes typing in programs its helper has
        // been loaded into, which this game usually is not.
        private volatile bool _editing;
        // Enter on a text field: the game opens it a moment later. Letters typed in that
        // moment are the field's, not first-letter navigation (Environment.TickCount, an
        // int so the input thread reads it whole).
        private volatile int _editHoldUntil;
        private bool EditHeld => unchecked(_editHoldUntil - Environment.TickCount) > 0;
        // The Key Binding screen waiting for the key to bind: letters and Backspace are the game's.
        private volatile bool _binding;
        private string _editText;
        private string _editName;
        private bool _echoTyping;
        private long _editClosedAt = -100000;

        private void UpdateEditing()
        {
            string text = _model.EditText;
            if (text != null && _editText == null)
            {
                _editName = _model.EditName ?? "Text entry";
                _echoTyping = !_gp.HasModule("nvdaHelperRemote.dll");
                Log.Info($"text entry '{_editName}' opened; echo typing {_echoTyping}");
                Queue(TextUtil.Join(_editName, "edit", text.Length == 0 ? "blank" : text, "Type, then press Enter"));
            }
            else if (text == null && _editText != null)
            {
                Log.Info($"text entry '{_editName}' closed with '{_editText}'");
                _editClosedAt = Now;
                _activatedAt = Now;   // what the entry changes (a list filtered by the search) is its result
                Say(TextUtil.Join(_editName, _editText.Length == 0 ? "blank" : _editText, "done"));
            }
            else if (text != null && text != _editText)
            {
                if (text.StartsWith(_editText, StringComparison.Ordinal))
                {
                    if (_echoTyping) Say(CharsForSpeech(text.Substring(_editText.Length)));
                }
                else if (_editText.StartsWith(text, StringComparison.Ordinal))
                    Say(CharsForSpeech(_editText.Substring(text.Length)));   // deleted
                else Say(text.Length == 0 ? "blank" : text);
            }
            _editText = text;
            _editing = text != null;
        }

        /// <summary>Typed characters as speech: a lone space or symbol is named.</summary>
        private static string CharsForSpeech(string s)
        {
            if (s.Length != 1) return s;
            switch (s[0])
            {
                case ' ': return "space";
                case '.': return "dot";
                case ',': return "comma";
                case '\'': return "apostrophe";
                case '-': return "dash";
                default: return s;
            }
        }

        // A list row that changes its words right after the player activated
        // something ("Sabotage Enemy Ship" becoming "Ship Sabotaged! ...") is that
        // action's result, even though list rows are otherwise not live text.
        private readonly Dictionary<uint, string> _rowText = new Dictionary<uint, string>();
        private const int FeedbackMs = 4000;
        private readonly Dictionary<uint, int> _tableRows = new Dictionary<uint, int>();

        private void UpdateRowFeedback()
        {
            bool recent = Now - _activatedAt < FeedbackMs;
            var results = new List<AccessItem>();
            var before = new Dictionary<AccessItem, string>();
            // What the rows said before: a row now showing another row's old words only moved
            // (verified: choosing a boarding aftermath turns that row into "Ship Sabotaged!"
            // and shifts "Panic Enemy Crew" up a row; only the first is the result).
            var prevRows = new HashSet<string>(_items.Where(i => i.Kind == ItemKind.Cell && i.Node != null && _rowText.ContainsKey(i.Node.Addr))
                                                      .Select(i => _rowText[i.Node.Addr]));
            foreach (var it in _items)
            {
                if (it.Node == null) continue;
                uint key;
                if (it.Kind == ItemKind.Cell) key = it.Node.Addr;
                else if (it.Kind == ItemKind.Edit)
                {
                    // A text field emptied by its clear button. The game redraws the
                    // plate as a new node once a search is set, so it is keyed by its name.
                    if (_editing || Now - _editClosedAt < 1500 || Now < _graceUntil) { _rowText.Remove(EditKey(it)); continue; }
                    key = EditKey(it);
                }
                else continue;
                if (_rowText.TryGetValue(key, out string was) && was != it.Label && recent && !IsSameFixture(it))
                {
                    results.Add(it);
                    before[it] = was;
                }
                _rowText[key] = it.Label;
            }
            if (_shipCombat && (Now - _endTurnAt < 2500 || Now - _turnStartedAt < 2500) && results.RemoveAll(r => r.Kind == ItemKind.Cell) > 0)
                Log.Info("turn over: the cards' changes not read");
            // Crew combat: the talent row is refilled with the next fighter's talents
            // after every action; that is not a result. (A chosen talent is confirmed by
            // "Choose a target", and hits and the next turn are announced on their own.)
            bool crew = CombatLayout.IsCrewCombat(_model);
            if (crew && results.RemoveAll(r => r.Kind == ItemKind.Cell) > 0)
                Log.Info("crew combat: talent row refilled; not read");
            if (results.Count > 1 && results.RemoveAll(r => r.Kind == ItemKind.Cell && prevRows.Contains(r.Label)) > 0)
                Log.Info("rows moved up or down; not read");
            // Several rows gaining (or losing) the same word at once is one result, not
            // the list refilling: Fire Weapons selecting four weapons is "4 selected".
            var changedCells = results.Where(r => r.Kind == ItemKind.Cell).ToList();
            if (changedCells.Count > 2 && changedCells.All(r => r.Table != null && _tableRows.TryGetValue(r.Table.Addr, out int n) && n == r.Table.CellCount))
            {
                var gained = changedCells.Select(r => Words(r.Label).Except(Words(before[r])).ToList()).ToList();
                var lost = changedCells.Select(r => Words(before[r]).Except(Words(r.Label)).ToList()).ToList();
                string word = null;
                if (gained.All(g => g.Count == 1 && g[0] == gained[0][0]) && lost.All(l => l.Count == 0)) word = gained[0][0];
                else if (lost.All(l => l.Count == 1 && l[0] == lost[0][0]) && gained.All(g => g.Count == 0)) word = "no longer " + lost[0][0];
                if (word != null)
                {
                    Log.Info($"rows changed together: {changedCells.Count} {word}");
                    Queue($"{changedCells.Count} {word}");
                    results.RemoveAll(r => changedCells.Contains(r));
                }
                else if (_shipCombat)
                {
                    // A move changed which weapons are in range: the range itself is announced;
                    // the cards say theirs when visited.
                    Log.Info($"{changedCells.Count} cards changed; not read");
                    results.RemoveAll(r => changedCells.Contains(r));
                }
            }
            // One or two rows changing is the action's result. The list growing or
            // shrinking, or more rows changing, is the list refilling (a search, a
            // filter): say how many rows it now has instead.
            var refilled = new HashSet<UiNode>();
            foreach (var table in _items.Where(i => i.Kind == ItemKind.Cell && i.Table != null).Select(i => i.Table).Distinct())
            {
                if (_tableRows.TryGetValue(table.Addr, out int rows) && rows != table.CellCount && recent) refilled.Add(table);
                _tableRows[table.Addr] = table.CellCount;
            }
            if (results.Count(r => r.Kind == ItemKind.Cell) > 2)
                foreach (var r in results.Where(r => r.Kind == ItemKind.Cell && r.Table != null)) refilled.Add(r.Table);
            foreach (var table in refilled)
            {
                Log.Info($"list refilled ({table.CellCount} rows), rows not read");
                results.RemoveAll(r => r.Table == table);
                if (table.CellCount < 0 || crew) continue;
                // After a search the rows are its results; otherwise the list just grew or shrank (a sale).
                bool searched = Now - _editClosedAt < FeedbackMs;
                Queue(searched ? (table.CellCount == 1 ? "1 result" : $"{table.CellCount} results")
                               : (table.CellCount == 1 ? "List now has 1 item" : $"List now has {table.CellCount} items"));
            }
            foreach (var it in results)
            {
                string said = WhatChanged(before[it], it.Label);
                Log.Info("row result: " + said);
                Queue(said);
            }
            // A task card's status or a row's star changing just after an action is its
            // result: "All crew wages paid", "blue star". (Keyed by name: the game
            // rebuilds the task bar.)
            foreach (var it in _items.Where(i => i.Quick != null))
            {
                string key = it.Label ?? "";
                string now = it.Status ?? "";
                if (_statusText.TryGetValue(key, out string was) && was != now && recent)
                {
                    string say = now.Length > 0 ? now : it.QuickIsStar ? "not starred" : null;
                    Log.Info("status result: " + key + ": " + say);
                    Queue(say);
                }
                _statusText[key] = now;
            }
        }

        private readonly Dictionary<string, string> _statusText = new Dictionary<string, string>();

        /// <summary>
        /// A row that only gained or lost a word or two says its name and those:
        /// "torpedoes, selected", "torpedoes, no longer selected". Otherwise its new words.
        /// </summary>
        private static string WhatChanged(string was, string now)
        {
            var a = Words(was); var b = Words(now);
            if (a.Count == 0 || b.Count == 0 || a[0] != b[0]) return now;
            var gained = b.Except(a).ToList(); var lost = a.Except(b).ToList();
            if (gained.Count + lost.Count == 0 || gained.Count + lost.Count > 2) return now;
            return string.Join(", ", new[] { b[0] }.Concat(gained).Concat(lost.Select(l => "no longer " + l)));
        }

        /// <summary>The comma- and sentence-separated parts of a row's words ("torpedoes", "selected", ...).</summary>
        private static List<string> Words(string label) =>
            (label ?? "").Split(new[] { ", ", ". " }, StringSplitOptions.RemoveEmptyEntries).Select(w => w.Trim().TrimEnd('.')).Where(w => w.Length > 0).ToList();

        // Crew combat: a fighter's health or morale changing is the result of an
        // action (a hit, a heal, a rout) and is announced as it happens.
        private readonly Dictionary<string, FighterState> _fighters = new Dictionary<string, FighterState>();

        private static uint EditKey(AccessItem it)
        {
            string label = it.Label ?? "";
            int colon = label.IndexOf(':');
            return 0xE0000000u | ((uint)(colon > 0 ? label.Substring(0, colon) : label).GetHashCode() & 0x0FFFFFFFu);
        }

        // Fighters already said to be down (a fighter at 0 HP, then gone from the field, is said once).
        private readonly HashSet<string> _down = new HashSet<string>();

        /// <summary>
        /// "Enemy Ken-Ji Neahtim: HP 11 (-24), morale 65 (-8)"; our own crew by name
        /// alone. A fighter reaching 0 HP or leaving the field "is down", once.
        /// </summary>
        private void UpdateFighters()
        {
            var now = _model.Items.Where(i => i.Fighter != null).Select(i => i.Fighter).ToList();
            if (now.Count == 0) { _fighters.Clear(); _down.Clear(); return; }
            string Key(FighterState f) => (f.Ours ? "o:" : "e:") + f.Name;
            string Who(FighterState f) => f.Ours ? f.Name : "Enemy " + f.Name;
            string Delta(int d) => " (" + (d > 0 ? "+" : "") + d + ")";
            foreach (var f in now)
            {
                string key = Key(f);
                if (_fighters.TryGetValue(key, out var was))
                {
                    if (f.Health == 0 && was.Health != 0)
                    {
                        if (_down.Add(key)) Queue(Who(f) + " is down");
                    }
                    else if (f.Health != 0)
                    {
                        var parts = new List<string>();
                        if (f.Health >= 0 && was.Health >= 0 && f.Health != was.Health) parts.Add($"HP {f.Health}" + Delta(f.Health - was.Health));
                        if (f.Morale >= 0 && was.Morale >= 0 && f.Morale != was.Morale) parts.Add($"morale {f.Morale}" + Delta(f.Morale - was.Morale));
                        if (parts.Count > 0) Queue(Who(f) + ": " + string.Join(", ", parts));
                    }
                }
                _fighters[key] = f;
            }
            foreach (var gone in _fighters.Keys.Where(k => !now.Any(f => Key(f) == k)).ToList())
            {
                var f = _fighters[gone];
                if (_down.Add(gone)) Queue(Who(f) + " is down");
                _fighters.Remove(gone);
            }
        }

        /// <summary>Take the new snapshot's items, keeping the focus on the same item where it still exists.</summary>
        private void Adopt(ScreenModel model, bool keepFocus)
        {
            var was = _focus >= 0 && _items != null && _focus < _items.Count ? _items[_focus] : null;
            _model = model;
            _items = Settings.TreeView ? model.TreeItems : model.Items;
            _treeActive = Settings.TreeView && !model.TreeIsFlat;
            _shipCombat = CombatLayout.IsShipCombat(model);
            if (model.Screen != null && Rtti.Short(model.Screen.Class) != "STCombatCrew") _crewActor = null;
            if (keepFocus && _focusKey != null)
            {
                int i = _items.FindIndex(x => x.Key == _focusKey);
                if (i < 0 && _focus >= 0)
                {
                    // Same label on a rebuilt node (the game rebuilds the task bar, and reuses
                    // node addresses for other things), or same node with new text (a counter).
                    int bar = _focusKey.IndexOf('|');
                    string addr = bar > 0 ? _focusKey.Substring(0, bar) : "";
                    string label = bar >= 0 ? _focusKey.Substring(bar + 1) : _focusKey;
                    var same = Enumerable.Range(0, _items.Count).Where(j => _items[j].Label == label).ToList();
                    if (same.Count == 1) i = same[0];
                    if (i < 0 && addr.Length > 0) i = _items.FindIndex(x => x.Node != null && x.Node.Addr.ToString("X8") == addr);
                    if (i < 0 && same.Count > 0) i = same[0];
                    if (i < 0 && was?.Node != null && was.Actionable)
                    {
                        // The button was replaced by the next step, drawn where it stood (verified:
                        // Hyperwarp Jump becomes Continue, a patrol's Draw Card becomes Start Fight).
                        var old = was.Node;
                        i = Enumerable.Range(0, _items.Count)
                                      .Where(j => _items[j].Actionable && _items[j].Enabled && _items[j].Node != null
                                                  && Math.Abs(_items[j].Node.WorldX - old.WorldX) + Math.Abs(_items[j].Node.WorldY - old.WorldY) < 40)
                                      .DefaultIfEmpty(-1).First();
                        if (i >= 0)
                        {
                            Log.Info($"focus: '{was.Label}' gone; '{_items[i].Label}' took its place");
                            _sayFocusAt = Now + SettleMs + 250;   // after what the action reported
                        }
                    }
                    if (i < 0) i = Math.Min(_focus, _items.Count - 1);
                }
                _focus = i;
            }
            else
            {
                _focus = DefaultFocus();
            }
            if (_treeActive)
            {
                // Groups open the first time they are seen if they ask to (the map's places);
                // after that they stay as the player left them. The focused item is always shown.
                foreach (var g in _items)
                    if (g.GroupKey != null && _decided.Add(g.GroupKey) && g.StartOpen) _open.Add(g.GroupKey);
                EnsureVisible(_focus);
                if (!keepFocus) _lastDepth = _focus >= 0 && _focus < _items.Count ? _items[_focus].Depth : -1;
            }
            _focusKey = _focus >= 0 && _focus < _items.Count ? _items[_focus].Key : null;
            RememberRows();
        }

        // Coming back to a screen (crew member → crew manifest) returns to the item
        // you left from, when it is still there with the same words.
        private readonly Dictionary<string, (string label, long at)> _screenFocus = new Dictionary<string, (string, long)>();

        private static string LabelOfKey(string key) { int bar = key.IndexOf('|'); return bar >= 0 ? key.Substring(bar + 1) : key; }

        /// <summary>Does the model show the item a focus key names (the same node, or the same words)?</summary>
        private static bool HasItem(ScreenModel model, string key)
        {
            int bar = key.IndexOf('|');
            string addr = bar > 0 ? key.Substring(0, bar) : "";
            string label = LabelOfKey(key);
            return model.Items.Any(x => x.Key == key || x.Label == label || addr.Length > 0 && x.Node != null && x.Node.Addr.ToString("X8") == addr);
        }

        private void RestoreScreenFocus()
        {
            if (_model.Screen == null || MapModel.IsMapScreen(_model)) return;
            if (!_screenFocus.TryGetValue(Rtti.Short(_model.Screen.Class) ?? "", out var saved) || Now - saved.at > 10 * 60 * 1000) return;
            int i = _items.FindIndex(x => x.Label == saved.label);
            if (i < 0) return;
            _focus = i;
            _focusKey = _items[i].Key;
            EnsureVisible(i);
            _lastDepth = _items[i].Depth;
        }

        private volatile bool _shipCombat;

        private int DefaultFocus()
        {
            if (_items.Count == 0) return -1;
            if (_model.DefaultItem != null && _items.Contains(_model.DefaultItem)) return _items.IndexOf(_model.DefaultItem);
            int i = _items.FindIndex(x => x.Kind == ItemKind.Continue);
            if (i >= 0) return i;
            // On the quadrant map, start at "Ship at ..." (the first line of the map list).
            if (MapModel.IsMapScreen(_model))
            {
                i = _items.FindIndex(x => x.Region == 5000 && x.Kind != ItemKind.Group);
                if (i >= 0) return i;
            }
            i = _items.FindIndex(x => x.Kind == ItemKind.Cell && x.Enabled);
            if (i >= 0) return i;
            // A menu that offers "Continue" starts there (the in-game menu).
            i = _items.FindIndex(x => x.Actionable && x.Enabled && (x.Label == "Continue" || x.Label == "Resume"));
            if (i >= 0) return i;
            i = _items.FindIndex(x => x.Actionable && x.Enabled && x.Kind != ItemKind.Continue && !x.InHud && !Drastic(x) && !Minor(x));
            if (i >= 0) return i;
            i = _items.FindIndex(x => x.Actionable && x.Enabled && x.Kind != ItemKind.Continue && !x.InHud && !Drastic(x));
            if (i >= 0) return i;
            i = _items.FindIndex(x => x.Actionable && x.Enabled && x.Kind != ItemKind.Continue);
            return i >= 0 ? i : 0;
        }

        private static readonly string[] DrasticWords = { "Surrender", "Quit", "Delete", "Dismiss", "Abandon", "Jettison", "Sell All", "Retire" };

        /// <summary>Paging and bookmark buttons: a poor first stop on a screen that has anything else.</summary>
        private static bool Minor(AccessItem x) =>
            x.Label == "Previous" || x.Label == "Next" || (x.Label ?? "").StartsWith("Star,", StringComparison.Ordinal);

        /// <summary>Buttons that should never be where focus lands by itself.</summary>
        private static bool Drastic(AccessItem x) =>
            x.Label != null && DrasticWords.Any(w => x.Label.StartsWith(w, StringComparison.OrdinalIgnoreCase));

        // ------------------------------------------------------------------ announcements

        private void AnnounceScreen()
        {
            string name = ScreenNames.For(_model);
            var parts = new List<string> { name };
            if (_model.Title != null && !string.Equals(_model.Title, name, StringComparison.OrdinalIgnoreCase)) parts.Add(_model.Title);
            if (_model.CombatSummary != null) parts.Add(_model.CombatSummary);
            if (_model.IsModal) parts.Add(DialogText());
            else if (_model.Screen != null && _rtti.IsA(_model.Screen.Class, "STLayerCommandList"))
            {
                // A command screen (a battle's outcome, the hail before a fight, a mission
                // step) is a story and a list of orders; the story says what the orders are
                // for (verified: a boarding victory's "We may choose up to 2 boarding
                // aftermath effects"), so it is read on arrival.
                var screen = _model.Screen;
                var story = _model.TextItems.Where(t => !t.InHud && t.Node.Ancestor(a => a.Addr == screen.Addr) != null
                                                        && !string.Equals(t.Label, _model.Title, StringComparison.OrdinalIgnoreCase)
                                                        && !IsClickHint(t.Label) && !VersionLine.IsMatch(t.Label ?? "")
                                                        && (t.Label ?? "").Count(char.IsLetter) >= 3)   // not the corner's "$10.0k", "0/25"
                                            .Select(t => t.Label).Take(8);
                parts.Add(TextUtil.Join(story));
            }
            Say(TextUtil.Join(parts));
            if (_focus >= 0) Queue(FocusText(false));
        }

        private void AnnounceDialog()
        {
            string name = ScreenNames.ForDialog(_model);
            string text = DialogText();
            if (name != null && (string.Equals(_model.Title, name, StringComparison.OrdinalIgnoreCase)
                                 || (text ?? "").StartsWith(name, StringComparison.OrdinalIgnoreCase))) name = null;
            Say(TextUtil.Join(name, text));
            if (_focus >= 0) Queue(FocusText(false));
        }

        private void AnnounceReturn()
        {
            Say(TextUtil.Join(ScreenNames.For(_model), _model.Title, _model.CombatStatus));
            if (_focus >= 0) Queue(FocusText(false));
        }

        private void AnnouncePanel()
        {
            Say(_model.Title ?? ScreenNames.ForPanel(_model.Panel));
            if (_focus >= 0) Queue(FocusText(false));
        }

        private HashSet<uint> _shownBefore;

        /// <summary>
        /// The text of a dialog: its standalone lines, not its buttons, and not the
        /// lines that were on screen before it opened (a dialog raised over the HUD
        /// starts with what it adds, the alert list, not the captain's name again).
        /// </summary>
        private string DialogText()
        {
            var all = _model.TextItems.Where(t => (t.Scroller == null || t.Scroller.Kind == NodeKind.Scroll)
                                                  && !IsClickHint(t.Label) && !(_model.Cinema != null && IsNoise(t.Label))
                                                  && !VersionLine.IsMatch(t.Label)).ToList();
            var added = _shownBefore == null ? all : all.Where(t => !_shownBefore.Contains(t.Node.Addr)).ToList();
            var lines = (added.Count > 0 ? added : all).Select(t => t.Label).Take(12).ToList();
            string speaker = _model.CurrentSpeaker();
            _lastSpeaker = speaker;
            if (speaker != null && lines.Count > 0) lines[lines.Count - 1] = speaker + ": " + lines[lines.Count - 1];
            return TextUtil.Join(lines);
        }

        private string _lastSpeaker;

        // The build number in a menu's corner ("v3.4.59") is still listed, just not read out first.
        private static readonly System.Text.RegularExpressions.Regex VersionLine =
            new System.Text.RegularExpressions.Regex(@"^v\d+(\.\d+)+$");

        /// <summary>"&lt;Click to advance&gt;" / "&lt; CHOOSE &gt;" are instructions for the mouse; Enter does it here.</summary>
        private static bool IsClickHint(string s) =>
            s != null && s.StartsWith("<", StringComparison.Ordinal) && s.EndsWith(">", StringComparison.Ordinal)
            && (s.IndexOf("click", StringComparison.OrdinalIgnoreCase) >= 0 || s.IndexOf("choose", StringComparison.OrdinalIgnoreCase) >= 0)
            && s.Length < 40;

        // ------------------------------------------------------------------ live text

        // Text that fades in during the first moments of a new screen belongs to the
        // screen, not to events: it is absorbed silently.
        private long _graceUntil;
        private const int GraceMs = 1200;

        private void ResetLiveText()
        {
            _graceUntil = Now + GraceMs;
            _rowText.Clear();
            _statusText.Clear();
            _tableRows.Clear();
            _fixtures.Clear();
            _firstSeen.Clear();
            _knownText.Clear();
            _pendingText.Clear();
            _changes.Clear();
            foreach (var t in _model.TextItems) _knownText[t.Node.Addr] = t.Label;
        }

        private static string LiveKey(AccessItem t) => t.Node.Addr.ToString("X8") + "|" + t.Label;

        private void UpdateLiveText()
        {
            TrackFixtures();
            if (Now < _graceUntil)
            {
                foreach (var t in _model.TextItems) _knownText[t.Node.Addr] = t.Label;
                return;
            }
            var present = new HashSet<uint>();
            var ready = new List<AccessItem>();
            // Lines appearing in bulk (the HUD fading in after a load, a panel filling
            // in) are the screen being built, not events; a status line appearing
            // for the first time is part of the screen too. Only their later changes are news.
            // (The event log and officers' remarks are always news, however many at once.)
            // Only lines at new places: a screen that rebuilds its readouts every turn (ship
            // combat) puts fresh nodes where old ones stood, and a changed value there is news.
            var fresh = _model.TextItems.Where(t => !_knownText.ContainsKey(t.Node.Addr) && !_pendingText.ContainsKey(t.Node.Addr)
                                                    && !_fixtures.ContainsKey(Spot(t.Node))
                                                    && !InLayer(t.Node, "STHudEventList", "STBarkBox")).ToList();
            bool bulk = fresh.Count >= 5;
            if (bulk) Log.Debug($"{fresh.Count} lines appeared at once; absorbed");
            foreach (var t in fresh)
                if (bulk || InLayer(t.Node, "STRegionMapHud", "STRegionMapHudEverywhere")) _knownText[t.Node.Addr] = t.Label;
            foreach (var t in _model.TextItems)
            {
                if (t.Scroller != null && t.Scroller.Kind == NodeKind.Table) continue;   // list rows scrolling in
                if (_model.InEditField(t.Node)) { _knownText[t.Node.Addr] = t.Label; continue; }   // echoed as typed
                present.Add(t.Node.Addr);
                if (_knownText.TryGetValue(t.Node.Addr, out string known) && known == t.Label) continue;
                if (_pendingText.TryGetValue(t.Node.Addr, out var p) && p.text == t.Label)
                {
                    if (Now - p.since >= SettleMs) { ready.Add(t); _knownText[t.Node.Addr] = t.Label; _pendingText.Remove(t.Node.Addr); }
                }
                else _pendingText[t.Node.Addr] = (t.Label, Now);
            }
            foreach (uint gone in _pendingText.Keys.Where(a => !present.Contains(a)).ToList()) _pendingText.Remove(gone);

            // Ship combat: readouts that changed are said per ship, with by how much:
            // "Our ship: hull 1930 of 1950 (-20), armor 19% (-3). Enemy: hull 1380 of 1500 (-36)."
            var bySide = new Dictionary<string, List<string>>();
            // Crew combat: a fighter's name and "Acting on Initiative 18" appearing is whose turn it is.
            bool turnTaken = false;
            foreach (var t in ready)
            {
                if (t.Side != null && t.Stat != null)
                {
                    if (IsSameFixture(t)) continue;
                    if (!bySide.TryGetValue(t.Side, out var list)) bySide[t.Side] = list = new List<string>();
                    list.Add(StatChange(t));
                    continue;
                }
                if (_model.CombatActor != null && (CombatLayout.ActingLine.IsMatch(t.Label ?? "")
                                                   || string.Equals(t.Label, _model.CombatActor, StringComparison.OrdinalIgnoreCase)))
                {
                    turnTaken = true;
                    continue;
                }
                if (IsNoise(t.Label) || IsClickHint(t.Label)) continue;
                // Ship combat's dice ("23 vs 24: torpedoes") before each "Miss!" or hit: the result is what counts.
                if (_shipCombat && RollLine.IsMatch(t.Label ?? "")) { Log.Debug("roll (not spoken): " + t.Label); continue; }
                if (IsSameFixture(t)) { Log.Debug("fixture unchanged (not spoken): " + t.Label); continue; }
                if (RecentlySaid(t.Label)) continue;
                if (IsTicker(t.Node.Addr)) { Log.Debug("ticker (not spoken): " + t.Label); continue; }
                string line = t.Label;
                // "Firing Hellfire Torpedo!!" is drawn over the ship that fires (verified live):
                // ours on the left, the enemy's on the right.
                System.Text.RegularExpressions.Match fx;
                if (_shipCombat && _model.Screen != null && (fx = FiringLine.Match(line)).Success)
                    line = (t.Node.WorldX < _model.Screen.WorldX ? "We fire " : "Enemy fires ") + fx.Groups[1].Value;
                // Crew combat: a blow's word ("Miss") floats over the fighter it fell on
                // (verified: "Miss" drawn just under our slot 1's portrait). Say whose.
                if (CombatLayout.IsCrewCombat(_model) && line.Length <= 24)
                {
                    var over = _model.Items.Where(i => i.Fighter != null && i.Node != null
                                                       && Math.Abs(i.Node.WorldX - t.Node.WorldX) < 90 && Math.Abs(i.Node.WorldY - t.Node.WorldY) < 250)
                                           .OrderBy(i => Math.Abs(i.Node.WorldX - t.Node.WorldX)).FirstOrDefault();
                    if (over != null && line.IndexOf(over.Fighter.Name, StringComparison.OrdinalIgnoreCase) < 0)
                        line += ", " + (over.Fighter.Ours ? over.Fighter.Name : "enemy " + over.Fighter.Name);
                }
                if (_model.Cinema != null)
                {
                    // Story dialogue: say who is talking when the speaker changes.
                    string speaker = _model.CurrentSpeaker();
                    if (speaker != null && speaker != _lastSpeaker) line = speaker + ": " + line;
                    if (speaker != null) _lastSpeaker = speaker;
                }
                Log.Info("live: " + line + (_shipCombat || CombatLayout.IsCrewCombat(_model) ? $" @({t.Node.WorldX:0},{t.Node.WorldY:0})" : ""));
                Queue(line);
            }
            foreach (string side in new[] { CombatLayout.Ours, CombatLayout.Enemy })
            {
                if (!bySide.TryGetValue(side, out var list)) continue;
                string line = (side == CombatLayout.Ours ? "Our ship: " : "Enemy: ") + string.Join(", ", list);
                Log.Info("live: " + line);
                Queue(line);
            }
            if (turnTaken) AnnounceActor();
            // Readouts seen for the first time are where changes are counted from.
            foreach (var t in _model.TextItems)
                if (t.Side != null && t.Stat != null && !float.IsNaN(t.StatValue) && !_statSaid.ContainsKey(t.Side + "|" + t.Stat))
                    _statSaid[t.Side + "|" + t.Stat] = t.StatValue;
        }

        private static readonly System.Text.RegularExpressions.Regex FiringLine =
            new System.Text.RegularExpressions.Regex(@"^Firing (.+?)!*$");
        private static readonly System.Text.RegularExpressions.Regex RollLine =
            new System.Text.RegularExpressions.Regex(@"^\d+ vs \d+: \S");

        // The value each ship readout had when last said (or first seen).
        private readonly Dictionary<string, float> _statSaid = new Dictionary<string, float>();

        /// <summary>"hull 1930 of 1950 (-20)": the readout and its change since it was last said.</summary>
        private string StatChange(AccessItem t)
        {
            string s = t.StatText ?? t.Label;
            if (float.IsNaN(t.StatValue)) return s;
            string key = t.Side + "|" + t.Stat;
            if (_statSaid.TryGetValue(key, out float was) && Math.Abs(was - t.StatValue) > 0.001f)
            {
                float d = t.StatValue - was;
                s += " (" + (d > 0 ? "+" : "") + AccessItem.FormatNumber(d) + ")";
            }
            _statSaid[key] = t.StatValue;
            return s;
        }

        /// <summary>
        /// Crew combat: whose turn it is now. On ours, focus goes to that fighter's
        /// talents (the talent, then its target, is the turn).
        /// </summary>
        private void AnnounceActor()
        {
            string who = _model.CombatActor;
            if (who == null) return;
            // The name line is shown only briefly; F5 still says whose turn it is.
            _crewActor = (_model.CombatActorOurs ? "Your turn: " : "Enemy turn: ") + who;
            if (!_model.CombatActorOurs)
            {
                Log.Info("live: enemy turn: " + who);
                Queue("Enemy turn: " + who);
                return;
            }
            Log.Info("live: your turn: " + who);
            Queue("Your turn: " + who);
            int i = _items.FindIndex(x => x.Kind == ItemKind.Cell && x.Enabled);
            if (i < 0) return;
            SetFocus(i);
            if (_treeActive) _lastDepth = _items[i].Depth;
            Queue(FocusText(false));
        }

        private string _crewActor;

        private static bool InLayer(UiNode n, params string[] classes) =>
            n.Ancestor(a => a.Class != null && classes.Contains(Rtti.Short(a.Class))) != null;

        // Fixtures: lines that sit in one place for a while (a stats panel). Some
        // screens rebuild them wholesale (ship combat after every turn); a fixture
        // that comes back with the same words in the same place is not news, but a
        // changed value there is ("1975/2000 Hull").
        // Keyed by node and words: a changed value starts its own clock, so it is
        // compared with what stood there before rather than taken as the fixture.
        private readonly Dictionary<string, long> _firstSeen = new Dictionary<string, long>();
        private readonly Dictionary<(int, int), string> _fixtures = new Dictionary<(int, int), string>();
        private const int FixtureMs = 2500;

        private static (int, int) Spot(UiNode n) => ((int)Math.Round(n.Left / 8f), (int)Math.Round(n.WorldY / 8f));

        private void TrackFixtures()
        {
            var seen = new HashSet<string>();
            foreach (var t in _model.TextItems)
            {
                string key = LiveKey(t);
                seen.Add(key);
                if (!_firstSeen.TryGetValue(key, out long since)) _firstSeen[key] = since = Now;
                if (Now - since >= FixtureMs || Now < _graceUntil) _fixtures[Spot(t.Node)] = t.Label;
            }
            foreach (string gone in _firstSeen.Keys.Where(a => !seen.Contains(a)).ToList()) _firstSeen.Remove(gone);
        }

        private bool IsSameFixture(AccessItem t) =>
            _fixtures.TryGetValue(Spot(t.Node), out string was) && was == t.Label;

        // The same words shown twice at once (a turn banner and a typewriter title) are said once.
        private readonly Dictionary<string, long> _recent = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase);

        private bool RecentlySaid(string line)
        {
            foreach (var k in _recent.Where(kv => Now - kv.Value > 3000).Select(kv => kv.Key).ToList()) _recent.Remove(k);
            if (_recent.ContainsKey(line)) return true;
            _recent[line] = Now;
            return false;
        }

        // A line that keeps changing (the fuel / range readout while travelling) is a
        // ticker: the first changes are spoken, then it goes quiet until it settles.
        private readonly Dictionary<uint, List<long>> _changes = new Dictionary<uint, List<long>>();

        private bool IsTicker(uint addr)
        {
            if (!_changes.TryGetValue(addr, out var list)) _changes[addr] = list = new List<long>();
            list.RemoveAll(t => Now - t > 15000);
            list.Add(Now);
            return list.Count > 2;
        }

        /// <summary>Numbers and percentages (progress counters, clocks) are not worth interrupting for.</summary>
        private static bool IsNoise(string s)
        {
            if (string.IsNullOrWhiteSpace(s)) return true;
            foreach (char c in s)
                if (char.IsLetter(c)) return false;
            return true;
        }

        // ------------------------------------------------------------------ keys

        public void HandleKey(KeyPress k)
        {
            if (k.Vk == Vks.Enter && k.Ctrl) { EndTurn(); return; }
            if ((Vks.IsLetter(k.Vk) || k.Vk == Vks.Back) && k.NoMods)
            {
                // Claimed just before a text entry opened (it is shown a tick later): the field's after all.
                if (_editing) { _window.PressKey(k.Vk); return; }
                if (k.Vk == Vks.Back) GoBack(); else JumpToLetter((char)k.Vk);
                return;
            }
            if (_focus >= 0 && _focus < _items.Count && _items[_focus].Kind == ItemKind.Slider && AdjustSlider(_items[_focus], k.Vk))
                return;
            if (k.Vk == Vks.F6) { ToggleTree(); return; }
            if (_treeActive && HandleTreeKey(k)) return;
            switch (k.Vk)
            {
                case Vks.Down: MoveVertical(+1); break;
                case Vks.Up: MoveVertical(-1); break;
                case Vks.Right: Move(+1); break;
                case Vks.Left: Move(-1); break;
                case Vks.Home: MoveTo(0); break;
                case Vks.End: MoveTo(_items.Count - 1); break;
                case Vks.Tab: MoveRegion(k.Shift ? -1 : +1); break;
                case Vks.PageDown: Page(+1); break;
                case Vks.PageUp: Page(-1); break;
                case Vks.Enter: if (k.Shift) ActivateQuick(); else Activate(); break;
                case Vks.F1: Help(); break;
                case Vks.F2: Speech.Say(_editing ? TextUtil.Join(_editName, "edit", string.IsNullOrEmpty(_editText) ? "blank" : _editText) : _lastSpoken); break;
                case Vks.F3: ReadScreen(); break;
                case Vks.F4: Describe(); break;
                case Vks.F5: WhereAmI(); break;
                case Vks.F12: Settings.Verbose = !Settings.Verbose; Say("Verbose logging " + (Settings.Verbose ? "on" : "off")); break;
            }
        }

        // ------------------------------------------------------------------ tree view

        // Busy screens are read as a tree (ScreenTree): groups open and close, and
        // only what is open is walked. Groups remember being open until the screen
        // changes; going back into a group returns to the item last left there.
        private volatile bool _treeActive;
        private readonly HashSet<string> _open = new HashSet<string>();
        private readonly HashSet<string> _decided = new HashSet<string>();
        private readonly Dictionary<string, string> _lastChild = new Dictionary<string, string>();
        private int _lastDepth = -1;

        private void ResetTree()
        {
            _open.Clear();
            _decided.Clear();
            _lastChild.Clear();
            _lastDepth = -1;
            // (Also what is said once per screen: descriptions, and readouts' last values.)
            _described.Clear();
            _statSaid.Clear();
            _seenRows.Clear();
            _seenRowCount.Clear();
        }

        private bool IsOpen(AccessItem g) => g?.GroupKey != null && _open.Contains(g.GroupKey);

        private bool Visible(AccessItem it)
        {
            for (var p = it.Parent; p != null; p = p.Parent)
                if (!IsOpen(p)) return false;
            return true;
        }

        /// <summary>Open the groups around item <paramref name="i"/> so it can be focused.</summary>
        private void EnsureVisible(int i)
        {
            if (!_treeActive || i < 0 || i >= _items.Count) return;
            for (var p = _items[i].Parent; p != null; p = p.Parent)
                if (p.GroupKey != null) _open.Add(p.GroupKey);
        }

        private int NextVisible(int from, int dir)
        {
            for (int i = from + dir; i >= 0 && i < _items.Count; i += dir)
                if (Visible(_items[i])) return i;
            return -1;
        }

        private List<int> SiblingsOf(AccessItem it)
        {
            var list = new List<int>();
            for (int i = 0; i < _items.Count; i++)
                if (_items[i].Parent == it.Parent) list.Add(i);
            return list;
        }

        private bool HandleTreeKey(KeyPress k)
        {
            if (_items.Count == 0) return false;
            if (_focus < 0 || _focus >= _items.Count) SetFocus(NextVisible(-1, +1));
            if (_focus < 0) return false;
            switch (k.Vk)
            {
                case Vks.Down: TreeVertical(+1); return true;
                case Vks.Up: TreeVertical(-1); return true;
                case Vks.Right: TreeRight(); return true;
                case Vks.Left: TreeLeft(); return true;
                case Vks.Home: TreeEnds(-1, k.Ctrl); return true;
                case Vks.End: TreeEnds(+1, k.Ctrl); return true;
                case Vks.Tab: TreeGroupJump(k.Shift ? -1 : +1); return true;
                case Vks.PageDown:
                case Vks.PageUp:
                {
                    int dir = k.Vk == Vks.PageDown ? +1 : -1;
                    var (table, _) = RowOf(_items[_focus]);
                    if (table != null && table.CellCount > 0) Page(dir); else TreeGroupJump(dir);
                    return true;
                }
                case Vks.Enter:
                    if (_items[_focus].Kind != ItemKind.Group) return false;   // controls activate as usual (shift+Enter too)
                    ToggleGroup(_items[_focus]);
                    return true;
                case Vks.Multiply:
                case Vks.Eight:
                    OpenSiblings();
                    return true;
            }
            return false;
        }

        /// <summary>
        /// Up / down through what is shown. In a list, row to row (scrolling it as
        /// needed); on a grid of cards, card by card.
        /// </summary>
        private void TreeVertical(int dir)
        {
            var cur = _items[_focus];
            var (table, row) = RowOf(cur);
            if (table != null && table.CellCount > 0 && cur.Kind != ItemKind.Group)
            {
                if (cur.GridCol >= 0 && cur.Kind == ItemKind.Cell)
                {
                    // Another card on this row?
                    int k = NextVisible(_focus, dir);
                    while (k >= 0 && _items[k].Kind != ItemKind.Cell && RowOf(_items[k]).table?.Addr == table.Addr) k = NextVisible(k, dir);
                    if (k >= 0 && _items[k].Kind == ItemKind.Cell && _items[k].Table?.Addr == table.Addr && _items[k].RowIdx == row)
                    {
                        SetFocus(k); SpeakFocus(true); return;
                    }
                }
                int want = row + dir;
                if (want >= 0 && want < table.CellCount)
                {
                    int col = cur.GridCol >= 0 ? (dir > 0 ? 0 : 99) : -1;
                    int j = RowItem(table.Addr, want, col);
                    if (j >= 0) { SetFocus(j); SpeakFocus(true); return; }
                    if (FocusRow(table.Addr, want, true, col)) return;
                }
                else
                {
                    // Out of the list: the first thing shown past its rows (going up: the list's own heading).
                    int i = _focus;
                    while (i >= 0 && i < _items.Count && RowOf(_items[i]).table?.Addr == table.Addr && _items[i].Kind != ItemKind.Group) i += dir;
                    while (i >= 0 && i < _items.Count && !Visible(_items[i])) i += dir;
                    if (i < 0 || i >= _items.Count) { Edge(dir > 0 ? "Bottom." : "Top."); return; }
                    SetFocus(i);
                    SpeakFocus(true);
                    return;
                }
            }
            int n = NextVisible(_focus, dir);
            if (n < 0) { Edge(dir > 0 ? "Bottom." : "Top."); return; }
            SetFocus(n);
            SpeakFocus(true);
        }

        /// <summary>Right: open a group, or step into an open one. At the top level a plain item just moves on.</summary>
        private void TreeRight()
        {
            var cur = _items[_focus];
            if (cur.HasChildren)
            {
                if (!IsOpen(cur)) { _open.Add(cur.GroupKey); SpeakFocus(true); return; }
                int j = -1;
                if (_lastChild.TryGetValue(cur.GroupKey, out string key)) j = _items.FindIndex(x => x.Parent == cur && x.Key == key);
                if (j < 0) j = _items.FindIndex(x => x.Parent == cur);
                if (j >= 0) { SetFocus(j); SpeakFocus(true); return; }
            }
            else if (cur.Parent == null)
            {
                int n = NextVisible(_focus, +1);
                if (n < 0) { Edge("Bottom."); return; }
                SetFocus(n);
            }
            SpeakFocus(true);
        }

        /// <summary>Left: close an open group, or step back out to the group holding this item.</summary>
        private void TreeLeft()
        {
            var cur = _items[_focus];
            if (cur.HasChildren && IsOpen(cur)) { _open.Remove(cur.GroupKey); SpeakFocus(true); return; }
            if (cur.Parent != null)
            {
                _lastChild[cur.Parent.GroupKey] = cur.Key;
                SetFocus(_items.IndexOf(cur.Parent));
                SpeakFocus(true);
                return;
            }
            int n = NextVisible(_focus, -1);
            if (n < 0) { Edge("Top."); return; }
            SetFocus(n);
            SpeakFocus(true);
        }

        /// <summary>Home / end: first or last item of this group; with control, of everything shown.</summary>
        private void TreeEnds(int dir, bool all)
        {
            int i;
            if (all) i = dir < 0 ? NextVisible(-1, +1) : NextVisible(_items.Count, -1);
            else
            {
                var sib = SiblingsOf(_items[_focus]);
                i = dir < 0 ? sib.First() : sib.Last();
            }
            if (i < 0) return;
            SetFocus(i);
            SpeakFocus(true);
        }

        /// <summary>Tab / shift tab: the next or previous top-level group.</summary>
        private void TreeGroupJump(int dir)
        {
            // Past the last group, round to the first (and back).
            for (int step = 1; step <= _items.Count; step++)
            {
                int i = ((_focus + dir * step) % _items.Count + _items.Count) % _items.Count;
                if (_items[i].Depth == 0 && _items[i].HasChildren && i != _focus)
                {
                    SetFocus(i);
                    SpeakFocus(true);
                    return;
                }
            }
            Say(_items[_focus].Depth == 0 && _items[_focus].HasChildren ? "This is the only group." : "No groups here.");
        }

        private void ToggleGroup(AccessItem g)
        {
            if (IsOpen(g)) _open.Remove(g.GroupKey); else _open.Add(g.GroupKey);
            SpeakFocus(true);
        }

        /// <summary>"*": open every group beside this one.</summary>
        private void OpenSiblings()
        {
            int opened = 0;
            foreach (int i in SiblingsOf(_items[_focus]))
                if (_items[i].HasChildren && _open.Add(_items[i].GroupKey)) opened++;
            Say(opened == 0 ? "No closed groups here." : opened == 1 ? "Opened 1 group." : $"Opened {opened} groups.");
        }

        private void ToggleTree()
        {
            Settings.TreeView = !Settings.TreeView;
            Settings.Save();
            Adopt(_model, keepFocus: true);
            if (!Settings.TreeView) Say("Flat list.");
            else Say(_model.TreeIsFlat ? "Groups on. This screen is short, so it stays one list." : "Groups on.");
            Queue(FocusText(true));
        }

        /// <summary>"Tasks, 12 items, collapsed, 2 of 7, level 1" / "Refuel Tanks, button, 1 of 12".</summary>
        private string TreeFocusText(bool withPosition)
        {
            var item = _items[_focus];
            var parts = new List<string>();
            if (item.Kind == ItemKind.Group)
            {
                parts.Add(item.Label);
                // A list counts all its rows, not just the ones the game has built so far.
                // (A grid of cards counts its cards: its row count is not reliable.)
                bool grid = item.Children.Any(c => c.GridCol >= 0);
                int count = !grid && item.Node != null && item.Node.Kind == NodeKind.Table && item.Node.CellCount > 0 ? item.Node.CellCount : item.Children.Count;
                parts.Add(count == 1 ? "1 item" : $"{count} items");
                parts.Add(IsOpen(item) ? "expanded" : "collapsed");
            }
            else
            {
                parts.Add(item.Speak());
                if (item.HasChildren) parts.Add(IsOpen(item) ? "expanded" : "collapsed");
            }
            if (item.Kind == ItemKind.Cell && item.Table != null && item.Table.CellCount > 0 && item.RowIdx >= 0)
                parts.Add(item.GridCol >= 0 ? GridPlace(item) : $"{item.RowIdx + 1} of {item.Table.CellCount}");
            else if (withPosition)
            {
                var sib = SiblingsOf(item);
                parts.Add($"{sib.IndexOf(_focus) + 1} of {sib.Count}");
            }
            if (withPosition && item.Depth != _lastDepth) parts.Add($"level {item.Depth + 1}");
            _lastDepth = item.Depth;
            string s = parts.Aggregate("", Then);
            if (item.Kind == ItemKind.Slider)
                s = TextUtil.Join(s, SliderReadout(item.Node), $"range {AccessItem.FormatNumber(item.Node.SliderMin)} to {AccessItem.FormatNumber(item.Node.SliderMax)}");
            if (Describes(item))
                s = TextUtil.Join(s, item.Description);
            return s;
        }

        // Descriptions already read on this screen: each is read the first time its
        // item is focused (and again if it changes: "Close range to 3 for 4 Reactor
        // Points"), not on every pass; F4 reads it any time.
        private readonly HashSet<string> _described = new HashSet<string>();

        private bool Describes(AccessItem item) =>
            item.Description != null && Settings.Descriptions && _described.Add(item.Description);

        /// <summary>A card's place in its row: "3 of 6" on a single-row grid, else row and column.</summary>
        private string GridPlace(AccessItem item)
        {
            if (item.Table.CellCount == 1)
            {
                int n = _items.Count(x => x.Kind == ItemKind.Cell && x.Table?.Addr == item.Table.Addr && x.RowIdx == item.RowIdx);
                return $"{item.GridCol + 1} of {Math.Max(n, item.GridCol + 1)}";
            }
            return $"row {item.RowIdx + 1} of {item.Table.CellCount}, column {item.GridCol + 1}";
        }

        /// <summary>The start of a long label, for saying which group you are in.</summary>
        private static string Short(string s)
        {
            if (string.IsNullOrEmpty(s)) return s;
            int cut = s.IndexOfAny(new[] { '.', ':' });
            return cut > 0 ? s.Substring(0, cut) : s;
        }

        /// <summary>
        /// Left / right step a focused slider, page up / down move it a tenth,
        /// home / end to its ends. A cocos slider takes the value of wherever it
        /// is touched, so the new value is set by clicking its point on the track.
        /// </summary>
        private bool AdjustSlider(AccessItem item, int vk)
        {
            var n = item.Node;
            float min = n.SliderMin, max = n.SliderMax, v = n.SliderValue;
            if (max <= min) return false;
            float step = max - min <= 100 ? 1f : (float)Math.Round((max - min) / 50f);
            float page = Math.Max(step, (float)Math.Ceiling((max - min) / 10f));
            float target;
            switch (vk)
            {
                case Vks.Left: target = v - step; break;
                case Vks.Right: target = v + step; break;
                case Vks.PageDown: target = v - page; break;
                case Vks.PageUp: target = v + page; break;
                case Vks.Home: target = min; break;
                case Vks.End: target = max; break;
                default: return false;
            }
            target = Math.Max(min, Math.Min(max, target));
            uint addr = n.Addr;
            float aim = target;
            var before = _model.TextItems.Where(t => t.Node != null).GroupBy(t => t.Node.Addr).ToDictionary(g => g.Key, g => g.First().Label);
            for (int attempt = 0; attempt < 3; attempt++)
            {
                // The track's ends are only reached by touching just past them (the
                // touch area extends by half the thumb; the value clamps at the ends).
                float x = aim >= max ? n.Right + 6f
                        : aim <= min ? n.Left - 6f
                        : n.Left + Math.Max(0.5f, Math.Min(n.WorldW - 0.5f, (aim - min + 0.3f * step) / (max - min) * n.WorldW));
                _window.ClickWorld(x, n.WorldY, _reader.DesignW, _reader.DesignH, out _, out _);
                System.Threading.Thread.Sleep(120);
                Refresh();
                var now = _items.FirstOrDefault(i => i.Node?.Addr == addr);
                if (now == null) return true;
                n = now.Node;
                if (Math.Abs(SliderShown(n) - target) < step * 0.5f) break;
                // Landed a step off (the track rounds): aim off by the difference and try again.
                aim += target - SliderShown(n);
            }
            string readout = SliderReadout(n);
            // What else the new value changed on the screen ("1/28 Attributes Assigned", a total price).
            var changed = _model.TextItems.Where(t => t.Node != null && before.TryGetValue(t.Node.Addr, out string was) && was != t.Label
                                                      && (t.Label ?? "").Length <= 60 && t.Label != readout
                                                      && !(t.Label ?? "").StartsWith(string.IsNullOrEmpty(item.Label) ? "|" : item.Label, StringComparison.OrdinalIgnoreCase))
                                          .Select(t => t.Label).Distinct().Take(2).ToList();
            Say(TextUtil.Join(new[] { readout ?? AccessItem.FormatNumber(SliderShown(n)) }.Concat(changed)));
            return true;
        }

        /// <summary>The value the game acts on: whole-number sliders count whole steps (the game floors them).</summary>
        private static float SliderShown(UiNode n)
        {
            bool whole = Math.Abs(n.SliderMin - Math.Round(n.SliderMin)) < 0.001 && Math.Abs(n.SliderMax - Math.Round(n.SliderMax)) < 0.001;
            return whole ? (float)Math.Floor(n.SliderValue + 0.001f) : n.SliderValue;
        }

        /// <summary>The line of text just below a slider that shows what its value means ("12 Units @ $14").</summary>
        private string SliderReadout(UiNode slider)
        {
            AccessItem best = null; float bestD = 70;
            // Text that belongs to the next slider down (its caption "Quickness 8", its
            // description) is not this slider's readout.
            var others = _items.Where(i => i.Kind == ItemKind.Slider && i.Node != null && i.Node != slider && !string.IsNullOrEmpty(i.Label)).ToList();
            foreach (var t in _items)
            {
                if (t.Kind != ItemKind.Text || t.Node == null) continue;
                float dy = slider.WorldY - t.Node.WorldY;
                if (dy <= 0 || Math.Abs(t.Node.WorldX - slider.WorldX) > slider.WorldW) continue;
                if (others.Any(o => o.Node.WorldY < t.Node.WorldY && (t.Label ?? "").StartsWith(o.Label, StringComparison.OrdinalIgnoreCase))) continue;
                if (dy < bestD) { bestD = dy; best = t; }
            }
            if (best != null) _knownText[best.Node.Addr] = best.Label;
            return best?.Label;
        }

        /// <summary>Test driver: focus the first item whose label contains <paramref name="text"/>.</summary>
        public bool FocusByLabel(string text)
        {
            // Exact label first, then a label that starts with the text, then one containing it.
            int i = _items.FindIndex(x => x.Label != null && string.Equals(x.Label, text, StringComparison.OrdinalIgnoreCase));
            if (i < 0) i = _items.FindIndex(x => x.Label != null && x.Label.StartsWith(text, StringComparison.OrdinalIgnoreCase));
            if (i < 0) i = _items.FindIndex(x => x.Label != null && x.Label.IndexOf(text, StringComparison.OrdinalIgnoreCase) >= 0);
            if (i < 0) return false;
            SetFocus(i);
            SpeakFocus(true);
            return true;
        }

        private void SetFocus(int i)
        {
            EnsureVisible(i);
            _focus = i;
            _focusKey = i >= 0 && i < _items.Count ? _items[i].Key : null;
        }

        private void Move(int dir)
        {
            if (_items.Count == 0) { Say("Nothing here."); return; }
            // Leaving the rows a list has built so far: scroll the list to build the next one.
            if (_focus >= 0 && _focus < _items.Count && TryMoveInList(_items[_focus], dir)) return;
            int i = _focus + dir;
            if (i < 0) { if (_focus < 0) SetFocus(0); Edge("Top."); return; }
            if (i >= _items.Count) { Edge("Bottom."); return; }
            SetFocus(i);
            SpeakFocus(true);
        }

        /// <summary>
        /// Up / down: in a list, row to row (the buttons on a row are reached with
        /// left / right), scrolling the list as needed; elsewhere, item to item.
        /// </summary>
        private void MoveVertical(int dir)
        {
            if (_items.Count == 0) { Say("Nothing here."); return; }
            if (_focus < 0 || _focus >= _items.Count) { Move(dir); return; }
            var (table, row) = RowOf(_items[_focus]);
            if (table == null || table.CellCount <= 0) { Move(dir); return; }

            int want = row + dir;
            if (want < 0 || want >= table.CellCount)
            {
                // Leave the list: the first item past its last row, or before its first.
                int i = _focus;
                while (i >= 0 && i < _items.Count && RowOf(_items[i]).table?.Addr == table.Addr) i += dir;
                if (i < 0) { Edge("Top."); return; }
                if (i >= _items.Count) { Edge("Bottom."); return; }
                SetFocus(i);
                SpeakFocus(true);
                return;
            }
            int col = _items[_focus].GridCol;
            int j = RowItem(table.Addr, want, col);
            if (j >= 0) { SetFocus(j); SpeakFocus(true); return; }
            if (!FocusRow(table.Addr, want, true, col)) Move(dir);
        }

        /// <summary>The row index and table of an item that is a table row or inside one.</summary>
        private static (UiNode table, int row) RowOf(AccessItem it)
        {
            if (it == null) return (null, -1);
            for (var p = it.Node; p != null; p = p.Parent)
                if (p.Kind == NodeKind.Cell)
                {
                    var t = p.Ancestor(a => a.Kind == NodeKind.Table);
                    return (t, t == null ? -1 : p.CellIdx);
                }
            return (null, -1);
        }

        /// <summary>
        /// Moving past the last (or first) built row of a longer list scrolls the
        /// list and lands on the next row. Returns false when an ordinary move does it.
        /// </summary>
        private bool TryMoveInList(AccessItem cur, int dir)
        {
            var (table, row) = RowOf(cur);
            if (table == null || table.CellCount <= 0) return false;
            int want = row + dir;
            if (want < 0 || want >= table.CellCount) return false;
            int next = _focus + dir;
            if (next >= 0 && next < _items.Count)
            {
                var (t2, r2) = RowOf(_items[next]);
                if (t2 != null && t2.Addr == table.Addr) return false;   // the neighbour is in the same list: plain move
            }
            return FocusRow(table.Addr, want, true);
        }

        /// <summary>
        /// The item for row <paramref name="row"/> of a list: the row itself, or on
        /// a grid the card in column <paramref name="col"/> (the last card if the row is shorter).
        /// </summary>
        private int RowItem(uint tableAddr, int row, int col)
        {
            int last = -1;
            for (int i = 0; i < _items.Count; i++)
            {
                var x = _items[i];
                if (x.Kind != ItemKind.Cell || x.Table == null || x.Table.Addr != tableAddr || x.RowIdx != row) continue;
                if (col < 0 || x.GridCol == col) return i;
                last = i;
            }
            return last;
        }

        /// <summary>Scroll table <paramref name="tableAddr"/> to row <paramref name="row"/>, re-read, and focus that row.</summary>
        private bool FocusRow(uint tableAddr, int row, bool speak, int col = -1)
        {
            var table = _model.Scene?.Find(n => n.Addr == tableAddr);
            if (table == null) return false;
            var after = _scroller.ScrollToRow(table, row);
            if (after == null) return false;
            Refresh();
            int i = RowItem(tableAddr, row, col);
            if (i < 0) { Log.Warn($"row {row} of table {tableAddr:X8} not built after scrolling"); return false; }
            SetFocus(i);
            if (speak) SpeakFocus(true);
            return true;
        }

        /// <summary>Page up / down: a screenful of rows in a list, else the next / previous panel.</summary>
        private void Page(int dir)
        {
            if (_focus < 0 || _focus >= _items.Count) { MoveRegion(dir); return; }
            var (table, row) = RowOf(_items[_focus]);
            if (table == null || table.CellCount <= 0) { MoveRegion(dir); return; }
            float rowSize = Math.Max(1f, ListScroller.RowSize(table, Math.Max(0, row)));
            int perPage = Math.Max(1, (int)((table.Direction != 0 ? table.WorldH : table.WorldW) / rowSize) - 1);
            int want = Math.Max(0, Math.Min(table.CellCount - 1, row + dir * perPage));
            if (want == row) { Edge(dir > 0 ? "Bottom." : "Top."); return; }
            if (!FocusRow(table.Addr, want, true)) SpeakFocus(true);
        }

        private void MoveTo(int i)
        {
            if (_items.Count == 0) { Say("Nothing here."); return; }
            SetFocus(Math.Max(0, Math.Min(i, _items.Count - 1)));
            SpeakFocus(true);
        }

        /// <summary>Jump to the first item of the next / previous panel or list.</summary>
        private void MoveRegion(int dir)
        {
            if (_items.Count == 0) { Say("Nothing here."); return; }
            int cur = _focus < 0 ? 0 : _focus;
            if (_items.All(x => x.Region == _items[0].Region))
            {
                // One panel (a dialog): Tab goes from control to control, round and round.
                for (int step = 1; step <= _items.Count; step++)
                {
                    int j = ((cur + dir * step) % _items.Count + _items.Count) % _items.Count;
                    if (_items[j].Actionable) { SetFocus(j); SpeakFocus(true); return; }
                }
                Say("No controls here.");
                return;
            }
            int region = _items[cur].Region;
            int i = cur;
            if (dir > 0)
            {
                while (i < _items.Count && _items[i].Region == region) i++;
                if (i >= _items.Count) i = 0;   // past the last panel: round to the first
            }
            else
            {
                int start = cur;
                while (start > 0 && _items[start - 1].Region == region) start--;
                int before = start == 0 ? _items.Count - 1 : start - 1;   // before the first panel: round to the last
                int prev = _items[before].Region;
                i = before;
                while (i > 0 && _items[i - 1].Region == prev) i--;
            }
            SetFocus(i);
            SpeakFocus(true);
        }

        private string FocusText(bool withPosition)
        {
            if (_focus < 0 || _focus >= _items.Count) return "";
            if (_treeActive) return TreeFocusText(withPosition);
            var item = _items[_focus];
            string s = item.Speak();
            if (item.Kind == ItemKind.Cell && item.Table != null && item.Table.CellCount > 0 && item.RowIdx >= 0)
                s = Then(s, item.GridCol >= 0 ? GridPlace(item) : $"{item.RowIdx + 1} of {item.Table.CellCount}");
            else if (withPosition)
                s = Then(s, $"{_focus + 1} of {_items.Count}");
            if (item.Kind == ItemKind.Slider)
                s = TextUtil.Join(s, SliderReadout(item.Node), $"range {AccessItem.FormatNumber(item.Node.SliderMin)} to {AccessItem.FormatNumber(item.Node.SliderMax)}");
            if (Describes(item))
                s = TextUtil.Join(s, item.Description);
            return s;
        }

        private void SpeakFocus(bool withPosition) => Say(FocusText(withPosition));

        /// <summary>"Close, button" + "3 of 9" = "Close, button, 3 of 9"; after a sentence, no comma.</summary>
        private static string Then(string s, string part)
        {
            if (string.IsNullOrEmpty(part)) return s;
            if (string.IsNullOrEmpty(s)) return part;
            char last = s[s.Length - 1];
            return s + (last == '.' || last == '!' || last == '?' || last == ':' ? " " : ", ") + part;
        }

        // At the top or bottom: say so, then (once) the item you are still on.
        // A held key repeating at the edge says only "Top." again, not the item each time.
        private string _edgeKey;
        private long _edgeAt;

        private void Edge(string word)
        {
            string key = word + "|" + _focusKey;
            bool again = key == _edgeKey && Now - _edgeAt < 1500;
            _edgeKey = key;
            _edgeAt = Now;
            Say(word);
            if (!again) Queue(FocusText(true));
        }

        // ------------------------------------------------------------------ first letter, back

        /// <summary>
        /// A letter: the next item whose name starts with it, round to the top after
        /// the last; pressed again, the one after. In a list, its rows (scrolling it
        /// for rows the game has not built yet), as in a Windows list; in a group,
        /// that group's items; then anything shown; then anything in a closed group.
        /// No match: focus stays, nothing said.
        /// </summary>
        private void JumpToLetter(char letter)
        {
            if (_items.Count == 0) return;
            int from = _focus >= 0 && _focus < _items.Count ? _focus : -1;
            var cur = from >= 0 ? _items[from] : null;
            var (table, row) = RowOf(cur);
            if (table != null && table.CellCount > 0 && row >= 0)
            {
                if (LetterInList(table.Addr, row, cur, letter)) return;
                from = _focus;   // (back where it was; the list may have been re-read)
            }
            uint skip = table?.Addr ?? 0;
            bool NotThisList(int i) => skip == 0 || RowOf(_items[i]).table?.Addr != skip;
            var all = Enumerable.Range(0, _items.Count).Where(NotThisList).ToList();
            int j = -1;
            if (_treeActive && from >= 0)
                j = NextMatch(SiblingsOf(_items[from]).Where(NotThisList).ToList(), from, letter);
            if (j < 0 && _treeActive)
                j = NextMatch(all.Where(i => Visible(_items[i])).ToList(), from, letter);
            // Last, anything on the screen: in the tree, inside a closed group too (it is opened).
            if (j < 0)
                j = NextMatch(all, from, letter);
            if (j < 0) { Log.Info($"letter {letter}: no match"); return; }
            SetFocus(j);
            SpeakFocus(true);
        }

        /// <summary>The first of <paramref name="order"/> after <paramref name="from"/> (round to the start, the focus itself last) whose name starts with the letter.</summary>
        private int NextMatch(List<int> order, int from, char letter)
        {
            int start = order.FindIndex(i => i > from);
            if (start < 0) start = 0;
            for (int n = 0; n < order.Count; n++)
            {
                int i = order[(start + n) % order.Count];
                if (StartsWithLetter(_items[i].Label, letter)) return i;
            }
            return -1;
        }

        /// <summary>
        /// Whether the name starts with the letter. Numbers and signs in front are
        /// passed over ("22 Strength" is under S), and accents ignored.
        /// </summary>
        internal static bool StartsWithLetter(string name, char letter)
        {
            if (string.IsNullOrEmpty(name)) return false;
            foreach (char c in name.Normalize(System.Text.NormalizationForm.FormD))
                if (char.IsLetter(c)) return char.ToUpperInvariant(c) == char.ToUpperInvariant(letter);
            return false;
        }

        /// <summary>
        /// A letter in a list: its rows after the focus (on a grid, its cards), round
        /// to the first row. The game builds only the rows on screen, so the list is
        /// scrolled to read the others. Returns false, with the focus back where it
        /// was, when no row starts with the letter.
        /// </summary>
        private bool LetterInList(uint tableAddr, int curRow, AccessItem cur, char letter)
        {
            int rows = _model.Scene?.Find(n => n.Addr == tableAddr)?.CellCount ?? 0;
            if (rows <= 0) return false;
            // Cards on the focused row after this one come first; the focused card itself, last.
            int curCol = cur.Kind == ItemKind.Cell ? Math.Max(0, cur.GridCol) : int.MaxValue;
            // On the focused row, the cards after the focus; round again at the end, the ones up to it.
            bool Wanted(int step, int col) => !(step == 0 && col <= curCol) && !(step == rows && col > curCol);
            string curKey = cur.Key;
            long sayAt = _sayFocusAt;
            long deadline = Now + 8000;
            bool scrolled = false;
            int end = rows;   // rows that really exist (a crew grid reports 12 rows for 5)
            try
            {
                for (int step = 0; step <= rows; step++)
                {
                    int r = (curRow + step) % rows;
                    if (r >= end) continue;
                    var cells = RowCells(tableAddr, r);
                    if (cells.Count == 0)
                    {
                        // A row seen before (scrolled past) that has nothing under the letter is passed over without scrolling to it.
                        var known = SeenRow(tableAddr, r);
                        if (known != null && !known.Any(k => Wanted(step, k.Key) && StartsWithLetter(k.Value, letter))) continue;
                        if (Now > deadline) { Log.Warn($"letter {letter}: list search gave up at row {r} of {rows}"); break; }
                        var t = _model.Scene?.Find(n => n.Addr == tableAddr);
                        if (t == null) break;
                        if (!ListScroller.CanScroll(t)) { end = Math.Min(end, Math.Max(r, curRow + 1)); continue; }   // all its rows are on screen
                        if (_scroller.ScrollToRow(t, r) == null) break;
                        scrolled = true;
                        Refresh();
                        cells = RowCells(tableAddr, r);
                        if (cells.Count == 0)
                        {
                            int built = _items.Where(x => x.Kind == ItemKind.Cell && x.Table?.Addr == tableAddr).Select(x => x.RowIdx).DefaultIfEmpty(-1).Max();
                            if (r > built) end = r;   // past the last row the list really has
                            Log.Debug($"letter {letter}: row {r} not built after scrolling");
                            continue;
                        }
                    }
                    foreach (var c in cells)
                    {
                        if (!Wanted(step, Math.Max(0, c.GridCol))) continue;
                        if (!StartsWithLetter(c.Label, letter)) continue;
                        SetFocus(_items.IndexOf(c));
                        _sayFocusAt = sayAt;
                        SpeakFocus(true);
                        return true;
                    }
                }
                // Nothing: back to where the focus was.
                if (scrolled)
                {
                    FocusRow(tableAddr, curRow, false, curCol == int.MaxValue ? -1 : curCol);
                    int k = _items.FindIndex(x => x.Key == curKey);
                    if (k >= 0) SetFocus(k);
                }
                Log.Info($"letter {letter}: no row in the list");
                return false;
            }
            finally
            {
                // A re-read after scrolling can take a row moving into the focused row's
                // place for "the next step"; the search says what it lands on itself.
                if (scrolled) _sayFocusAt = sayAt;
            }
        }

        private List<AccessItem> RowCells(uint tableAddr, int row) =>
            _items.Where(x => x.Kind == ItemKind.Cell && x.Table?.Addr == tableAddr && x.RowIdx == row).OrderBy(x => x.GridCol).ToList();

        // The words of every list row seen on this screen, by list, row and card, so a
        // letter passes over rows off screen that it knows do not match. A list whose
        // row shows other words than remembered (sorted, filtered, refilled) is forgotten.
        private readonly Dictionary<uint, Dictionary<(int row, int col), string>> _seenRows = new Dictionary<uint, Dictionary<(int, int), string>>();
        private readonly Dictionary<uint, int> _seenRowCount = new Dictionary<uint, int>();

        private void RememberRows()
        {
            foreach (var c in _items)
            {
                if (c.Kind != ItemKind.Cell || c.Table == null || c.RowIdx < 0) continue;
                uint t = c.Table.Addr;
                if (!_seenRows.TryGetValue(t, out var rows) || _seenRowCount[t] != c.Table.CellCount)
                {
                    _seenRows[t] = rows = new Dictionary<(int, int), string>();
                    _seenRowCount[t] = c.Table.CellCount;
                }
                var key = (c.RowIdx, Math.Max(0, c.GridCol));
                if (rows.TryGetValue(key, out string was) && was != c.Label)
                {
                    Log.Debug($"list {t:X8} row {key.Item1}: '{was}' now '{c.Label}'; rows seen forgotten");
                    rows.Clear();
                }
                rows[key] = c.Label;
            }
        }

        /// <summary>The cards (column, words) of a row seen before, or null.</summary>
        private List<KeyValuePair<int, string>> SeenRow(uint tableAddr, int row)
        {
            if (!_seenRows.TryGetValue(tableAddr, out var rows)) return null;
            var cards = rows.Where(kv => kv.Key.row == row).Select(kv => new KeyValuePair<int, string>(kv.Key.col, kv.Value)).OrderBy(kv => kv.Key).ToList();
            return cards.Count > 0 ? cards : null;
        }

        private static readonly string[] BackNames = { "Close", "Back", "Cancel" };

        /// <summary>
        /// Backspace: the screen's own way back, its Close, Back or Cancel button (the
        /// game menu's Continue). A panel or dialog without one gets the game's Escape;
        /// a story, a battle or a top screen (the map) has nothing to go back to.
        /// </summary>
        private void GoBack()
        {
            var back = BackControl();
            if (back != null)
            {
                Log.Info($"back: '{back.Label}'");
                Activate(back);
                return;
            }
            bool story = _model.Cinema != null || _model.Items.Any(i => i.Kind == ItemKind.Continue);
            if ((_model.IsModal || _model.IsPanel) && !story)
            {
                Log.Info("back: no Close or Back here; Escape to the game");
                _window.PressKey(Vks.Escape);
                _activatedAt = Now;
                return;
            }
            Say("Nothing to go back to.");
        }

        private AccessItem BackControl()
        {
            var controls = _model.Items.Where(i => i.Actionable && i.Node != null && i.Kind != ItemKind.Cell && i.Kind != ItemKind.Place).ToList();
            // A real button before "click outside to close" (a dialog's Cancel before it);
            // a story's "click anywhere" is not a way back.
            foreach (bool closer in new[] { false, true })
                foreach (string name in BackNames)
                {
                    var b = controls.FirstOrDefault(i => i.IsCloser == closer && string.Equals((i.Label ?? "").Trim(), name, StringComparison.OrdinalIgnoreCase));
                    if (b != null && !(closer && _model.Cinema != null)) return b;
                }
            // The game menu (Escape on a top screen): Continue returns to the game.
            if (_model.IsModal && _model.Root?.Class != null && Rtti.Short(_model.Root.Class) == "STEMenuBox")
                return controls.FirstOrDefault(i => i.Label == "Continue" || i.Label == "Resume");
            return null;
        }

        private const string BindPrompt = "Strike your custom keybinding";

        /// <summary>Control+Enter in ship combat: press End Turn wherever the focus is.</summary>
        private void EndTurn()
        {
            var end = _model.Items.FirstOrDefault(i => i.Actionable && string.Equals((i.Label ?? "").Trim(), "End Turn", StringComparison.OrdinalIgnoreCase));
            if (end == null) { Say(_model.IsModal ? "Answer this window first." : "No End Turn here."); return; }
            Activate(end);
        }

        private void Activate()
        {
            if (_focus < 0 || _focus >= _items.Count) { Say("Nothing here."); return; }
            Activate(_items[_focus]);
        }

        private void Activate(AccessItem item)
        {
            if (!item.Actionable) { Say(item.Label); return; }
            if (!item.Enabled) { Say(item.Label + ", unavailable."); return; }
            if (_model.Busy && !item.InHud)
            {
                // The game is playing out an action and ignores clicks until it is done.
                Say("Busy, wait a moment.");
                return;
            }
            if (item.Kind == ItemKind.Place)
            {
                if (item.TileCol == _model.Screen?.ShipCol && item.TileRow == _model.Screen?.ShipRow)
                {
                    // Clicking the ship's own system enters orbit there.
                    _window.ClickWorld(item.Node.WorldX, item.Node.WorldY, _reader.DesignW, _reader.DesignH, out _, out _);
                    _activatedAt = Now;
                    return;
                }
                Say("Setting course.");
                if (!_mapNav.TravelTo(item.Node.Addr)) Say("Could not reach that place on the map.");
                else _travel = (Now, _model.Screen?.ShipCol ?? -1, _model.Screen?.ShipRow ?? -1);
                _activatedAt = Now;
                return;
            }
            if (!IsClickable(item))
            {
                // Scroll it into view first, then click where it landed.
                item = BringIntoView(item);
                if (item == null || !IsClickable(item))
                {
                    Say("Could not scroll to that item.");
                    Log.Warn($"activate: could not bring '{_items.ElementAtOrDefault(_focus)?.Label}' into view");
                    return;
                }
            }
            var (x, y) = ClickPoint(item);
            if (item.Kind == ItemKind.Edit) _editHoldUntil = Environment.TickCount + 1500;
            _window.ClickWorld(x, y, _reader.DesignW, _reader.DesignH, out int cx, out int cy);
            _activatedAt = Now;
            Log.Info($"activate '{item.Label}' @({x:0},{y:0}) -> client ({cx},{cy})");
            if (_shipCombat && string.Equals((item.Label ?? "").Trim(), "End Turn", StringComparison.OrdinalIgnoreCase)) _endTurnAt = _activatedAt;
            if (item.Kind == ItemKind.Cell && CombatLayout.IsCrewCombat(_model)) AimTalent(item);
        }

        private static readonly System.Text.RegularExpressions.Regex HitsSlots =
            new System.Text.RegularExpressions.Regex(@"hits enemy slots? (\d+(?:(?:, | and | to )\d+)*)");
        private static readonly System.Text.RegularExpressions.Regex AllySlots =
            new System.Text.RegularExpressions.Regex(@"targets our slots? (\d+(?:(?:, | and | to )\d+)*)");

        /// <summary>
        /// Crew combat: a talent is chosen, then its target. Move to the first
        /// position the talent can reach (an enemy it hits, a crewmate it helps, or
        /// for a move our own positions), so Enter there completes the action.
        /// </summary>
        private void AimTalent(AccessItem talent)
        {
            string label = talent.Label ?? "";
            var hits = HitsSlots.Match(label);
            var allies = AllySlots.Match(label);
            bool ours;
            List<int> slots = null;
            if (hits.Success) { ours = false; slots = ParseSlots(hits.Groups[1].Value); }
            else if (allies.Success) { ours = true; slots = ParseSlots(allies.Groups[1].Value); }
            else if (label.StartsWith("move", StringComparison.OrdinalIgnoreCase)) ours = true;
            else return;
            int i = _items.FindIndex(x => x.Fighter != null && x.Actionable && x.Fighter.Ours == ours && x.Fighter.Health != 0
                                          && (slots == null || slots.Contains(x.Fighter.Slot)));
            if (i < 0) return;
            SetFocus(i);
            Queue((ours ? (hits.Success || allies.Success ? "Choose who to help: " : "Choose where to move: ") : "Choose a target: ") + FocusText(false));
        }

        /// <summary>"1 to 3", "1, 3 and 4", "2": the slots a talent reaches.</summary>
        private static List<int> ParseSlots(string s)
        {
            var result = new List<int>();
            foreach (var part in s.Replace(" and ", ", ").Split(new[] { ", " }, StringSplitOptions.RemoveEmptyEntries))
            {
                var ends = part.Split(new[] { " to " }, StringSplitOptions.None);
                if (!int.TryParse(ends[0], out int a)) continue;
                int b = ends.Length > 1 && int.TryParse(ends[1], out int e) ? e : a;
                for (int n = a; n <= b; n++) result.Add(n);
            }
            return result;
        }

        /// <summary>
        /// Shift+Enter: a task card's status plate, which does the job at once
        /// ("Buy 1 water-fuel for $12") instead of opening the task's window.
        /// Anything else activates as with Enter.
        /// </summary>
        private void ActivateQuick()
        {
            var item = _focus >= 0 && _focus < _items.Count ? _items[_focus] : null;
            if (item?.Quick == null) { Activate(); return; }
            if (!item.QuickEnabled) { Say((item.QuickIsStar ? "Star" : item.Status ?? item.Label) + ", unavailable."); return; }
            if (_model.Busy && !item.InHud) { Say("Busy, wait a moment."); return; }
            if (!IsClickable(item))
            {
                item = BringIntoView(item);   // a row's star: scroll the row into view first
                if (item?.Quick == null || !IsClickable(item)) { Say("Could not scroll to that item."); return; }
            }
            var (x, y) = FreePoint(item.Quick, item);
            _window.ClickWorld(x, y, _reader.DesignW, _reader.DesignH, out int cx, out int cy);
            _activatedAt = Now;
            Log.Info($"quick action '{item.Label}: {item.Status}' @({x:0},{y:0}) -> client ({cx},{cy})");
        }

        /// <summary>
        /// Where to click an item: its centre (a table row, whose node has no size: the
        /// centre of its content box, its first sized child), unless another control
        /// overlaps it there and would take the click, as the Sell cargo plate does the
        /// Star Atlas button's centre. Then a point further into the item.
        /// </summary>
        private (float x, float y) ClickPoint(AccessItem item)
        {
            var n = item.Node;
            if (item.Kind == ItemKind.Cell)
            {
                var box = n.Children.FirstOrDefault(c => c.WorldW > 1 && c.WorldH > 1 && c.VisibleChain);
                if (box != null) return FreePoint(box, item);
            }
            return FreePoint(n, item);
        }

        private static readonly (float fx, float fy)[] ClickSpots =
            { (0f, 0f), (0.25f, 0.25f), (-0.25f, 0.25f), (0.25f, -0.25f), (-0.25f, -0.25f), (0f, 0.3f), (0f, -0.3f), (0.3f, 0f), (-0.3f, 0f) };

        private (float x, float y) FreePoint(UiNode n, AccessItem self)
        {
            var others = _model.Items.Where(o => o != self && o.Actionable && o.Node != null && o.Node != n && o.Node != self.Node
                                                 && o.Kind != ItemKind.Continue && !o.IsCloser && o.Kind != ItemKind.Place && o.Kind != ItemKind.Cell
                                                 && o.Node.Ancestor(a => a == n) == null && n.Ancestor(a => a == o.Node) == null).ToList();
            bool Covered(float x, float y) => others.Any(o => x >= o.Node.Left && x <= o.Node.Right && y >= o.Node.Bottom && y <= o.Node.Top);
            foreach (var (fx, fy) in ClickSpots)
            {
                float x = n.WorldX + fx * n.WorldW, y = n.WorldY + fy * n.WorldH;
                if (!Covered(x, y)) return (x, y);
            }
            return (n.WorldX, n.WorldY);
        }

        /// <summary>A control inside a scroll view can only be clicked where the view shows it.</summary>
        private bool IsClickable(AccessItem item)
        {
            var sc = item.Scroller;
            if (sc == null) return true;
            var (x, y) = ClickPoint(item);
            return y >= sc.Bottom + 2 && y <= sc.Top - 2 && x >= sc.Left + 2 && x <= sc.Right - 2;
        }

        /// <summary>Scroll the focused item's list so the item is visible; returns the re-read item.</summary>
        private AccessItem BringIntoView(AccessItem item)
        {
            var (table, row) = RowOf(item);
            if (table != null && row >= 0)
            {
                string key = item.Key;
                if (!FocusRow(table.Addr, row, false)) return null;
                // Back onto the same control within the row (the row itself, or a button in it).
                int i = _items.FindIndex(x => x.Key == key);
                if (i >= 0) SetFocus(i);
                return _items.ElementAtOrDefault(_focus);
            }
            var sc = item.Scroller;
            if (sc == null) return item;
            uint addr = item.Node.Addr;
            var after = _scroller.ScrollTo(sc, view =>
            {
                var n = view.Find(x => x.Addr == addr);
                return n == null ? (float?)null : (view.Direction != 0 ? n.WorldY : n.WorldX);
            }, 4f);
            if (after == null) return null;
            Refresh();
            return _items.FirstOrDefault(x => x.Node?.Addr == addr);
        }

        private void ReadScreen()
        {
            var text = _items.Where(i => !i.Actionable).Select(i => i.Label);
            string all = TextUtil.Join(text);
            Say(all.Length > 0 ? all : "No text on this screen.");
        }

        private void Describe()
        {
            if (_focus < 0 || _focus >= _items.Count) { Say("Nothing here."); return; }
            var item = _items[_focus];
            string keys = item.Quick == null ? null
                        : item.QuickIsStar ? (item.Status == null ? "Not starred. " : "") + "Shift Enter changes its star."
                        : "Enter opens its window. Shift Enter does it at once.";
            Say(TextUtil.Join(item.Description ?? (keys == null ? "No description." : null), keys));
        }

        private void WhereAmI()
        {
            var parts = new List<string> { ScreenNames.For(_model) };
            if (_model.Title != null) parts.Add(_model.Title);
            if (_model.CombatSummary != null) parts.Add(_model.CombatSummary);
            if (CombatLayout.IsCrewCombat(_model) && _model.CombatActor == null && _crewActor != null)
                parts.Add(_crewActor);
            if (_model.IsModal) parts.Add("dialog");
            if (_treeActive && _focus >= 0 && _focus < _items.Count)
            {
                var path = new List<string>();
                for (var p = _items[_focus].Parent; p != null; p = p.Parent) path.Insert(0, p.Kind == ItemKind.Group ? p.Label : Short(p.Label));
                if (path.Count > 0) parts.Add("in " + string.Join(", ", path));
            }
            int controls = _items.Count(i => i.Actionable);
            parts.Add(controls == 1 ? "1 control" : controls + " controls");
            Say(TextUtil.Join(parts));
            if (_focus >= 0) Queue(FocusText(true));
        }

        private const string LetterHelp =
            "A letter moves to the next item starting with it; in a list, to the next row. Shift and a letter is the game's own shortcut for that letter. " +
            "Backspace goes back, with the screen's Back, Close or Cancel button. Escape is the game's own back key, and opens the game menu on the map. " +
            "Number keys are the game's own shortcuts.";

        private void Help()
        {
            // What this screen adds, said first; the general keys follow.
            string here = _shipCombat
                ? "Ship combat. Each turn starts on your first weapon in range: Enter fires it, Enter again cancels. Repeat Firing Orders fires last turn's weapons. " +
                  "Choose Talent shows the talents instead of the weapons, Fire Weapons shows the weapons again. A move, then end the turn. " +
                  "Control Enter ends the turn from anywhere. " +
                  "Your ship and the enemy are groups: right arrow opens one. F5 reads the range, reactor points and both ships."
                : CombatLayout.IsCrewCombat(_model)
                ? "Crew combat. On your fighter's turn, focus goes to its talents: Enter on a talent, then Enter on the position to use it on. " +
                  "F5 says the turn and who is acting."
                : null;
            if (here != null) Say(here);
            Action<string> say = s => { if (here != null) Queue(s); else Say(s); };
            if (_treeActive)
                say("This screen is grouped. Up and down arrows move through what is shown. Right arrow opens a group, or enters an open one; " +
                    "left arrow closes it, or goes back out to its group. Enter activates, or opens and closes a group. Star opens every group at this level. " +
                    "Home and end go to the first and last item of this group, with control, of the whole screen. Tab and shift tab jump between the top groups. " +
                    "F6 switches between groups and one flat list.");
            else
                say("Up and down arrows move between rows, left and right between the items of a row. Tab and shift tab jump between panels and lists. " +
                "Page up and page down move a page in a list; home and end go to the first and last item. Enter activates. " +
                "On a landing zone task, Enter opens its window and shift Enter does it at once; on a list row, shift Enter changes its star. F6 switches between groups and one flat list. " +
                "On a slider, left and right adjust it, page up and page down by a tenth, home and end to its ends. " +
                "F2 repeats. F3 reads all text on the screen. F4 reads the focused item's description. F5 says where you are. " +
                LetterHelp + " " +
                (_editing ? "You are in a text entry: type, then press Enter." : "In a text entry, type, then press Enter."));
            if (_treeActive)
                Queue("On a landing zone task, Enter opens its window and shift Enter does it at once; on a list row, shift Enter changes its star. " +
                      "On a slider, left and right adjust it, page up and page down by a tenth. Page up and page down move a page in a list. " +
                      "F2 repeats. F3 reads all text on the screen. F4 reads the focused item's description. F5 says where you are. " +
                      LetterHelp + " In a text entry, type, then press Enter.");
        }

        private void Say(string s)
        {
            if (string.IsNullOrWhiteSpace(s)) return;
            _lastSpoken = s;
            Speech.Say(s);
        }

        private void Queue(string s)
        {
            if (string.IsNullOrWhiteSpace(s)) return;
            _lastSpoken = s;
            Speech.Queue(s);
        }
    }
}
