using System;
using System.Collections.Generic;
using System.Linq;
using PegasusGame;
using Hearthstone.UI;
using Filter = BattlegroundsMinionGalleryManager.GALLERY_FITLER;
using UnityEngine;
using HearthstoneAccess.Core;

namespace HearthstoneAccess
{
    // The guide follows the gallery's card order and changes its visible filters.
    // Keep a separate read-only index for searches across both tabs.
    class MinionPoolBrowser
    {
        private const int AnyType = -2;
        private const int Spells = -1;

        // A card of the pool, read line by line
        private sealed class PoolCard : UiItem
        {
            private readonly EntityDef m_def;
            private readonly bool m_banned;
            private readonly List<string> m_spellTypes; // the types a Tavern spell goes with in the guide
            internal readonly int Tier;

            internal PoolCard(IUiComponent parent, EntityDef def, int tier, bool banned, List<string> spellTypes) : base(parent)
            {
                m_def = def;
                Tier = tier;
                m_banned = banned;
                m_spellTypes = spellTypes;
            }

            internal bool MatchesSpellType(int type)
            {
                if (type == AnyType || type == (int)TAG_RACE.ALL) return true;
                if (type == (int)TAG_RACE.INVALID) return !m_def.HasBaconSubsetTag();
                return m_def.HasTag(BattlegroundsMinionGalleryManager.GetBaconSubsetTagForFilter(TypeFilters[(TAG_RACE)type]));
            }

            private EntityDef Golden => DefLoader.Get().GetEntityDef(m_def.GetTag(GAME_TAG.BACON_TRIPLE_UPGRADE_MINION_ID), false);

            // (Some are only golden in the guide)
            private bool OnlyGolden => Golden != null && m_def.HasTag(GAME_TAG.ONLY_GOLD_IN_GUIDE);

            internal override List<string> GetLines()
            {
                var def = AsInThisGame(OnlyGolden ? Golden : m_def);
                string name = OnlyGolden ? GoldenName(def) : def.GetName();

                var lines = new List<string>();
                lines.Add(m_banned ? Text.Get("ACCESSIBILITY_REWRITE_BATTLEGROUNDS_POOL_BANNED", "{0}, banned", name) : name);
                lines.Add(Numbers(def));
                CardWords.AddLineIfExists(def.GetCardTextInHand(), lines);
                CardWords.AddLineIfExists(def.GetRaceText(), lines);
                CardWords.AddLineIfExists(SpokenText.HumanizeList(m_spellTypes), lines);
                lines.Add(TierName(Tier));
                return lines;
            }

            // Its golden version, then its related card
            internal override IEnumerable<List<string>> GetPages()
            {
                if (Golden != null && !OnlyGolden)
                {
                    var golden = AsInThisGame(Golden);
                    var lines = new List<string> { GoldenName(golden) + ", " + Numbers(golden) };
                    CardWords.AddLineIfExists(golden.GetCardTextInHand(), lines);
                    yield return lines;
                }
                var related = Related();
                if (related != null)
                {
                    yield return RelatedCards.InBattlegrounds(related, inGuide: true);
                }
            }

            // What a search looks through: the name, the text and the types, as the collection manager's does
            internal bool Matches(string[] words)
            {
                string all = string.Join("\n", new[] { m_def.GetName(), AsInThisGame(m_def).GetCardTextInHand(), m_def.GetRaceText(), string.Join(" ", m_spellTypes) });
                return words.All(word => SearchableString.SearchInternationalText(all, word));
            }

            private static string GoldenName(EntityDef golden) => Words.Format(WordKey.BATTLEGROUNDS_GAMEPLAY_READ_CARD_PREMIUM_GOLDEN, golden.GetName());

            private static string Numbers(EntityDef def) => def.IsMinion()
                ? Words.Format(WordKey.READ_CARD_ATK_HEALTH, def.GetATK(), def.GetHealth())
                : Words.Format(WordKey.BATTLEGROUNDS_GAMEPLAY_READ_CARD_COST, def.GetCost());

            // The card the guide shows next to this one (BattlegroundsMinionGalleryManager.SetBigCard), or null. Also one
            // it only shows in the tavern (a spell or a hero power, which its page has no picture for).
            private EntityDef Related()
            {
                int id = m_def.GetTag(GAME_TAG.BACON_GUIDE_RELATED_CARD);
                if (id == 0)
                {
                    id = m_def.GetTag(GAME_TAG.BACON_EVOLUTION_CARD_ID);
                }
                var def = id != 0 ? DefLoader.Get().GetEntityDef(id, false) : null;
                return def != null ? AsInThisGame(def) : null;
            }

