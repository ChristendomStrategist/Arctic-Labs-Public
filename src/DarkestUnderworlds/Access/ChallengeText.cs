using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Godot;
using gih;

namespace DarkestUnderworlds.Access
{
    /// <summary>Reading the challenge (card game) board.</summary>
    internal static class ChallengeText
    {
        public static Challenge Current => Game.current?.challenge;

        public static string Score()
        {
            Challenge c = Current;
            if (c == null) return "";
            return TextUtil.Join("Wins " + c.wins + " of " + c.progressGoal, "losses " + c.losses + " of " + c.maxStrikes,
                "round " + c.rounds);
        }

        /// <summary>The two random factors of the last play, as the dice next to the score show them.</summary>
        public static string Dice()
        {
            Challenge c = Current;
            if (c == null || c.positiveRandom <= 0) return "";
            return "dice plus " + c.positiveRandom + ", minus " + c.negativeRandom;
        }

        /// <summary>Situation sprites, top to bottom.</summary>
        public static List<Node> SituationSprites(Node cardGame)
        {
            var list = new List<Node>();
            if (cardGame == null) return list;
            foreach (Node n in cardGame.GetChildren())
                if (NodeUtil.HasScript(n, "SituationSprite") && NodeUtil.IsShown(n) && !n.IsQueuedForDeletion())
                {
                    var d = Cards.State(n);
                    if (d != null && d.ContainsKey("z") && d["z"].AsInt32() == Cards.ZoneSituation) list.Add(n);
                }
            return list.OrderBy(n => ((Control)n).GlobalPosition.Y).ToList();
        }

        /// <summary>Tiles in hand in reading order: top row left to right, then bottom row.</summary>
        public static List<Node> HandSprites(Node cardGame)
        {
            var list = new List<Node>();
            if (cardGame == null) return list;
            foreach (Node n in cardGame.GetChildren())
                if (NodeUtil.HasScript(n, "CardSprite") && NodeUtil.IsShown(n) && !n.IsQueuedForDeletion())
                {
                    var d = Cards.State(n);
                    if (d != null && d.ContainsKey("z") && d["z"].AsInt32() == Cards.ZoneHand) list.Add(n);
                }
            return list.OrderBy(n => Math.Round(((Control)n).GlobalPosition.Y / 50.0)).ThenBy(n => ((Control)n).GlobalPosition.X).ToList();
        }

        public static List<TextureButton> BagButtons(Node cardGame, bool shownOnly = true)
        {
            var list = new List<TextureButton>();
            if (cardGame == null) return list;
            foreach (string name in new[] { "HeroDeck", "TeamDeck", "StoryDeck" })
            {
                var b = cardGame.GetNodeOrNull<TextureButton>("%" + name);
                if (b != null && (!shownOnly || NodeUtil.IsShown(b))) list.Add(b);
            }
            return list;
        }

        public static void AddItems(Node cardGame, List<Item> items)
        {
            items.Add(new Item { Kind = ItemKind.Text, Source = cardGame.GetNodeOrNull("%ChallengeInfo") ?? cardGame, Live = Score, Group = "Score" });
            foreach (Node s in SituationSprites(cardGame)) Cards.AddCardItem(s, items);
            foreach (Node t in HandSprites(cardGame)) Cards.AddCardItem(t, items);
            foreach (TextureButton b in BagButtons(cardGame)) Cards.AddBagItem(b, items);
            var insight = cardGame.GetNodeOrNull<TextureButton>("%UseInsight");
            if (insight != null && NodeUtil.IsShown(insight))
            {
                items.Add(new Item
                {
                    Kind = ItemKind.Button,
                    Target = ItemCollector.IsReachable(insight) ? insight : null,
                    Source = insight,
                    Live = () => TextUtil.Join("Use Insight", ItemCollector.Tip(insight), GameInfo.InsightText()),
                    Group = "Bags",
                });
            }
        }

        public static string Situations(Node cardGame)
        {
            var sprites = SituationSprites(cardGame);
            if (sprites.Count == 0) return "No situations.";
            var sb = new StringBuilder();
            int i = 0;
            foreach (Node s in sprites)
            {
                i++;
                if (sb.Length > 0) sb.Append(' ');
                sb.Append("Situation ").Append(i).Append(": ").Append(Cards.CardText(s, false)).Append('.');
            }
            return sb.ToString();
        }

        public static string Hand(Node cardGame)
        {
            var sprites = HandSprites(cardGame);
            if (sprites.Count == 0) return "No tiles in hand.";
            var sb = new StringBuilder();
            foreach (Node s in sprites)
            {
                if (sb.Length > 0) sb.Append(' ');
                sb.Append(Cards.CardText(s, false)).Append('.');
            }
            return sb.ToString();
        }

        public static string Bags(Node cardGame)
        {
            var sb = new StringBuilder();
            foreach (TextureButton b in BagButtons(cardGame, false))
            {
                if (sb.Length > 0) sb.Append(". ");
                sb.Append(Cards.BagText(b));
            }
            return sb.Length == 0 ? "No bags." : sb.ToString();
        }

        /// <summary>The game opens the review of previous plays when the score is clicked.</summary>
        public static void OpenReview(Node cardGame)
        {
            if (cardGame == null) return;
            Variant results = NodeUtil.GetProp(cardGame, "colorResults");
            if (results.VariantType != Variant.Type.Array || results.AsGodotArray().Count == 0)
            {
                Speech.Say("No plays to review yet.");
                return;
            }
            var click = new InputEventMouseButton { Pressed = true, ButtonIndex = MouseButton.Left };
            cardGame.Call("_on_challenge_info_gui_input", click);
        }

        public static void UseInsight(Node cardGame)
        {
            var b = cardGame?.GetNodeOrNull<TextureButton>("%UseInsight");
            if (b == null || !NodeUtil.IsShown(b))
            {
                Speech.Say("No insight to use here.");
                return;
            }
            if (b.Disabled)
            {
                Speech.Say(TextUtil.Join("Can't use insight now", ItemCollector.Tip(b)));
                return;
            }
            b.EmitSignal(BaseButton.SignalName.Pressed);
            Speech.Say("Insight used. Select a tile or a situation, and the other side says its odds.");
        }

        public static void CloseReview(Node review)
        {
            if (review != null && NodeUtil.Valid(review)) review.Call("fadeOut");
        }
    }
}

