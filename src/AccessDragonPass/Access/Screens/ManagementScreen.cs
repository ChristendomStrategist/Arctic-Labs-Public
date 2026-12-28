using System;
using System.Collections.Generic;
using AccessDragonPass.Input;
using AccessDragonPass.Ui;

namespace AccessDragonPass.Access.Screens
{
    /// <summary>
    /// Every management screen (Clan, Farming, Magic, Relations, Trade, War,
    /// Map, Lore, Saga, Controls) shares a frame: the menu down the left
    /// (season, year, clan name and one button per screen, in MenuHolder), and
    /// a bottom panel (CCBottomView) with a blessings list, the six resource
    /// counts and the advisors. The screen's own content comes first in the
    /// focus order, then the bottom panel, then the menu.
    /// </summary>
    internal class ManagementScreen : ScreenHandler
    {
        /// <summary>Ctrl+1..9, Ctrl+0: menu buttons in screen order.</summary>
        protected static readonly string[] MenuButtons =
        {
            "MHButClan", "MHButFarming", "MHButMagic", "MHButRelations", "MHButTrade",
            "MHButWar", "MHButMap", "MHButLore", "MHButSaga", "MHButControls",
        };

        private static readonly Dictionary<string, string> Titles = new Dictionary<string, string>
        {
            ["ClanController"] = "Clan",
            ["FoodController"] = "Farming",
            ["MagicController"] = "Magic",
            ["RelationsController"] = "Relations",
            ["TradeController"] = "Trade",
            ["WarController"] = "War",
            ["MapController"] = "Map",
            ["LoreController"] = "Lore",
            ["SagaController"] = "Saga",
            ["ControlsController"] = "Controls",
        };

        private static readonly Dictionary<string, int> MenuIndex = new Dictionary<string, int>
        {
            ["ClanController"] = 0, ["FoodController"] = 1, ["MagicController"] = 2, ["RelationsController"] = 3,
            ["TradeController"] = 4, ["WarController"] = 5, ["MapController"] = 6, ["LoreController"] = 7,
            ["SagaController"] = 8, ["ControlsController"] = 9,
        };

        private DateTime _seasonConfirmUntil;

        public static bool IsManagement(ScreenContext ctx) => ctx.Active?.Find(n => n.Shown && n.NameIs("MenuHolder")) != null;

        public override string Title(ScreenContext ctx)
        {
            string title = Titles.TryGetValue(ctx.Id, out string t) ? t : base.Title(ctx);
            // A new season arrived with this screen: say it first, as part of the announcement.
            string news = _seasonNews;
            _seasonNews = null;
            return news == null ? title : TextUtil.Join(Loc.Get("season_changed", news), title);
        }

        public override bool AutoReadParagraphs => true;

        /// <summary>The screen's own content: everything except the menu and the bottom panel.</summary>
        protected virtual List<Item> ContentItems(ScreenContext ctx)
        {
            var items = new List<Item>();
            if (ctx.Active == null) return items;
            foreach (var layerChild in ctx.Active.Children)
                foreach (var el in Walkable(layerChild))
                    items.AddRange(ItemBuilder.Build(el));
            return items;
        }

        /// <summary>The top-level pieces of the controller, minus the shared frame.</summary>
        protected static IEnumerable<UiNode> Walkable(UiNode controllerRoot)
        {
            foreach (var c in controllerRoot.Children)
            {
                if (c.NameIs("MenuHolder") || c.NameIs("CCBottomView")) continue;
                yield return c;
            }
        }

        public override List<Item> BuildItems(ScreenContext ctx)
        {
            var items = ContentItems(ctx);
            items.AddRange(BottomItems(ctx));
            items.AddRange(MenuItems(ctx));
            return items;
        }

        protected virtual List<Item> BottomItems(ScreenContext ctx)
        {
            var items = new List<Item>();
            var bottom = ctx.Find("CCBottomView");
            if (bottom == null) return items;
            foreach (var c in bottom.Children)
            {
                if (c.NameIs("SacredGridLabels"))
                {
                    string stats = Stats(ctx);
                    if (!string.IsNullOrEmpty(stats)) items.Add(new Item { Kind = ItemKind.Text, Label = stats, Key = "stats", Node = c });
                    continue;
                }
                if (c.Find(n => n.Class == "AdviceView") != null)
                {
                    string advice = Advice.Current(c);
                    if (advice != null) items.Add(new Item { Kind = ItemKind.Text, Label = advice, Key = "advice", Node = c });
                    continue;
                }
                items.AddRange(ItemBuilder.Build(c));
            }
            return items;
        }

