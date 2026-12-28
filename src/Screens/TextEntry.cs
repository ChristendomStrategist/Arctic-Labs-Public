using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace AccessibleOperator
{
    /// <summary>Typing into a game InputField: the mod steps aside and echoes the text.</summary>
    internal static class TextEntry
    {
        private static InputField editing;
        private static string last = "";
        private static float grace;

        public static bool Active { get { return editing != null; } }

        public static void Begin(InputField f)
        {
            if (f == null || !f.IsInteractable()) { Speech.Say("unavailable"); return; }
            editing = f;
            last = f.text ?? "";
            grace = Time.realtimeSinceStartup + 0.5f;
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(f.gameObject);
            f.ActivateInputField();
            Speech.Say("Editing. " + (last.Length > 0 ? last : "blank") + ". Enter to finish.");
        }

        /// <summary>Returns true while typing (screens must not handle keys).</summary>
        public static bool Tick()
        {
            if (editing == null) return false;
            if (!editing.gameObject.activeInHierarchy)
            {
                editing = null;
                return false;
            }
            bool focused = editing.isFocused;
            if (!focused && Time.realtimeSinceStartup > grace)
            {
                string done = editing.text;
                editing = null;
                Speech.Say("Done editing. " + (done.Length > 0 ? done : "blank"));
                return false;
            }
            string now = editing.text ?? "";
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
