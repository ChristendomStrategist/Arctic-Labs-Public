using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;
using com.jutsugames.operator112.gamelogic.calls;
using UnityEngine;

namespace AccessibleOperatorII
{
    /// <summary>The phone: the ringing call, the live conversation, its options and transcript.</summary>
    internal static class Calls
    {
        /// <summary>Set when the player picks an option; the game then prints it as the operator's line.</summary>
        public static bool PlayerChose;
        private static int choseFrame = -1;

        /// <summary>The call in progress, if any.</summary>
        public static Conversation Live()
        {
            var w = GameInfo.CallWin;
            return w != null && w.currentConv != null && w.currentConv.rolling ? w.currentConv : null;
        }

        /// <summary>A call is waiting to be answered.</summary>
        public static bool Ringing()
        {
            var a = GameInfo.Alerts;
            var w = GameInfo.CallWin;
            return a != null && a.IsConversationButtonActive && w != null && w.currentConv != null && !w.currentConv.rolling;
        }

        public static bool Answer()
        {
            if (!Ringing()) return false;
            GameInfo.Alerts.StartNewConversationButton();
            return true;
        }

        public static List<ConversationElement> Options()
        {
            var l = new List<ConversationElement>();
            var w = GameInfo.CallWin;
            if (w == null || Live() == null || !w.WaitingForAnswer || w.dialogueOptions == null) return l;
            // A pick destroys the old buttons only at the end of the frame.
            if (Time.frameCount == choseFrame) return l;
            foreach (Transform t in w.dialogueOptions)
            {
                if (!t.gameObject.activeInHierarchy) continue;
                var d = t.GetComponent<DialogueOption>();
                var ce = d != null ? d.GetConversationElement() : null;
                if (ce != null && ce.isActive) l.Add(ce);
            }
            return l;
        }

        public static string OptionText(ConversationElement ce)
        {
            string s = Speech.Clean(ce.getButtonText());
            s = Speech.Clean(s.Trim('[', ']', ' ', '-'));
            return s.Length > 0 ? s : Speech.Clean(ce.getConvText());
        }

        public static string OptionsText()
        {
            var opts = Options();
            if (opts.Count == 0) return "";
            var sb = new StringBuilder();
            for (int i = 0; i < opts.Count; i++)
            {
                if (sb.Length > 0) sb.Append(" ");
                sb.Append((i + 1) + ": " + Speech.EndSentence(OptionText(opts[i])));
            }
            return sb.ToString();
        }

        public static bool Choose(int n)
        {
            if (Live() == null) return false;
            var opts = Options();
            if (n < 1 || n > opts.Count)
            {
                Speech.Say(opts.Count == 0 ? "No options yet." : "Only " + opts.Count + (opts.Count == 1 ? " option." : " options."));
                return true;
            }
            var ce = opts[n - 1];
            PlayerChose = true;
            choseFrame = Time.frameCount;
            Speech.Say(OptionText(ce));
            GameInfo.CallWin.ChooseDialogueOption(ce);
            return true;
        }

        private static readonly Regex Pauses = new Regex(@"\[\[[0-9.]+\]\]");

        /// <summary>A line as the game will print it, without its timing marks.</summary>
        public static string CleanLine(string text, Conversation c)
        {
            if (string.IsNullOrEmpty(text)) return "";
            if (c != null && c.incidentScene != null && c.incidentScene.Location != null)
            {
                string a = c.incidentScene.Location.address;
                text = Regex.Replace(text, @"\[\[ADDRESS\]\]", string.IsNullOrEmpty(a) ? "..." : a, RegexOptions.IgnoreCase);
            }
            text = Regex.Replace(text, @"\[\[COAST_DISTANCE\]\]", "", RegexOptions.IgnoreCase);
            text = Pauses.Replace(text, " ");
            return Speech.Clean(text.Trim().TrimStart('-'));
        }

        public static string Transcript()
        {
            var w = GameInfo.CallWin;
            if (w == null || w.dialogueText == null) return "";
            return Speech.Bullets(w.dialogueText.text);
        }

        /// <summary>Location tracing: "located" or "locating, 40 percent".</summary>
        public static string LocationState(Conversation c)
        {
            if (c == null) return "";
            if (c.isLocationSet)
            {
                var loc = c.incidentScene != null ? c.incidentScene.Location : null;
                string a = loc != null ? Speech.Clean(loc.address) : "";
                return a.Length > 0 ? "Location: " + a : "Location found";
            }
            if (c.timeToSetLocation < 0f) return "Location tracing not available";
            float p = 0f;
            try { p = c.GetSetLocationProgress(); } catch { }
            return "Locating, " + Mathf.RoundToInt(Mathf.Clamp01(p) * 100f) + " percent";
        }
    }
}
