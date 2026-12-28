using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEngine;

namespace DarkestSkies
{
    /// <summary>
    /// Picks the top active screen every frame, keeps the cursor on it, reads
    /// what appears, and turns the navigation keys into cursor moves and clicks.
    ///
    /// Up/Down walk every line (texts and controls), Tab/Shift+Tab jump between
    /// controls only, Home/End go to the ends, Enter uses the control, Left/Right
    /// change a choice or slider, Space or F1 reads detail, Backspace goes back,
    /// I reads the screen again.
    /// </summary>
    internal static class ScreenManager
    {
        private static readonly List<Screen> screens = new List<Screen>();
        public static Screen Current;
        private static List<Item> items = new List<Item>();
        private static int cursor = -1;

        private static string sig = "";
        private static Screen fallTo;
        private static float fallSince;
        private static string pendingSig;
        private static float pendingSince;
        private static float nextRefresh;
        /// <summary>How many times each text was on screen when last read: a repeat of an old text is new too.</summary>
        private static Dictionary<string, int> announcedTexts = new Dictionary<string, int>();
        private static string lastGroup = "";
        /// <summary>The cursor was placed by the mod, not moved by the player: it may move again as the screen fills in.</summary>
        private static bool autoLanded;

        public static string CurrentName { get { return Current != null ? Current.Key : "none"; } }

        /// <summary>A screen that reads the arrows, Enter and Tab is open.</summary>
        public static bool Navigating { get { return Current != null && Current.Navigable; } }

        public static Item Focused { get { return cursor >= 0 && cursor < items.Count ? items[cursor] : null; } }

        public static void Register(Screen s)
        {
            screens.Add(s);
            screens.Sort((a, b) => b.Priority.CompareTo(a.Priority));
        }

        public static void Tick()
        {
            Screen top = null;
            foreach (var s in screens)
            {
                bool active;
                try { active = s.IsActive(); }
                catch (Exception e) { Log.Error("IsActive " + s.Key, e); active = false; }
                if (active) { top = s; break; }
            }

            // Falling back to a lesser screen (or none) waits a moment: between a story and the
            // port the main panel blinks out for a frame or two, and the HUD should not be read.
            float t = Time.realtimeSinceStartup;
            if (top != Current && Current != null && (top == null || top.Priority < Current.Priority))
            {
                if (top != fallTo) { fallTo = top; fallSince = t; }
                if (t - fallSince < 0.25f) top = Current;
            }
            else fallTo = null;

            if (top != Current) { fallTo = null; Switch(top); }
            else if (Current != null && t >= nextRefresh) Refresh();

            TextEntry.Tick();
            if (Current == null) return;
            try { Current.Tick(); } catch (Exception e) { Log.Error("screen tick " + Current.Key, e); }
            if (!TextEntry.Active) HandleKeys();
        }

        private static List<Item> BuildItems(Screen s)
        {
            var list = new List<Item>();
            try { s.Build(list); }
            catch (Exception e) { Log.Error("build " + s.Key, e); }
            // Two lines may read the same (a story come back to): each keeps an identity of its own,
            // or the cursor, put back by it four times a second, could never get past the first.
            var seen = new Dictionary<string, int>();
            foreach (var i in list)
            {
                int n; seen.TryGetValue(i.Id, out n); seen[i.Id] = ++n;
                if (n > 1) i.Id += "~" + n;
            }
            return list;
        }

        private static string Signature(List<Item> list)
        {
            var sb = new StringBuilder();
            foreach (var i in list) sb.Append(i.Id).Append('|');
            return sb.ToString();
        }

