using static HearthstoneAccess.Hooks;

namespace HearthstoneAccess
{
    // The Tavern Brawl screen (Screens/Brawl) and two more popups (card lists, reconnecting), driven by the brawl-* and
    // dialog-* hooks here. They're optional: one a game update breaks only loses that action.
    internal static class BrawlHooks
    {
        private static BrawlScreen Brawl(object instance) => BrawlScreen.Get().Attach(instance as TavernBrawlDisplay);

        private static bool s_activeBefore;
        // The brawl screen whose data has been filled in (RefreshDataBasedUI ran), and the one made the screen
        private static TavernBrawlDisplay s_refreshed, s_shown;

        // Every frame: the brawl screen becomes the screen once its data is in and its scene has loaded
        internal static void Frame()
        {
            // The sign-up screen of Heroic Brawl, Brawliseum and other session brawls
            Guard("brawl store", BrawlStoreScreen.Frame);
            var display = TavernBrawlDisplay.Get();
            if (display == null)
            {
                s_shown = null;
                return;
            }
            var scenes = SceneMgr.Get();
            if (display == s_shown || display != s_refreshed || scenes == null || scenes.IsTransitioning() || scenes.GetMode() != SceneMgr.Mode.TAVERN_BRAWL)
            {
                return;
            }
            s_shown = display;
            Ui.SetScreen(Brawl(display));
        }

        internal static void Register()
        {
            // The brawl screen becomes the screen once its data is in (RefreshDataBasedUI) and the scene has loaded.
            // The data can come inside Start, before that, so it's looked at each frame (Frame).
            After("brawl-refresh-data", (i, a, r) =>
            {
                // A brawl that needs a ticket or is showing rewards is transitioning (not read yet)
                var status = TavernBrawlManager.Get()?.PlayerStatus;
                if (status == PegasusShared.TavernBrawlStatus.TB_STATUS_TICKET_REQUIRED || status == PegasusShared.TavernBrawlStatus.TB_STATUS_IN_REWARDS)
                {
                    Brawl(i).m_isTransitioning = true;
                }
                s_refreshed = i as TavernBrawlDisplay;
            });
            Before("brawl-active-screen", (i, a) => s_activeBefore = i.Field<PegasusShared.TavernBrawlStatus>("m_currentlyShowingMode") == PegasusShared.TavernBrawlStatus.TB_STATUS_ACTIVE);
            After("brawl-active-screen", (i, a, r) =>
            {
                // Only once the brawl is the screen (the first time, Frame reads it)
                if (!s_activeBefore && i == (object)s_shown)
                {
                    Brawl(i).OnActiveScreenShown();
                }
            });
            Before("brawl-create-deck", (i, a) => Brawl(i).m_isTransitioning = true);
            After("brawl-delete-response", (i, a, r) =>
            {
                if (a[0] is AlertPopup.Response response && response != AlertPopup.Response.CANCEL)
                {
                    Brawl(i).m_isTransitioning = true;
                }
                else
                {
                    CollectionScreen.Get().OnDeleteDeckCanceled();
                }
            });
            After("brawl-deck-created", (i, a, r) =>
            {
                var deck = TavernBrawlManager.Get()?.CurrentDeck();
                if (deck != null && (long)a[0] == deck.ID)
                {
                    var brawl = Brawl(i);
                    // A deck pasted from the clipboard skips the class picker, so the return to the brawl screen when a
                    // class is chosen (detail-brawl-deck-hero) never runs. The brawl screen takes over here instead, in
                    // silence, as it's still transitioning: Done reads it, as after choosing a class.
                    if (!Ui.IsCurrentScreen(brawl))
                    {
                        Ui.SetScreen(brawl);
                    }
                    brawl.m_isTransitioning = false;
                }
            });

            // The rewards at the end of a Heroic Brawl run (HeroicBrawlRewardPopup). The brawl screen stays quiet under
            // them (m_isTransitioning); Done leaves the brawl for the main menu.
            After("brawl-heroic-chest", (i, a, r) =>
            {
                if (i is HeroicBrawlRewardDisplay display)
                {
                    HeroicBrawlRewardPopup.For(display).ReadChest();
                }
            });
            After("brawl-heroic-ready", (i, a, r) =>
            {
                if (i is HeroicBrawlRewardDisplay display)
                {
                    HeroicBrawlRewardPopup.For(display).ReadRewards();
                }
            });
            Before("brawl-heroic-done", (i, a) => HeroicBrawlRewardPopup.Hide(i as HeroicBrawlRewardDisplay));
            Before("brawl-heroic-gone", (i, a) => HeroicBrawlRewardPopup.Hide(i as HeroicBrawlRewardDisplay));

            // Popups
            After("dialog-shown-CardListPopup", (i, a, r) => DialogPopup.OnShown(i as DialogBase));
            After("dialog-shown-LuckyDrawEventDialog", (i, a, r) => DialogPopup.OnShown(i as DialogBase));
            After("dialog-reconnect-state", (i, a, r) => DialogPopup.OnShown(i as DialogBase));
            Before("dialog-reconnect-success", (i, a) => DialogPopup.Do<ReconnectReader>(i as DialogBase, dialog => dialog.OnReconnected()));
        }
    }
}
