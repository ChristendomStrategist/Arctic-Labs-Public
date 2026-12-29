using System.Collections.Generic;
using System.Linq;
using HearthstoneAccess.Core;

namespace HearthstoneAccess
{
    // A starship's pieces: yours, when the game asks whether to launch it, or your opponent's, to look at
    internal class StarshipPopup : IUiPopup
    {
        private const int PiecesOnAPage = 3;

        private static readonly StarshipPopup s_instance = new StarshipPopup();

        private StarshipHUDManager m_target;
        private UiList<MatchCard> m_pieces;
        private bool m_isOpen;

        internal static StarshipPopup For(StarshipHUDManager target)
        {
            s_instance.m_target = target;
            return s_instance;
        }

        internal void Read()
        {
            m_pieces = new UiList<MatchCard>(this, m_target.Field<List<Actor>>("m_starshipPiecesToShow").Select(piece => new MatchCard(this, piece.GetCard())).ToList());
            Ui.ShowUI(this);
            Ui.Output(this, Words.Get(WordKey.GAMEPLAY_STARSHIP_HUD_INTRO));
            m_pieces.StartReading();
            m_isOpen = true;
        }

        // It's closing: its keys do nothing from here on
        internal void OnClosing() => m_isOpen = false;

        public void HandlePopupInput()
        {
            if (!m_isOpen)
            {
                return;
            }
            ShowPage();

            if (KeyContext.Down.Count != 0) Ui.ReadScreenStatus(this, MatchPlay.Get(), MatchPlay.Get().PopupStatusKeys);

            if (KeyBinding.CONFIRM.IsPressed())
            {
                Launch();
            }
            else if (KeyBinding.BACK.IsPressed())
            {
                m_target.Field<PlayButton>("m_abortLaunchButton").TriggerRelease();
            }
            else
            {
                m_pieces.HandlePopupInput();
            }
        }

        // The game's page follows the piece being read (StarshipHUDManager turns a page once the one before is dealt)
        private void ShowPage()
        {
            var dealing = m_target.Field<Spell>("m_RevealCardsHUDSpell");
            if (dealing != null && dealing.GetActiveState() == SpellStateType.ACTION)
            {
                return;
            }
            int reading = m_pieces.GetItemBeingReadIndex();
            int first = m_target.Field<int>("m_pageCurrentIndex");
            if (reading < first)
            {
                m_target.PageLeft(null);
            }
            else if (reading >= first + PiecesOnAPage)
            {
                m_target.PageRight(null);
            }
        }

        private void Launch()
        {
            if (m_pieces.Items.Any(piece => !piece.GetCard().GetEntity().IsControlledByFriendlySidePlayer()))
            {
                return; // your opponent's
            }
            var me = GameState.Get().GetFriendlySidePlayer();
            if (me.GetNumAvailableResources() < GameUtils.StarshipLaunchCost(me))
            {
                Ui.Output(this, GameStrings.Get("GAMEPLAY_STARSHIP_HUD_ENOUGH_MANA"));
                return;
            }
            m_target.Field<PlayButton>("m_launchButton").TriggerRelease();
        }

        public string GetPopupHelp() => Words.Format(WordKey.GAMEPLAY_STARSHIP_HUD_HELP, KeyBinding.CONFIRM, KeyBinding.BACK);
    }
}