        private static void Switch(Screen top)
        {
            if (Current != null)
            {
                try { Current.OnClose(); } catch (Exception e) { Log.Error("close " + Current.Key, e); }
            }
            Current = top;
            items = new List<Item>();
            cursor = -1;
            lostId = null;
            pendingSig = null;
            openPending = false;
            lastGroup = "";
            if (top == null) { Log.Write("SCRN", "none"); return; }
            Log.Write("SCRN", top.Key);
            try { top.OnOpen(); } catch (Exception e) { Log.Error("open " + top.Key, e); }
            items = BuildItems(top);
            sig = Signature(items);
            announcedTexts = TextSet(items);
            nextRefresh = Time.realtimeSinceStartup + 0.25f;
            cursor = Landing(top);
            autoLanded = true;
            if (!top.Navigable) return;
            bool ready = true;
            try { ready = top.Ready(items); } catch (Exception e) { Log.Error("ready " + top.Key, e); }
            if (!ready)
            {
                // Read the opening once the screen has filled in (see Refresh), or in 2 s regardless.
                openPending = true;
                openDeadline = Time.realtimeSinceStartup + 2f;
                announcedTexts = new Dictionary<string, int>();
                return;
            }
            AnnounceScreen(true);
        }

        private static int Landing(Screen s)
        {
            string id = null;
            try { id = s.LandingId(items); } catch (Exception e) { Log.Error("landing " + s.Key, e); }
            if (id != null)
            {
                int i = items.FindIndex(x => x.Id == id);
                if (i >= 0) return i;
            }
            int c = items.FindIndex(x => x.IsControl && !x.Disabled);
            if (c < 0) c = items.FindIndex(x => x.IsControl);
            return c >= 0 ? c : (items.Count > 0 ? 0 : -1);
        }

        /// <summary>Screen name, then the texts before the landing control, then the focused item.</summary>
        public static void AnnounceScreen(bool interrupt)
        {
            if (Current == null) return;
            var parts = new List<string>();
            string name = Current.Name;
            if (!string.IsNullOrEmpty(name)) parts.Add(name);
            string intro = null;
            try { intro = Current.Intro(items); } catch (Exception e) { Log.Error("intro " + Current.Key, e); }
            if (intro == null)
            {
                var sb = new List<string>();
                for (int i = 0; i < items.Count && i < cursor; i++)
                    if (!items[i].IsControl && !items[i].Past && (sb.Count == 0 || sb[sb.Count - 1] != items[i].Label)) sb.Add(items[i].Label);
                intro = Speech.Sentences(sb);
            }
            if (!string.IsNullOrEmpty(intro)) parts.Add(intro);
            var f = Focused;
            if (f != null) parts.Add(f.Speak());
            if (f != null) lastGroup = f.Group;
            string text = Speech.Sentences(parts);
            if (interrupt) Speech.Say(text); else Speech.Queue(text);
            SyncSelection();
        }

        private static Dictionary<string, int> TextSet(List<Item> list)
        {
            var counts = new Dictionary<string, int>();
            foreach (var i in list)
                if (!i.IsControl && !i.Past)
                {
                    int n; counts.TryGetValue(i.Label, out n); counts[i.Label] = n + 1;
                }
            return counts;
        }

        /// <summary>Rebuild soon (after a click), so the result is read without waiting.</summary>
        public static void RefreshSoon(float delay = 0.1f)
        {
            nextRefresh = Math.Min(nextRefresh, Time.realtimeSinceStartup + delay);
        }

