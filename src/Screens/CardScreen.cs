using System.Collections.Generic;
using Call911.General;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace AccessibleOperator
{
    /// <summary>
    /// Full-screen title cards: the credits (main menu) and the new chapter card
    /// in career mode. The game changes the card on a timer; each one is read.
    /// </summary>
    internal class CardScreen : Screen
    {
        public override string Id { get { return "card"; } }

        private static CreditsManager C { get { return Singleton<CreditsManager>.instance; } }
        private string shown = "";

        public override bool IsActive()
        {
            var c = C;
            if (c == null) return false;
            var canvas = Priv.Field<GameObject>(c, "creditsCanvas");
            return canvas != null && canvas.activeInHierarchy;
        }

        private static bool IsCredits { get { return SceneManager.GetActiveScene().name == "Menu"; } }

        public override string Title() { return IsCredits ? "Credits" : ""; }

        private static string Card()
        {
            var c = C;
            var title = Priv.Field<Text>(c, "title");
            var sub = Priv.Field<Text>(c, "subtitle");
            return Speech.Join(title != null ? Speech.Clean(title.text) : "", sub != null ? Speech.Clean(sub.text) : "");
        }

        protected override void Build(List<Item> items)
        {
            items.Add(new Item("card", Card));
        }

        protected override void Announce(bool withTitle)
        {
            shown = Card();
            Speech.Say(IsCredits ? Speech.Join("Credits. Escape stops them", shown) : shown);
        }

        public override void Tick()
        {
            string now = Card();
            if (now != shown) { shown = now; Speech.Say(now); }
            base.Tick();
        }

        // Escape is the game's own (CreditsManager stops the credits).
    }
}
