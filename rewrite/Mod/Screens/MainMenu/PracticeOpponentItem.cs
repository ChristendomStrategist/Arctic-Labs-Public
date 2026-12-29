using System.Collections.Generic;
using System.Linq;
using HearthstoneAccess.Core;

namespace HearthstoneAccess
{
    // An opponent in practice: the name, and whether you still haven't beaten it
    class PracticeOpponentItem : UiItem
    {
        private readonly PracticeAIButton m_button;

        internal PracticeOpponentItem(IUiComponent parent, PracticeAIButton button) : base(parent)
        {
            m_button = button;
        }

        // PracticePickerTrayDisplay.UpdateAIDeckButtons
        internal override List<string> GetLines()
        {
            var ret = new List<string> { GameDbf.Scenario.GetRecord(m_button.GetMissionID())?.ShortName };
            var lockedHeroes = PracticePickerTrayDisplay.Get()?.Field<List<Achievement>>("m_lockedHeroes");
            if (lockedHeroes != null && lockedHeroes.Any(hero => hero.ClassReward == m_button.GetClass()))
            {
                ret.Add(Words.Get(WordKey.SCREEN_CHOOSE_OPPONENT_MENU_UNDEFEATED_OPPONENT_LABEL));
            }
            return ret;
        }
    }
}