            // The server can change a card's numbers for this game, and some cards have a text of their own for Duos
            private static EntityDef AsInThisGame(EntityDef def)
            {
                bool changed = BattlegroundsMinionGalleryManager.Get().GetServerMinionDataIfDifferent(GameUtils.TranslateCardIdToDbId(def.GetCardId()), out int number1, out int number2, out int tier);
                bool duosText = def.HasTag(GAME_TAG.USE_DUOS_ALT_TEXT_IN_GUIDE) && GameMgr.Get().IsBattlegroundDuoGame();
                if (!changed && !duosText)
                {
                    return def;
                }
                def = def.Clone();
                if (changed)
                {
                    def.SetTag(GAME_TAG.TAG_SCRIPT_DATA_NUM_1, number1);
                    def.SetTag(GAME_TAG.TAG_SCRIPT_DATA_NUM_2, number2);
                    def.SetTag(GAME_TAG.TECH_LEVEL, tier);
                }
                if (duosText)
                {
                    def.SetTag(GAME_TAG.USE_ALTERNATE_CARD_TEXT, 1);
                }
                return def;
            }
        }

        // Also used by the type filter: a minion counts as these types in the pool without being them
        internal static readonly Dictionary<GAME_TAG, TAG_RACE> s_subsetTags = new Dictionary<GAME_TAG, TAG_RACE>
        {
            { GAME_TAG.BACON_SUBSET_BEAST, TAG_RACE.BEAST },
            { GAME_TAG.BACON_SUBSET_DEMON, TAG_RACE.DEMON },
            { GAME_TAG.BACON_SUBSET_DRAGON, TAG_RACE.DRAGON },
            { GAME_TAG.BACON_SUBSET_ELEMENTALS, TAG_RACE.ELEMENTAL },
            { GAME_TAG.BACON_SUBSET_MECH, TAG_RACE.MECHANICAL },
            { GAME_TAG.BACON_SUBSET_MURLOC, TAG_RACE.MURLOC },
            { GAME_TAG.BACON_SUBSET_NAGA, TAG_RACE.NAGA },
            { GAME_TAG.BACON_SUBSET_PIRATE, TAG_RACE.PIRATE },
            { GAME_TAG.BACON_SUBSET_QUILLBOAR, TAG_RACE.QUILBOAR },
            { GAME_TAG.BACON_SUBSET_UNDEAD, TAG_RACE.UNDEAD },
            { GAME_TAG.BACON_SUBSET_ABERRATION, TAG_RACE.ABERRATION },
        };

        private static readonly Dictionary<TAG_RACE, Filter> TypeFilters = new Dictionary<TAG_RACE, Filter>
        {
            { TAG_RACE.INVALID, Filter.FILTER_TYPE_NEUTRAL },
            { TAG_RACE.BEAST, Filter.FILTER_TYPE_BEAST },
            { TAG_RACE.DEMON, Filter.FILTER_TYPE_DEMON },
            { TAG_RACE.DRAGON, Filter.FILTER_TYPE_DRAGON },
            { TAG_RACE.ELEMENTAL, Filter.FILTER_TYPE_ELEMENTAL },
            { TAG_RACE.MECHANICAL, Filter.FILTER_TYPE_MECH },
            { TAG_RACE.MURLOC, Filter.FILTER_TYPE_MURLOC },
            { TAG_RACE.NAGA, Filter.FILTER_TYPE_NAGA },
            { TAG_RACE.PIRATE, Filter.FILTER_TYPE_PIRATE },
            { TAG_RACE.QUILBOAR, Filter.FILTER_TYPE_QUILLBOAR },
            { TAG_RACE.UNDEAD, Filter.FILTER_TYPE_UNDEAD },
            { TAG_RACE.ALL, Filter.FILTER_TYPE_ALL },
            { TAG_RACE.ABERRATION, Filter.FILTER_TYPE_ABERRATION },
        };

        private readonly IUiComponent m_parent;
        private readonly Action m_onClose;
        private readonly BattlegroundsMinionGalleryManager m_gallery;
        private readonly List<int> m_types = new List<int> { AnyType };
        private readonly Dictionary<int, List<PoolCard>> m_rows = new Dictionary<int, List<PoolCard>>();
        private readonly List<PoolCard> m_searchable = new List<PoolCard>();
        private readonly UiMenu m_filters;
        private int m_tier, m_typeIndex;
        private bool m_spells, m_wasVisible, m_closed, m_searching;
        private int Type => m_types[m_typeIndex];
        private UiList<PoolCard> m_cards;
        private List<int> m_rowOfCard;
        private int m_lastRow;
        private const int TierLine = 2, TypeLine = 3;

