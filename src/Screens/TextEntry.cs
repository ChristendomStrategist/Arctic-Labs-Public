using System;
using TMPro;
using UnityEngine;

namespace DarkestSkies
{
    /// <summary>
    /// Typing into one of the game's text boxes. Enter on an edit item focuses the
    /// box; from then on keys go to the box, the mod echoes what is typed or
    /// erased, and Enter or Escape ends the edit (back to arrow navigation).
    /// </summary>
    internal static class TextEntry
    {
        private static TMP_InputField box;
        private static string last = "";

        public static bool Active { get { return box != null; } }

        public static void Begin(TMP_InputField f)
        {
            box = f;
            last = f.text ?? "";
            try
            {
                f.Select();
                f.ActivateInputField();
            }
            catch (Exception e) { Log.Error("text entry", e); }
            Speech.Say("Editing. " + (last.Length > 0 ? last + ". " : "") + "Type, then press Enter.");
        }

        public static void Tick()
        {
            if (box == null) return;
            bool gone;
            try { gone = box.WasCollected || !box.gameObject.activeInHierarchy; }
            catch { gone = true; }
            if (gone) { box = null; return; }

            string now = box.text ?? "";
            if (now != last)
            {
                if (now.Length == last.Length + 1 && now.StartsWith(last)) Speech.Say(Char(now[now.Length - 1]));
                else if (now.Length + 1 == last.Length && last.StartsWith(now)) Speech.Say(Char(last[last.Length - 1]) + " deleted");
                else Speech.Say(now.Length > 0 ? now : "empty");
                last = now;
            }

            if (Keys.Take(KeyCode.Return) || Keys.Take(KeyCode.KeypadEnter) || Keys.Take(KeyCode.Escape))
            {
                try { box.DeactivateInputField(); } catch { }
                Speech.Say("Done editing. " + (now.Length > 0 ? now : "empty"));
                box = null;
                ScreenManager.RefreshSoon();
            }
        }

        private static string Char(char c)
        {
            if (c == ' ') return "space";
            if (char.IsUpper(c)) return "cap " + c;
            return c.ToString();
        }
    }
}
