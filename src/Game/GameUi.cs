using System;
using System.Collections.Generic;
using Skyless.Assets.Code.Skyless.Game.Handlers;
using UnityEngine;

namespace DarkestSkies
{
    /// <summary>The game's own UI verbs the mod reuses.</summary>
    internal static class GameUi
    {
        private static readonly string[] BackWords = { "back", "cancel", "close", "leave", "exit", "done", "return", "no" };

        /// <summary>
        /// Backspace: a visible Back/Cancel/Close button on the screen, else the
        /// game's own UI-cancel handler (what Backspace did before the mod took it).
        /// </summary>
        public static bool Back(List<Item> items)
        {
            foreach (var word in BackWords)
                foreach (var i in items)
                {
                    if (!i.IsControl || i.Disabled || i.Role != Role.Button) continue;
                    string l = i.Label.ToLowerInvariant();
                    if (l == word || l.StartsWith(word + " ") || (i.Go != null && i.Go.name.ToLowerInvariant().Contains(word + "button")))
                    {
                        Log.Write("BACK", i.Label);
                        i.Activate();
                        return true;
                    }
                }
            return Cancel();
        }

        public static bool Cancel()
        {
            try
            {
                var h = U.FindOne<RuntimeInputHandler>();
                if (h == null) return false;
                Log.Write("BACK", "OnUICancel");
                h.OnUICancel();
                return true;
            }
            catch (Exception e) { Log.Error("cancel", e); return false; }
        }
    }
}
