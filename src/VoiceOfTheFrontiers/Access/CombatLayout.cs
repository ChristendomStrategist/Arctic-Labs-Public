using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using VoiceOfTheFrontiers.Game;

namespace VoiceOfTheFrontiers.Access
{
    /// <summary>
    /// The two combat screens, laid out for playing turns rather than as the game
    /// draws them. The generic reading put ship combat's controls four and five
    /// levels deep, between both ships' readouts, with paging buttons for a one-page
    /// card row and no word of which ship a readout belonged to.
    ///
    /// Ship combat, top level:
    ///   "Turn 3, range 4, 6 of 8 reactor points"
    ///   Fire Weapons, Repeat Firing Orders, then the card row as a group (open:
    ///   the weapons, or the talents after Choose Talent), the other orders,
    ///   the moves (Advance, Retreat, Escape, Board), End Turn,
    ///   "Our ship" and "Enemy" as groups named with their hull, armor and shield,
    ///   then the log, status and officers buttons, and anything not recognised.
    /// Crew combat, top level:
    ///   "Turn 2. Your turn: Apollo Essing", the acting fighter's talents (open),
    ///   the eight positions (open), the other buttons, Surrender last.
    ///
    /// Everything is recognised by its words, which the game has kept across
    /// versions; anything not recognised is still listed, at the end. When the
    /// screen does not look like a battle in progress (no End Turn, no fighters)
    /// the generic reading is used.
    /// </summary>
    internal static class CombatLayout
    {
        public const string Ours = "ours", Enemy = "enemy";

        public static bool IsShipCombat(ScreenModel m) =>
            m.Screen != null && Rtti.Short(m.Screen.Class) == "STCombatShip" && !m.IsModal && !m.IsPanel;

        public static bool IsCrewCombat(ScreenModel m) =>
            m.Screen != null && Rtti.Short(m.Screen.Class) == "STCombatCrew" && !m.IsModal && !m.IsPanel;

        private const RegexOptions I = RegexOptions.IgnoreCase | RegexOptions.CultureInvariant;

        // "Turn 3", "TURN 3", and the heading typing itself out ("T", "Tur", "Turn").
        private static readonly Regex TurnLine = new Regex(@"^t(?:u(?:r(?:n)?)?)?\s*(\d+)?$", I);
        private static readonly Regex RangeLine = new Regex(@"^Range (\d+)$", I);
        private static readonly Regex ReactorLine = new Regex(@"^(\d+)\s*/\s*(\d+) Reactor Pts$", I);
        private static readonly Regex ShipLine = new Regex(@"^(.+?) with (\d+)\s*/\s*(\d+) Reactor Pts(?::\s*(.+))?$", I);
        private static readonly Regex CaptainLine = new Regex(@"^(.+?) \(Level (\d+)(?:,\s*([-+]?\d+) Hostility)?\)$", I);
        public static readonly Regex ActingLine = new Regex(@"^Acting on Initiative (\d+)$", I);

        /// <summary>A ship's readouts: the game's words, and how they are said.</summary>
        private static readonly (Regex rx, string stat, Func<Match, string> say)[] Readouts =
        {
            (new Regex(@"^(\d+)\s*/\s*(\d+) Hull$", I), "hull", m => $"hull {m.Groups[1].Value} of {m.Groups[2].Value}"),
            (new Regex(@"^([-+]?\d+)% Armor$", I), "armor", m => $"armor {m.Groups[1].Value}%"),
            (new Regex(@"^([-+]?\d+)% Shields?$", I), "shield", m => $"shield {m.Groups[1].Value}%"),
            (new Regex(@"^([-+]?\d+) Avg Morale$", I), "morale", m => $"morale {m.Groups[1].Value}"),
            (new Regex(@"^Engines? ([-+]?\d+)%$", I), "engine", m => $"engine {m.Groups[1].Value}%"),
            (new Regex(@"^([-+]?\d+) Speed$", I), "speed", m => $"speed {m.Groups[1].Value}"),
            (new Regex(@"^([-+]?\d+) Agility$", I), "agility", m => $"agility {m.Groups[1].Value}"),
            (new Regex(@"^([-+]?\d+) HP$", I), "HP", m => $"HP {m.Groups[1].Value}"),
        };

