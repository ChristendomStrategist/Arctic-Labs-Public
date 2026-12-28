using System;
using System.Collections.Generic;
using Godot;
using gih;

namespace DarkestUnderworlds.Access
{
    /// <summary>The game's composite widgets, each read as one item.</summary>
    internal static class Widgets
    {
        public static bool TryDescribe(Node n, List<Item> items)
        {
            // Name entry: the chosen pronoun is shown by disabling its button.
            if (n is Button pb && (n.Name == "HeButton" || n.Name == "SheButton" || n.Name == "TheyButton"))
            {
                items.Add(new Item
                {
                    Kind = ItemKind.Button,
                    Target = pb,
                    Source = pb,
                    Live = () => TextUtil.Join(NodeUtil.Text(pb), "pronoun", pb.Disabled ? "chosen" : ""),
                });
                return true;
            }
            // Randomize only fills in the name field; say the name it picked (the pressed button
            // is read again when its words change).
            if (n is Button rb && n.Name == "RandomizeButton")
            {
                var field = n.GetParent()?.GetNodeOrNull<LineEdit>("Container/Name");
                items.Add(new Item
                {
                    Kind = ItemKind.Button,
                    Target = rb,
                    Source = rb,
                    Live = () => TextUtil.Join("Randomize name, button",
                        field != null && NodeUtil.Valid(field) && field.Text.Length > 0 ? "name: " + field.Text : ""),
                });
                return true;
            }
            switch (NodeUtil.ScriptName(n))
            {
                case "ResponseButton":
                    Response(n, items);
                    return true;
                case "PersonButton":
                    TeamPortrait(n, items);
                    return true;
                case "CandidateButton":
                    Candidate(n, items);
                    return true;
                case "UnderworldItem":
                    StoryChoice(n, items);
                    return true;
                case "InfobarItem":
                    InfobarItem(n, items);
                    return true;
                case "CardSprite":
                case "SituationSprite":
                    Cards.AddCardItem(n, items);
                    return true;
                case "DeckButton":
                    Cards.AddBagItem(n, items);
                    return true;
                case "Score":
                case "RandomRoll":
                case "OddsPreview":
                case "ConsequenceLabel":
                case "HoverTip":
                case "Tutorial":
                case "ChoiceIdentifier":
                case "FrameCounter":
                case "Canceller":
                    return true;
                case "FacePicker":
                    Faces(n, items);
                    return true;
            }
            return false;
        }

        // ----- narrative responses -----

        public static Button ButtonOf(Node widget)
        {
            foreach (Node c in widget.GetChildren())
                if (c is Button b) return b;
            return null;
        }

        /// <summary>1-based choice number from the node name "R 3"; 0 for Continue and specials.</summary>
        public static int ResponseNumber(Node response)
        {
            string name = response.Name;
            if (name.StartsWith("R ") && int.TryParse(name.Substring(2), out int n) && n > 0 && n < 100) return n;
            return 0;
        }

        public static bool IsContinue(Node response) => response.Name == "Continue" || NodeUtil.GetBool(response, "isContinue");

        public static string ResponseText(Node response)
        {
            if (IsContinue(response)) return "Continue";
            Node label = response.GetNodeOrNull("%Label");
            string text = TextUtil.ForSpeech(NodeUtil.RawText(label) ?? "");
            int number = ResponseNumber(response);
            string speaker = ResponseSpeaker(response);
            if (!string.IsNullOrEmpty(speaker) && !text.StartsWith(speaker, StringComparison.OrdinalIgnoreCase))
                text = speaker + ": " + text;
            if (number > 0) text = number + ". " + text;
            if (ResponseWaiting(response)) text = TextUtil.Join(text, "unavailable");
            return text;
        }

        /// <summary>
        /// A response that stays disabled until something else is done (Proceed before a name is
        /// entered). Responses are also disabled while they fade in; that is not worth saying.
        /// </summary>
        private static bool ResponseWaiting(Node response)
        {
            Button b = ButtonOf(response);
            if (b == null || !b.Disabled) return false;
            return NodeUtil.GetBool(response, "requireExplicitEnable") || NodeUtil.EffectiveAlpha((CanvasItem)response) > 0.98f;
        }

        /// <summary>Who a response belongs to, as the game shows by its color (not you, not a narrator).</summary>
        private static string ResponseSpeaker(Node response)
        {
            int team = NodeUtil.GetInt(response, "teamIndex", 0);
            try
            {
                Game g = Game.current;
                if (g == null || team == -3210) return "";
                if (team >= 2 && team <= 5) return GameInfo.PersonName(g.Team(team));
                if (team < 0) return GameInfo.PersonName(g.PersonWithIndex(-team));
            }
            catch { }
            return "";
        }

