using HearthstoneAccess.Core;

namespace HearthstoneAccess
{
    // Bob's tavern between an adventure's fights opens with a message, once a session, and the match doesn't start until
    // its Okay is pressed (InfoPopupMulliganIntro.ShowPopup). The game loads it on the way: Frame reads it once it's there.
    internal class TavernIntroPopup : SpokenPopup
    {
        private static readonly TavernIntroPopup s_instance = new TavernIntroPopup();

        internal static TavernIntroPopup Get() => s_instance;

        private InfoPopupMulliganIntro m_intro; // while its message is on the way or open
        private bool m_open;

        // There from when the message opens until it's gone
        private Spell Message => m_intro.Field<Spell>("m_introSpell");

        internal void OnComing(InfoPopupMulliganIntro intro)
        {
            Close();
            m_intro = intro;
        }

        internal void Frame()
        {
            if (m_intro == null)
            {
                return;
            }
            var message = Message;
            if (message != null && !message.IsFinished())
            {
                if (!m_open)
                {
                    Read();
                }
            }
            else if (m_open || GameState.Get() == null)
            {
                Close(); // Okay was pressed, or the match is over
            }
        }

        private void Read()
        {
            m_open = true;
            Menu = new UiMenu(this, null, null);
            Menu.AddOption(GameStrings.Get("GLOBAL_OKAY"), Okay);
            Forget();
            Ui.ShowUI(this);
            Say(GameStrings.Get("DALA_TAVERN_POPUP")); // these words are in its layout, whatever the adventure
            Menu.StartReading(readMenuName: false);
        }

        // Its only button, which only its layout has. The match goes on as soon as the message has taken it, and Frame
        // closes this.
        private void Okay() => GameUi.Press(GameUi.Part<UIBButton>(GameUi.LayoutPart(Message, "OkayButton")));

        private void Close()
        {
            m_intro = null;
            if (m_open)
            {
                m_open = false;
                Ui.HideUI(this);
            }
        }
    }
}
