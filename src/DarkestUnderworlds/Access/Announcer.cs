using System;
using Godot;
using gih;

namespace DarkestUnderworlds.Access
{
    /// <summary>
    /// Things the game only animates: consequences flying to a portrait, items gained or spent,
    /// tutorial tips sliding in. Consequences come from the game's own UI signals; tips are
    /// watched in the tree.
    /// </summary>
    internal static class Announcer
    {
        private static Node _connectedUi;
        private static ulong _lastTipId;

        /// <summary>The tip on screen (or the last one), for H.</summary>
        public static string CurrentTip { get; private set; } = "";

        public static Node CurrentTipNode { get; private set; }

        public static void Tick(Node root)
        {
            Node ui = root.GetNodeOrNull("UI");
            if (ui != null && ui != _connectedUi)
            {
                _connectedUi = ui;
                try
                {
                    ui.Connect("addConsequence", Callable.From<string, Variant>(OnAddConsequence));
                    ui.Connect("removeConsequence", Callable.From<string>(OnRemoveConsequence));
                    ui.Connect("inventory", Callable.From<string, Variant, bool>(OnInventory));
                    Log.Info("connected to UI signals");
                }
                catch (Exception ex) { Log.Exception("connect UI signals", ex); }
            }
            WatchTips(root.GetNodeOrNull("Director"));
            WatchTeam();
            WatchResources();
            ConnectSteam();
        }

        private static Game _teamGame;
        private static System.Collections.Generic.List<string> _teamNames;
        private static string _escort;

        /// <summary>Someone joins or leaves: the portrait just appears or vanishes on screen.</summary>
        private static void WatchTeam()
        {
            Game g = Game.current;
            if (g != _teamGame)
            {
                _teamGame = g;
                _teamNames = null;
                _escort = null;
            }
            if (g == null) return;
            var names = new System.Collections.Generic.List<string>();
            string escort;
            try
            {
                for (int slot = 2; slot <= 4; slot++)
                {
                    Person p = g.Team(slot);
                    if (p != null) names.Add(GameInfo.PersonName(p));
                }
                escort = GameInfo.PersonName(g.Team(5));
            }
            catch { return; }
            if (_teamNames == null)
            {
                _teamNames = names;
                _escort = escort;
                return;
            }
            foreach (string n in names)
                if (!_teamNames.Contains(n)) Speech.Output(n + " joins your team.", false);
            foreach (string n in _teamNames)
                if (!names.Contains(n)) Speech.Output(n + " leaves your team.", false);
            // Slot 5 is someone traveling with you for a while (the game's "escort").
            if (escort != _escort)
            {
                if (escort.Length > 0) Speech.Output(escort + " travels with you.", false);
                else if (_escort.Length > 0) Speech.Output(_escort + " no longer travels with you.", false);
            }
            _teamNames = names;
            _escort = escort;
        }

        private static Game _resGame;
        private static int _flashbacks = -1, _connections = -1, _items = -1, _insights = -1;

        /// <summary>
        /// The counters on the top bar only animate when they change. Flashback, inventory and
        /// Insight gains are already read from the flying labels; say what is spent and how many
        /// are left, connection changes (no label), and each whole Insight gained. Only counters
        /// the top bar currently shows are read, like the screen.
        /// </summary>
        private static void WatchResources()
        {
            Game g = Game.current;
            if (g != _resGame)
            {
                _resGame = g;
                _flashbacks = _connections = _items = _insights = -1;
            }
            if (g == null) return;
            int flashbacks, connections, items, insights, phase;
            bool insightsShown;
            try
            {
                flashbacks = g.flashbacksRemaining;
                connections = g.connections;
                items = g.itemsRemaining;
                insights = g.insights;
                phase = (int)g.phase;
                insightsShown = g.insightsVisible;
            }
            catch { return; }
            if (_flashbacks >= 0)
            {
                if ((phase & 4) != 0 && connections != _connections)
                    Speech.Output(connections < _connections
                        ? Spent(_connections - connections, "Connection", "Connections") + " used, " + connections + " left."
                        : Spent(connections - _connections, "Connection", "Connections") + " gained, " + connections + " now.", false);
                else if ((phase & 8) != 0 && flashbacks < _flashbacks)
                    Speech.Output(Spent(_flashbacks - flashbacks, "Flashback", "Flashbacks") + " used, " + flashbacks + " left.", false);
                // Inventory counts the unspecified items still in your pack; a situation that
                // costs Inventory spends one, and so does taking a specific item ("Gained: rope").
                if ((phase & 2) != 0 && items < _items)
                    Speech.Output(Spent(_items - items, "Inventory item", "Inventory items") + " used, " + items + " left.", false);
                if (insightsShown && insights > _insights) Speech.Output("Insight gained, " + insights + " available.", false);
            }
            _flashbacks = flashbacks;
            _connections = connections;
            _items = items;
            _insights = insights;
        }

