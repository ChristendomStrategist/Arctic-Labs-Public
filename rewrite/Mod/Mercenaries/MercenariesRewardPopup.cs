using System;
using System.Collections.Generic;
using System.Linq;
using Hearthstone.DataModels;
using Hearthstone.UI;
using HearthstoneAccess.Core;
using UnityEngine;

namespace HearthstoneAccess
{
    // The Mercenaries rewards that come in a popup of their own, not in reward boxes (a won bounty) or a scroll (a
    // task): what a lost run still gave ("Battle Spoils"), what a run the game ended gave ("Run Ended"), and a mercenary
    // with everything upgraded ("Mercenary Maxed Out!"). RewardUtils shows them after a run, on entering the village or
    // from the collection. Enter closes them as a click does.
    internal sealed class MercenariesRewardPopup : RewardListPopup
    {
        // How long the popup's closing animation may take before the game is told that it's done without it
        private const float ClosingTime = 4f;

        // What RewardUtils was asked to show. The popup itself is there a moment later, once its layout has loaded: the
        // game then says what's to happen after it (RegisterDoneCallback), and it's read.
        private static MercenariesRewardPopup s_next;

        internal static void Register()
        {
            Hooks.Prefix("merc-reward-lost", (i, a) => Next(ForRun("GLUE_LETTUCE_MAP_CONSOLATION_REWARD_TITLE", "GLUE_LETTUCE_MAP_CONSOLATION_REWARD_SUBTITLE", a[1] as RewardListDataModel)));
            Hooks.Prefix("merc-reward-ended", (i, a) => Next(ForRun("GLUE_LETTUCE_MAP_AUTO_RETIRE_REWARD_TITLE", "GLUE_LETTUCE_MAP_AUTO_RETIRE_REWARD_SUBTITLE", a[1] as RewardListDataModel)));
            Hooks.Prefix("merc-reward-maxed", (i, a) => Next(ForMaxedOut(a[0] as LettuceMercenaryDataModel)));
            Hooks.After("merc-reward-run-made", (i, a, r) =>
            {
                if (i is MercenariesConsolationReward made)
                {
                    Shown(made.Widget, made.VisualController, made.RegisterDoneCallback);
                }
            });
            Hooks.After("merc-reward-maxed-made", (i, a, r) =>
            {
                if (i is MercenaryFullyUpgraded made)
                {
                    Shown(made.Widget, made.VisualController, made.RegisterDoneCallback);
                }
            });
        }

        private static bool Next(MercenariesRewardPopup popup)
        {
            s_next = Ui.IsAccessibilityEnabled() && MercenariesWords.IsSupportEnabled() ? popup : null;
            return false; // the game goes on and shows it
        }

        private static void Shown(Widget widget, VisualController controller, Action<Action> whenDone)
        {
            var popup = s_next;
            if (popup == null)
            {
                return;
            }
            s_next = null; // (whenDone comes back here)
            popup.m_widget = widget;
            popup.m_controller = controller;
            whenDone(() => Ui.HideUI(popup));
            Ui.ShowUI(popup);
            popup.ReadContent();
        }

        private static MercenariesRewardPopup ForRun(string title, string text, RewardListDataModel rewards) => new MercenariesRewardPopup
        {
            m_title = GameStrings.Get(title),
            m_text = GameStrings.Get(text),
            m_heading = CommonWords.UI_REWARDS_TITLE,
            m_items = popup => (rewards?.Items ?? Enumerable.Empty<RewardItemDataModel>()).Select(reward => (UiItem)new RewardModelItem(popup, reward)).ToList(),
            m_closeState = "clicked",
            m_closedEvent = "LOSE_REWARDS_CLOSE",
        };

        private static MercenariesRewardPopup ForMaxedOut(LettuceMercenaryDataModel mercenary) => new MercenariesRewardPopup
        {
            m_title = GameStrings.Get("GLUE_LETTUCE_COLLECTION_FULLY_UPGRADED_MESSAGE"),
            m_items = popup => new List<UiItem> { new UiTextLines(popup, MercenariesWords.GetLinesForMercenaryDataModel(mercenary, true)) },
            m_closeState = "DISMISS_REWARD",
            m_closedEvent = "HIDE_COMPLETE_code",
        };

        private string m_title;
        private string m_text;
        private string m_heading;
        private Func<MercenariesRewardPopup, List<UiItem>> m_items;
        private string m_closeState; // what a click on the popup sets: its closing animation
        private string m_closedEvent; // what it sends once that has played, and the game goes on
        private Widget m_widget;
        private VisualController m_controller;
        private float m_closingSince = -1f;

        private MercenariesRewardPopup()
        {
        }

        protected override void ReadContent() => Read(m_title, m_text, m_heading, m_items(this));

        protected override void OnConfirm()
        {
            if (m_closingSince >= 0f)
            {
                return; // on its way
            }
            m_closingSince = Time.realtimeSinceStartup;
            if (m_controller == null || !m_controller.SetState(m_closeState))
            {
                ModLog.Info($"mercenaries reward: no {m_closeState} state; closing it at once");
                GameUi.Send(m_widget, m_closedEvent);
            }
        }

        public override void HandlePopupInput()
        {
            if (m_widget == null)
            {
                Ui.HideUI(this); // the game took it away
                return;
            }
            if (m_closingSince >= 0f && Time.realtimeSinceStartup - m_closingSince > ClosingTime)
            {
                m_closingSince = Time.realtimeSinceStartup;
                ModLog.Info("mercenaries reward: its closing animation didn't finish; going on without it");
                GameUi.Send(m_widget, m_closedEvent);
                return;
            }
            base.HandlePopupInput();
        }

        public override string GetPopupHelp() => m_heading == null ? Sayings.PRESS_ENTER_TO_CONTINUE
            : SpokenText.CombineSentences(Words.Get(WordKey.UI_REWARD_SCROLL_HELP), Sayings.PRESS_ENTER_TO_CONTINUE);
    }
}
