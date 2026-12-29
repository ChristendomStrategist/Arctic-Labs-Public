using System.Linq;

namespace HearthstoneAccess
{
    // The question on a choice's banner ("Choose One", "Discover a spell"...), noted as the game writes it there
    internal static class ChoiceBanner
    {
        private static Banner s_banner;
        private static string s_headline;

        internal static void Register()
        {
            Hooks.Before("match-banner-text", Note);
            Hooks.Before("match-banner-caption", Note);
        }

        private static void Note(object banner, object[] args)
        {
            s_banner = banner as Banner;
            s_headline = args[0] as string;
        }

        // source: the card that asks. Some have a banner of their own, which the game writes straight from its data
        // (Banner.SetupBanner).
        internal static string Headline(Banner banner, int source)
        {
            if (banner != null && banner == s_banner)
            {
                return s_headline;
            }
            int card = GameUtils.TranslateCardIdToDbId(GameState.Get()?.GetEntity(source)?.GetCardId());
            var own = card == 0 ? null : GameDbf.CustomDiscoverBanner.GetRecords().FirstOrDefault(b => b.CardsWithThisBanner.Any(c => c.CustomDiscoverCardId == card));
            return own != null ? GameStrings.Get(own.BannerHeaderId) : GameStrings.Get("GAMEPLAY_CHOOSE_ONE");
        }
    }
}
