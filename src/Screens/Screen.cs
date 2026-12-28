using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace AccessibleOperatorII
{
    internal class Item
    {
        public object Key;
        public Func<string> Label;
        public Action Activate;
        /// <summary>Left/Right. Return value spoken; null = speak the label again.</summary>
        public Func<int, string> Adjust;
        /// <summary>Extra detail on demand (Shift+Enter / I).</summary>
        public Func<string> Detail;
        public GameObject Go;
        /// <summary>Activation changes the whole screen: no check that the item is still there.</summary>
        public bool Quiet;

        public Item(object key, Func<string> label, Action activate = null)
        {
            Key = key; Label = label; Activate = activate;
        }

        public string Text()
        {
            try { return Label != null ? Label() ?? "" : ""; }
            catch (Exception e) { Log.Error("label", e); return "?"; }
        }
    }

    /// <summary>
    /// A screen is a flat list of items walked with Up/Down, Home/End, first
    /// letters; Enter activates, Left/Right adjusts. Subclasses rebuild the
    /// list from the live UI; focus is kept across rebuilds by item key.
    /// </summary>
    internal abstract class Screen
    {
        public abstract string Id { get; }
        public abstract bool IsActive();
        /// <summary>Spoken when the screen opens.</summary>
        public virtual string Title() { return ""; }

        protected readonly List<Item> Items = new List<Item>();
        protected int Index;
        private float nextRefresh;
        private float settleAt = -1f;
        private object settleKey;
        protected bool FirstLetterNav = true;
        protected bool Wrap = true;
        /// <summary>After an activation, read the first item that appears (a search result).</summary>
        protected bool AnnounceNewItems;
        private HashSet<object> watchBefore;
        private float watchUntil = -1f;
        protected float RefreshInterval = 0.3f;

        public Item Current { get { return Index >= 0 && Index < Items.Count ? Items[Index] : null; } }
        public int Count { get { return Items.Count; } }

        protected abstract void Build(List<Item> items);

        public virtual void Enter()
        {
            ResetPending();
            Index = 0;
            Refresh();
            Announce(true);
        }

        public virtual void Leave() { }

        /// <summary>Title then the focused item.</summary>
        protected virtual void Announce(bool withTitle)
        {
            Speech.Say(TitleAndCurrent(withTitle ? Title() : ""));
        }

        /// <summary>Title then the focused item, once when the item is the window's own heading ("Free game").</summary>
        protected string TitleAndCurrent(string title)
        {
            string cur = Current != null ? Current.Text() : "";
            if (string.Equals(Speech.Clean(title), Speech.Clean(cur), StringComparison.OrdinalIgnoreCase)) cur = "";
            return Speech.Join(title, cur);
        }

        public void Refresh()
        {
            object key = Current != null ? Current.Key : null;
            Items.Clear();
            try { Build(Items); }
            catch (Exception e) { Log.Error(Id + ".Build", e); }
            if (key != null)
            {
                int i = Items.FindIndex(x => Equals(x.Key, key));
                if (i >= 0) { Index = i; return; }
            }
            if (Index >= Items.Count) Index = Items.Count - 1;
            if (Index < 0) Index = 0;
        }

        public virtual void Tick()
        {
            float now = Time.realtimeSinceStartup;
            if (now >= nextRefresh)
            {
                nextRefresh = now + RefreshInterval;
                Refresh();
            }
            if (settleAt > 0 && now >= settleAt)
            {
                settleAt = -1f;
                Refresh();
                // The activated item disappeared: the UI changed under us, say where we are now.
                if (Current != null && !Equals(Current.Key, settleKey) && Items.FindIndex(x => Equals(x.Key, settleKey)) < 0)
                {
                    Index = 0;
                    watchUntil = -1f;
                    Speech.Queue(Current.Text());
                }
            }
            if (watchUntil > 0f && settleAt < 0f)
            {
                if (now >= watchUntil || watchBefore == null) watchUntil = -1f;
                else
                {
                    var fresh = Items.Find(x => x.Key != null && !watchBefore.Contains(x.Key));
                    if (fresh != null)
                    {
                        Speech.Queue(fresh.Text());
                        // A progress line ("Searching...") is not the result: keep watching for it.
                        if (fresh.Activate == null && fresh.Adjust == null)
                        {
                            foreach (var it in Items) if (it.Key != null) watchBefore.Add(it.Key);
                            watchUntil = now + 8f;
                        }
                        else watchUntil = -1f;
                    }
                }
            }
            HandleKeys();
        }

        protected void CancelSettle() { settleAt = -1f; watchUntil = -1f; }

        /// <summary>Called on every screen switch: a check queued before leaving must not fire on return.</summary>
        public void ResetPending() { settleAt = -1f; watchUntil = -1f; }

        protected void Settle(float delay = 0.4f)
        {
            settleKey = Current != null ? Current.Key : null;
            settleAt = Time.realtimeSinceStartup + delay;
            if (AnnounceNewItems)
            {
                watchBefore = new HashSet<object>();
                foreach (var it in Items) if (it.Key != null) watchBefore.Add(it.Key);
                watchUntil = settleAt + 4f;
            }
        }

        protected virtual bool HandleKeys()
        {
            if (Keys.Take(KeyCode.DownArrow)) { Move(1); return true; }
            if (Keys.Take(KeyCode.UpArrow)) { Move(-1); return true; }
            if (Keys.Take(KeyCode.Home)) { MoveTo(0); return true; }
            if (Keys.Take(KeyCode.End)) { MoveTo(Items.Count - 1); return true; }
            if (Keys.Take(KeyCode.PageDown)) { MoveTo(Math.Min(Items.Count - 1, Index + 10)); return true; }
            if (Keys.Take(KeyCode.PageUp)) { MoveTo(Math.Max(0, Index - 10)); return true; }
            if (Keys.Enter()) { ActivateCurrent(); return true; }
            if (Keys.Take(KeyCode.Space)) { ActivateCurrent(); return true; }
            if (Keys.Take(KeyCode.LeftArrow)) { AdjustCurrent(-1); return true; }
            if (Keys.Take(KeyCode.RightArrow)) { AdjustCurrent(1); return true; }
            if (Keys.Enter(Mod.Shift) || Keys.Take(KeyCode.I)) { DetailCurrent(); return true; }
            if (FirstLetterNav)
            {
                char c = Keys.Letter();
                if (c != '\0' && Keys.Mods == Mod.None) { Keys.Consume(KeyCode.A + (c - 'a')); FirstLetter(c); return true; }
            }
            return false;
        }

        public void Move(int dir)
        {
            Refresh();
            if (Items.Count == 0) { Speech.Say("Nothing here"); return; }
            int n = Index + dir;
            if (n < 0 || n >= Items.Count)
            {
                if (!Wrap) { Speech.Say(Current.Text()); return; }
                n = (n + Items.Count) % Items.Count;
            }
            Index = n;
            Speech.Say(Current.Text());
        }

        public void MoveTo(int i)
        {
            Refresh();
            if (Items.Count == 0) { Speech.Say("Nothing here"); return; }
            Index = Mathf.Clamp(i, 0, Items.Count - 1);
            Speech.Say(Current.Text());
        }

        protected void FirstLetter(char c)
        {
            Refresh();
            for (int step = 1; step <= Items.Count; step++)
            {
                int i = (Index + step) % Items.Count;
                string t = Items[i].Text().TrimStart();
                if (t.Length > 0 && char.ToLowerInvariant(t[0]) == c)
                {
                    Index = i;
                    Speech.Say(Items[i].Text());
                    return;
                }
            }
        }

        protected virtual void ActivateCurrent()
        {
            Refresh();
            var it = Current;
            if (it == null) return;
            if (it.Activate == null)
            {
                if (it.Adjust != null) { AdjustCurrent(1); return; }
                Speech.Say(it.Text());
                return;
            }
            try { it.Activate(); }
            catch (Exception e) { Log.Error(Id + " activate", e); }
            if (!it.Quiet) Settle();
        }

        protected virtual void AdjustCurrent(int dir)
        {
            var it = Current;
            if (it == null || it.Adjust == null) return;
            string r = null;
            try { r = it.Adjust(dir); }
            catch (Exception e) { Log.Error(Id + " adjust", e); }
            Speech.Say(r ?? it.Text());
        }

        protected void DetailCurrent()
        {
            var it = Current;
            if (it == null) return;
            string d = it.Detail != null ? it.Detail() : null;
            Speech.Say(string.IsNullOrEmpty(d) ? it.Text() : d);
        }

        public string DumpItems()
        {
            Refresh();
            var sb = new StringBuilder();
            sb.AppendLine("screen " + Id + ": " + Title());
            for (int i = 0; i < Items.Count; i++)
                sb.AppendLine((i == Index ? "> " : "  ") + Items[i].Text());
            return sb.ToString();
        }
    }
}
