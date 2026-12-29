using System;
using HearthstoneAccess.Core;

namespace HearthstoneAccess
{
    // Cards you can try for a while: the trial has started, or it's over (TrialCardPeriodPopup). The words are the ones
    // the game gives it, from the trial's record.
    internal class TrialCardsPopup : SpokenPopup
    {
        private static readonly TrialCardsPopup s_instance = new TrialCardsPopup();

        internal static TrialCardsPopup For(TrialCardPeriodPopup target)
        {
            s_instance.m_target = target;
            return s_instance;
        }

        private TrialCardPeriodPopup m_target;

        internal void ReadPopup()
        {
            Open(cutIn: false);
            var trial = m_target.Field<TrialCardPeriodDbfRecord>("m_trialCardPeriodToShow");
            if (trial != null)
            {
                string set = trial.SetDisplayName;
                if (m_target.Field<object>("m_currentlyDisplayedTrialCardState")?.ToString() == "EXPIRED")
                {
                    Say(OwnWords(trial.ConcludedPopupTitleOverride) ?? GameStrings.Get("GLUE_TRIAL_IGM_EXPIRED"));
                    Say(OwnWords(trial.ConcludedPopupDescriptionOverride) ?? GameStrings.Format("GLUE_TRIAL_IGM_EXPIREBODY", set));
                }
                else
                {
                    Say(OwnWords(trial.IntroPopupTitleOverride) ?? GameStrings.Format("GLUE_TRIAL_IGM_TITLE", set));
                    Say(OwnWords(trial.IntroPopupDescriptionOverride) ?? GameStrings.Format("GLUE_TRIAL_IGM_ACTIVEBODY", set));
                    var left = EventTimingManager.Get()?.GetEventEndTimeUtc(trial.EventTiming) - DateTime.UtcNow;
                    Say(left.HasValue ? TrialCardManager.GetTrialPeriodCountdownString(left.Value) : null);
                }
            }
            Say(GetPopupHelp());
        }

        // A trial can have its own title and text
        private static string OwnWords(DbfLocValue words) => string.IsNullOrEmpty(words) ? null : (string)words;

        public override void HandlePopupInput()
        {
            if (KeyBinding.CONFIRM.IsPressed())
            {
                GameUi.Part<CustomVisualReward>(m_target)?.Complete();
            }
        }

        public override string GetPopupHelp() => Words.Format(WordKey.PRESS_KEY_TO_CONTINUE, KeyBinding.CONFIRM);
    }
}