        private static void Refresh()
        {
            float now = Time.realtimeSinceStartup;
            nextRefresh = now + 0.25f;
            string keepId = Focused != null ? Focused.Id : null;
            keepObject = Focused != null ? Focused.Object : IntPtr.Zero;
            // While the screen is still changing, keep looking for the item that went
            // away rather than adopting whatever slid into its place.
            if (lostId != null && cursor == lostAt) { keepId = lostId; keepObject = lostObject; }
            var fresh = BuildItems(Current);
            string s = Signature(fresh);
            items = fresh;
            if (openPending)
            {
                bool ready = false;
                try { ready = Current.Ready(items); } catch { ready = true; }
                // Ready, and unchanged since the last look (a quarter second): the story has filled in.
                if ((ready && s == sig) || now > openDeadline)
                {
                    openPending = false;
                    sig = s;
                    pendingSig = null;
                    announcedTexts = TextSet(items);
                    cursor = Landing(Current);
                    autoLanded = true;
                    Log.Write("SCRN", Current.Key + " filled in");
                    AnnounceScreen(true);
                    return;
                }
                sig = s;
                return;
            }
            if (s == sig) { Hold(keepId); SayChangedState(now); return; }
            if (s != pendingSig) { pendingSig = s; pendingSince = now; Hold(keepId); return; }
            if (now - pendingSince < 0.3f) { Hold(keepId); return; }

            // The screen settled into new content.
            pendingSig = null;
            sig = s;
            lostId = null;
            bool kept = Refind(keepId, true);
            var newTexts = new List<string>();
            int lastNew = -1;
            var seen = new Dictionary<string, int>();
            for (int k = 0; k < items.Count; k++)
            {
                var i = items[k];
                if (i.IsControl || i.Past) continue;
                int n, before;
                seen.TryGetValue(i.Label, out n); seen[i.Label] = ++n;
                announcedTexts.TryGetValue(i.Label, out before);
                if (n > before) { newTexts.Add(i.Label); lastNew = k; }
            }
            announcedTexts = TextSet(items);
            int next = -1;
            // The control just used went dim or away and new text came in (a story
            // choice and its outcome): go on to the first choice the new text offers.
            if (lastNew >= 0 && (!kept || (Focused != null && Focused.IsControl && Focused.Disabled)))
            {
                next = items.FindIndex(lastNew, x => x.IsControl && !x.Disabled && !IsChrome(x));
                if (next < 0 && !kept) next = Landing(Current);
            }
            // A place just picked in a port: go into what it opened.
            if (next < 0 && kept && lastNew >= 0 && Focused != null && Focused.Id == activatedId && now - activatedAt < 3f)
            {
                bool opens = false;
                try { opens = Current.OpensContent(Focused); } catch { }
                if (opens)
                {
                    int land = Landing(Current);
                    if (land >= 0 && land != cursor) next = land;
                }
            }
            if (next >= 0) { cursor = next; kept = false; }
            else if (kept && autoLanded)
            {
                // Still where the mod put it: follow the screen as it fills in (a control appearing late).
                int land = Landing(Current);
                if (land != cursor) { cursor = land; kept = false; }
            }
            if (!kept) autoLanded = true;
            Log.Write("CHNG", Current.Key + " new texts " + newTexts.Count + (kept ? "" : ", cursor moved"));
            if (!Current.Navigable || !Current.ReadChanges) return;
            var parts = new List<string>();
            if (newTexts.Count > 0) parts.Add(Speech.Sentences(newTexts));
            if (!kept && Focused != null) parts.Add(Focused.Speak());
            if (parts.Count > 0) Speech.Say(Speech.Sentences(parts));
            if (!kept) SyncSelection();
        }

        private static bool IsChrome(Item i)
        {
            try { return Current != null && Current.Chrome(i); } catch { return false; }
        }

        private static bool openPending;
        private static float openDeadline;
        private static string activatedId, activatedLabel;
        private static float activatedAt = -10f;

        /// <summary>
        /// The control just used changed in place (a prospect claimed, a tab picked):
        /// say what it is now. Only right after use, so live readouts do not chatter.
        /// </summary>
        private static void SayChangedState(float now)
        {
            if (activatedId == null || now - activatedAt > 3f) return;
            var f = Focused;
            if (f == null || f.Id != activatedId) return;
            string said = f.Speak();
            if (said == activatedLabel) return;
            // Say only what changed: a long card that gained "Claimed" is not read again.
            int same = 0, max = Math.Min(said.Length, activatedLabel.Length);
            while (same < max && said[same] == activatedLabel[same]) same++;
            while (same > 0 && said[same - 1] != ' ') same--;
            string news = same > 20 ? said.Substring(same) : said;
            string rw = f.RoleWord();
            if (news != said && rw.Length > 0 && news.StartsWith(rw + ". ")) news = news.Substring(rw.Length + 2);
            activatedLabel = said;
            // "Success!", or failure, appears on a choice as it dims: that word alone is the news.
            int dim = f.Disabled && rw.Length > 0 ? news.IndexOf(rw + ", unavailable", StringComparison.Ordinal) : -1;
            if (dim >= 0) news = news.Substring(0, dim).TrimEnd(' ', ',');
            if (news.Length == 0) return;
            // A story choice dims once taken; its outcome is on the way, so "button, unavailable" is only noise.
            string bare = rw.Length > 0 && news.StartsWith(rw) ? news.Substring(rw.Length).TrimStart(',', '.', ' ') : news;
            if (bare.TrimEnd('.') == "unavailable") return;
            if (Current.Navigable) Speech.Say(news);
        }

