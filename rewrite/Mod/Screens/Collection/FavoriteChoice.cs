using System;
using HearthstoneAccess.Core;

namespace HearthstoneAccess
{
    internal static class FavoriteChoice
    {
        // Keep the option available for inspection. Recheck on activation, after any purchase or favorites update.
        internal static void Add(UiMenu menu, IUiComponent owner, string label, Func<bool> canToggle, Func<bool> owned, Action change)
        {
            menu.AddOption(string.IsNullOrEmpty(label) ? GameStrings.Get("GLUE_COLLECTION_MANAGER_FAVORITE_BUTTON_MULTIPLE") : label, () =>
            {
                if (canToggle()) change();
                else Ui.Output(owner, owned()
                    ? Text.Get("ACCESSIBILITY_REWRITE_FAVORITE_LAST", "You need at least one favorite")
                    : Text.Get("ACCESSIBILITY_REWRITE_FAVORITE_UNOWNED", "You don't own this item"));
            });
        }
    }
}
