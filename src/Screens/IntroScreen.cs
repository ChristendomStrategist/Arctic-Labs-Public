using System.Collections.Generic;
using UnityEngine;

namespace AccessibleOperator
{
    /// <summary>The intro movie; the game skips it on any key and then opens the menu.</summary>
    internal class IntroScreen : Screen
    {
        private VideoPlayer video;
        private float nextFind;

        public override string Id { get { return "intro"; } }

        public override bool IsActive()
        {
            if ((video == null || !video) && Time.unscaledTime >= nextFind)
            {
                nextFind = Time.unscaledTime + 0.5f;
                video = Object.FindObjectOfType<VideoPlayer>();
            }
            return video != null && video && video.isActiveAndEnabled;
        }

        public override string Title() { return "Intro video. Press any key to skip."; }

        protected override void Build(List<Item> items)
        {
            items.Add(new Item("intro", () => "Intro video. Press any key to skip."));
        }

        public override void Enter() { Refresh(); Speech.Say(Title()); }

        // Keys are left to the game, which skips on any key.
        protected override bool HandleKeys() { return false; }
    }
}