        // Ship combat's buttons, by the words on them.
        private static readonly string[] FirstOrders = { "Fire Weapons", "Repeat Firing Orders" };
        private static readonly string[] Moves = { "Advance", "Retreat", "Escape", "Board Enemy Ship" };
        private static readonly string[] Reference = { "Combat Log", "Ship Status", "Consult Officers" };
        private static readonly Regex MoveWords = new Regex(@"range to \d|scan range|board", I);

        public static bool Arrange(ScreenModel m)
        {
            try
            {
                if (IsShipCombat(m)) return ArrangeShip(m);
                if (IsCrewCombat(m)) return ArrangeCrew(m);
                if (m.Screen != null && Rtti.Short(m.Screen.Class) == "STCombatCrewSelect" && !m.IsModal && !m.IsPanel) return ArrangeCrewSelect(m);
            }
            catch (Exception ex) { Log.Exception("combat layout", ex); }
            return false;
        }

        // ------------------------------------------------------------------ boarding party

        // "Slot 3. Tinwar Andato. previous" (the slot's arrows, named by the model from the slot's lines).
        private static readonly Regex SlotButton = new Regex(@"^Slot (\d)\. (.+?)\. (previous|next)$", I);
        // The slot's own lines: its number, "4: Venron Burn", "Prefers Slot 4", "<No Crew Selected>".
        private static readonly Regex SlotLine = new Regex(@"^(\d|\d: .+|Prefers Slot \d|<No Crew Selected>|Select Combat Crew)$", I);
        private static readonly Regex PrefersSlot = new Regex(@"^(.+?):.*\bPrefers Slot (\d)", I);

        /// <summary>
        /// Choosing who boards (STCombatCrewSelect, seen live): Enter on a crew member puts
        /// them in their preferred slot (or the next free one). Laid out as the crew, Fight,
        /// then the party, one line per slot ("Slot 3: Tinwar Andato, prefers slot 4"), each
        /// said when it changes, with that slot's arrows; the list tools last.
        /// </summary>
        private static bool ArrangeCrewSelect(ScreenModel m)
        {
            var items = m.Items;
            var fight = items.FirstOrDefault(i => i.Actionable && Is(i, "Fight"));
            var arrows = items.Where(i => i.Actionable && SlotButton.IsMatch(i.Label ?? "")).ToList();
            if (fight == null || arrows.Count == 0) return false;
            var left = new List<AccessItem>(items);
            var quiet = new List<AccessItem>();
            var cells = items.Where(i => i.Kind == ItemKind.Cell).ToList();
            var prefers = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            foreach (var c in cells)
            {
                var px = PrefersSlot.Match(c.Label ?? "");
                if (px.Success) prefers[px.Groups[1].Value.Trim()] = int.Parse(px.Groups[2].Value);
            }
            var slots = new SortedDictionary<int, (string name, AccessItem prev, AccessItem next)>();
            foreach (var a in arrows)
            {
                var x = SlotButton.Match(a.Label);
                int n = int.Parse(x.Groups[1].Value);
                string name = x.Groups[2].Value.Trim();
                slots.TryGetValue(n, out var s);
                s.name = name.StartsWith("<", StringComparison.Ordinal) ? null : name;
                bool prev = x.Groups[3].Value.Equals("previous", StringComparison.OrdinalIgnoreCase);
                if (prev) s.prev = a; else s.next = a;
                slots[n] = s;
                a.Label = $"Slot {n}, " + (prev ? "previous crew member" : "next crew member");
                left.Remove(a);
            }
            var names = new HashSet<string>(slots.Values.Where(v => v.name != null).Select(v => v.name), StringComparer.OrdinalIgnoreCase);
            foreach (var t in items.Where(i => i.Kind == ItemKind.Text).ToList())
            {
                string s = (t.Label ?? "").Trim();
                if (SlotLine.IsMatch(s) || names.Contains(s)) { t.LiveQuiet = true; quiet.Add(t); left.Remove(t); }
            }
            var party = new List<AccessItem>();
            var lines = new List<string>();
            foreach (var kv in slots)
            {
                var (name, prev, next) = kv.Value;
                string label = $"Slot {kv.Key}: " + (name ?? "empty");
                if (name != null && prefers.TryGetValue(name, out int p) && p != kv.Key) label += $", prefers slot {p}";
                if (name != null) lines.Add(label);
                // One line per slot, on its arrow's node: said when the slot changes.
                party.Add(new AccessItem { Node = (prev ?? next).Node, Kind = ItemKind.Text, Label = label });
                party.Add(prev);
                party.Add(next);
            }
            foreach (var c in cells) left.Remove(c);
            left.Remove(fight);
            var tools = left.Where(i => i.Actionable && (Is(i, "Actions") || Is(i, "Filter") || Is(i, "Sort") || Is(i, "Unpin") || Is(i, "Pin"))).ToList();
            foreach (var x in tools) left.Remove(x);

            var b = new Builder();
            if (cells.Count > 0) b.Group("Crew", "crewselect:crew", true, cells[0].Table ?? cells[0].Node, cells);
            b.Add(fight);
            b.Section();
            b.Group($"Boarding party, {lines.Count} of {slots.Count} slots filled", "crewselect:party", false, party.First(i => i != null).Node, party);
            b.Section();
            foreach (var x in tools) b.Add(x);
            b.Section();
            foreach (var x in left) b.Add(x);

            m.Items = b.Flat;
            m.Quiet = quiet;
            m.TreeItems = b.Tree;
            m.TreeIsFlat = false;
            m.Title = null;
            m.DefaultItem = cells.FirstOrDefault(c => { var px = PrefersSlot.Match(c.Label ?? ""); return !(px.Success && names.Contains(px.Groups[1].Value.Trim())); }) ?? fight;
            m.CombatSummary = lines.Count == 0 ? "No one chosen yet: Enter on a crew member puts them in their slot, then Fight."
                                               : "Boarding party: " + string.Join(", ", lines);
            return true;
        }

