using System;
using System.Collections;
using System.Collections.Generic;

namespace VI_Millionaire
{
    /// <summary>
    /// The country and language picker shown on a fresh install.
    /// </summary>
    /// <remarks>
    /// This is the first screen a player ever meets, and it is the one place where a mod
    /// announcing in English is actively wrong: the player has not chosen a language yet, so the
    /// mod cannot know what they read. The old version opened with a full English sentence
    /// explaining the arrow keys.
    ///
    /// So this screen says as little of its own as any screen in the mod. It reads the country
    /// names, which are game text and already written in the language they name, and leaves it at
    /// that. Once a language is confirmed, <see cref="Loc.DetectFrom"/> is told about it and the
    /// rest of the mod switches over.
    /// </remarks>
    public sealed class LanguageScreen : AccessScreen
    {
        public static readonly LanguageScreen Instance = new LanguageScreen();

        private object host;

        private LanguageScreen()
        {
        }

        /// <summary>
        /// Deliberately empty. A title here would be a mod-authored English word spoken to
        /// someone who may not read English, before they have had the chance to say so.
        /// </summary>
        public override string Name
        {
            get { return ""; }
        }

        public override bool StillValid
        {
            get { return GameReflect.IsLive(host); }
        }

        public override bool ClosesOnBack
        {
            get { return false; }
        }

        public override bool SupportsTypeahead
        {
            get { return false; }
        }

        public void OpenOrRefresh(object languageStep)
        {
            host = languageStep;

            if (ScreenStack.IsOpen(this)) { Refresh(); return; }
            ScreenStack.Push(this);
        }

        /// <summary>
        /// The game switched a country's highlight on or off.
        /// </summary>
        /// <remarks>
        /// Only the "on" half of that says anything, and telling them apart matters more than it
        /// looks. <c>ShowHideOrange</c> is called twice per move — once to darken the country
        /// being left, once to light the one being arrived at — and on the first of those no
        /// country is lit at all. Reading "nothing is lit" as index zero meant every single move
        /// announced France, the first country in the list, before the one the player had
        /// actually moved to. That is the persistent double announcement on the opening screen.
        /// </remarks>
        public void OnSelectionShown(object languageStep)
        {
            host = languageStep;
            if (!ScreenStack.IsOpen(this)) return;

            int lit = SelectedGameIndex();
            if (lit < 0) return;

            FollowGameIndex(lit);
        }

        /// <summary>
        /// Confirms the choice and switches the mod's own announcements to that language.
        /// </summary>
        public void OnConfirmed(object languageStep)
        {
            host = languageStep;

            AccessItem item = Current;
            string chosen = item != null ? item.Label : "";

            if (string.IsNullOrEmpty(chosen))
            {
                // The old code spoke a bare " selected." when it had never recorded a name.
                // Saying nothing is better than saying nothing-shaped.
                ScreenStack.Close(this, announce: false);
                return;
            }

            // Only meaningful when the mod has strings for that language; DetectFrom falls back
            // to English rather than guessing.
            if (string.IsNullOrEmpty(AccessSettings.Language)) Loc.DetectFrom(chosen);

            Speech.Say(chosen, SpeechPriority.High);
            ScreenStack.Close(this, announce: false);
        }

        public override void Rebuild()
        {
            Items.Clear();
            if (host == null) return;

            IList countries = GameReflect.GetList(host, "mCountries");
            if (countries == null) return;

            for (int i = 0; i < countries.Count; i++)
            {
                object country = countries[i];

                string label = GameReflect.TextField(country, "mTxt");
                if (string.IsNullOrEmpty(label))
                {
                    label = MenuHelper.Humanize(GameReflect.GetMember(country, "mCountry"));
                }

                if (string.IsNullOrEmpty(label)) continue;

                Items.Add(new AccessItem
                {
                    Label = label,
                    Tag = label,
                    GameIndex = i
                });
            }
        }

        protected override void AnnounceOpen()
        {
            // Just the country under the cursor, in its own language. No English scaffolding.
            AccessItem item = Current;
            if (item != null) Speech.Say(item.Describe(SelectedIndex, Count), SpeechPriority.High);
        }

        protected override void ApplySelection(int index)
        {
            // The game marks its selection by enabling one highlight image rather than by holding
            // an index we can write, so there is nothing to push down. Home, End and search are
            // therefore description-only on this screen; the arrows, which the game owns, work
            // normally.
        }

        protected override void OnReset()
        {
            host = null;
        }

        /// <summary>
        /// Land on the country the game already has lit, or the first one if none is.
        /// </summary>
        /// <remarks>
        /// Falling back to zero is right here and wrong in <see cref="OnSelectionShown"/>. The
        /// screen has to open somewhere, so an unlit board opens on the first country; a move
        /// that finds nothing lit has caught the game mid-step and must say nothing at all.
        /// </remarks>
        protected override int DefaultStartIndex()
        {
            int lit = SelectedGameIndex();
            return lit < 0 ? 0 : lit;
        }

        /// <summary>
        /// Which country the game currently has selected, found by looking for the one whose
        /// highlight image is switched on, or -1 when none of them is.
        /// </summary>
        /// <remarks>
        /// The -1 is the whole point of this method's shape. Between darkening one country and
        /// lighting the next there is a moment with no answer to this question, and it has to be
        /// reported as "no answer" rather than as a country.
        /// </remarks>
        private int SelectedGameIndex()
        {
            if (host == null) return -1;

            IList countries = GameReflect.GetList(host, "mCountries");
            if (countries == null) return -1;

            for (int i = 0; i < countries.Count; i++)
            {
                object highlight = GameReflect.GetMember(countries[i], "mOrange");
                if (GameReflect.IsVisible(highlight)) return i;
            }

            return -1;
        }
    }
}
