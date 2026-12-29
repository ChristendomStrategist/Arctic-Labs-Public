using System.Collections.Generic;
using System.Linq;
using Hearthstone.DataModels;
using Hearthstone.UI;
using Hearthstone.Core.Streaming;
using Hearthstone.Streaming;
using HearthstoneAccess.Core;

namespace HearthstoneAccess
{
    partial class HubScreen
    {
        internal static string WithBadge(string name, bool fresh) => fresh
            ? Text.Get("ACCESSIBILITY_REWRITE_MENU_BADGE", "{0}, new", name) : name;

        private static string ShopLabel()
        {
            var store = Box.Get()?.m_StoreButton;
            if (store != null && store.IsVisualClosed()) return GameStrings.Get("GLUE_STORE_CLOSED_BUTTON_TEXT");
            var data = GlobalDataContext.Get();
            bool badge = data != null && data.GetDataModel(ShopButtonDataModel.ModelId, out var model)
                && model is ShopButtonDataModel shop && shop.HasNewItems && shop.CanDisplayNewItemsBadge;
            return WithBadge(Words.Get(WordKey.GLOBAL_SHOP), badge);
        }

        private static string TreasuresLabel()
        {
            var available = LuckyDrawScreen.GetOpenTreasures().Select(draw => draw.ButtonDataModel).Where(button => button != null).ToList();
            var title = GameStrings.Get("GLUE_LUCKY_DRAW_TITLE");
            if (available.Count > 0 && available.All(button => button.IsAllRewardsOwned))
                return Text.Get("ACCESSIBILITY_REWRITE_TREASURES_FINISHED", "{0}, completed", title);
            title = WithBadge(title, available.Any(button => button.FreePullsRemaining));
            return available.Any(button => button.IsEndingSoon) ? Text.Get("ACCESSIBILITY_REWRITE_TREASURES_ENDING", "{0}, ending soon", title) : title;
        }

        private static string JournalLabel()
        {
            var journal = Words.Get(WordKey.GLOBAL_JOURNAL);
            if (SpjManager.Get()?.GetJournalBoxButtonDataModel()?.ShouldShowNotifyBadge == true)
                return WithBadge(journal, true);
            return journal;
        }

        private static string ModeLabel(string title, BoxMenuButton button)
        {
            var box = Box.Get();
            return box != null && box.IsInStateWithButtons() && !box.Field<bool>("m_waitingForNetData")
                && box.Field<HashSet<PegUIElement>>("OnPressDisabledButtons")?.Contains(button) == true
                ? CardWords.Locked(title) : title;
        }

        // During a transition the box temporarily disables all four buttons.
        private bool CanPress(BoxMenuButton button)
        {
            var box = Box.Get();
            if (box == null || button == null || box.Field<bool>("m_waitingForNetData"))
            {
                Ui.Output(this, CommonWords.GLOBAL_PLEASE_WAIT);
                return false;
            }
            if (box.Field<HashSet<PegUIElement>>("OnPressDisabledButtons")?.Contains(button) != true) return true;
            if (!box.IsInStateWithButtons()) Ui.Output(this, CommonWords.GLOBAL_PLEASE_WAIT);
            else if (button == box.m_BattleGroundsButton)
                Ui.Output(this, GameStrings.Get(GameDownloadManagerProvider.Get()?.IsModuleDownloading(DownloadTags.Content.Bgs) == true
                    ? "GLUE_TOOLTIP_BUTTON_BACON_DESC_DOWNLOADING" : "GLUE_TOOLTIP_BUTTON_BACON_DESC_LOCKED"));
            else if (button == box.m_GameModesButton) Ui.Output(this, GameStrings.Get("GLUE_TOOLTIP_BUTTON_GAME_MODES_LOCKED_DESC"));
            else if (button == box.m_ArenaButton) Ui.Output(this, GameStrings.Get("GLUE_TOOLTIP_BUTTON_FORGE_NOT_UNLOCKED"));
            else Ui.Output(this, box.m_PlayButton.IsFeatureActive() ? CommonWords.GLOBAL_PLEASE_WAIT : GameStrings.Get("GLUE_TOOLTIP_BUTTON_TRADITIONAL_UNAVAILABLE_DESC"));
            return false;
        }
    }
}