        private static string lostId;
        private static IntPtr keepObject, lostObject;
        private static int lostAt = -1;

        private static void Hold(string id)
        {
            if (Refind(id, false)) lostId = null;
            else { lostId = id; lostObject = keepObject; lostAt = cursor; }
        }

        /// <summary>Puts the cursor back on the item with that id. False when it is gone (cursor re-landed).</summary>
        private static bool Refind(string id, bool reland)
        {
            if (items.Count == 0) { cursor = -1; return id == null; }
            if (id != null)
            {
                // The very same object first: an equal line added or dropped above it changes its number.
                int tilde = id.LastIndexOf('~');
                string bare = tilde > 0 ? id.Substring(0, tilde) : id;
                int i = keepObject == IntPtr.Zero ? -1 : items.FindIndex(x => x.Object == keepObject && (x.Id == id || x.Id.StartsWith(bare, StringComparison.Ordinal)));
                if (i < 0) i = items.FindIndex(x => x.Id == id);
                if (i >= 0) { cursor = i; return true; }
            }
            if (reland || cursor < 0) cursor = Landing(Current);
            else cursor = Math.Min(cursor, items.Count - 1);
            return false;
        }

        // ---- keys ----

        private static void HandleKeys()
        {
            if (!Keys.AnyDown) return;
            bool used = false;
            try { used = Current.HandleKey(); } catch (Exception e) { Log.Error("keys " + Current.Key, e); }
            if (used || !Current.Navigable) return;

            if (Keys.Take(KeyCode.I)) { AnnounceScreen(true); return; }
            if (items.Count == 0) return;

            if (Keys.Take(KeyCode.DownArrow)) Move(cursor + 1);
            else if (Keys.Take(KeyCode.UpArrow)) Move(cursor - 1);
            else if (Keys.Take(KeyCode.Home)) Move(0);
            else if (Keys.Take(KeyCode.End)) Move(items.Count - 1);
            else if (Keys.Take(KeyCode.Tab)) NextControl(1);
            else if (Keys.Take(KeyCode.Tab, Mod.Shift)) NextControl(-1);
            else if (Keys.Take(KeyCode.DownArrow, Mod.Ctrl)) NextGroup(1);
            else if (Keys.Take(KeyCode.UpArrow, Mod.Ctrl)) NextGroup(-1);
            else if (Keys.Enter() || Keys.Enter(Mod.Shift)) Activate();
            else if (Keys.Take(KeyCode.LeftArrow) || Keys.Take(KeyCode.LeftArrow, Mod.Shift)) Adjust(-1);
            else if (Keys.Take(KeyCode.RightArrow) || Keys.Take(KeyCode.RightArrow, Mod.Shift)) Adjust(1);
            else if (Keys.Take(KeyCode.Space) || Keys.Take(KeyCode.F1)) Detail();
            else if (Keys.Take(KeyCode.Backspace)) Back();
        }

        private static void Move(int to)
        {
            if (items.Count == 0) return;
            to = Math.Max(0, Math.Min(items.Count - 1, to));
            cursor = to;
            autoLanded = false;
            SpeakFocused();
        }

