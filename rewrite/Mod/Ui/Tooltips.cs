using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using HearthstoneAccess.Core;

namespace HearthstoneAccess
{
    // The keyword explanations the game shows beside a card (a match, the collection, an opened pack): the words it
    // makes each one with, kept by the tooltip-* hooks
    internal static class Tooltips
    {
        private sealed class Explanation
        {
            internal string Title;
            internal string Body;
            internal bool Shown;
            internal bool Locked; // a Titan's ability that has been used
        }

        // The game keeps its panels and uses them again for the next card
        private static readonly ConditionalWeakTable<TooltipPanel, Explanation> s_panels = new ConditionalWeakTable<TooltipPanel, Explanation>();
        // The tutorial makes new ones each time
        private static readonly List<Explanation> s_tutorial = new List<Explanation>();

        internal static void Register()
        {
            // TooltipPanelManager.SetupTooltipPanel: every panel goes through it, with its title and text
            Hooks.Postfix("tooltip-panel", (manager, args, result) =>
            {
                if (result is TooltipPanel panel)
                {
                    var words = s_panels.Of(panel, _ => new Explanation());
                    words.Title = args[0] as string;
                    words.Body = args[1] as string;
                    words.Shown = true;
                }
            });
            // TooltipPanel.SetLockVisibility: off for every panel at first, then on for the abilities with a lock
            Hooks.Postfix("tooltip-lock", (panel, args, result) => s_panels.Of((TooltipPanel)panel, _ => new Explanation()).Locked = (bool)args[0]);
            Hooks.Postfix("tooltip-hidden", (manager, args, result) =>
            {
                foreach (var words in Current())
                {
                    words.Shown = false;
                }
            });
            // TutorialKeywordManager starts again with no panels for each card
            Hooks.Prefix("tooltip-tutorial-new", (manager, args) =>
            {
                s_tutorial.Clear();
                return false;
            });
            Hooks.Postfix("tooltip-tutorial", (manager, args, result) =>
                s_tutorial.Add(new Explanation { Title = args[0] as string, Body = args[1] as string, Shown = true }));
        }

        private static List<TooltipPanel> Panels => TooltipPanelManager.Get()?.GetCurrentTooltipPanels();

        private static IEnumerable<Explanation> Current()
        {
            foreach (var panel in Panels ?? new List<TooltipPanel>())
            {
                if (panel != null && s_panels.TryGetValue(panel, out var words))
                {
                    yield return words;
                }
            }
        }

        internal static bool Any => Panels?.Count > 0 || s_tutorial.Count > 0;

        internal static void Read(IUiComponent reader)
        {
            foreach (var words in Current().Where(w => w.Shown).Concat(s_tutorial).ToList())
            {
                Ui.Output(reader, words.Locked ? CardWords.Locked(words.Title) : words.Title);
                Ui.Output(reader, words.Body);
            }
        }
    }
}
