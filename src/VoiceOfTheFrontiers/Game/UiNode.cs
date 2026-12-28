using System.Collections.Generic;

namespace VoiceOfTheFrontiers.Game
{
    internal enum NodeKind
    {
        Other,
        Label,       // CCLabelBMFont / CCLabelAtlas (Text is set)
        Sprite,      // CCSprite (Frame may be set)
        MenuItem,    // CCMenuItem (Enabled/Selected/Hover* set)
        Table,       // CCTableView (CellCount, View*)
        Scroll,      // CCScrollView that is not a table
        Cell,        // CCTableViewCell (CellIdx)
        Slider,      // CCControlSlider
        Checkbox,    // STECheckbox
        Hover,       // STHover / hover layers: tooltips, never read as content
        TextWriter,  // CCGTextWriterWidget: typewriter text
    }

    /// <summary>
    /// A snapshot of one cocos2d node, read from the game across the process
    /// boundary. Positions are already resolved to the running scene's world
    /// space (cocos points, y-up) so children can be sorted and clicked.
    /// </summary>
    internal sealed class UiNode
    {
        public uint Addr;
        public string Class;         // RTTI class, e.g. "cocos2d::CCLabelBMFont", "STNewGameCell"
        public NodeKind Kind;
        public string Text;          // label text if this node is a label, else null
        public string Frame;         // sprite-frame name (sprites; menu items take their normal image's)
        public int Opacity = 255;    // displayed opacity where the class exposes one
        public int Tag;
        public int ZOrder;
        public bool Visible;         // this node's own m_bVisible
        public bool VisibleChain;    // visible and every ancestor visible
        public float ScaleX = 1, ScaleY = 1;

        // CCMenuItem
        public bool Enabled = true;
        public bool Selected;
        public string HoverTitle, HoverDesc, HoverClass;
        public uint Listener, Selector;
        public uint NormalImage, DisabledImage;

        // CCTableView / CCScrollView
        public int CellCount = -1;
        public float[] CellPositions;   // m_vCellsPositions: cell i spans [pos[i], pos[i+1]) along the scroll axis
        public int FillOrder;           // 0 top-down, 1 bottom-up
        public int Direction = 1;
        public float ViewW, ViewH;
        public uint Container;
        // CCTableViewCell
        public int CellIdx = -1;

        // CCControlSlider
        public float SliderValue, SliderMin, SliderMax;

        // Crew combat: the character a skeleton node draws (from the position tooltips)
        public string CrewName, CrewJob;
        public int CrewSlot = -1;
        public int CrewHp = -1, CrewMorale = -1;

        // CCTMXTiledMap: size in tiles and tile size in its own (unscaled) points
        public int TmxCols, TmxRows;
        public float TmxTileW, TmxTileH;
        // STRegionMap (the quadrant map screen): the player's ship tile
        public int ShipCol = -1, ShipRow = -1;
        public uint ShipNode;

        // World-space (cocos points, origin bottom-left, y up).
        public float WorldX, WorldY;    // centre of the node's content box
        public float WorldW, WorldH;    // content size after cumulative scale

        public UiNode Parent;
        public readonly List<UiNode> Children = new List<UiNode>();

        public float Left => WorldX - WorldW / 2f;
        public float Right => WorldX + WorldW / 2f;
        public float Top => WorldY + WorldH / 2f;
        public float Bottom => WorldY - WorldH / 2f;

        public bool IsLabel => Text != null;

        /// <summary>Visible to a sighted player: visible chain and not faded out.</summary>
        public bool Shown => VisibleChain && Opacity > 8;

        /// <summary>Depth-first pre-order walk (this node first), without recursion.</summary>
        public IEnumerable<UiNode> Descendants()
        {
            var stack = new Stack<UiNode>();
            stack.Push(this);
            while (stack.Count > 0)
            {
                var n = stack.Pop();
                yield return n;
                for (int i = n.Children.Count - 1; i >= 0; i--) stack.Push(n.Children[i]);
            }
        }

        /// <summary>First descendant matching <paramref name="pred"/>, depth-first.</summary>
        public UiNode Find(System.Func<UiNode, bool> pred)
        {
            foreach (var n in Descendants())
                if (pred(n)) return n;
            return null;
        }

        /// <summary>Nearest ancestor (not this node) matching <paramref name="pred"/>.</summary>
        public UiNode Ancestor(System.Func<UiNode, bool> pred)
        {
            for (var p = Parent; p != null; p = p.Parent)
                if (pred(p)) return p;
            return null;
        }

        public bool IsInside(UiNode ancestor)
        {
            for (var p = Parent; p != null; p = p.Parent)
                if (p == ancestor) return true;
            return false;
        }

        public override string ToString()
        {
            var sb = new System.Text.StringBuilder();
            sb.Append(Rtti.Short(Class) ?? "?");
            sb.Append($" {Addr:X8}");
            if (Text != null) sb.Append(" \"").Append(Text.Length > 60 ? Text.Substring(0, 60) + "…" : Text).Append('"');
            if (Frame != null) sb.Append(" [").Append(Frame).Append(']');
            if (HoverTitle != null) sb.Append(" hover=\"").Append(HoverTitle).Append('"');
            if (Kind == NodeKind.MenuItem && !Enabled) sb.Append(" disabled");
            if (Kind == NodeKind.MenuItem && Selected) sb.Append(" selected");
            if (CellCount >= 0) sb.Append($" cells={CellCount} view={ViewW:0}x{ViewH:0}");
            if (CellIdx >= 0) sb.Append($" idx={CellIdx}");
            sb.Append($" @({WorldX:0},{WorldY:0}) {WorldW:0}x{WorldH:0}");
            if (Tag != 0) sb.Append($" tag={Tag}");
            if (Opacity < 255) sb.Append($" op={Opacity}");
            if (!VisibleChain) sb.Append(" (hidden)");
            return sb.ToString();
        }
    }
}
