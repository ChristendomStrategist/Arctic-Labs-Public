using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace AccessibleOperatorII
{
    /// <summary>Typing into a game text field (legacy or TextMeshPro): the mod steps aside and echoes the text.</summary>
    internal static class TextEntry
    {
        private static Selectable editing;
        private static Func<string> getText;
        private static Func<bool> focused;
        private static string last = "";
        private static float grace;

        public static bool Active { get { return editing != null; } }

        public static void Begin(InputField f)
        {
            if (f == null) return;
            Start(f, () => f.text ?? "", () => f.isFocused, f.ActivateInputField);
        }

        public static void Begin(TMP_InputField f)
        {
            if (f == null) return;
            // Typing replaces the old text, as in any Windows edit box: the game leaves it unselected,
            // so new letters went in front of the old name.
            f.onFocusSelectAll = true;
            Start(f, () => f.text ?? "", () => f.isFocused, f.ActivateInputField);
            Later.Run(() => Log.Write("EDIT", "focused=" + f.isFocused + " selection " + f.selectionStringAnchorPosition + "-" + f.selectionStringFocusPosition + " of " + (f.text ?? "").Length), 5, "edit-log");
        }

        private static void Start(Selectable f, Func<string> text, Func<bool> isFocused, Action activate)
        {
            if (!f.IsInteractable()) { Speech.Say("unavailable"); return; }
            editing = f;
            getText = text;
            focused = isFocused;
            last = text();
            grace = Time.realtimeSinceStartup + 0.5f;
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(f.gameObject);
            activate();
            Speech.Say("Editing. " + (last.Length > 0 ? last + ", selected" : "blank") + ". Enter to finish.");
        }

        /// <summary>Returns true while typing (screens must not handle keys).</summary>
        public static bool Tick()
        {
            if (editing == null) return false;
            if (!editing || !editing.gameObject.activeInHierarchy)
            {
                editing = null;
                return false;
            }
            if (!focused() && Time.realtimeSinceStartup > grace)
            {
                string done = getText();
                editing = null;
                Speech.Say("Done editing. " + (done.Length > 0 ? done : "blank"));
                // The Enter that ended the edit must not also press the focused item (Rename again).
                Keys.Consume(KeyCode.Return);
                Keys.Consume(KeyCode.KeypadEnter);
                return true;
            }
            string now = getText();
            if (now != last)
            {
                if (now.Length > last.Length && now.StartsWith(last))
                    Speech.Say(Spell(now.Substring(last.Length)));
                else if (now.Length < last.Length && last.StartsWith(now))
                    Speech.Say(Spell(last.Substring(now.Length)) + " deleted");
                else
                    Speech.Say(now.Length > 0 ? now : "blank");
                last = now;
            }
            if (Keys.Take(KeyCode.UpArrow) || Keys.Take(KeyCode.DownArrow))
                Speech.Say(now.Length > 0 ? now : "blank");
            return true;
        }

        private static string Spell(string s)
        {
            if (s == " ") return "space";
            return s;
        }
    }
}