        private static void SpeakFocused()
        {
            var f = Focused;
            if (f == null) return;
            string text = f.Speak();
            if (!string.IsNullOrEmpty(f.Group) && f.Group != lastGroup) text = Speech.EndSentence(f.Group) + " " + text;
            lastGroup = f.Group;
            Speech.Say(text);
            SyncSelection();
        }

        private static void NextControl(int dir)
        {
            int n = items.Count;
            for (int k = 1; k <= n; k++)
            {
                int i = ((cursor + dir * k) % n + n) % n;
                if (items[i].IsControl) { cursor = i; autoLanded = false; SpeakFocused(); return; }
            }
            SpeakFocused();
        }

        private static void NextGroup(int dir)
        {
            var f = Focused;
            string g = f != null ? f.Group : "";
            for (int i = cursor + dir; i >= 0 && i < items.Count; i += dir)
            {
                if (items[i].Group != g)
                {
                    // Land on the first item of that group.
                    string ng = items[i].Group;
                    while (dir < 0 && i > 0 && items[i - 1].Group == ng) i--;
                    cursor = i; autoLanded = false; SpeakFocused(); return;
                }
            }
            SpeakFocused();
        }

        private static void Activate()
        {
            var f = Focused;
            if (f == null) return;
            if (!f.IsControl) { SpeakFocused(); return; }
            if (f.Disabled)
            {
                string why = f.Detail != null ? f.Detail() : null;
                Speech.Say(Speech.Join(f.Label, "unavailable", why));
                return;
            }
            Log.Write("ACT ", f.Label);
            autoLanded = false;
            activatedId = f.Id;
            activatedLabel = f.Speak();
            activatedAt = Time.realtimeSinceStartup;
            try { f.Activate(); } catch (Exception e) { Log.Error("activate " + f.Label, e); }
            if (f.Role == Role.Toggle || f.Role == Role.Choice || f.Role == Role.Dropdown)
                Later.Run(() => { if (Focused == f) Speech.Say(Speech.Join(f.StateText())); }, 2, "state");
            RefreshSoon();
        }

        private static void Adjust(int dir)
        {
            var f = Focused;
            if (f == null || f.OnAdjust == null) return;
            try { f.OnAdjust(dir); } catch (Exception e) { Log.Error("adjust " + f.Label, e); }
            Later.Run(() => Speech.Say(f.StateText()), 2, "adjust");
            RefreshSoon();
        }

        private static void Detail()
        {
            var f = Focused;
            if (f == null) return;
            string d = null;
            try { d = f.Detail != null ? f.Detail() : null; } catch (Exception e) { Log.Error("detail", e); }
            if (!string.IsNullOrEmpty(d)) { Speech.Say(d); return; }
            // The game's own tooltip, by hovering the control (or the text line).
            Tooltips.Read(f.Go, f.IsControl ? f.Description : null);
        }

        private static void Back()
        {
            bool done = false;
            try { done = Current.Back(); } catch (Exception e) { Log.Error("back " + Current.Key, e); }
            if (!done) done = GameUi.Back(items);
            if (!done) Speech.Say("Nothing to go back to.");
            RefreshSoon();
        }

        /// <summary>Keeps the game's own selection on the cursor's control, so highlights and scrolling follow.</summary>
        private static void SyncSelection()
        {
            var f = Focused;
            if (f == null || !f.IsControl || f.Go == null || f.Disabled) return;
            Ui.Select(f.Go);
        }

        public static void DumpItems(string name)
        {
            var sb = new StringBuilder();
            sb.AppendLine("screen=" + CurrentName + " cursor=" + cursor);
            for (int i = 0; i < items.Count; i++)
            {
                var it = items[i];
                sb.AppendLine((i == cursor ? "> " : "  ") + (string.IsNullOrEmpty(it.Group) ? "" : "[" + it.Group + "] ") + it.Speak() + "   {" + it.Id + "}");
            }
            File.WriteAllText(Path.Combine(Log.GameRoot, "DarkestSkies.items." + name + ".txt"), sb.ToString(), new UTF8Encoding(false));
            Log.Write("CMD ", "items " + items.Count);
        }
    }
}