        internal static MinionPoolBrowser Open(IUiComponent parent, Action onClose)
        {
            var gallery = BattlegroundsMinionGalleryManager.Get();
            try
            {
                if (gallery is null) return Unavailable();
                var pool = gallery.Field<List<BattlegroundsMinionPoolData>>("m_poolData");
                if (pool == null || pool.Count == 0) return Unavailable();
                var button = Reflect.Call(gallery, "GetBattlegroundsButton") as Transform;
                if (button != null && !GameUi.IsOn(button, "DISABLE_TRAY"))
                    return Unavailable();
                var browser = new MinionPoolBrowser(parent, onClose, gallery, pool);
                // Some clients supply the pool before the tray button. The same
                // reader works there without sending events to a missing widget.
                if (button != null) EventFunctions.TriggerEvent(button, "SHOW_TRAY", TriggerEventParameters.Standard);
                browser.m_wasVisible = gallery.Field<bool>("m_guideShown");
                browser.m_filters.StartReading();
                return browser;
            }
            catch (Exception e)
            {
                ModLog.Info("guide: unable to open: " + e);
                return Unavailable();
            }

            MinionPoolBrowser Unavailable()
            {
                UiOutput.AtEdge();
                return null;
            }
        }

        private MinionPoolBrowser(IUiComponent parent, Action onClose, BattlegroundsMinionGalleryManager gallery,
            List<BattlegroundsMinionPoolData> pool)
        {
            m_parent = parent;
            m_onClose = onClose;
            m_gallery = gallery;
            var active = gallery.Field<List<int>>("m_activeMinionTypesInPool");
            if (active != null) m_types.AddRange(active.Where(type => TypeFilters.ContainsKey((TAG_RACE)type)).Distinct());
            m_rows[Spells] = new List<PoolCard>();
            foreach (int type in m_types.Skip(1)) m_rows[type] = new List<PoolCard>();
            foreach (var item in pool)
            {
                if (item == null) continue;
                var def = DefLoader.Get().GetEntityDef(item.CardDBID);
                if (def == null) continue;
                bool spell = item.CardType == (int)TAG_CARDTYPE.BATTLEGROUND_SPELL;
                var subsets = s_subsetTags.Where(s => def.HasTag(s.Key) && m_rows.ContainsKey((int)s.Value)).Select(s => (int)s.Value).ToList();
                var card = new PoolCard(parent, def, item.Tier, item.Banned, spell ? subsets.Select(TypeName).ToList() : new List<string>());
                if (spell) m_rows[Spells].Add(card);
                else
                {
                    var types = item.MinionType.Union(subsets).Where(m_rows.ContainsKey).ToList();
                    if (types.Count == 0) continue;
                    foreach (int type in types) m_rows[type].Add(card);
                }
                m_searchable.Add(card);
            }
            // The client keeps the selection when the tray closes. Its filter
            // mask uses all the bits of an axis for "any" on that axis.
            var flags = gallery.Field<Filter>("m_activeFilters");
            m_spells = (flags & Filter.FILTER_TAVERN_SPELLS) != 0;
            if ((flags & Filter.FILTER_TIER_ANY) != Filter.FILTER_TIER_ANY)
                m_tier = Enumerable.Range(1, 7).FirstOrDefault(t => (flags & TierFilter(t)) != 0);
            if ((flags & Filter.FILTER_TYPE_ANY) != Filter.FILTER_TYPE_ANY)
                m_typeIndex = Math.Max(0, m_types.FindIndex(type => type != AnyType && (flags & TypeFilters[(TAG_RACE)type]) != 0));

            m_filters = new UiMenu(parent, Text.Get("ACCESSIBILITY_REWRITE_GUIDE_NAME", "Guide"), () => Close(true));
            m_filters.AddOption(() => Text.Get("ACCESSIBILITY_REWRITE_GUIDE_COUNT", "Cards, {0}", Visible().Count()), Browse);
            m_filters.AddOption(() => Text.Get("ACCESSIBILITY_REWRITE_GUIDE_TAB", "Tab, {0}",
                GameStrings.Get(m_spells ? "GAMEPLAY_BACON_GUIDE_TAVERN_SPELL_TAB" : "GAMEPLAY_BACON_GUIDE_MINIONS_TAB")), () =>
            {
                m_spells = !m_spells;
                Change(m_spells ? Filter.FILTER_TAVERN_SPELLS : Filter.FILTER_MINIONS);
            });
            m_filters.AddOption(() => Text.Get("ACCESSIBILITY_REWRITE_GUIDE_TIER", "Tier, {0}", m_tier == 0 ? Any : m_tier.ToString()), null);
            m_filters.AddOption(() => Text.Get("ACCESSIBILITY_REWRITE_GUIDE_TYPE", "Type, {0}", TypeName(Type)), null);
        }

