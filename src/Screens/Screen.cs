using System;
using System.Collections.Generic;
using UnityEngine;

namespace DarkestSkies
{
    /// <summary>
    /// One accessible screen: a predicate over live game state plus a fresh
    /// declaration of its items. Screens hold no cursor; the manager keeps it
    /// and finds it again by item id after every rebuild.
    /// </summary>
    internal abstract class Screen
    {
        /// <summary>Stable key for logging.</summary>
        public abstract string Key { get; }

        /// <summary>Spoken when the screen opens. Null or "" = say nothing (the first text usually names it).</summary>
        public virtual string Name { get { return null; } }

        /// <summary>Higher wins when several are active (a popup over a panel).</summary>
        public virtual int Priority { get { return 0; } }

        public abstract bool IsActive();

        public abstract void Build(List<Item> items);

        /// <summary>New text appearing on the open screen is read out (story results). Off for live HUDs.</summary>
        public virtual bool ReadChanges { get { return true; } }

        /// <summary>Backspace. True when handled.</summary>
        public virtual bool Back() { return false; }

        /// <summary>Screen-specific keys, checked before navigation. True when the key was used.</summary>
        public virtual bool HandleKey() { return false; }

        /// <summary>The mod reads arrows, Enter and Tab here. False for the flight view, where those keys are free.</summary>
        public virtual bool Navigable { get { return true; } }

        /// <summary>Id of the item to land on when the screen opens; null = first control.</summary>
        public virtual string LandingId(List<Item> items) { return null; }

        /// <summary>False while the screen is still filling in: its opening is read once it settles.</summary>
        public virtual bool Ready(List<Item> items) { return true; }

        /// <summary>Controls the cursor should not jump to by itself (a panel's Close button, its arrows).</summary>
        public virtual bool Chrome(Item i) { return false; }

        /// <summary>True when using this control opens content the cursor should move into (a port's place).</summary>
        public virtual bool OpensContent(Item used) { return false; }

        /// <summary>What the opening announcement says before the focused item; null = the texts before the first control.</summary>
        public virtual string Intro(List<Item> items) { return null; }

        public virtual void OnOpen() { }
        public virtual void OnClose() { }
        public virtual void Tick() { }
    }

    /// <summary>
    /// A screen that is a piece of the game's UI found by path, read generically
    /// by Scan. Active while the piece is visible and has something to use.
    /// </summary>
    internal class ContainerScreen : Screen
    {
        private readonly string key, name, path;
        private readonly int priority;
        private readonly bool needsControl;

        private readonly Func<bool> when;

        public ContainerScreen(string key, string path, int priority, string name = null, bool needsControl = true, Func<bool> when = null)
        {
            this.key = key; this.path = path; this.priority = priority; this.name = name; this.needsControl = needsControl; this.when = when;
        }

        public override string Key { get { return key; } }
        public override string Name { get { return name; } }
        public override int Priority { get { return priority; } }

        protected Transform root;

        public override bool IsActive()
        {
            if (when != null && !when()) return false;
            root = Find.Path(path);
            if (root == null || !Ui.Visible(root.gameObject)) return false;
            return HasContent(root, needsControl);
        }

        public static bool HasContent(Transform root, bool needsControl)
        {
            foreach (var s in U.InChildren<UnityEngine.UI.Selectable>(root))
                if (Ui.Usable(s)) return true;
            if (needsControl) return false;
            return Ui.Texts(root).Count > 0;
        }

        public override void Build(List<Item> items)
        {
            items.AddRange(Scan.Build(root));
            Story.Tidy(items);
        }

        /// <summary>
        /// A story panel beside other controls (a port's places, the panel's close button):
        /// land on the first choice in the story itself.
        /// </summary>
        /// <summary>A port shows its list of places a moment before the story or shop beside it.</summary>
        public override bool Ready(List<Item> items)
        {
            bool places = false;
            foreach (var i in items)
                if (i.Root != null && Under(i.Root, "LocationList")) { places = true; break; }
            return !places || Content(items) != null;
        }

        /// <summary>
        /// Land on the first control of the content, past a panel's header (close button,
        /// panel arrows) and a port's list of places.
        /// </summary>
        public override string LandingId(List<Item> items)
        {
            var c = Content(items);
            if (c != null) return c.Id;
            // Nothing to use past the header (an Officers panel with no officers): land on the first line of it.
            bool header = false;
            foreach (var i in items)
            {
                if (i.Root == null) continue;
                if (InPanelHeader(i.Root) || Under(i.Root, "LocationList")) { header = true; continue; }
                if (header) return i.Id;
            }
            return null;
        }

        public override bool Chrome(Item i)
        {
            return i != null && i.Root != null && (InPanelHeader(i.Root) || Under(i.Root, "LocationList"));
        }

        public override bool OpensContent(Item used)
        {
            return used != null && used.Root != null && Under(used.Root, "LocationList") && !Under(used.Root, "Header");
        }

        private Item Content(List<Item> items)
        {
            foreach (var i in items)
            {
                if (!i.IsControl || i.Disabled || i.Root == null) continue;
                if (InPanelHeader(i.Root) || Under(i.Root, "LocationList")) continue;
                return i;
            }
            return null;
        }

        /// <summary>Inside a panel's header: the bar with its title, Close button and panel arrows.</summary>
        private bool InPanelHeader(Transform t)
        {
            for (; t != null && t != root; t = t.parent)
                if (t.name == "Header" && (t.Find("ExitButton") != null || t.Find("RightHandHeaderArrows") != null))
                    return true;
            return false;
        }

        private bool Under(Transform t, string name)
        {
            for (; t != null && t != root; t = t.parent)
                if (t.name == name) return true;
            return false;
        }
    }
}
