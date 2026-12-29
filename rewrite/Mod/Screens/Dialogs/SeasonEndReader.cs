using HearthstoneAccess.Core;

namespace HearthstoneAccess
{
    // The end of a ranked season: the rank you reached, your reward chest, the new season and its reminders, one page
    // after another (the season-* hooks; the first page comes from a coroutine, CollectionHooks.WatchSeasonEnd)
    internal sealed class SeasonEndReader : MessageDialogReader
    {
        private readonly SeasonEndDialog m_dialog;

        internal SeasonEndReader(SeasonEndDialog dialog)
        {
            m_dialog = dialog;
        }

        // The page it's on (SeasonEndDialog.MODE is private to the game: by its name)
        internal string Page => m_dialog.Field<object>("m_currentMode")?.ToString();

        // The page read last, or null before the first
        internal string LastReadPage { get; private set; }

        private SeasonEndDialog.SeasonEndInfo Info => m_dialog.Field<SeasonEndDialog.SeasonEndInfo>("m_seasonEndInfo");

        private static string ChestHelp => Words.Format(WordKey.UI_SEASON_END_DIALOG_CHEST_EARNED_HELP, KeyBinding.CONFIRM);

        internal override void Read()
        {
            LastReadPage = Page;
            var text = PageText(LastReadPage);
            if (text == null)
            {
                return;
            }
            Open();
            Say(text);
            Say(GetPopupHelp());
        }

        private string PageText(string page)
        {
            switch (page)
            {
                case "RANK_EARNED":
                    return Words.Format(WordKey.UI_SEASON_END_DIALOG_RANK_EARNED, GameUtils.GetRankedSeasonName(Info.m_seasonID),
                        m_dialog.Field<TranslatedMedalInfo>("m_seasonBestMedalInfo").GetRankName());
                case "CHEST_EARNED":
                    return Words.Get(WordKey.UI_SEASON_END_DIALOG_CHEST_EARNED);
                case "SEASON_WELCOME":
                    return Words.Format(WordKey.UI_SEASON_END_DIALOG_SEASON_WELCOME,
                        GameUtils.GetRankedSeasonName(m_dialog.Field<NetCache.NetCacheRewardProgress>("m_rewardProgress").Season));
                case "REDUCED_WELCOME":
                    return Words.Get(WordKey.UI_SEASON_END_DIALOG_REDUCED_WELCOME);
                case "REMINDER_CHEST":
                    return Words.Format(WordKey.UI_SEASON_END_DIALOG_REMINDER_CHEST, RankMgr.Get().GetLeagueRecord(Info.m_leagueId).SeasonRollRewardMinWins);
                case "STAR_MULTIPLIER":
                    return Words.Format(WordKey.UI_RANKED_BONUS_STARS_POPUP, m_dialog.Field<TranslatedMedalInfo>("m_currentMedalInfo").starsPerWin);
                case "REMINDER_CARDBACK":
                    return Words.Format(WordKey.UI_SEASON_END_DIALOG_REMINDER_CARDBACK, RankMgr.Get().GetLocalPlayerMedalInfo().GetSeasonCardBackMinWins());
                default:
                    return null;
            }
        }

        // Enter opens the chest on its page, and presses OK on the others
        protected override void Continue()
        {
            if (Page != "CHEST_EARNED")
            {
                m_dialog.Field<UIBButton>("m_okayButton").TriggerRelease();
                return;
            }
            var chest = m_dialog.Field<PegUIElement>("m_rewardChestLegacy");
            if (chest != null)
            {
                chest.TriggerRelease();
            }
            else if (!m_dialog.Field<bool>("m_chestOpened"))
            {
                m_dialog.Field<Hearthstone.UI.Widget>("m_rankedRewardChestWidget").TriggerEvent("CLICKED");
            }
        }

        public override string GetPopupHelp() => Page == "CHEST_EARNED" ? ChestHelp : base.GetPopupHelp();
    }
}