        private static string Any => Text.Get("ACCESSIBILITY_REWRITE_GUIDE_ANY", "any");
        private static string TierName(int tier) => Words.Format(WordKey.BATTLEGROUNDS_GAMEPLAY_READ_CARD_TIER, tier);
        private static Filter TierFilter(int tier) => tier == 0 ? Filter.FILTER_TIER_ANY : (Filter)(1 << (tier - 1));
        private static string TypeName(int key) => key == AnyType ? Any
            : key == (int)TAG_RACE.ALL ? GameStrings.Get("GLOBAL_RACE_ALL")
            : key == (int)TAG_RACE.INVALID ? GameStrings.Get("GLOBAL_CLASS_NEUTRAL")
            : GameStrings.GetRaceNameBattlegrounds((TAG_RACE)key);

        // The game builds a limited row of pucks per type, then applies the
        // filters. A multi-type minion can be in several rows but only one search result.
        private IEnumerable<(int Row, PoolCard Card)> Visible()
        {
            int cap = m_gallery.m_maxPucksPerTile;
            foreach (var type in m_spells ? new[] { Spells } : m_types.Skip(1))
            {
                if (!m_spells && Type != AnyType && Type != type) continue;
                var row = m_rows[type];
                int count = cap > 0 ? Math.Min(cap, row.Count) : row.Count;
                for (int i = 0; i < count; i++)
                {
                    var card = row[i];
                    if ((m_tier == 0 || card.Tier == m_tier) && (!m_spells || card.MatchesSpellType(Type)))
                        yield return (type, card);
                }
            }
        }

        internal string GetHelp() => m_cards == null
            ? Text.Get("ACCESSIBILITY_REWRITE_GUIDE_FILTER_KEYS", "Up and Down choose a filter. Enter opens Cards or switches tabs. Left and Right change the tier or type. Tab and Shift + Tab change type from any filter. {0} searches all cards. {1} or {2} closes the guide.", KeyBinding.GLOBAL_FIND, KeyBinding.BACK, KeyBinding.BATTLEGROUNDS_GUIDE)
            : Text.Get("ACCESSIBILITY_REWRITE_GUIDE_CARD_KEYS", "Left and Right move between cards. Up and Down read a card. {0} searches, {1} returns to the filters and {2} closes the guide.", KeyBinding.GLOBAL_FIND, KeyBinding.BACK, KeyBinding.BATTLEGROUNDS_GUIDE);

        internal bool HandleInput()
        {
            bool visible = m_gallery.Field<bool>("m_guideShown");
            if (!ReferenceEquals(m_gallery, BattlegroundsMinionGalleryManager.Get()) || (m_wasVisible && !visible))
            {
                Close(true);
                return false;
            }
            m_wasVisible |= visible;
            if (KeyBinding.BATTLEGROUNDS_GUIDE.IsPressed()) Close(true);
            else if (KeyBinding.GLOBAL_FIND.IsPressed()) AskWhatToFind();
            else if (MatchKeys.AnyDown)
            {
                Close(false);
                return false;
            }
            else if (m_cards == null) FilterInput();
            else if (KeyBinding.BACK.IsPressed())
            {
                m_cards = null;
                m_filters.StartReading(false);
            }
            else if (KeyBinding.READ_NEXT_ITEM.IsPressed()) GoTo(m_cards.GetItemBeingReadIndex() + 1);
            else if (KeyBinding.READ_PREV_ITEM.IsPressed()) GoTo(m_cards.GetItemBeingReadIndex() - 1);
            else if (KeyBinding.READ_FIRST_ITEM.IsPressed()) GoTo(0);
            else if (KeyBinding.READ_LAST_ITEM.IsPressed()) GoTo(m_cards.Count - 1);
            else m_cards.GetItemBeingRead()?.HandlePopupInput();
            return true;
        }

