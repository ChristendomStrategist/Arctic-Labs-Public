using System.Runtime.CompilerServices;

namespace HearthstoneAccess
{
    // The game's text bubbles (NotificationManager): tips and instructions, and quotes whose voice line is missing. The
    // ones with a voice aren't read: you hear them.
    internal static class TipBubbles
    {
        // The game keeps a bubble's text only in what it draws, so it's noted when the bubble is given it
        private static readonly ConditionalWeakTable<Notification, string> s_texts = new ConditionalWeakTable<Notification, string>();

        internal static string TextOf(Notification bubble) => !(bubble is null) && s_texts.TryGetValue(bubble, out var text) ? text : null;

        internal static void Register()
        {
            // Skip optional popups at their source. Their callers keep and update a real Notification
            // and some mark the hint as seen, so don't suppress CreatePopupText itself.
            Hooks.Prefix("notify-bg-mode", SkipFloatingTip);
            Hooks.Prefix("notify-bg-queue", SkipFloatingTip);
            Hooks.Prefix("notify-bg-arrange", SkipFloatingTip);
            Hooks.Prefix("notify-bg-duos", SkipFloatingTip);
            Hooks.Prefix("notify-bg-guide", SkipFloatingTip);
            Hooks.Prefix("notify-bg-timewarp", SkipFloatingTip);
            Hooks.Prefix("notify-bg-darkgift", SkipFloatingTip);
            Hooks.After("notify-text", (i, a, r) =>
            {
                var bubble = (Notification)i;
                s_texts.Remove(bubble);
                s_texts.Add(bubble, a[0] as string ?? "");
            });
            Hooks.After("notify-popup-text", (i, a, r) =>
            {
                if (r is Notification bubble && !TutorialHooks.SilencesPopups)
                {
                    Read(BattlegroundsTutorial.OnPopup(bubble, a[3] as string));
                }
            });
            Hooks.After("notify-quote-silent", (i, a, r) => Read(a[1] as string ?? TextOf(i.Field<Notification>("m_quote"))));
        }

        // Tutorial missions still need their instructions. F8 leaves the game's visuals alone.
        internal static bool SkipOptionalTips => ModOptionsPopup.SkipTips && !InTutorialGame;

        private static bool SkipFloatingTip(object instance, object[] args) =>
            Ui.IsAccessibilityEnabled() && SkipOptionalTips;

        private static void Read(string text)
        {
            if (!SkipOptionalTips)
            {
                Ui.OutputNotification(text);
            }
        }

        private static bool InTutorialGame
        {
            get
            {
                var game = GameState.Get()?.GetGameEntity();
                return game is Tutorial_MissionEntity || game is TB_BaconShop_Tutorial;
            }
        }
    }
}