        // ------------------------------------------------------------------ ship combat

        private static bool ArrangeShip(ScreenModel m)
        {
            var items = m.Items;
            var endTurn = items.FirstOrDefault(i => i.Actionable && Is(i, "End Turn"));
            if (endTurn == null) return false;

            var left = new List<AccessItem>(items);   // what is not placed yet, in the game's order
            var quiet = new List<AccessItem>();

            // ---- the battle's state, in one line
            int turn = -1, range = -1;
            string reactor = null;
            foreach (var t in items.Where(i => i.Kind == ItemKind.Text))
            {
                string s = (t.Label ?? "").Trim();
                Match x;
                if ((x = TurnLine.Match(s)).Success)
                {
                    if (x.Groups[1].Success) turn = Math.Max(turn, int.Parse(x.Groups[1].Value));
                    else t.LiveQuiet = true;   // the heading still typing itself out
                    quiet.Add(t);
                }
                else if (t.Node == m.Screen && (x = RangeLine.Match(s)).Success) { range = int.Parse(x.Groups[1].Value); quiet.Add(t); }
                else if (reactor == null && (x = ReactorLine.Match(s)).Success) { reactor = t.Label = $"{x.Groups[1].Value} of {x.Groups[2].Value} reactor points"; quiet.Add(t); }
            }
            foreach (var q in quiet) left.Remove(q);
            var status = new List<string>();
            if (turn > 0) status.Add("Turn " + turn);
            if (range > 0) status.Add("range " + range);
            if (reactor != null) status.Add(reactor);
            m.CombatTurn = turn;
            m.CombatStatus = Sentence(string.Join(", ", status));

            // ---- the two ships: each one's readouts sit in its own panel with its name line
            var ships = items.Where(i => i.Kind == ItemKind.Text && ShipLine.IsMatch(i.Label ?? "")).Take(2).ToList();
            var sides = new Dictionary<AccessItem, string>();
            if (ships.Count == 2)
            {
                var captains = items.Where(i => i.Kind == ItemKind.Text && CaptainLine.IsMatch(i.Label ?? "")).ToList();
                var readouts = items.Where(i => i.Kind == ItemKind.Text && Readouts.Any(r => r.rx.IsMatch(i.Label ?? ""))).ToList();
                // The enemy is the side whose captain shows hostility; else the ship with
                // a faction banner on its name line; else the one on the right.
                int enemy = -1;
                foreach (var c in captains.Where(c => CaptainLine.Match(c.Label).Groups[3].Success))
                    if ((enemy = PanelOf(c, ships, m, nearest: true)) >= 0) break;
                if (enemy < 0)
                {
                    var faction = ships.Select(s => ShipLine.Match(s.Label).Groups[4].Success).ToList();
                    if (faction[0] != faction[1]) enemy = faction[0] ? 0 : 1;
                }
                if (enemy < 0) enemy = ships[0].Node.WorldX > ships[1].Node.WorldX ? 0 : 1;
                string SideOf(int panel) => panel < 0 ? null : panel == enemy ? Enemy : Ours;
                sides[ships[0]] = SideOf(0);
                sides[ships[1]] = SideOf(1);
                foreach (var it in captains.Concat(readouts))
                {
                    string side = SideOf(PanelOf(it, ships, m, nearest: true));
                    if (side != null) sides[it] = side;
                }
                // Other lines and buttons drawn in a ship's panel (its effects).
                foreach (var it in left.Where(i => !sides.ContainsKey(i) && !i.Actionable && i.Kind == ItemKind.Text))
                {
                    string side = SideOf(PanelOf(it, ships, m, nearest: false));
                    if (side != null) sides[it] = side;
                }
            }
            var enemyButton = left.FirstOrDefault(i => i.Actionable && (i.Label ?? "").StartsWith("Enemy ship", StringComparison.OrdinalIgnoreCase));
            if (enemyButton != null) sides[enemyButton] = Enemy;

            // Readouts say whose they are when they change; the name lines repeat the reactor count.
            foreach (var kv in sides)
            {
                var it = kv.Key;
                it.Side = kv.Value;
                if (ships.Contains(it)) { it.LiveQuiet = true; continue; }
                foreach (var (rx, stat, say) in Readouts)
                {
                    var x = rx.Match(it.Label ?? "");
                    if (!x.Success) continue;
                    it.StatText = say(x);
                    it.Label = Sentence(it.StatText);
                    it.Stat = stat;
                    it.StatValue = float.Parse(x.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture);
                    break;
                }
                var cx = CaptainLine.Match(it.Label ?? "");
                if (it.Stat == null && cx.Success && cx.Groups[3].Success)
                {
                    it.Stat = "hostility";
                    it.StatText = "hostility " + cx.Groups[3].Value;
                    it.StatValue = float.Parse(cx.Groups[3].Value, System.Globalization.CultureInfo.InvariantCulture);
                }
            }
            // Two readouts of one kind on one side ("120 HP", "165 HP") are told apart.
            foreach (var g in sides.Keys.Where(i => i.Stat != null).OrderBy(i => items.IndexOf(i)).GroupBy(i => i.Side + "|" + i.Stat))
            {
                int n = 0;
                foreach (var it in g) { if (n > 0) it.Stat += " " + (n + 1); n++; }
            }

            // ---- the orders, by their words
            AccessItem Take(Func<AccessItem, bool> pred)
            {
                var it = left.FirstOrDefault(i => i.Actionable && pred(i));
                if (it != null) left.Remove(it);
                return it;
            }
            var first = FirstOrders.Select(w => Take(i => Is(i, w))).Where(i => i != null).ToList();
            var cards = left.Where(i => i.Kind == ItemKind.Cell).ToList();
            foreach (var c in cards) left.Remove(c);
            var paging = left.Where(i => Is(i, "Page Up") || Is(i, "Page Down") || i.Kind == ItemKind.Text && (i.Label ?? "").StartsWith("Page ", StringComparison.Ordinal)
                                         && Regex.IsMatch(i.Label, @"^Page \d+ of \d+$")).ToList();
            foreach (var p in paging) left.Remove(p);
            left.Remove(endTurn);
            var moves = left.Where(i => i.Actionable && !sides.ContainsKey(i)
                                        && (Moves.Any(w => Is(i, w)) || MoveWords.IsMatch(i.Description ?? "") && !Reference.Any(w => Is(i, w)))).ToList();
            foreach (var mv in moves) left.Remove(mv);
            var reference = Reference.Select(w => Take(i => Is(i, w))).Where(i => i != null).ToList();
            // The rest of the order panel (Choose Talent, Fighters, and whatever else the game puts beside Fire Weapons).
            var panel = first.Count > 0 ? first[0].Node?.Parent : null;
            var orders = left.Where(i => i.Actionable && !sides.ContainsKey(i) && (panel != null && i.Node?.Parent == panel || Is(i, "Choose Talent") || Is(i, "Fighters"))).ToList();
            foreach (var o in orders) left.Remove(o);

            // ---- what the card row shows now
            string kind = cards.Count == 0 ? null
                        : cards.Any(c => Regex.IsMatch(c.Label ?? "", @"\bx\d+\b") || (c.Label ?? "").IndexOf("talent", StringComparison.OrdinalIgnoreCase) >= 0) ? "Talents"
                        : cards.Any(c => Regex.IsMatch(c.Label ?? "", @"fires at|cannot fire", I)) ? "Weapons"
                        : "Choices";
            m.GridKind = kind;
            // Nothing can fire at this range (seen live at range 1 after a boarding): the
            // status says so, as a sighted player sees every card greyed out.
            if (kind == "Weapons" && cards.All(c => (c.Label ?? "").IndexOf("out of range", StringComparison.Ordinal) >= 0))
                m.CombatStatus = Sentence(string.Join(", ", status.Concat(new[] { "no weapon in range" })));

            // ---- lay it out
            var b = new Builder();
            var statusItem = new AccessItem { Node = m.Screen, Kind = ItemKind.Text, Label = m.CombatStatus, LiveQuiet = true };
            if (!string.IsNullOrEmpty(m.CombatStatus)) b.Add(statusItem);
            foreach (var o in first) b.Add(o);
            if (cards.Count > 0)
            {
                var table = cards[0].Table;
                b.Group(kind, "combat:cards", true, table ?? cards[0].Node, cards.Concat(paging));
            }
            else foreach (var p in paging) b.Add(p);
            b.Section();
            foreach (var o in orders) b.Add(o);
            foreach (var mv in moves) b.Add(mv);
            b.Add(endTurn);

            string ourGroup = null, enemyGroup = null;
            foreach (var side in new[] { Ours, Enemy })
            {
                var mine = items.Where(i => sides.TryGetValue(i, out string s) && s == side).ToList();
                if (mine.Count == 0) continue;
                foreach (var it in mine) left.Remove(it);
                var ship = mine.FirstOrDefault(i => ships.Contains(i));
                var captain = mine.FirstOrDefault(i => CaptainLine.IsMatch(i.Label ?? ""));
                int Rank(AccessItem i) { int r = Array.FindIndex(Readouts, x => i.Stat.StartsWith(x.stat, StringComparison.Ordinal)); return r < 0 ? 99 : r; }
                var stats = mine.Where(i => i.Stat != null && i != captain).OrderBy(Rank).ToList();
                var rest = mine.Where(i => i != ship && i != captain && !stats.Contains(i)).ToList();
                string label = GroupName(side, ship, stats);
                if (side == Ours) ourGroup = label; else enemyGroup = label;
                b.Group(label, "combat:" + side, false, ship?.Node ?? mine[0].Node,
                        new[] { captain, ship }.Concat(stats).Concat(rest));
            }
            b.Section();
            foreach (var r in reference) b.Add(r);
            // Anything not recognised, in the game's order.
            b.Section();
            foreach (var it in left) b.Add(it);

            m.Items = b.Flat;
            m.Quiet = quiet;
            m.TreeItems = b.Tree;
            m.TreeIsFlat = false;
            m.Title = null;   // (the heading is the turn, typing itself out: the status line says it)
            // A turn starts on the first weapon it can fire (Enter fires it); Fire Weapons
            // only shows the weapons, it does not choose them (verified live).
            m.DefaultItem = (kind == "Weapons" ? cards.FirstOrDefault(i => i.Enabled && (i.Label ?? "").IndexOf("out of range", StringComparison.Ordinal) < 0)
                                                ?? cards.FirstOrDefault(i => i.Enabled) : null)
                            ?? first.FirstOrDefault(i => i.Enabled) ?? cards.FirstOrDefault(i => i.Enabled);
            m.CombatSummary = TextUtil.Join(m.CombatStatus, ourGroup, enemyGroup);
            return true;
        }

