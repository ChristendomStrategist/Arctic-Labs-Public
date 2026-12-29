namespace HearthstoneAccess
{
    // RankedCardBackProgressDisplay, after a ranked game: the wins still needed for the season's card back, or that you
    // have it now
    internal static class CardBackProgress
    {
        internal static void Read(RankedCardBackProgressDisplay display)
        {
            int winsLeft = display.Field<MedalInfoTranslator>("m_medalInfo").GetSeasonCardBackWinsRemaining();
            Ui.Output(EndScreen.Get(), winsLeft == 0
                ? GameStrings.Get("GLOBAL_REWARD_CARD_BACK_HEADLINE")
                : GameStrings.Format("GLOBAL_REMINDER_CARDBACK_SEASON_END_DIALOG", winsLeft));
        }
    }
}
