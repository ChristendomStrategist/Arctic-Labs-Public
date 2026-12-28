using System.Collections.Generic;
using AccessDragonPass.Ui;

namespace AccessDragonPass.Access
{
    /// <summary>
    /// Spoken names for elements. Most buttons carry a caption; the ones drawn
    /// as pictures only (the management bar, close boxes) get a name here,
    /// keyed by the element name from the game's .ui files.
    /// </summary>
    internal static class Labels
    {
        private static readonly Dictionary<uint, string> Named = new Dictionary<uint, string>();

        static Labels()
        {
            void N(string element, string label) => Named[IwUi.Hash(element)] = label;

            // Management bar (MenuHolder.ui)
            N("MHButClan", "Clan");
            N("MHButFarming", "Farming");
            N("MHButMagic", "Magic");
            N("MHButRelations", "Relations");
            N("MHButTrade", "Trade");
            N("MHButWar", "War");
            N("MHButMap", "Map");
            N("MHButLore", "Lore");
            N("MHButSaga", "Saga");
            N("MHButManual", "Manual");
            N("MHButControls", "Controls");
            N("MHSeasonWheel", "Season wheel");

            // Manual (Manual.ui)
            N("ManualToc", "Contents");
            N("ManualNextPage", "Next page");
            N("ManualPrevPage", "Previous page");
            N("ManualCloseMyth", "Close");
            N("whiteBg", "");

            // Myths (MythController): switches between the summary and the full myth.
            N("MythdetailBut", "Details");

            // Magic screen: the pop-up with the result of a sacrifice or a building.
            N("MCresultBut", "Close");

            // Scenes (SceneController.ui)
            N("sagaButton", "Saga");
            N("manualButton", "Manual");

            // Alert pop-up
            N("LeaderShadow", "");

            // Full-screen hot-spots behind pop-ups (news, battle results, magic): tapping outside closes them.
            N("blackdrop", "");

            // Mission dialogs (Caravan, Emissary, Explore, Heroquest): the leader's picture opens their details.
            N("leaderImage", "Leader details");
            N("leaderImg", "Leader details");
            N("ExpleaderImg", "Leader details");
            N("CravanSegLeft", "Small caravan");
            N("CravanSegMiddle", "Medium caravan");
            N("CravanSegRight", "Large caravan");
            N("SpdSegLeft", "Slow");
            N("SpdSegMiddle", "Normal speed");
            N("SpdSegRight", "Fast");
            foreach (string good in new[] { "Cattle", "Food", "Goods", "Horses", "Treasure" })
            {
                N("sell" + good, "Sell " + good.ToLowerInvariant());
                N("buy" + good, "Buy " + good.ToLowerInvariant());
            }
        }

        /// <summary>Elements whose text is layout scaffolding, not content.</summary>
        public static bool IsNoise(UiNode n) => false;

        private static readonly HashSet<uint> LeaderNameButtons = new HashSet<uint>
        {
            IwUi.Hash("leaderName"), IwUi.Hash("ExpleaderName"), IwUi.Hash("leaderNameBut"), IwUi.Hash("leaderButton"),
        };

        public static string For(UiNode n)
        {
            if (Named.TryGetValue(n.NameHash, out string fixedLabel)) return fixedLabel;
            string inner = ItemBuilder.InnerText(n);
            // The button showing the mission leader's name opens the leader chooser.
            if (LeaderNameButtons.Contains(n.NameHash) && inner.Length > 0) return Loc.Get("leader", inner);
            if (inner.Length > 0) return inner;
            string name = n.Name ?? "";
            if (name.IndexOf("close", System.StringComparison.OrdinalIgnoreCase) >= 0) return Loc.Get("close");
            if (name.IndexOf("cancel", System.StringComparison.OrdinalIgnoreCase) >= 0) return Loc.Get("cancel");
            return Humanize(name);
        }

        /// <summary>"Button_settings" -> "settings", "CCReorganize" -> "Reorganize". Last resort.</summary>
        public static string Humanize(string name)
        {
            if (string.IsNullOrEmpty(name) || name[0] == '#') return "";
            string s = name;
            int us = s.LastIndexOf('_');
            if (us >= 0 && us < s.Length - 1) s = s.Substring(us + 1);
            // Drop a leading run of capitals used as a screen prefix ("CCFeast" -> "Feast").
            int i = 0;
            while (i + 1 < s.Length && char.IsUpper(s[i]) && char.IsUpper(s[i + 1])) i++;
            if (i > 0) s = s.Substring(i);
            var sb = new System.Text.StringBuilder();
            for (int k = 0; k < s.Length; k++)
            {
                if (k > 0 && char.IsUpper(s[k]) && !char.IsUpper(s[k - 1])) sb.Append(' ');
                sb.Append(s[k]);
            }
            return sb.ToString();
        }
    }
}