        /// <summary>"Our ship, Guardian Interceptor: hull 1930 of 1950, armor 29%, shield 28%".</summary>
        private static string GroupName(string side, AccessItem ship, List<AccessItem> stats)
        {
            string who = side == Ours ? "Our ship" : "Enemy";
            var sx = ship == null ? null : ShipLine.Match(ship.Label ?? "");
            if (sx != null && sx.Success)
            {
                who += ", " + sx.Groups[1].Value.Trim();
                if (sx.Groups[4].Success) who += ", " + sx.Groups[4].Value.Trim();
            }
            var main = stats.Where(s => s.Stat == "hull" || s.Stat == "armor" || s.Stat == "shield").Select(s => s.StatText).ToList();
            return main.Count == 0 ? who : who + ": " + string.Join(", ", main);
        }

        /// <summary>
        /// Which ship's panel an item is drawn in: the innermost game container holding
        /// it and exactly one ship's name line. When the game draws both panels'
        /// lines in one container, a readout goes with the clearly nearer name line.
        /// </summary>
        private static int PanelOf(AccessItem it, List<AccessItem> ships, ScreenModel m, bool nearest)
        {
            int i = ships.IndexOf(it);
            if (i >= 0) return i;
            if (it.Node == null) return -1;
            for (var p = it.Node.Parent; p != null && p != m.Scene; p = p.Parent)
            {
                bool a = ships[0].Node == p || ships[0].Node.IsInside(p);
                bool b = ships[1].Node == p || ships[1].Node.IsInside(p);
                if (a && b) break;
                if (a) return 0;
                if (b) return 1;
            }
            if (!nearest) return -1;
            float d0 = Dist(it.Node, ships[0].Node), d1 = Dist(it.Node, ships[1].Node);
            if (d0 < d1 * 0.7f) return 0;
            if (d1 < d0 * 0.7f) return 1;
            return -1;
        }

