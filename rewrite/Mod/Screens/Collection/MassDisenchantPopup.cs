using HearthstoneAccess.Core;

namespace HearthstoneAccess
{
    // Disenchanting every extra card at once (MassDisenchant). CollectionHooks.cs drives it.
    internal class MassDisenchantPopup : IUiPopup
    {
        private static readonly MassDisenchantPopup s_instance = new MassDisenchantPopup();

        internal static MassDisenchantPopup Get() => s_instance;

        private MassDisenchant m_target;
        private bool m_isPlayingAnim;
        private UiMenu m_menu;

        internal MassDisenchantPopup Attach(MassDisenchant target)
        {
            if (target != null && target != m_target)
            {
                GameUi.StartFresh(this);
            }
            m_target = target;
            return this;
        }

        internal void ReadScreen()
        {
            if (Ui.IsCurrentlyFocused(this))
            {
                return; // the game shows it again after disenchanting
            }
            m_isPlayingAnim = false;
            Ui.ShowUI(this);

            m_menu = new UiMenu(this, GameStrings.Get("GLUE_MASS_DISENCHANT_HEADLINE"), Cancel);
            m_menu.AddOption(Words.Format(WordKey.SCREEN_COLLECTION_MANAGER_CRAFTING_MASS_DISENCHANT_FOR_N_DUST,
                m_target.Field<int>("m_totalCardsToDisenchant"), m_target.Field<int>("m_totalAmount")), m_target.Field<NormalButton>("m_disenchantButton").TriggerRelease);
            m_menu.AddOption(GameStrings.Get("GLOBAL_CANCEL"), Cancel);
            // Use the same bars the game selected, which may separate normal and golden copies.
            var bars = m_target.Field<bool>("m_useSingle") ? m_target.m_singleDisenchantBars : m_target.m_doubleDisenchantBars;
            if (bars != null)
            {
                foreach (var bar in bars)
                {
                    if (bar == null || bar.GetNumCards() <= 0) continue;
                    string rarity = GameStrings.GetRarityText(bar.m_rarity);
                    if (bar.m_premiumType == TAG_PREMIUM.GOLDEN)
                    {
                        rarity = Words.Format(WordKey.READ_COLLECTION_CARD_NAME_GOLDEN, rarity);
                    }
                    string line = Text.Get("ACCESSIBILITY_REWRITE_COLLECTION_DUST_BY_RARITY", "{0}, {1} |4(card,cards), {2} dust", rarity, bar.GetNumCards(), bar.GetAmountDust());
                    int golden = bar.Field<int>("m_numGoldCards");
                    if (golden > 0 && bar.m_premiumType != TAG_PREMIUM.GOLDEN)
                        line = SpokenText.CombineSentences(line, GameStrings.Format("GLUE_MASS_DISENCHANT_NUM_GOLDEN_CARDS", golden));
                    m_menu.AddOption(line, null);
                }
            }
            m_menu.StartReading();
        }

        private static void Cancel() => CraftingTray.Get().m_massDisenchantButton.TriggerRelease();

        // The menu's keys wait until the animation is over
        internal void OnAnimStarted()
        {
            m_isPlayingAnim = true;
        }

        internal void HideThis() => Ui.HideUI(this);

        public void HandlePopupInput()
        {
            if (!m_isPlayingAnim)
            {
                m_menu?.HandlePopupInput();
            }
        }

        public string GetPopupHelp() => m_isPlayingAnim ? "" : m_menu?.GetHelp();
    }
}
