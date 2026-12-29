using Hearthstone.DataModels;
using Hearthstone.Progression;
using Hearthstone.UI;
using HearthstoneAccess.Core;

namespace HearthstoneAccess
{
    // CoinPreview: a coin opened in the collection, with its flavor text and making it a favorite
    internal class CoinPreviewPopup : IUiPopup
    {
        private static readonly CoinPreviewPopup s_instance = new CoinPreviewPopup();

        internal static CoinPreviewPopup Get() => s_instance;

        private UiMenu m_menu;

        // CoinPreview.EnterPreviewWhenReady
        internal void OnShown(CoinPreview preview, CardDataModel card, int coin)
        {
            m_menu = new UiMenu(this, card.Name, () => GameUi.Send(preview.Field<WidgetTemplate>("m_widget"), "CODE_HIDE_COIN_PREVIEW"));
            m_menu.AddOption(Words.Get(WordKey.SCREEN_COLLECTION_MANAGER_CRAFTING_READ_FLAVOR), () => Ui.Output(this, card.FlavorText));
            FavoriteChoice.Add(m_menu, this, null, () => CanToggleFavorite(coin),
                () => CosmeticCoinManager.Get().GetCoinsOwned()?.Contains(coin) == true,
                () => preview.m_favoriteButton.TriggerRelease());
            Ui.ShowUI(this);
            m_menu.StartReading();
        }

        // As CoinPreview.UpdateView decides it: a coin you have, unless it's your only favorite
        private static bool CanToggleFavorite(int coin)
        {
            var coins = CosmeticCoinManager.Get();
            return coins.GetCoinsOwned()?.Contains(coin) == true && !(coins.GetTotalFavoriteCoins() == 1 && coins.IsFavoriteCoin(coin));
        }

        // CoinPreview.OnFinishHideAnim
        internal void OnHidden() => Ui.HideUI(this);

        public void HandlePopupInput() => m_menu?.HandlePopupInput();

        public string GetPopupHelp() => m_menu?.GetHelp();
    }
}
