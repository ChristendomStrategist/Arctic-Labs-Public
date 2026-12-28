using System.Collections.Generic;
using System.Text;

namespace AccessDragonPass.Ui
{
    /// <summary>
    /// A copy of one IwUI element, taken while the game was parked. Snapshots
    /// are plain managed objects, so the rest of the mod never touches game
    /// memory directly and can hold on to them between ticks.
    /// </summary>
    internal sealed class UiNode
    {
        public uint Addr;
        public string Class;
        public uint NameHash;
        public string Caption;          // null when the element has no caption property
        public bool? Checked;           // checkboxes and radio buttons, once mapped
        public int Index = -1;          // selected index of list-like widgets (ListFilter)
        public uint TextColour;         // textColour property, 0xAABBGGRR; 0 when unset
        public uint Colour;             // element tint, 0xAABBGGRR
        public uint UpTexture;          // buttons: name hash of the texture drawn when not pressed
        public uint Texture;            // images: name hash of the texture shown
        public string TextureName => TextureVariants.Name(Texture);
        public int SliderValue, SliderMin, SliderMax;   // CIwUISlider
        public string PersonName;       // CPersonModel: "Name, age N" from the game's people data
        public int PersonId;            // CPersonModel: id in the game's people data
        public short[] Ring;            // ReorganizeController: the seven ring slots (person ids, -1 empty; [0] chief)

        /// <summary>
        /// Drawn in the blue the game uses for an advisor's recommended
        /// responses (normal response text is dark brown).
        /// </summary>
        public bool IsHighlighted
        {
            get
            {
                if (TextColour == 0 || Class != "CTextButton") return false;
                int r = (int)(TextColour & 0xFF), g = (int)((TextColour >> 8) & 0xFF), b = (int)((TextColour >> 16) & 0xFF);
                return b > r + 0x30 && b > g + 0x10;
            }
        }
        public bool IsButtonLike;       // derives from CIwUIButton (can be pressed from the game thread)
        public bool IsCheckbox;         // derives from CIwUICheckbox
        public bool IsListItm;          // a PickListView row (selected state in Checked)
        public bool IsRadio;            // a CCheckBox in radio mode: clicking a checked one does nothing
        public bool Enabled = true;     // the element's "enabled" property
        public bool OwnVisible;
        public bool Shown;              // visible itself and every ancestor visible
        public int X, Y, W, H;          // relative to parent
        public int AbsX, AbsY;          // in UI (root) coordinates
        public UiNode Parent;
        public readonly List<UiNode> Children = new List<UiNode>();

        public string Name => UiNames.Get(NameHash);

        public bool Is(string cls) => Class == cls;
        public bool NameIs(string name) => NameHash == IwUi.Hash(name);

        public int CenterX => AbsX + W / 2;
        public int CenterY => AbsY + H / 2;

        public string Text => TextUtil.ForSpeech(Caption);

        /// <summary>Depth-first search of this subtree.</summary>
        public UiNode Find(string name)
        {
            uint h = IwUi.Hash(name);
            return Find(n => n.NameHash == h);
        }

        public UiNode Find(System.Predicate<UiNode> match)
        {
            if (match(this)) return this;
            foreach (var c in Children)
            {
                var r = c.Find(match);
                if (r != null) return r;
            }
            return null;
        }

        public IEnumerable<UiNode> Descendants()
        {
            foreach (var c in Children)
            {
                yield return c;
                foreach (var d in c.Descendants()) yield return d;
            }
        }

        /// <summary>Nearest ancestor (or self) whose class is one of <paramref name="classes"/>.</summary>
        public UiNode Ancestor(params string[] classes)
        {
            for (var n = this; n != null; n = n.Parent)
                foreach (var c in classes)
                    if (n.Class == c) return n;
            return null;
        }

        /// <summary>All caption text in this subtree, in tree order.</summary>
        public string AllText(bool shownOnly = true)
        {
            var sb = new StringBuilder();
            Collect(this, sb, shownOnly);
            return TextUtil.ForSpeech(sb.ToString());
        }

        private static void Collect(UiNode n, StringBuilder sb, bool shownOnly)
        {
            if (shownOnly && !n.Shown) return;
            if (!string.IsNullOrWhiteSpace(n.Caption))
            {
                if (sb.Length > 0) sb.Append(". ");
                sb.Append(n.Caption);
            }
            foreach (var c in n.Children) Collect(c, sb, shownOnly);
        }

        public override string ToString() =>
            $"{Class} '{Name}'{(Shown ? "" : " (hidden)")} [{AbsX},{AbsY} {W}x{H}]{(Caption != null ? " \"" + TextUtil.ForSpeech(Caption) + "\"" : "")}{(TextureName != null ? " <" + TextureName + ">" : "")}{(TextColour != 0 ? $" text={TextColour:X8}" : "")}{(Colour != 0xFFFFFFFF ? $" tint={Colour:X8}" : "")}";

        public void Dump(StringBuilder sb, int depth = 0)
        {
            sb.Append(' ', depth * 2).Append(ToString()).Append('\n');
            foreach (var c in Children) c.Dump(sb, depth + 1);
        }
    }
}