        // ------------------------------------------------------------------ crew combat

        private static bool ArrangeCrew(ScreenModel m)
        {
            var items = m.Items;
            var positions = items.Where(i => i.Fighter != null).ToList();
            if (positions.Count == 0) return false;
            var left = new List<AccessItem>(items);
            foreach (var p in positions) left.Remove(p);
            var quiet = new List<AccessItem>();

            int turn = -1;
            string actor = null;
            bool actorOurs = false;
            foreach (var t in items.Where(i => i.Kind == ItemKind.Text))
            {
                string s = (t.Label ?? "").Trim();
                Match x;
                if ((x = TurnLine.Match(s)).Success)
                {
                    if (x.Groups[1].Success) turn = Math.Max(turn, int.Parse(x.Groups[1].Value));
                    else t.LiveQuiet = true;
                    quiet.Add(t);
                }
                else if (ActingLine.IsMatch(s)) quiet.Add(t);
                else
                {
                    // The name of the fighter whose turn it is, shown on its own.
                    var f = positions.FirstOrDefault(p => string.Equals(p.Fighter.Name, s, StringComparison.OrdinalIgnoreCase));
                    if (f != null) { actor = f.Fighter.Name; actorOurs = f.Fighter.Ours; quiet.Add(t); }
                }
            }
            foreach (var q in quiet) left.Remove(q);
            m.CombatTurn = turn;
            m.CombatActor = actor;
            m.CombatActorOurs = actorOurs;
            m.CombatStatus = TextUtil.Join(turn > 0 ? "Turn " + turn : null, actor == null ? null : (actorOurs ? "Your turn: " : "Enemy turn: ") + actor);

            var talents = left.Where(i => i.Kind == ItemKind.Cell).ToList();
            foreach (var c in talents) left.Remove(c);
            var paging = left.Where(i => Is(i, "Page Up") || Is(i, "Page Down") || i.Kind == ItemKind.Text && Regex.IsMatch(i.Label ?? "", @"^Page \d+ of \d+$")).ToList();
            foreach (var p in paging) left.Remove(p);
            var surrender = left.Where(i => i.Actionable && (i.Label ?? "").StartsWith("Surrender", StringComparison.OrdinalIgnoreCase)).ToList();
            foreach (var s in surrender) left.Remove(s);
            var buttons = left.Where(i => i.Actionable).ToList();
            foreach (var bt in buttons) left.Remove(bt);

            var b = new Builder();
            if (!string.IsNullOrEmpty(m.CombatStatus))
                b.Add(new AccessItem { Node = m.Screen, Kind = ItemKind.Text, Label = m.CombatStatus, LiveQuiet = true });
            if (talents.Count > 0)
                b.Group(actor != null && actorOurs ? actor + "'s talents" : "Talents", "combat:talents", true, talents[0].Table ?? talents[0].Node, talents.Concat(paging));
            else foreach (var p in paging) b.Add(p);
            b.Group("Crew positions", "combat:positions", true, positions[0].Node, positions);
            b.Section();
            foreach (var bt in buttons) b.Add(bt);
            foreach (var it in left) b.Add(it);   // (texts not recognised)
            foreach (var s in surrender) b.Add(s);

            m.Items = b.Flat;
            m.Quiet = quiet;
            m.TreeItems = b.Tree;
            m.TreeIsFlat = false;
            m.Title = null;
            m.CombatSummary = m.CombatStatus;
            return true;
        }