        private static void Response(Node n, List<Item> items)
        {
            Button b = ButtonOf(n);
            if (b == null) return;
            // Responses fade in; until then they are not there for a sighted player either.
            if (NodeUtil.EffectiveAlpha((CanvasItem)n) < 0.3f) return;
            if (IsContinue(n))
            {
                items.Add(new Item { Kind = ItemKind.Button, Target = b, Source = n, Text = "Continue", Group = "Story" });
                return;
            }
            items.Add(new Item
            {
                Kind = ItemKind.Button,
                Target = b,
                Source = n,
                Live = () => ResponseText(n),
                Group = "Responses",
            });
        }

        // ----- team portraits (info bar) -----

        private static void TeamPortrait(Node n, List<Item> items)
        {
            int slot = NodeUtil.GetInt(n, "index", 0);
            Person p = GameInfo.TeamMember(slot);
            Button b = n.GetNodeOrNull<Button>("Button");
            if (p == null || b == null) return;
            items.Add(new Item
            {
                Kind = ItemKind.Person,
                Target = ItemCollector.IsReachable(b) ? b : null,
                Source = n,
                Live = () => GameInfo.PersonSummary(GameInfo.TeamMember(slot)),
                Detail = () => GameInfo.PersonProfile(GameInfo.TeamMember(slot)),
                Group = "Team",
            });
        }

        // ----- recruiting candidates -----

        public static Person CandidatePerson(Node n)
        {
            int index = NodeUtil.GetInt(n, "index", -1);
            try
            {
                var all = Game.current?.allCandidates;
                if (all != null && index >= 0 && index < all.Count) return all[index];
            }
            catch { }
            return null;
        }

        public static string CandidateText(Node n)
        {
            Person p = CandidatePerson(n);
            if (p == null) return NodeUtil.Text(n.GetNodeOrNull("Info"));
            var parts = new List<string> { GameInfo.PersonName(p) };
            if (!string.IsNullOrEmpty(p.profession)) parts.Add(p.profession);
            try
            {
                if (Game.current.TeamIndex(p) >= 0) parts.Add("on your team");
                parts.Add(GameInfo.PersonStates(p.Dict()));
            }
            catch { }
            Button b = ButtonOf(n);
            if (b != null && b.Disabled) parts.Add("talking now");
            return TextUtil.Join(parts.ToArray());
        }

        private static void Candidate(Node n, List<Item> items)
        {
            Button b = ButtonOf(n);
            items.Add(new Item
            {
                Kind = ItemKind.Person,
                Target = b != null && ItemCollector.IsReachable(b) ? b : null,
                Source = n,
                Live = () => CandidateText(n),
                Detail = () => GameInfo.PersonProfile(CandidatePerson(n)),
                Group = "Candidates",
            });
        }

        // ----- New Game: missions and hells -----

        private static void StoryChoice(Node n, List<Item> items)
        {
            Button b = n.GetNodeOrNull<Button>("Button");
            if (b == null) return;
            items.Add(new Item
            {
                Kind = ItemKind.Button,
                Target = b,
                Source = n,
                Live = () => StoryChoiceText(n),
                Detail = () => StoryInfo(n),
                Group = n.GetParent()?.Name == "MissionContents" ? "Missions" : "Hells",
            });
        }

        private static string StoryChoiceText(Node n)
        {
            string label = NodeUtil.Text(n.GetNodeOrNull("%Label"));
            var parts = new List<string> { label };
            if (NodeUtil.IsShown(n.GetNodeOrNull("%Selected"))) parts.Add("selected");
            if (NodeUtil.IsShown(n.GetNodeOrNull("%Lock"))) parts.Add("locked");
            // "Don't choose at random" in the info box dims the item; the game reads it from Player.cfg.
            else if (NotRandom(n)) parts.Add("not picked at random");
            return TextUtil.Join(parts.ToArray());
        }

        private static bool NotRandom(Node item)
        {
            string file = NodeUtil.GetString(item, "fileName");
            if (string.IsNullOrEmpty(file)) return false;
            try { return PlayerValue.Bool("never-" + file); }
            catch { return false; }
        }

        public static Godot.Collections.Dictionary StoryDict(Node n)
        {
            int index = NodeUtil.GetInt(n, "index", 0);
            if (index <= 0) return null;
            bool mission = n.GetParent()?.Name == "MissionContents";
            var glue = Controller.Owner?.GetNodeOrNull<ScriptManagerGlue>("/root/ScriptManager");
            if (glue == null) return null;
            Godot.Collections.Array list = mission ? glue.AllJobs() : glue.AllUnderworlds();
            return index - 1 < list.Count ? list[index - 1].AsGodotDictionary() : null;
        }

