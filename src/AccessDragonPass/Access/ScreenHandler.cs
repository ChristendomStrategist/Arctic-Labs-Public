using System.Collections.Generic;
using AccessDragonPass.Input;
using AccessDragonPass.Ui;

namespace AccessDragonPass.Access
{
    /// <summary>
    /// What the mod knows about the screen on top: the snapshot, the active
    /// layer (a controller or a pop-up), and the focus order built from it.
    /// </summary>
    internal sealed class ScreenContext
    {
        public UiNode Root;             // UI view root
        public UiNode RootController;   // the game's RootController element
        public UiNode Active;           // topmost shown layer
        public List<UiNode> Layers = new List<UiNode>();
        public string Id;

        /// <summary>The tutorial hint on screen, if any (never part of the focus order).</summary>
        public UiNode Tutorial;

        /// <summary>IwUI's keyboard layer is up: a text field is being edited.</summary>
        public bool Typing;

        public static ScreenContext From(UiNode root)
        {
            var ctx = new ScreenContext { Root = root };
            ctx.RootController = root.Find(n => n.Class == "RootController");
            if (ctx.RootController != null)
                foreach (var c in ctx.RootController.Children)
                    if (c.Shown && !IsOverlay(c)) ctx.Layers.Add(c);
            foreach (var c in root.Children)
                if (c.Shown && c != ctx.RootController && c.Class != "CIwUISoftKeyboard" && !IsOverlay(c)) ctx.Layers.Add(c);
            ctx.Tutorial = root.Find(n => n.Shown && n.Class == "TutorialBox" && !string.IsNullOrWhiteSpace(n.Caption));
            foreach (var c in root.Children)
                if (c.Class == "CIwUISoftKeyboard" && c.Shown) ctx.Typing = true;
            // Unnamed full-screen elements are transition fades; look past them.
            for (int i = ctx.Layers.Count - 1; i >= 0 && ctx.Active == null; i--)
                if (!IsTransient(ctx.Layers[i])) ctx.Active = ctx.Layers[i];
            // A modal pop-up raised inside the screen (news, alerts) owns the keyboard until it closes.
            if (ctx.Active != null)
            {
                var modal = ctx.Active.Find(n => n != ctx.Active && n.Shown && IsModal(n));
                // The saga opened from the end of the game covers that screen; on the
                // Saga management screen it is the screen's own content.
                if (modal == null && ctx.Active.Find(n => n.Shown && n.NameIs("MenuHolder")) == null)
                    modal = ctx.Active.Find(n => n != ctx.Active && n.Shown && n.Class == "SagaView");
                if (modal != null) ctx.Active = modal;
            }
            ctx.Id = ctx.Active == null ? (ctx.Layers.Count > 0 ? "loading" : "") : ScreenId(ctx.Active);
            return ctx;
        }

        /// <summary>Pop-ups that block the screen they appear in.</summary>
        public static bool IsModal(UiNode n) =>
            (n.Class == "NewsController" || n.Class == "BattleResultsController" || n.Class == "ChooseLeader" || n.Class == "CIwUIAlertDialog" || n.NameIs("AlertView")) && HasContent(n);

        private static bool HasContent(UiNode n) => n.Find(c => c != n && c.Shown && !string.IsNullOrWhiteSpace(c.Caption)) != null;

        /// <summary>Hint boxes float above a screen without replacing it.</summary>
        public static bool IsOverlay(UiNode layer) => layer.Class == "TutorialBox";

        public static bool IsTransient(UiNode layer) =>
            (layer.Class == "CIwUIElement" || layer.Class == "CIwUIImage") && layer.Name.StartsWith("#");

        /// <summary>A controller is known by its class; a plain element by its name.</summary>
        public static string ScreenId(UiNode layer)
        {
            if (layer.Class != "CIwUIElement" && layer.Class != "CIwUIImage") return layer.Class;
            return layer.Name;
        }

        public UiNode Find(string name) => Active?.Find(n => n.Shown && n.NameIs(name));

        public UiNode FindAnywhere(string name) => Root?.Find(n => n.Shown && n.NameIs(name));

        public UiNode Layer(string classOrName)
        {
            foreach (var l in Layers)
                if (l.Class == classOrName || l.NameIs(classOrName)) return l;
            return null;
        }
    }

    /// <summary>Per-screen behaviour. The defaults give every screen generic navigation.</summary>
    internal class ScreenHandler
    {
        /// <summary>Spoken screen name.</summary>
        public virtual string Title(ScreenContext ctx) => Labels.Humanize(ctx.Id.Replace("Controller", ""));

        /// <summary>What to say when the screen appears (after the title): by default its story-length text.</summary>
        public virtual string Intro(ScreenContext ctx)
        {
            var parts = new List<string>();
            foreach (var it in ItemBuilder.Build(ctx.Active))
                if (it.Kind == ItemKind.Text && AccessController.IsParagraph(it.Label)) parts.Add(it.Label);
            return TextUtil.Join(parts.ToArray());
        }

        /// <summary>Read new story-length text as soon as it appears on this screen.</summary>
        public virtual bool AutoReadParagraphs => true;

        /// <summary>True once the screen has filled in enough to announce.</summary>
        public virtual bool IsReady(ScreenContext ctx, List<Item> items) => items.Count > 0;

        /// <summary>Where focus starts when the screen appears; -1 for the first button.</summary>
        public virtual int InitialFocus(ScreenContext ctx, List<Item> items) => -1;

        /// <summary>The focus order.</summary>
        public virtual List<Item> BuildItems(ScreenContext ctx) => ItemBuilder.Build(ctx.Active);

        /// <summary>Called every tick while this screen is active, to announce changes.</summary>
        public virtual void Tick(ScreenContext ctx, AccessController ac) { }

        /// <summary>Screen-specific keys. Return true when handled.</summary>
        public virtual bool HandleKey(ScreenContext ctx, AccessController ac, KeyPress key) => false;

        /// <summary>Everything worth reading on F5.</summary>
        public virtual string ReadAll(ScreenContext ctx, List<Item> items)
        {
            var parts = new List<string>();
            foreach (var it in items) if (it.Kind == ItemKind.Text) parts.Add(it.Label);
            return TextUtil.Join(parts.ToArray());
        }

        /// <summary>
        /// The answers to the question on screen: by default the buttons that
        /// follow the first story-length paragraph. Number keys pick them.
        /// </summary>
        public virtual List<Item> Choices(ScreenContext ctx, List<Item> items)
        {
            var list = new List<Item>();
            int first = items.FindIndex(i => i.Kind == ItemKind.Text && AccessController.IsParagraph(i.Label));
            if (first < 0) return list;
            for (int i = first + 1; i < items.Count; i++)
                if (items[i].Kind == ItemKind.Button || items[i].Kind == ItemKind.Row) list.Add(items[i]);
            return list;
        }

        /// <summary>Extra lines for Shift+F1.</summary>
        public virtual string Help(ScreenContext ctx) => "";

        /// <summary>The element Escape presses, or null.</summary>
        public virtual UiNode BackButton(ScreenContext ctx)
        {
            if (ctx.Active == null) return null;
            foreach (var n in ctx.Active.Descendants())
            {
                if (!n.Shown || !ItemBuilder.IsButton(n)) continue;
                string t = (Labels.For(n) ?? "").ToLowerInvariant();
                if (t == "back" || t == "close" || t == "cancel" || t == "done" || t == "ok" || t.StartsWith("close"))
                    return n;
            }
            return null;
        }
    }
}
