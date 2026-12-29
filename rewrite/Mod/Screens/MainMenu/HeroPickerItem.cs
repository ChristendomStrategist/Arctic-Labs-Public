using System.Collections.Generic;
using HearthstoneAccess.Core;

namespace HearthstoneAccess
{
    // A hero to choose: the class for a new deck; the hero's name in an adventure, and whether the adventure is
    // complete with it (the crown over it)
    class HeroPickerItem : UiItem
    {
        private readonly HeroPickerButton m_button;
        private readonly bool m_inCreateDeckMode;

        internal HeroPickerItem(IUiComponent parent, HeroPickerButton button, bool inCreateDeckMode = false) : base(parent)
        {
            m_button = button;
            m_inCreateDeckMode = inCreateDeckMode;
        }

        internal override List<string> GetLines()
        {
            var ret = new List<string>();
            var hero = m_button.GetEntityDef();
            CardWords.AddLineIfExists(m_inCreateDeckMode ? GameStrings.GetClassName(hero.GetClass()) : hero?.GetName(), ret);
            if (!m_inCreateDeckMode && MenuData.AdventureCompleteWith(m_button))
            {
                ret.Add(Words.Get(WordKey.SCREEN_ADVENTURE_SCREEN_ADVENTURE_COMPLETE));
            }
            return ret;
        }

        internal HeroPickerButton GetHeroPickerButton()
        {
            return m_button;
        }
    }
}