        // ------------------------------------------------------------------ helpers

        /// <summary>
        /// The item is the game's button of that name, maybe with a count or state the
        /// game adds: "Fire Weapons (2)", "Choose Talent: checked" (seen live).
        /// </summary>
        private static bool Is(AccessItem i, string label)
        {
            string s = (i.Label ?? "").Trim();
            if (!s.StartsWith(label, StringComparison.OrdinalIgnoreCase)) return false;
            if (s.Length == label.Length) return true;
            string rest = s.Substring(label.Length);
            return rest.StartsWith(" (", StringComparison.Ordinal) || rest[0] == ':' || rest[0] == ',' || rest[0] == '.';
        }

        private static float Dist(UiNode a, UiNode b) =>
            (float)Math.Sqrt((a.WorldX - b.WorldX) * (a.WorldX - b.WorldX) + (a.WorldY - b.WorldY) * (a.WorldY - b.WorldY));

        private static string Sentence(string s) =>
            string.IsNullOrEmpty(s) ? s : char.ToUpperInvariant(s[0]) + s.Substring(1);

        /// <summary>The flat list and the tree, built together; each section is a Tab stop.</summary>
        private sealed class Builder
        {
            public readonly List<AccessItem> Flat = new List<AccessItem>();
            public readonly List<AccessItem> Tree = new List<AccessItem>();
            private readonly HashSet<AccessItem> _added = new HashSet<AccessItem>();
            private int _region = 1;
            private bool _used;

            /// <summary>Start a new Tab stop (if the current one holds anything).</summary>
            public void Section() { if (_used) { _region++; _used = false; } }

            public void Add(AccessItem it)
            {
                if (it == null || !_added.Add(it)) return;
                it.Region = _region; _used = true;
                it.Parent = null; it.Children = null; it.Depth = 0;
                Flat.Add(it);
                Tree.Add(it);
            }

            public void Group(string label, string key, bool open, UiNode node, IEnumerable<AccessItem> kids)
            {
                var list = kids.Where(k => k != null && !_added.Contains(k)).Distinct().ToList();
                if (list.Count == 0) return;
                Section();
                var head = new AccessItem
                {
                    Kind = ItemKind.Group, Label = label, GroupKey = key, StartOpen = open, Node = node ?? list[0].Node,
                    Region = _region, Children = new List<AccessItem>(),
                };
                Tree.Add(head);
                foreach (var k in list)
                {
                    _added.Add(k);
                    k.Region = _region;
                    k.Parent = head; k.Depth = 1; k.Children = null;
                    head.Children.Add(k);
                    Tree.Add(k);
                    Flat.Add(k);
                }
                _used = true;
                Section();
            }
        }
    }
}
