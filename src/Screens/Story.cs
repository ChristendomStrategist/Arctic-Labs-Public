using System;
using System.Collections.Generic;
using System.Text;
using Failbetter.Presentation.PresentationData;
using Skyless.Assets.Code.Skyless.UI.Presenters.Storylets;
using UnityEngine;

namespace DarkestSkies
{
    /// <summary>
    /// The story panel. The game keeps every page of a story in one long scroll:
    /// after "Continue" the last page, its dimmed choices included, stays above
    /// the new one, and going back to a story repeats its choices word for word.
    /// Here only the newest page has choices; earlier pages stay above it as
    /// text to read again. Each choice also says what its icons show: the odds
    /// of a test, and what is missing when it cannot be taken.
    /// </summary>
    internal static class Story
    {
        public static void Tidy(List<Item> items)
        {
            Transform now = null;
            foreach (var i in items)
            {
                var p = Page(i.Root);
                if (p != null && (now == null || p.GetSiblingIndex() > now.GetSiblingIndex())) now = p;
            }
            if (now == null) return;
            var current = new HashSet<string>();
            foreach (var i in items)
            {
                var p = Page(i.Root);
                if (p == null || Same(p, now)) current.Add(i.Label);
            }
            // Backwards, so of a line repeated on several earlier pages the latest stays.
            for (int k = items.Count - 1; k >= 0; k--)
            {
                var i = items[k];
                // A story cannot be closed before it ends; a dimmed Close says nothing.
                if (i.Disabled && i.Label == "Close") { items.RemoveAt(k); continue; }
                var p = Page(i.Root);
                if (p == null || Same(p, now)) continue;
                if (i.IsControl || !current.Add(i.Label)) { items.RemoveAt(k); continue; }
                i.Past = true;
                i.Group = "Earlier";
            }
        }

        private static bool Same(Transform a, Transform b) { return a.Pointer == b.Pointer; }

        /// <summary>The page of the story t is on ("StoryletIn" asks, "StoryletEnd" tells the outcome), or null.</summary>
        private static Transform Page(Transform t)
        {
            for (; t != null; t = t.parent)
            {
                string n = t.name;
                if (n.StartsWith("StoryletIn", StringComparison.Ordinal) || n.StartsWith("StoryletEnd", StringComparison.Ordinal)) return t;
                if (n == "Viewport") return null;
            }
            return null;
        }

        /// <summary>Adds the odds and the missing requirements to a story choice, and all of its requirements to Space.</summary>
        public static void Choice(Item item)
        {
            var b = U.InParent<BranchPresenter>(item.Root);
            if (b == null) return;
            var branch = b._theBranch;
            if (branch == null) return;
            var say = new List<string>();
            var challenges = branch.Challenges;
            for (int i = 0; challenges != null && i < challenges.Count; i++)
            {
                string s = Test(challenges[i]);
                if (s.Length > 0) say.Add(s);
            }
            var needs = branch.QualityRequirements;
            for (int i = 0; item.Disabled && needs != null && i < needs.Count; i++)
                if (needs[i] != null && needs[i].IsLocked) say.Add(Tip(needs[i]));
            item.Description = Speech.Sentences(say);
            item.Detail = () => Details(branch);
        }

        private static string Test(ChallengePresentation c)
        {
            if (c == null) return "";
            return Speech.Clean(c.Name) + " test, " + c.TargetNumber + " percent";
        }

        private static string Tip(QRequirementPresentation r)
        {
            string s = Speech.Clean(r.Tooltip);
            return s.Length > 0 ? s : Speech.Clean(r.QualityName);
        }

        private static string Details(BranchPresentation branch)
        {
            var parts = new List<string>();
            var ch = branch.Challenges;
            for (int i = 0; ch != null && i < ch.Count; i++)
                if (ch[i] != null) { parts.Add(Test(ch[i])); parts.Add(Speech.Clean(ch[i].Description)); }
            var needs = branch.QualityRequirements;
            for (int i = 0; needs != null && i < needs.Count; i++)
                if (needs[i] != null) parts.Add(Tip(needs[i]));
            parts.RemoveAll(string.IsNullOrEmpty);
            return parts.Count == 0 ? null : Speech.Sentences(parts);
        }

        /// <summary>dev: the raw texts behind every choice on screen.</summary>
        public static void Dump()
        {
            foreach (var b in U.Find<BranchPresenter>())
            {
                var br = b._theBranch;
                if (br == null) continue;
                var sb = new StringBuilder("branch '" + br.Name + "' locked=" + br.IsLocked + " disabled=" + b.Disabled);
                var ch = br.Challenges;
                for (int i = 0; ch != null && i < ch.Count; i++)
                    sb.Append("\n   TEST name=" + ch[i].Name + " level=" + ch[i].ChallengeLevel + " target=" + ch[i].TargetNumber + " type=" + ch[i].Type + " desc=" + ch[i].Description + " second=" + ch[i].SecondChanceAvailable + "/" + ch[i].SecondChanceDescription);
                var q = br.QualityRequirements;
                for (int i = 0; q != null && i < q.Count; i++)
                    sb.Append("\n   NEED name=" + q[i].QualityName + " level=" + q[i].RequirementLevel + " status=" + q[i].Status + " locked=" + q[i].IsLocked + " cost=" + q[i].IsCost + " tip=" + q[i].Tooltip + " at=" + q[i].AvailableAtMessage);
                Log.Write("CMD ", sb.ToString());
            }
        }
    }
}
