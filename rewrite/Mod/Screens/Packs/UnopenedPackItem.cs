using System.Collections.Generic;
using HearthstoneAccess.Core;

namespace HearthstoneAccess
{
    class UnopenedPackItem : UiItem
    {
        private readonly UnopenedPack m_pack;

        internal UnopenedPackItem(IUiComponent parent, UnopenedPack pack) : base(parent)
        {
            m_pack = pack;
        }

        internal override List<string> GetLines()
        {
            var ret = new List<string>();

            ret.Add(Words.Format(WordKey.UI_REWARD_N_CARD_PACKS, m_pack.GetCount()));

            CardWords.AddLineIfExists(GetLockedRibbonText(), ret);
            CardWords.AddLineIfExists(GetPackName(), ret);

            return ret;
        }

        // Why it can't be opened yet, as the game writes it on the pack's ribbon (UnopenedPack.UpdateState). Without a
        // reason the ribbon keeps the words it has in the game's layout.
        public string GetLockedRibbonText()
        {
            if (m_pack.CanOpenPack(out var reason))
            {
                return null;
            }
            return string.IsNullOrEmpty(reason) ? GameUi.FixedText(m_pack.m_LockedRibbonText) : GameStrings.Get(reason);
        }

        private string GetPackName()
        {
            return CardWords.GetCardPackName(m_pack.GetBoosterId());
        }

        public bool IsLocked()
        {
            return !m_pack.CanOpenPack();
        }

        public UnopenedPack GetUnopenedPack()
        {
            return m_pack;
        }
    }
}