        private static string StoryInfo(Node n)
        {
            try
            {
                var d = StoryDict(n);
                if (d == null) return "Picked at random from the unlocked ones.";
                string Get(string k) => d.ContainsKey(k) ? TextUtil.ForSpeech(d[k].AsString()) : "";
                return TextUtil.Join(Get("label"), Get("summary"), Get("author"), Get("artists"), Get("warning"), Get("stats"),
                    d.ContainsKey("neverRandom") && d["neverRandom"].AsBool() ? "Never picked at random" : "");
            }
            catch (Exception ex)
            {
                Log.Exception("StoryInfo", ex);
                return "";
            }
        }

        // ----- top bar -----

        private static void InfobarItem(Node n, List<Item> items)
        {
            string name = n.Name;
            if (n is TextureRect) return; // logos, supporter seal: decoration
            if (name == "Contextual" || name == "Insight")
            {
                items.Add(new Item
                {
                    Kind = ItemKind.Text,
                    Source = n,
                    Live = () => name == "Insight" ? GameInfo.InsightText() : ContextualText(n),
                    Group = "Top bar",
                    Detail = () => name == "Insight" ? "" : TextUtil.ForSpeech(GameInfo.Tr((Game.current != null && ((int)Game.current.phase & 4) != 0) ? "TT-Connections" : "TT-Flashbacks")),
                });
                return;
            }
            if (n is BaseButton b)
            {
                if (!ItemCollector.IsReachable(b)) return;
                Item item = ItemCollector.ControlItem(b);
                bool onInfoBar = false;
                for (Node p = n.GetParent(); p != null; p = p.GetParent())
                    if (p.Name == "InfoBar") onInfoBar = true;
                item.Group = onInfoBar ? "Top bar" : null;
                if (name == "InventoryButton")
                    item.Live = () => TextUtil.Join("Inventory", TextUtil.Count(Game.current?.itemsRemaining ?? 0, "item"));
                else if (name == "UnderworldButton")
                    item.Text = "Underworld";
                else if (name == "MenuButton" || name == "Options")
                    item.Text = "Options";
                items.Add(item);
            }
        }

        private static string ContextualText(Node n)
        {
            Game g = Game.current;
            if (g == null) return "";
            int phase = (int)g.phase;
            if ((phase & 4) != 0) return TextUtil.Count(g.connections, "connection");
            if ((phase & 8) != 0) return TextUtil.Count(g.flashbacksRemaining, "flashback");
            return NodeUtil.Text(n.GetNodeOrNull("%ContextualValue"));
        }

        // ----- face picker -----

        private static void Faces(Node picker, List<Item> items)
        {
            Node contents = picker.GetNodeOrNull("%Contents");
            if (contents == null) return;
            int i = 0;
            int total = 0;
            foreach (Node fb in contents.GetChildren()) if (fb.GetNodeOrNull<Button>("Button") != null) total++;
            foreach (Node fb in contents.GetChildren())
            {
                Button b = fb.GetNodeOrNull<Button>("Button");
                if (b == null) continue;
                i++;
                int number = i;
                string face = FaceName(fb);
                items.Add(new Item
                {
                    Kind = ItemKind.Button,
                    Target = b,
                    Source = fb,
                    Live = () => TextUtil.Join("Face " + number + " of " + total, FaceDescription(face), b.Disabled ? "chosen" : ""),
                    Group = "Faces",
                });
            }
        }

        private static string FaceName(Node faceButton)
        {
            var tex = faceButton.GetNodeOrNull<TextureRect>("Face")?.Texture;
            string path = tex?.ResourcePath ?? "";
            int slash = path.LastIndexOf('/');
            string file = slash >= 0 ? path.Substring(slash + 1) : path;
            int dot = file.IndexOf('.');
            return dot > 0 ? file.Substring(0, dot) : file;
        }

        // The artists' notes on the portraits that describe what they show (Data/Faces.def).
        private static readonly Dictionary<string, string> FaceNotes = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            { "Portrait1", "brown hat" }, { "Portrait2", "red hat" }, { "Portrait3", "blue headband" },
            { "Portrait4", "yellow headscarf" }, { "Portrait5", "looking over the shoulder" }, { "Portrait6", "blue hat" },
            { "Portrait7", "dark skin" }, { "Portrait8", "blond" }, { "Portrait9", "grey hair" },
            { "Portrait10", "blue headscarf" }, { "Portrait20", "hood" }, { "Portrait24", "glasses" },
        };

        private static string FaceDescription(string face) =>
            face != null && FaceNotes.TryGetValue(face, out string note) ? note : "";
    }
}