        /// <summary>"Flashback" for one, "2 Flashbacks" for more.</summary>
        private static string Spent(int n, string one, string many) => n == 1 ? one : n + " " + many;

        private static bool _steamChecked;
        private static GodotObject _steam;

        /// <summary>
        /// Achievements show only as Steam's overlay toast, which a screen reader does not see.
        /// GodotSteam reports each one stored; read its name.
        /// </summary>
        private static void ConnectSteam()
        {
            if (_steamChecked) return;
            _steamChecked = true;
            try
            {
                if (!Engine.HasSingleton("Steam")) return;
                _steam = Engine.GetSingleton("Steam");
                if (_steam.HasSignal("user_achievement_stored"))
                {
                    _steam.Connect("user_achievement_stored",
                        Callable.From<Variant, Variant, Variant, Variant, Variant>(OnAchievementStored));
                    Log.Info("connected to Steam achievements");
                }
            }
            catch (Exception ex) { Log.Exception("ConnectSteam", ex); }
        }

        private static void OnAchievementStored(Variant gameId, Variant group, Variant name, Variant current, Variant max)
        {
            try
            {
                string api = name.AsString();
                string shown = api;
                try { shown = _steam.Call("getAchievementDisplayAttribute", api, "name").AsString(); } catch { }
                if (string.IsNullOrWhiteSpace(shown)) shown = api;
                long cur = current.AsInt64(), mx = max.AsInt64();
                Speech.Output(cur == 0 && mx == 0
                    ? "Achievement unlocked: " + shown
                    : "Achievement progress: " + shown + ", " + cur + " of " + mx, false);
            }
            catch (Exception ex) { Log.Exception("OnAchievementStored", ex); }
        }

        private static string PersonNameFromIndex(string index)
        {
            if (!int.TryParse(index, out int i)) return "";
            try { return GameInfo.PersonName(Game.current?.PersonWithIndex(i)); } catch { return ""; }
        }

        private static void OnAddConsequence(string what, Variant from)
        {
            try
            {
                string[] parts = what.Split(':');
                string index = parts[0];
                string name = parts.Length > 2 ? parts[2] : parts.Length > 1 ? parts[1] : what;
                name = TextUtil.ForSpeech(name);
                string text;
                switch (index)
                {
                    case "insight":
                        // "(Insight)" is progress toward the next Insight; a whole one is announced by the counter.
                        text = name == "(Insight)" ? "Insight progress" : name;
                        break;
                    case "flashback":
                    case "inventory":
                        text = name;
                        break;
                    case "achievement":
                        text = "Achievement: " + name;
                        break;
                    default:
                        string who = PersonNameFromIndex(index);
                        text = string.IsNullOrEmpty(who) ? name : who + ": " + name;
                        break;
                }
                Speech.Output(text, false);
            }
            catch (Exception ex) { Log.Exception("OnAddConsequence", ex); }
        }

        private static void OnRemoveConsequence(string what)
        {
            try
            {
                string[] parts = what.Split(':');
                string who = PersonNameFromIndex(parts[0]);
                string name = TextUtil.ForSpeech(parts.Length > 1 ? parts[1] : what);
                Speech.Output((who.Length > 0 ? who + ": " : "") + "no longer " + name, false);
            }
            catch (Exception ex) { Log.Exception("OnRemoveConsequence", ex); }
        }

        private static void OnInventory(string what, Variant from, bool remove)
        {
            Speech.Output((remove ? "Used: " : "Gained: ") + TextUtil.ForSpeech(what), false);
        }

        private static void WatchTips(Node director)
        {
            if (director == null) return;
            Node tip = null;
            for (int i = director.GetChildCount() - 1; i >= 0; i--)
            {
                Node c = director.GetChild(i);
                if (NodeUtil.HasScript(c, "Tutorial") && !c.IsQueuedForDeletion())
                {
                    tip = c;
                    break;
                }
            }
            if (tip == null)
            {
                CurrentTipNode = null;
                return;
            }
            CurrentTipNode = tip;
            ulong id = tip.GetInstanceId();
            if (id == _lastTipId) return;
            string body = NodeUtil.Text(tip.GetNodeOrNull("%Body"));
            if (body.Length == 0 || !NodeUtil.IsShown(tip, 0.5f)) return;
            _lastTipId = id;
            CurrentTip = body;
            if (Settings.ReadTips) Speech.Output("Tip: " + body, false);
            else Log.Info("tip: " + body);
        }

        /// <summary>Closes the tip on screen the way its close button does.</summary>
        public static bool CloseTip()
        {
            Node tip = CurrentTipNode;
            if (tip == null || !NodeUtil.Valid(tip)) return false;
            tip.Call("close", true);
            return true;
        }
    }
}
