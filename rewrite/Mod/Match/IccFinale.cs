using System.Collections.Generic;
using Blizzard.T5.Core;

namespace HearthstoneAccess
{
    // The victory screens after the Lich King (Knights of the Frozen Throne). Enter does nothing on them until their
    // lines have been spoken, so "Press Enter to continue" is said then and not with the rest of the end screen. The
    // last one also has a postcard with your new death knight, which only its own Continue button closes: it's read,
    // and Enter presses that button. MatchHooks.Frame runs this each frame.
    internal static class IccFinale
    {
        private static EndGameScreen s_screen;
        private static bool s_saidContinue, s_readPostcard;

        // The finale, and the prologue's two (won with Jaina or with Finley)
        internal static bool WaitsForLines(EndGameScreen screen) => screen is VictoryScreenICCFinale || screen is VictoryScreenICCPrologue || screen is VictoryScreenFinleyBubbleHearth;

        internal static void Frame()
        {
            var screen = EndGameScreen.Get();
            if (!WaitsForLines(screen))
            {
                s_screen = null;
                return;
            }
            if (screen != s_screen)
            {
                s_screen = screen;
                s_saidContinue = s_readPostcard = false;
            }
            // The game listens for a click only once it takes one
            if (!s_saidContinue && screen.m_hitbox.HasEventListener(UIEventType.RELEASE))
            {
                s_saidContinue = true;
                Ui.Output(EndScreen.Get(), Sayings.PRESS_ENTER_TO_CONTINUE);
            }
            if (!s_readPostcard && screen is VictoryScreenICCFinale finale && finale.m_ContinueButton.HasEventListener(UIEventType.RELEASE))
            {
                s_readPostcard = true;
                EndScreen.Get().ShowOverlay(Postcard(finale), () => finale.m_ContinueButton.TriggerRelease());
            }
        }

        // Your hero's class as a death knight: its name and its story
        private static List<string> Postcard(VictoryScreenICCFinale finale)
        {
            var lines = new List<string>();
            var hero = GameState.Get().GetFriendlySidePlayer().GetStartingHero().GetClass();
            if (finale.Field<Map<TAG_CLASS, string>>("m_dkHeroMap").TryGetValue(hero, out var card))
            {
                CardWords.AddLineIfExists(DefLoader.Get().GetEntityDef(card)?.GetName(), lines);
            }
            if (finale.Field<Map<TAG_CLASS, string>>("m_heroDesriptions").TryGetValue(hero, out var story))
            {
                CardWords.AddLineIfExists(GameStrings.Get(story), lines);
            }
            return lines;
        }
    }
}
