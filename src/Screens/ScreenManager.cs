using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace AccessibleOperator
{
    internal static class ScreenManager
    {
        private static readonly List<Screen> screens = new List<Screen>();
        private static Screen current;
        public static string CurrentName { get { return current != null ? current.Id : "(none)"; } }
        public static Screen Current { get { return current; } }

        public static void Register(Screen s) { screens.Add(s); }

        public static void Tick()
        {
            // The game's own keyboard navigation would fight ours: no Move/Submit/Cancel events.
            var es = EventSystem.current;
            if (es != null && es.sendNavigationEvents) es.sendNavigationEvents = false;

            Screen next = null;
            foreach (var s in screens)
            {
                bool on = false;
                try { on = s.IsActive(); }
                catch (Exception e) { Log.Error(s.Id + ".IsActive", e); }
                if (on) { next = s; break; }
            }
            if (next != current)
            {
                if (current != null)
                {
                    try { current.Leave(); } catch (Exception e) { Log.Error(current.Id + ".Leave", e); }
                }
                current = next;
                Log.Write("SCRN", CurrentName);
                if (current != null)
                {
                    current.ResetPending();
                    try { current.Enter(); } catch (Exception e) { Log.Error(current.Id + ".Enter", e); }
                    Tutorial.AfterScreenChange();
                }
            }

            if (TextEntry.Tick()) return;
            if (GlobalKeys()) return;
            if (current != null)
            {
                try { current.Tick(); } catch (Exception e) { Log.Error(current.Id + ".Tick", e); }
            }
        }

        private static bool GlobalKeys()
        {
            if (Keys.Take(KeyCode.F2)) { Speech.Say(Speech.Last); return true; }
            if (Keys.Take(KeyCode.F1)) { Speech.Say(Help.For(current)); return true; }
            return false;
        }

        public static void DumpItems(string name)
        {
            string text = current != null ? current.DumpItems() : "no screen";
            string path = Path.Combine(Log.GameRoot, "AccessibleOperator.items." + name + ".txt");
            File.WriteAllText(path, text, new UTF8Encoding(false));
            Log.Write("CMD ", "items -> " + path);
        }
    }
}
