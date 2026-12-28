using System.Collections.Generic;
using System.Text;
using Call911.GUI;
using UnityEngine;

namespace AccessibleOperator
{
    /// <summary>The live 911 call: its options and transcript.</summary>
    internal static class Conversations
    {
        /// <summary>True between the player picking an option and the game printing it.</summary>
        public static bool PlayerChose;

        public static TalkDetailsPanel Active()
        {
            var g = GameInfo.Gm;
            var d = GameInfo.Displayed();
            if (d == null) return null;
            var w = d.reportWindow;
            if (w == null || w.talkDetailsPanel == null) return null;
            var p = w.talkDetailsPanel;
            if (!p.gameObject.activeInHierarchy || p.conversation == null) return null;
            return p;
        }

        public static List<TalkButton> Options(TalkDetailsPanel p)
        {
            var l = new List<TalkButton>();
            var opts = p != null ? Priv.TalkOptions(p) : null;
            if (opts == null) return l;
            foreach (Transform t in opts)
            {
                if (!t.gameObject.activeInHierarchy) continue;
                var tb = t.GetComponent<TalkButton>();
                if (tb != null && tb.getElement() != null) l.Add(tb);
            }
            return l;
        }

        public static string OptionText(TalkButton tb)
        {
            // Options are written as "[WHERE ARE YOU?]".
            return Speech.Clean(Speech.Clean(tb.getElement().getButtonText()).Trim('[', ']', ' '));
        }

        public static string OptionsText(TalkDetailsPanel p)
        {
            var opts = Options(p);
            if (opts.Count == 0) return "";
            var sb = new StringBuilder();
            for (int i = 0; i < opts.Count; i++)
            {
                if (sb.Length > 0) sb.Append(" ");
                string o = OptionText(opts[i]);
                sb.Append((i + 1) + ": " + o + (o.Length > 0 && ".?!".IndexOf(o[o.Length - 1]) >= 0 ? "" : "."));
            }
            return sb.ToString();
        }

        public static void OptionsShown(TalkDetailsPanel p)
        {
            if (p == null || p.conversation == null || !p.conversation.rolling) return;
            string s = OptionsText(p);
            if (s.Length > 0) Speech.Queue(s);
        }

        public static bool Choose(int n)
        {
            var p = Active();
            if (p == null) return false;
            var opts = Options(p);
            if (n < 1 || n > opts.Count)
            {
                Speech.Say(opts.Count == 0 ? "No options yet." : "Only " + opts.Count + " options.");
                return true;
            }
            PlayerChose = true;
            Speech.Say(OptionText(opts[n - 1]));
            opts[n - 1].optionChosen();
            return true;
        }

        public static string Transcript(TalkDetailsPanel p)
        {
            if (p == null || p.convText == null) return "";
            return Speech.Clean(p.convText.text.Replace("\n", " "));
        }
    }
}
