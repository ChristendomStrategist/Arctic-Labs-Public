using System;
using System.Collections.Generic;
using Hearthstone.Progression;
using HearthstoneAccess.Core;

namespace HearthstoneAccess
{
    class DeckBoxItem : UiItem
    {
        private readonly CollectionDeckBoxVisual m_deck;

        private bool m_inCollectionManager;

        internal DeckBoxItem(IUiComponent parent, CollectionDeckBoxVisual deck, bool inCollectionManager = false) : base(parent)
        {
            m_deck = deck;
            m_inCollectionManager = inCollectionManager;
        }

        internal CollectionDeckBoxVisual GetDeck()
        {
            return m_deck;
        }

        internal string Name => m_deck.GetCollectionDeck()?.Name ?? "";

        internal override List<string> GetLines()
        {
            return m_inCollectionManager ? GetCommonDeckLines() : GetLinesForNormalDeck();
        }

        private List<string> GetLinesForNormalDeck()
        {
            // Name and class
            var ret = GetCommonDeckLines();
            if (!string.IsNullOrEmpty(DeckMenu.DisabledReason(m_deck))) ret[0] = CardWords.Locked(ret[0]);
            try
            {
                var heroClass = m_deck.GetClass();
                var heroLevel = GameUtils.GetHeroLevel(heroClass);
                ret.Add(Words.Format(WordKey.SCREEN_CHOOSE_DECK_HERO_LEVEL, heroLevel.CurrentLevel?.Level));
                if (HeroWins(heroClass) is int wins)
                    ret.Add(GameStrings.Format("GLOBAL_HERO_WINS", wins, ""));
            }
            catch (Exception)
            {
                // In some scenarios such as the first time we open practice mode right after the tutorial ends the hero
                // level isn't populated
            }
            if (m_deck.IsLoanerDeck() && FreeDeckMgr.Get().Status == FreeDeckMgr.FreeDeckStatus.TRIAL_PERIOD)
            {
                ret.Insert(1, Words.Format(WordKey.SCREEN_DECK_PICKER_TRAY_DISPLAY_LOANER_DECK, FreeDeckMgr.Get().TrialPeriodEndTime));
            }
            return ret;
        }

        // After the golden portrait unlocks, the next milestone carries the running win count.
        // Keep the earlier total until the next achievement has loaded.
        private static int? HeroWins(TAG_CLASS heroClass)
        {
            if (!GameUtils.HERO_SKIN_ACHIEVEMENTS.TryGetValue(heroClass, out var milestones)) return null;
            var manager = AchievementManager.Get();
            if (manager == null) return null;

            var first = manager.GetAchievementDataModel(milestones.Golden500Win);
            if (first == null) return 0;
            if (!manager.IsAchievementComplete(first.ID)) return first.Progress;

            var next = manager.GetAchievementDataModel(milestones.Honored1kWin);
            return next?.Progress ?? first.Progress;
        }

        private List<string> GetCommonDeckLines()
        {
            var ret = new List<string>();

            // Deck name
            var deckName = Name;
            ret.Add(deckName);

            if (SceneMgr.Get()?.GetMode() != SceneMgr.Mode.ADVENTURE)
            {
                // Format
                var deckFormat = m_deck.GetFormatType();
                ret.Add(GameStrings.GetFormatName(deckFormat));
            }

            // Hero name
            var className = GameStrings.GetClassName(m_deck.GetClass());
            if (!className.Equals(deckName, StringComparison.InvariantCultureIgnoreCase))
            {
                ret.Add(className);
            }

            if (m_deck.GetClass() == TAG_CLASS.DEATHKNIGHT)
            {
                ret.Add(CardWords.Runes(m_deck.GetCollectionDeck().Runes));
            }

            // A deck with too few cards, or cards it can't have
            if (m_deck.Field<bool>("m_isShowingInvalidCardCount"))
            {
                var collectionDeck = m_deck.GetCollectionDeck();
                var count = m_deck.Field<CollectionDeck.CardCountByStatus>("m_cardCountByStatus");
                bool extra = count?.Extra > 0;
                ret.Add(Words.Format(WordKey.SCREEN_COLLECTION_MANAGER_EDIT_DECK_CARDS_IN_DECK,
                    extra ? count.Total : collectionDeck.GetTotalValidCardCount(), extra ? count.Max : collectionDeck.GetMaxCardCount()));
                if (extra) ret.Add(GameStrings.FormatPlurals("GLUE_COLLECTION_DECK_EXTRA_CARDS_LABEL", GameStrings.MakePlurals(count.Extra)));
            }
            if (m_deck.Field<int>("m_invalidSideboardCardCount") > 0 || m_deck.Field<int>("m_missingSideboardCardCount") > 0)
            {
                ret.Add(GameStrings.Get("GLUE_COLLECTION_INVALID_SIDEBOARD_CARDS_HEADER"));
            }
            if (m_deck.m_trialCardIcon != null && GameUi.IsOn(m_deck.m_trialCardIcon.gameObject))
            {
                ret.Add(Text.Get("ACCESSIBILITY_REWRITE_COLLECTION_DECK_TRIAL", "Contains trial cards"));
            }

            var deck = m_deck.GetCollectionDeck();
            if (deck != null && m_inCollectionManager) ret.AddRange(DeckReadings.Requirements(deck));
            return ret;
        }
    }
}
