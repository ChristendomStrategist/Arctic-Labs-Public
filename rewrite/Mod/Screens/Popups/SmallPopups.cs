using System.Collections.Generic;
using HearthstoneAccess.Core;

// Adding a friend, the game's banners, and the quests it shows at login. PopupHooks.cs drives them.
namespace HearthstoneAccess
{
    internal class AddFriendPopup : IUiPopup
    {
        private static readonly AddFriendPopup s_instance = new AddFriendPopup();

        internal static AddFriendPopup Get() => s_instance;

        internal void ReadFrame()
        {
            Ui.ShowUI(this);
            Ui.Output(this, GameStrings.Get("GLOBAL_ADDFRIEND_INSTRUCTION"));
        }

        // The keys go to the box for the BattleTag or email
        public void HandlePopupInput()
        {
        }

        public string GetPopupHelp() => "";
    }

    // BannerPopup: a header and a text the game passes it (BannerPopup.Show); what it doesn't pass is part of that
    // banner's own layout
    internal class BannerReader : SpokenPopup, IUiRefocusable
    {
        private static readonly BannerReader s_instance = new BannerReader();

        internal static BannerReader For(BannerPopup target)
        {
            if (s_instance.m_target != target)
            {
                s_instance.m_target = target;
                s_instance.m_headerText = null;
                s_instance.m_text = null;
            }
            return s_instance;
        }

        private BannerPopup m_target;
        private string m_headerText;
        private string m_text;

        internal void ReadPopup(string headerText, string bannerText)
        {
            m_headerText = Words(m_target.m_header, headerText);
            m_text = Words(m_target.m_text, bannerText);
            ReadContent();
        }

        private static string Words(UberText label, string given)
        {
            if (label == null)
            {
                return null;
            }
            return given != null ? GameStrings.Format(given) : GameUi.FixedText(label);
        }

        // Read again when a popup on top of it closes, as the reward scroll is when the banner over it closes
        public void OnGainedFocus()
        {
            if (m_target != null)
            {
                ReadContent();
            }
        }

        private void ReadContent()
        {
            Open();
            Say(m_headerText);
            Say(m_text);
            Say(GetPopupHelp());
        }

        public override void HandlePopupInput()
        {
            if (KeyBinding.CONFIRM.IsPressed())
            {
                // Its button, or a click anywhere for a banner without one
                var button = m_target.m_dismissButton != null ? m_target.m_dismissButton : m_target.Field<PegUIElement>("m_inputBlocker");
                button?.TriggerRelease();
            }
        }

        public override string GetPopupHelp() => Sayings.PRESS_ENTER_TO_CONTINUE;
    }

    // WelcomeQuests: the quests from before the reward track, shown at login or when there's a new one
    internal class WelcomeQuestsPopup : IUiPopup
    {
        private static readonly WelcomeQuestsPopup s_instance = new WelcomeQuestsPopup();

        internal static WelcomeQuestsPopup For(WelcomeQuests target)
        {
            s_instance.m_target = target;
            return s_instance;
        }

        private WelcomeQuests m_target;
        private UiList<QuestTileItem> m_quests;
        private QuestTileItem m_onlyQuest;

        internal void ReadQuests()
        {
            m_onlyQuest = null;
            m_quests = null;

            Ui.ShowUI(this);
            Ui.Output(this, CommonWords.UI_POPUP, true);

            var tiles = m_target.Field<List<QuestTile>>("m_currentQuests");
            if (tiles == null || tiles.Count == 0)
            {
                // Nothing left to do: the game shows its caption for that instead
                Ui.Output(this, GameUi.FixedText(m_target.m_allCompletedCaption));
                return;
            }
            Ui.Output(this, Headline());
            if (tiles.Count == 1)
            {
                m_onlyQuest = new QuestTileItem(this, tiles[0].GetQuest());
                m_onlyQuest.ReadAllLines();
            }
            else
            {
                m_quests = new UiList<QuestTileItem>(this, tiles.ConvertAll(tile => new QuestTileItem(this, tile.GetQuest())));
                m_quests.StartReading();
            }
        }

        // WelcomeQuests.ShowQuests: a special quest, the quests at login, or only new ones
        private string Headline()
        {
            var request = m_target.Field<object>("m_showRequestData");
            if (request == null)
            {
                return null;
            }
            if (request.Field<Achievement>("m_achievement") != null)
            {
                return GameStrings.Get("GLUE_SPECIAL_QUEST_NOTIFICATION_HEADER");
            }
            return GameStrings.Get(request.Field<bool>("m_fromLogin") ? "GLUE_QUEST_NOTIFICATION_HEADER" : "GLUE_QUEST_NOTIFICATION_HEADER_NEW_ONLY");
        }

        public void HandlePopupInput()
        {
            if (KeyBinding.CONFIRM.IsPressed())
            {
                m_target.m_clickCatcher.TriggerRelease();
            }
            else
            {
                m_onlyQuest?.HandlePopupInput();
                m_quests?.HandlePopupInput();
            }
        }

        public string GetPopupHelp()
        {
            if (m_quests == null && m_onlyQuest == null)
            {
                return Sayings.PRESS_ENTER_TO_CONTINUE;
            }
            var number = new GameStrings.PluralNumber { m_index = 0, m_number = m_quests != null ? 2 : 1 }; // one quest, or more than one
            var text = Words.FormatPlurals(WordKey.UI_WELCOME_QUESTS_HELP, new[] { number });
            return SpokenText.CombineSentences(text, Sayings.PRESS_CONFIRM_ONCE_DONE);
        }
    }
}
