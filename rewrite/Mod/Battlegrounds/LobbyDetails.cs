using System;
using System.Collections.Generic;
using System.Linq;
using Hearthstone.DataModels;
using HearthstoneAccess.Core;
using Stat = GameSaveKeySubkeyId;

namespace HearthstoneAccess
{
    internal partial class BattlegroundsScreen
    {
        private void OpenShop()
        {
            var display = Lobby;
            if (display?.GetBaconLobbyDataModel()?.ShopOpen == true)
                display.OpenBattlegroundsShop();
            else
                Ui.Output(this, GameStrings.Get("GLUE_STORE_CLOSED_BUTTON_TEXT"));
        }

        private const string Info = "GLUE_BACON_INFO_POPUP_";

        private string RuleTitle()
        {
            var title = GameStrings.Get(Info + "TITLE");
            return !m_duos && Lobby?.GetBaconLobbyDataModel()?.HasNewRules == true
                ? SpokenText.CombineWordsWithComma(title, CommonWords.COLLECTION_CARD_NEW) : title;
        }

        private void OpenRules()
        {
            Lobby?.InfoButtonRelease(null);
            string suffix = m_duos ? "_DUOS" : "";
            var pages = new List<UiTextLines>
            {
                new UiTextLines(this, SpokenText.CombineSentences(RuleTitle(), GameStrings.Get(Info + "SUMMARY" + suffix)))
            };
            void AddPage(string key, string variant, params (int index, string words)[] controls)
            {
                var tips = GameStrings.Get(Info + key + "_TIPS" + variant);
                var rows = tips.Replace("\\n", "\n").Split('•').Select(SpokenText.Tidy).Where(t => !string.IsNullOrWhiteSpace(t)).ToList();
                foreach (var control in controls)
                {
                    if (control.index >= rows.Count) continue;
                    var rule = rows[control.index];
                    int colon = rule.IndexOfAny(new[] { ':', '：' });
                    rows[control.index] = colon < 0 ? SpokenText.CombineSentences(rule, control.words)
                        : rule.Substring(0, colon + 1) + " " + control.words;
                }
                rows.Insert(0, GameStrings.Get(Info + key));
                pages.Add(new UiTextLines(this, rows));
            }
            AddPage("RECRUIT", suffix,
                (1, Text.Get("ACCESSIBILITY_REWRITE_BG_RULE_BUY", "Press {0} on a minion in the Tavern. Costs 3 gold", KeyBinding.CONFIRM)),
                (2, Text.Get("ACCESSIBILITY_REWRITE_BG_RULE_SELL", "Press {0} twice on a friendly minion to gain 1 gold", KeyBinding.CONFIRM)),
                (7, Text.Get("ACCESSIBILITY_REWRITE_BG_RULE_MOVE", "Press {0} on your minion, choose a place with the arrows and press {1}", KeyBinding.SPACE, KeyBinding.CONFIRM)));
            AddPage("COMBAT", suffix);
            if (m_duos)
            {
                AddPage("DUOS_RULES", "",
                    (2, Text.Get("ACCESSIBILITY_REWRITE_BG_RULE_PORTAL", "Press {0} to switch between your board and your teammate's", KeyBinding.BATTLEGROUNDS_DUOS_SWITCH_TO_TEAMMATES_BOARD)),
                    (3, Text.Get("ACCESSIBILITY_REWRITE_BG_RULE_PASS", "Press {0} twice on a card in hand. Costs 1 gold", KeyBinding.SPACE)),
                    (4, Text.Get("ACCESSIBILITY_REWRITE_BG_RULE_PING", "Press {0} for a check, {1} for a cross, {2} for a portal or {3} for a question", KeyBinding.BATTLEGROUNDS_DUOS_PING_CHECK, KeyBinding.BATTLEGROUNDS_DUOS_PING_CROSS, KeyBinding.BATTLEGROUNDS_DUOS_PING_WARP, KeyBinding.BATTLEGROUNDS_DUOS_PING_QUESTION)));
            }
            AddPage("FORMING_PARTY", suffix, (3, Text.Get("ACCESSIBILITY_REWRITE_BG_RULE_SWAP", "The leader can use {0} in the party list to rearrange teams of three or more players", KeyBinding.SPACE)));
            m_rules = new UiList<UiTextLines>(this, pages);
            m_rules.SetGoBackAction(ReadMenu);
            m_state = State.Rules;
            m_rules.StartReading();
        }