        protected static List<Item> MenuItems(ScreenContext ctx)
        {
            var items = new List<Item>();
            var menu = ctx.Find("MenuHolder");
            if (menu == null) return items;
            string season = SeasonLine(ctx);
            if (season.Length > 0) items.Add(new Item { Kind = ItemKind.Text, Label = season, Key = "season", Node = menu });
            var wheel = ctx.Find("MHSeasonWheel");
            if (wheel != null)
            {
                var it = ItemBuilder.ForControl(wheel);
                if (it != null) { it.Label = Loc.Get("end_season"); items.Add(it); }
            }
            foreach (string b in MenuButtons)
            {
                var n = menu.Find(x => x.Shown && x.NameIs(b));
                var it = n == null ? null : ItemBuilder.ForControl(n);
                if (it != null) items.Add(it);
            }
            return items;
        }

        /// <summary>"Sea Season 1330, Anmangarn clan".</summary>
        public static string SeasonLine(ScreenContext ctx)
        {
            string season = TextUtil.Join(ctx.Find("MHStorm")?.Text, ctx.Find("MHSeason")?.Text).Replace(". ", " ");
            string year = ctx.Find("MHData")?.Text;
            string clan = ctx.Find("MHPlayerName")?.Text;
            return TextUtil.Join(TextUtil.Join(season, year).Replace(". ", " "), string.IsNullOrEmpty(clan) ? null : Loc.Get("clan_name", clan));
        }

        /// <summary>The six resource counts from the bottom panel.</summary>
        public static string Stats(ScreenContext ctx)
        {
            var labels = ctx.Find("SacredGridLabels");
            if (labels == null) return null;
            var parts = new List<string>();
            foreach (var q in labels.Children)
                if (q.Shown && q.Class == "QuantityLabel") parts.Add(q.AllText().Replace(":.", ""));
            return string.Join(", ", parts);
        }

        public override int InitialFocus(ScreenContext ctx, List<Item> items) => items.Count > 0 ? 0 : -1;

        private static string _season;
        private static string _seasonNews;

        /// <summary>A new year is starting (Sacred Time): say the season on the next management screen, whatever it was before.</summary>
        public static void ExpectNewSeason() => _season = "";

        /// <summary>
        /// Say the new season: with the screen announcement when the season's
        /// events brought you back to a screen, on its own when a season that
        /// ends without events leaves you on the same screen.
        /// </summary>
        public override void Tick(ScreenContext ctx, AccessController ac)
        {
            string season = SeasonLine(ctx);
            if (string.IsNullOrEmpty(season)) return;
            if (_season != null && season != _season)
            {
                if (ac.AnnouncePending) _seasonNews = season;
                else Speech.Queue(Loc.Get("season_changed", season));
            }
            _season = season;
        }

        /// <summary>Management screens are not questions: number keys are not answers here.</summary>
        public override List<Item> Choices(ScreenContext ctx, List<Item> items) => new List<Item>();

        public override bool HandleKey(ScreenContext ctx, AccessController ac, KeyPress key)
        {
            // Ctrl+1..9, Ctrl+0: jump to a management screen.
            if (key.Ctrl && !key.Alt && !key.Shift && (key.Digit > 0 || key.Vk == 0x30 || key.Vk == 0x60))
            {
                int index = key.Digit > 0 ? key.Digit - 1 : 9;
                PressMenu(ctx, index);
                return true;
            }
            if (key.Vk == 0x09 && key.Ctrl)                                   // Ctrl+Tab / Ctrl+Shift+Tab
            {
                int current = MenuIndex.TryGetValue(ctx.Id, out int i) ? i : -1;
                int next = current < 0 ? 0 : (current + (key.Shift ? MenuButtons.Length - 1 : 1)) % MenuButtons.Length;
                PressMenu(ctx, next);
                return true;
            }
            if (key.Is(0x71))                                                 // F2
            {
                Speech.Say(TextUtil.Join(SeasonLine(ctx), Stats(ctx), Reputation.Describe()));
                return true;
            }
            if (key.Is(0x53))                                                 // S: end the season (press twice)
            {
                if (DateTime.Now > _seasonConfirmUntil)
                {
                    _seasonConfirmUntil = DateTime.Now.AddSeconds(3);
                    Speech.Say(Loc.Get("end_season_confirm"));
                }
                else
                {
                    _seasonConfirmUntil = DateTime.MinValue;
                    var wheel = ctx.Find("MHSeasonWheel");
                    if (wheel != null) Actions.Click(wheel);
                }
                return true;
            }
            if (key.Is(0x70))                                                 // F1: the game's manual
            {
                var manual = ctx.Find("MHButManual");
                if (manual != null) Actions.Click(manual);
                return true;
            }
            return false;
        }

        private static void PressMenu(ScreenContext ctx, int index)
        {
            if (index < 0 || index >= MenuButtons.Length) return;
            var b = ctx.Find(MenuButtons[index]);
            if (b == null) { Speech.Say(Loc.Get("nothing")); return; }
            Actions.Click(b);
        }

        public override string Help(ScreenContext ctx) => Loc.Get("help_management");
    }
}
