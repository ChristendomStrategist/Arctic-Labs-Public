using AccessDragonPass.Game;

namespace AccessDragonPass.Ui
{
    /// <summary>Copies the live IwUI tree into <see cref="UiNode"/>s. Call only while parked.</summary>
    internal static class UiReader
    {
        private const int MaxNodes = 6000;
        private static int _count;

        /// <summary>The whole on-screen tree, from the UI view's root element.</summary>
        public static UiNode ReadScreen()
        {
            uint root = IwUi.RootElement;
            if (root == 0) return null;
            _count = 0;
            return Read(root, null, 0, 0, true, 0);
        }

        public static UiNode Read(uint el, UiNode parent, int baseX, int baseY, bool parentShown, int depth)
        {
            string cls = GameImage.ClassOf(el);
            if (cls == null || depth > 40 || ++_count > MaxNodes) return null;
            var n = new UiNode
            {
                Addr = el,
                Class = cls,
                Parent = parent,
                NameHash = IwUi.NameHash(el),
                X = Mem.I32(el + IwUi.El_PosX),
                Y = Mem.I32(el + IwUi.El_PosY),
                W = Mem.I32(el + IwUi.El_SizeW),
                H = Mem.I32(el + IwUi.El_SizeH),
            };
            n.OwnVisible = IwUi.IsVisible(el);
            n.Colour = Mem.U32(el + IwUi.El_Colour);
            n.Shown = parentShown && n.OwnVisible;
            n.AbsX = baseX + n.X;
            n.AbsY = baseY + n.Y;
            n.Caption = IwUi.Caption(el);
            n.IsButtonLike = IwUi.IsButtonLike(el);
            n.Enabled = IwUi.IsEnabled(el);
            ReadExtra(n);

            int count = IwUi.ChildCount(el);
            for (int i = 0; i < count; i++)
            {
                uint c = IwUi.Child(el, i);
                if (c == 0) continue;
                var child = Read(c, n, n.AbsX + ScrollX(n), n.AbsY + ScrollY(n), n.Shown, depth + 1);
                if (child != null) n.Children.Add(child);
            }
            return n;
        }

        /// <summary>Class-specific fields (checkbox state, list rows...). Filled in as they are mapped.</summary>
        private static void ReadExtra(UiNode n)
        {
            if (n.IsButtonLike && !IwUi.IsListItm(n.Addr))
                n.UpTexture = IwUi.ButtonUpTexture(n.Addr);
            if (n.Class == "CIwUIImage")
                n.Texture = IwUi.ImageTexture(n.Addr);
            if (n.Class == "CPersonModel")
            {
                n.PersonName = IwUi.PersonNameAge(n.Addr);
                n.PersonId = IwUi.PersonId(n.Addr);
            }
            if (n.Class == "ReorganizeController")
            {
                n.Ring = new short[7];
                for (int i = 0; i < 7; i++) n.Ring[i] = Mem.I16(n.Addr + IwUi.Reorganize_Ring + (uint)(2 * i));
            }
            if (n.Class == "CIwUISlider")
            {
                n.SliderValue = IwUi.ShortProperty(n.Addr, IwUi.Hash_SliderValue, 0);
                n.SliderMin = IwUi.ShortProperty(n.Addr, IwUi.Hash_SliderMin, 0);
                n.SliderMax = IwUi.ShortProperty(n.Addr, IwUi.Hash_SliderMax, 100);
            }
            if (n.Class == "CTextButton" || n.Class == "CCheckBox" || n.Class == "CIwUILabel")
                n.TextColour = IwUi.TextColour(n.Addr);
            if (n.IsButtonLike && IwUi.IsListItm(n.Addr))
            {
                n.IsListItm = true;
                n.Checked = Mem.U8(n.Addr + IwUi.ListItm_Selected) != 0;
            }
            if (n.Class == "ListFilter")
                n.Index = Mem.I32(n.Addr + IwUi.ListFilter_Selected);
            if (IwUi.IsCheckbox(n.Addr))
            {
                n.IsCheckbox = true;
                n.Checked = IwUi.IsChecked(n.Addr);
                n.IsRadio = n.Class == "CCheckBox" && Mem.U8(n.Addr + IwUi.CCheckBox_RadioFlag) != 0;
                // A CCheckBox the game has made unselectable (a blessing not yet learned) is drawn dimmed.
                if (n.Class == "CCheckBox" && Mem.U8(n.Addr + IwUi.CCheckBox_Selectable) == 0) n.Enabled = false;
            }
        }

        // Scrollable views offset their content; unknown until mapped.
        private static int ScrollX(UiNode n) => 0;
        private static int ScrollY(UiNode n) => 0;
    }
}