        private void FilterInput()
        {
            int step = KeyBinding.READ_NEXT_VALID_ITEM.IsPressed() ? 1 : KeyBinding.READ_PREV_VALID_ITEM.IsPressed() ? -1 : 0;
            bool tab = step != 0;
            int at = m_filters.GetIndex();
            if (!tab && at >= TierLine) step = KeyBinding.GLOBAL_LEFT.IsPressed() ? -1 : KeyBinding.GLOBAL_RIGHT.IsPressed() ? 1 : 0;
            if (step == 0)
            {
                m_filters.HandlePopupInput();
                return;
            }
            if (!tab && at == TierLine)
            {
                if (m_tier + step < 0 || m_tier + step > 7) UiOutput.AtEdge();
                else Change(TierFilter(m_tier += step));
                return;
            }
            if (m_typeIndex + step < 0 || m_typeIndex + step >= m_types.Count)
            {
                UiOutput.AtEdge();
                return;
            }
            m_typeIndex += step;
            if (at != TypeLine)
                Ui.Output(m_parent, Type == AnyType ? Text.Get("ACCESSIBILITY_REWRITE_GUIDE_ALL_TYPES", "Any type") : TypeName(Type));
            Change(Type == AnyType ? Filter.FILTER_TYPE_ANY : TypeFilters[(TAG_RACE)Type]);
        }

        private void Change(Filter filter)
        {
            if (m_gallery.m_guideWidget != null)
                EventFunctions.TriggerEvent(m_gallery.m_guideWidget.transform, filter.ToString(), TriggerEventParameters.Standard);
            m_filters.ReadCurrentOption();
        }

        private void Browse()
        {
            var items = Visible().ToList();
            if (items.Count == 0)
            {
                UiOutput.AtEdge();
                return;
            }
            m_rowOfCard = m_spells || items[0].Row == items[items.Count - 1].Row ? null : items.Select(item => item.Row).ToList();
            m_lastRow = AnyType;
            m_cards = new UiList<PoolCard>(m_parent, items.Select(item => item.Card).ToList());
            GoTo(0);
        }

        private void GoTo(int index)
        {
            if (index < 0 || index >= m_cards.Count)
            {
                UiOutput.AtEdge();
                return;
            }
            if (m_rowOfCard != null && m_rowOfCard[index] != m_lastRow)
            {
                m_lastRow = m_rowOfCard[index];
                Ui.Output(m_parent, TypeName(m_lastRow));
            }
            m_cards.StartReadingFromIndex(index);
        }

        // ---- Control+F: finds cards among every minion and Tavern spell

        private static GameObject TextBoxOwner => InputManager.Get().gameObject;

        private void AskWhatToFind()
        {
            m_searching = true;
            Ui.Output(m_parent, Words.Get(WordKey.SCREEN_COLLECTION_MANAGER_SEARCH_PROMPT));
            UniversalInputManager.Get().UseTextInput(new UniversalInputManager.TextInputParams
            {
                m_owner = TextBoxOwner,
                m_rect = new Rect(0.3f, 0.45f, 0.4f, 0.06f),
                m_showBackground = true,
                m_maxCharacters = 40,
                m_completedCallback = Find,
                m_canceledCallback = (byPlayer, by) => Find(null),
            });
            Ui.AllowTextInput();
        }

        private void Find(string what)
        {
            m_searching = false;
            if (m_closed) return;
            var words = (what ?? "").Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            if (words.Length == 0)
            {
                ReadAgain();
                return;
            }
            var found = m_searchable.Where(card => card.Matches(words)).ToList();
            if (found.Count == 0)
            {
                Ui.Output(m_parent, GameStrings.Get("GLUE_COLLECTION_NO_RESULTS"));
                ReadAgain();
                return;
            }
            m_rowOfCard = null;
            m_cards = new UiList<PoolCard>(m_parent, found);
            GoTo(0);
        }

        // Where you were before the text box opened
        private void ReadAgain()
        {
            if (m_cards == null)
            {
                m_filters.StartReading(false);
            }
            else
            {
                m_cards.StartReadingFromIndex(m_cards.GetItemBeingReadIndex());
            }
        }

        internal void Drop()
        {
            m_closed = true;
            if (m_searching && InputManager.Get() != null) UniversalInputManager.Get()?.CancelTextInput(TextBoxOwner);
            if (m_gallery != null && m_gallery.Field<bool>("m_guideShown")) m_gallery.HideTray();
        }

        private void Close(bool announce)
        {
            m_onClose();
            Drop();
            if (announce) Ui.Output(m_parent, Text.Get("ACCESSIBILITY_REWRITE_GUIDE_CLOSED", "Guide closed"));
        }
    }
}