        // The lobby model always supplies Solos finishes, even when the displayed rating
        // belongs to Duos. Use the same saved record as the game's full statistics page.
        private sealed class LobbyStats : UiItem
        {
            private readonly BattlegroundsScreen m_screen;
            private GameSaveKeyId m_page;
            private List<string> m_details;

            internal LobbyStats(BattlegroundsScreen screen) : base(screen, 2) => m_screen = screen;
            internal override bool RefreshOnRepeat => true;

            internal void Summary()
            {
                foreach (string line in GetLines().Take(3)) Ui.Output(m_screen, line);
            }

            private long Number(Stat key)
            {
                GameSaveDataManager.Get().GetSubkeyValue(m_page, key, out long value);
                return value;
            }

            private List<long> Values(Stat key)
            {
                GameSaveDataManager.Get().GetSubkeyValue(m_page, key, out List<long> values);
                return values ?? new List<long>();
            }

            internal override List<string> GetLines()
            {
                var display = m_screen.Lobby;
                var model = display?.GetBaconLobbyDataModel();
                if (model == null) return new List<string> { CommonWords.GLOBAL_PLEASE_WAIT };
                bool duo = model.BattlegroundsInDuosMode;
                var page = duo ? GameSaveKeyId.BACON_DUOS : GameSaveKeyId.BACON;
                if (page != m_page) m_details = null;
                m_page = page;
                bool ready = GameSaveDataManager.Get().IsDataReady(page);
                string Counter(Stat key, int solo) => !duo ? solo.ToString() : ready ? Number(key).ToString() : CommonWords.GLOBAL_PLEASE_WAIT;
                var result = new List<string>
                {
                    SpokenText.CombineWordsWithColon(GameStrings.Get("GLUE_BACON_FIRST_PLACE_LABEL"), Counter(Stat.BACON_FIRST_PLACE_FINISHES, model.FirstPlaceFinishes)),
                    SpokenText.CombineWordsWithColon(GameStrings.Get(duo ? "GLUE_BACON_TOP_2_LABEL" : "GLUE_BACON_TOP_4_LABEL"), Counter(Stat.BACON_TOP_4_FINISHES, model.Top4Finishes)),
                    SpokenText.CombineWordsWithColon((RatingMode(duo) + " " + GameStrings.Get("GLUE_BACON_RATING_LABEL")).Trim(), model.Rating.ToString())
                };
                if (ready) result.AddRange(m_details ??= Details(display, duo));
                return result;
            }

            private static string Name(string card) => string.IsNullOrEmpty(card) ? null : DefLoader.Get()?.GetEntityDef(card)?.GetName();
            private static string Name(long id) => id > 0 ? Name(GameUtils.TranslateDbIdToCardId((int)id)) : null;

