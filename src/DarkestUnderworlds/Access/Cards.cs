using System;
using System.Collections.Generic;
using Godot;
using gih;

namespace DarkestUnderworlds.Access
{
    /// <summary>Tiles, situations and bags of the challenge (card) game.</summary>
    internal static class Cards
    {
        // Challenge.Zone values as the UI dictionary carries them in "z".
        public const int ZoneHand = 3;
        public const int ZoneSituationDiscarded = 4;
        public const int ZoneSituation = 6;

        public static Godot.Collections.Dictionary State(Node sprite)
        {
            Variant v = NodeUtil.GetProp(sprite, "currentState");
            return v.VariantType == Variant.Type.Dictionary ? v.AsGodotDictionary() : null;
        }

        public static bool IsSituation(Node sprite) => NodeUtil.HasScript(sprite, "SituationSprite");

        public static void AddCardItem(Node n, List<Item> items)
        {
            var d = State(n);
            if (d == null || !d.ContainsKey("id")) return;
            Button b = n.GetNodeOrNull<Button>("Button");
            bool situation = IsSituation(n);
            items.Add(new Item
            {
                Kind = ItemKind.Card,
                Target = b != null && b.Visible && ItemCollector.IsReachable(b) ? b : null,
                Source = n,
                Live = () => CardText(n, false),
                Detail = () => CardText(n, true),
                Group = situation ? "Situations" : "Tiles",
            });
        }

        /// <summary>
        /// A tile or situation as the player sees it: title, who acts, corner symbol, rules text,
        /// then its state and (with an Insight in use) the odds. D adds the flavor text.
        /// </summary>
        public static string CardText(Node n, bool full)
        {
            var d = State(n);
            if (d == null) return NodeUtil.Text(n.GetNodeOrNull("%Title"));
            string Get(string k) => d.ContainsKey(k) ? TextUtil.ForSpeech(d[k].AsString()) : "";
            bool situation = IsSituation(n);
            string title = Get("title");
            var parts = new List<string> { title };
            if (!situation && d.ContainsKey("actor"))
            {
                // Trait tiles already name their owner ("Aria is Robust").
                string who = GameInfo.PersonName(GameInfo.TeamMember(d["actor"].AsInt32()));
                if (who.Length > 0 && title.IndexOf(who, StringComparison.OrdinalIgnoreCase) < 0) parts.Add(who);
            }
            string mechanics = Get("mechanics");
            if (d.ContainsKey("flags"))
            {
                // The rules text often says it already ("Must win"); don't say it twice.
                foreach (string flag in FlagWords(d["flags"].AsInt32()).Split(new[] { ", " }, StringSplitOptions.RemoveEmptyEntries))
                    if (mechanics.IndexOf(flag, StringComparison.OrdinalIgnoreCase) < 0) parts.Add(flag);
            }
            if (full) parts.Add(Get("flavor"));
            parts.Add(mechanics);

            bool playing = ChallengeText.Current?.phase == Challenge.Phase.Playing;
            if (d.ContainsKey("selected")) parts.Add(playing ? "selected" : "in play");
            if (playing && d.ContainsKey("disabled")) parts.Add("can't be chosen now");
            if (d.ContainsKey("vs") && !d.ContainsKey("disabled") && GlueInsightActive())
                parts.Add(OddsWords(d["vs"].AsInt32()));
            return TextUtil.Join(parts.ToArray());
        }

        private static bool GlueInsightActive()
        {
            try { return GameInfo.Glue?.InsightActive() ?? false; } catch { return false; }
        }

        public static string FlagWords(int flags)
        {
            var words = new List<string>();
            if ((flags & 0x2) != 0 || (flags & 0x200) != 0) words.Add("crisis");
            if ((flags & 0x8) != 0) words.Add("must win");
            if ((flags & 0x10000) != 0) words.Add("gateway");
            if ((flags & 0x8000) != 0) words.Add("one use");
            return string.Join(", ", words);
        }

        /// <summary>
        /// The odds preview shows 9 pips, colored ones are wins; the game's modifier shifts them
        /// (see OddsPreview.gd: clamp(modifier, -2, 3)).
        /// </summary>
        public static string OddsWords(int modifier)
        {
            int wins = WinningPips(Math.Clamp(modifier, -2, 3));
            return "odds " + wins + " in 9";
        }

        /// <summary>Counts the pips OddsPreview.positionPips colors as wins for a clamped modifier.</summary>
        public static int WinningPips(int m)
        {
            // Replays OddsPreview.positionPips: pips left of center (x &lt;= center) are wins.
            const float size = 9f, spacing = size * 2f;
            float centerX = 0f;
            int eff = -m + 1;
            float left = centerX - spacing * 3 + eff * spacing + size;
            int wins = 0;
            for (int i = 0; i < 9; i++)
            {
                float x = left - size / 2f;
                if (!(x > centerX)) wins++;
                switch (i)
                {
                    case 0: left += spacing; break;
                    case 2: left += spacing; break;
                    case 5: left += spacing; break;
                    case 7: left += spacing; break;
                }
            }
            return wins;
        }

        // ----- bags -----

        public static void AddBagItem(Node n, List<Item> items)
        {
            if (n is not TextureButton b) return;
            items.Add(new Item
            {
                Kind = ItemKind.Button,
                Target = ItemCollector.IsReachable(b) ? b : null,
                Source = n,
                Live = () => BagText(b),
                Group = "Bags",
            });
        }

        public static string BagText(TextureButton b)
        {
            string id = b.Name.ToString();
            string name = id switch
            {
                "HeroDeck" => "Hero Bag",
                "TeamDeck" => "Team Bag",
                "StoryDeck" => "Story Bag",
                _ => ItemCollector.Humanize(b.Name),
            };
            // How many tiles are left in it (the screen shows them piled on the bag). Story tiles
            // fly in without joining the drawn pile, so count from the challenge itself.
            int count = BagCount(id);
            if (count < 0 && NodeUtil.HasScript(b.GetParent(), "DeckContainer")) count = NodeUtil.GetInt(b.GetParent(), "pile", -1);
            string tip = ItemCollector.Tip(b);
            string key = b.Shortcut != null && !b.Disabled ? "key " + b.Shortcut.GetAsText() : "";
            string state = !b.Disabled ? "" : count == 0 ? "empty" : "can't draw now";
            return TextUtil.Join(name, count >= 0 ? TextUtil.Count(count, "tile") : "", tip != name ? tip : "", key, state);
        }

        private static int BagCount(string id)
        {
            Challenge c = ChallengeText.Current;
            if (c == null) return -1;
            try
            {
                return id switch
                {
                    "HeroDeck" => c.deck?.Count ?? -1,
                    "TeamDeck" => c.teamDeck?.Count ?? -1,
                    "StoryDeck" => c.storyDeck?.Count ?? -1,
                    _ => -1,
                };
            }
            catch { return -1; }
        }
    }
}

