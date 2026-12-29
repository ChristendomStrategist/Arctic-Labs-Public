using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using HearthstoneAccess.Core;

namespace HearthstoneAccess
{
    // The credits (CreditsDisplay, from the game's Other menu): each year the game has credits for, from the same text
    // files the game scrolls (CREDITS_*.txt, without their colour marks and blank lines). Left and Right go from year
    // to year, starting with the newest as the game does; Up and Down read the lines; Backspace leaves as the game's
    // Back button does. MenuHooks.cs drives it.
    internal class CreditsScreen : IUiScreen
    {
        private static readonly CreditsScreen s_instance = new CreditsScreen();

        internal static CreditsScreen Get() => s_instance;

        private static readonly Regex s_marks = new Regex("<[^>]*>");

        private CreditsDisplay m_display;
        private UiList<UiTextLines> m_years;

        internal void OnOpened(CreditsDisplay display)
        {
            m_display = display;
            m_years = null;
            Ui.SetScreen(this);
        }

        public void OnGainedFocus()
        {
            if (m_years == null)
            {
                var years = Years();
                m_years = new UiList<UiTextLines>(this, years);
                m_years.SetGoBackAction(Leave);
                Ui.Output(this, GameStrings.Get("GLOBAL_OPTIONS_CREDITS"));
                m_years.StartReadingFromIndex(Math.Max(0, years.Count - 1));
                return;
            }
            m_years.StartReading();
        }

        // The years in the game's order (CreditsDisplay.Awake), each read as its label and then its lines
        private List<UiTextLines> Years()
        {
            var years = new List<UiTextLines>();
            foreach (var year in GameDbf.CreditsYear.GetRecords().OrderBy(r => r.ID))
            {
                var label = string.IsNullOrEmpty(year.ButtonLabel) ? year.ID.ToString() : (string)year.ButtonLabel;
                var lines = new List<string> { label };
                lines.AddRange(LinesOf(year.ContentsFilename));
                years.Add(new UiTextLines(this, lines));
            }
            return years;
        }

        // A year's credits as the game finds them (CreditsDisplay.GetFilePath and LoadCreditsText)
        private static IEnumerable<string> LinesOf(string fileName)
        {
            if (string.IsNullOrEmpty(fileName))
            {
                return Enumerable.Empty<string>();
            }
            var path = GameStrings.GetAssetPath(Localization.GetActualLocale(), fileName);
            if (path == null || !File.Exists(path))
            {
                ModLog.Error("credits: no file for " + fileName);
                return Enumerable.Empty<string>();
            }
            return File.ReadAllLines(path).Select(line => s_marks.Replace(line, "").Trim()).Where(line => line.Length > 0).ToList();
        }

        private void Leave()
        {
            if (m_display != null)
            {
                m_display.m_doneButton.TriggerRelease();
            }
        }

        public void HandleInput() => m_years?.HandlePopupInput();

        public string GetHelp() => m_years?.GetHelp(true);
    }
}