            private List<string> Details(BaconDisplay display, bool duo)
            {
                var lines = new List<string>();
                void Add(string key, object value) => lines.Add(SpokenText.CombineWordsWithColon(GameStrings.Get("GLUE_BACON_STATS_LABEL_" + key), value.ToString()));
                Add("TRIPLES", Number(Stat.BACON_TRIPLES_CREATED));
                Add("UPGRADES", Number(Stat.BACON_TAVERN_UPGRADES));
                Add("MINIONS_DESTROYED", Values(Stat.BACON_MINIONS_KILLED_COUNT).Sum());
                Add(duo ? "TEAMS_ELIMINATED" : "PLAYERS_ELIMINATED", Values(Stat.BACON_HEROES_KILLED_COUNT).Sum());
                Add("DAMAGE_ONE_TURN", Number(Stat.BACON_MOST_DAMAGE_ONE_TURN));
                Add("WIN_STREAK", Number(Stat.BACON_LONGEST_COMBAT_WIN_STREAK));
                if (duo)
                {
                    Add("CARDS_PASSED", Number(Stat.BACON_CARDS_PASSED));
                    Add("PINGS_SENT", Number(Stat.BACON_PINGS_SENT));
                }
                long seconds = Number(Stat.BACON_TIME_PLAYED);
                Add("TIME_PLAYED", seconds < 3600 ? GameStrings.Format("GLUE_BACON_STATS_VALUE_MINUTES_PLAYED", seconds / 60)
                    : GameStrings.Format("GLUE_BACON_STATS_VALUE_HOURS_PLAYED", seconds / 3600));
                var big = Values(Stat.BACON_LARGEST_MINION_ATTACK_HEALTH);
                if (big.Count >= 3) Add("BIGGEST_MINION", $"{Name(big[0])} {big[1]}/{big[2]}");
                void Top(string label, Stat cards, Stat amounts)
                {
                    var ids = Values(cards);
                    var counts = Values(amounts);
                    if (ids.Count == 0 || ids.Count != counts.Count) return;
                    var items = Enumerable.Range(0, ids.Count).OrderByDescending(i => counts[i]).Take(5)
                        .Select(i => (name: Name(ids[i]), count: counts[i])).Where(x => !string.IsNullOrEmpty(x.name))
                        .Select(x => $"{x.name} {x.count}").ToList();
                    if (items.Count > 0) Add(label, string.Join(", ", items));
                }
                Top("TOP_5_HEROES_WINS", Stat.BACON_HEROES_WON_WITH, Stat.BACON_HEROES_WON_WITH_COUNT);
                Top("TOP_5_HEROES_GAMES", Stat.BACON_HEROES_PICKED, Stat.BACON_HEROES_PICKED_COUNT);
                Top("MOST_PURCHASED_MINIONS", Stat.BACON_BOUGHT_MINIONS, Stat.BACON_BOUGHT_MINIONS_COUNT);
                var places = Values(Stat.BACON_PAST_GAME_PLACES);
                if (places.Count == 0) return lines;
                var games = places.Take(5).Select(p => new BaconPastGameStatsDataModel { Place = (int)p }).ToList();
                var anomalies = Values(Stat.BACON_PAST_GAME_ANOMALY);
                try
                {
                    Reflect.Call(display, "InitializePastGameStatsPageData", games, m_page, false);
                    if (duo) Reflect.Call(display, "InitializePastGameStatsPageData", games, m_page, true);
                }
                catch (Exception e)
                {
                    // An older history may have placements but incomplete card data.
                    ModLog.Detail("Incomplete Battlegrounds history " + (e.InnerException ?? e).GetType().Name);
                }
                lines.Add(GameStrings.Get("GLUE_BACON_STATS_LABEL_LAST_5_ROSTERS"));
                for (int i = games.Count - 1; i >= 0; i--)
                {
                    var g = games[i];
                    var place = GameStrings.Get("GAMEPLAY_END_OF_GAME_PLACE_" + g.Place);
                    var anomaly = Name(anomalies.ElementAtOrDefault(i - Math.Max(0, places.Count - anomalies.Count)));
                    lines.Add(SpokenText.CombineSentences(place, anomaly ?? ""));
                    Board(lines, g.HeroName ?? Name(g.Hero?.CardId), g.Minions, g.Trinket1, g.Trinket2);
                    if (duo && g.TeammateHero != null)
                        Board(lines, Text.Get("ACCESSIBILITY_REWRITE_BG_HISTORY_PARTNER", "Teammate {0}", g.TeammateHeroName ?? Name(g.TeammateHero.CardId)),
                            g.TeammateMinions, g.TeammateTrinket1, g.TeammateTrinket2);
                }
                return lines;
            }

            private static void Board(List<string> lines, string hero, IEnumerable<CardDataModel> minions, params CardDataModel[] trinkets)
            {
                if (string.IsNullOrEmpty(hero)) return;
                var cards = new List<string>();
                foreach (var card in minions ?? Enumerable.Empty<CardDataModel>())
                {
                    string name = Name(card?.CardId);
                    if (string.IsNullOrEmpty(name)) continue;
                    if (card.Premium == TAG_PREMIUM.GOLDEN) name = Words.Format(WordKey.BATTLEGROUNDS_GAMEPLAY_READ_CARD_PREMIUM_GOLDEN, name);
                    cards.Add($"{name} {card.Attack}/{card.Health}");
                }
                lines.Add(cards.Count == 0 ? hero : SpokenText.CombineWordsWithColon(hero, string.Join(", ", cards)));
                var items = trinkets.Select(t => Name(t?.CardId)).Where(t => !string.IsNullOrEmpty(t)).ToList();
                if (items.Count > 0) lines.Add(SpokenText.CombineWordsWithColon(Words.Get(WordKey.BATTLEGROUNDS_GAMEPLAY_ZONE_PLAYER_TRINKETS), string.Join(", ", items)));
            }
        }
    }
}
