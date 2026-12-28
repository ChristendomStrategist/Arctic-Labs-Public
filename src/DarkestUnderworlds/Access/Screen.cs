using System.Collections.Generic;
using Godot;

namespace DarkestUnderworlds.Access
{
    /// <summary>
    /// One screen or dialog of the game: where its nodes are, what it is called, and how it is
    /// read. The generic walk covers most screens; subclasses add what the walk cannot see.
    /// </summary>
    internal abstract class Screen
    {
        protected Screen(Node root)
        {
            Root = root;
        }

        public Node Root { get; }

        /// <summary>Spoken when the screen appears (and by Ctrl+R).</summary>
        public abstract string Name { get; }

        /// <summary>Extra words after the name when the screen appears; null for none.</summary>
        public virtual string Intro() => null;

        public virtual List<Item> BuildItems() => ItemCollector.Collect(Root);

        /// <summary>Per-frame work while this screen is on top (watching for new text and so on).</summary>
        public virtual void Tick() { }

        public virtual void OnEnter() { }

        /// <summary>Where the cursor starts when the focused control is not an item; -1 for the top.</summary>
        public virtual int InitialCursor(List<Item> items) => -1;

        public virtual void OnLeave() { }

        /// <summary>Screen keys, checked before the global ones. Return true when handled.</summary>
        public virtual bool OnKey(KeyInfo key) => false;

        /// <summary>Enter on an item with nothing to press (text); true when the screen handled it.</summary>
        public virtual bool ActivateText(Item item) => false;

        /// <summary>What Up and Down say when the screen has nothing to read.</summary>
        public virtual string EmptyText => "Nothing to read here.";

        /// <summary>Lines for Shift+F1, besides the global keys.</summary>
        public virtual string KeysHelp => null;

        /// <summary>
        /// When the game moves focus on its own (not in answer to a key), should the mod say it?
        /// The story screen says no: it moves focus to Continue after every line.
        /// </summary>
        public virtual bool AnnounceGameFocus(Control focus) => true;

        public bool IsValid => NodeUtil.Valid(Root) && Root.IsInsideTree();

        public bool Same(Screen other) => other != null && other.GetType() == GetType() && other.Root == Root;
    }

    /// <summary>A key press as the mod sees it.</summary>
    internal struct KeyInfo
    {
        public Key Key;
        public bool Ctrl, Shift, Alt, Echo;

        public bool Plain => !Ctrl && !Shift && !Alt;
        public bool Is(Key k, bool ctrl = false, bool shift = false, bool alt = false) =>
            Key == k && Ctrl == ctrl && Shift == shift && Alt == alt;
    }

    /// <summary>A screen read entirely by the generic walk, with a fixed name.</summary>
    internal class SimpleScreen : Screen
    {
        private readonly string _name;

        public SimpleScreen(Node root, string name) : base(root)
        {
            _name = name;
        }

        public override string Name => _name;
    }

    /// <summary>
    /// The game's dialogs (Options, New Game, Credits...) share one layout: a "Title Bar" with a
    /// Back button and the title label. The title becomes the screen name.
    /// </summary>
    internal class DialogScreen : Screen
    {
        private readonly string _fallback;

        public DialogScreen(Node root, string fallbackName) : base(root)
        {
            _fallback = fallbackName;
        }

        public override string Name
        {
            get
            {
                Node bar = NodeUtil.FindByName(Root, "Title Bar");
                string title = NodeUtil.Text(bar?.GetNodeOrNull("Label"));
                if (string.IsNullOrEmpty(title)) return _fallback;
                // Titles are drawn in capitals ("OPTIONS"); say them as words.
                return title.ToUpperInvariant() == title && title.Length > 1
                    ? char.ToUpperInvariant(title[0]) + title.Substring(1).ToLowerInvariant()
                    : title;
            }
        }

        public override List<Item> BuildItems()
        {
            Node bar = NodeUtil.FindByName(Root, "Title Bar");
            Node titleLabel = bar?.GetNodeOrNull("Label");
            return ItemCollector.Collect(Root, n => n == titleLabel);
        }
    }
}
