using AccessDragonPass.Game;

namespace AccessDragonPass.Ui
{
    /// <summary>
    /// Field layout of Marmalade IwUI objects in this build, recovered from
    /// live memory (see docs/game-internals.md for how each was confirmed).
    /// All reads assume the game thread is parked.
    /// </summary>
    internal static class IwUi
    {
        // ---- globals (RVAs into the s86) ----
        public const uint G_UIView = 0x4DBF54;          // CIwUIView* (IwGetUIView)
        public const uint G_RootController = 0x4C62B4;  // RootController*

        // ---- CIwUIView ----
        public const uint View_RootElement = 0x0C;      // embedded CIwUIElement

        // ---- CIwManaged ----
        public const uint Managed_Hash = 0x04;          // IwHashString(name): lowercase djb2

        // ---- CIwUIElement ----
        public const uint El_Parent = 0x18;
        public const uint El_Children = 0x1C;           // CIwUIElement** data
        public const uint El_ChildCount = 0x20;
        public const uint El_Flags = 0x2C;
        public const uint El_PosX = 0x5C;               // int32, relative to parent
        public const uint El_PosY = 0x60;
        public const uint El_SizeW = 0x64;
        public const uint El_SizeH = 0x68;
        public const uint El_PropFirst = 0xB8;          // CIwProperty* (list linked through +0x10)
        public const uint El_Colour = 0x9C;             // 0xAABBGGRR tint; segmented buttons show the selected one opaque

        public const uint Flag_Visible = 0x00020000;

        // ---- CIwProperty ----
        public const uint Prop_Hash = 0x04;
        public const uint Prop_Next = 0x10;
        public const uint Prop_Value = 0x14;            // CIwPropertyString: -> { char* }

        public static readonly uint Hash_Caption = Hash("caption");
        public static readonly uint Hash_Enabled = Hash("enabled");
        public static readonly uint Hash_TextColour = Hash("textColour");

        /// <summary>The element's textColour property as 0xAABBGGRR, or 0 if it has none.</summary>
        public static uint TextColour(uint el)
        {
            uint p = Property(el, Hash_TextColour);
            return p == 0 ? 0 : Mem.U32(p + Prop_Value);
        }

        // ---- CIwUIButton ----
        public const uint Fn_ButtonSetPressed = 0x93653;  // void __thiscall CIwUIButton::SetPressed(bool)
        public const uint Btn_Pressed = 0xF4;             // bool
        public const uint Fn_ButtonSetEnabled = 0x9357C;  // void __thiscall CIwUIButton::SetEnabled(bool): SetPressed ignores a disabled button
        private const int VtSlot_ButtonMarker = 36;        // a CIwUIButton override every button subclass keeps
        private const uint Rva_ButtonMarker = 0x938CD;

        /// <summary>True for CIwUIButton and everything derived from it.</summary>
        public static bool IsButtonLike(uint el)
        {
            uint vt = Mem.U32(el);
            return vt != 0 && Mem.U32(vt + 4 * VtSlot_ButtonMarker) == GameImage.Rva(Rva_ButtonMarker);
        }

        // ---- ListFilter (the game's sliding category strip) ----
        public const uint ListFilter_Selected = 0x120;      // int: index of the selected segment
        public const uint FilterSegment_Strip = 0x100;      // ListFilterSegment -> its ListFilterSegments strip
        public const uint Fn_SegmentsTapped = 0x160930;     // void __thiscall ListFilterSegments::SegmentTapped(ListFilterSegment*)

        // ---- PickListItm and the other *ListItm rows (PickListView lists) ----
        private const int VtSlot_KeyHandler = 34;
        private const uint Rva_ListItmKeyHandler = 0x19C8E0;  // shared by Pick/Lore/Raid/Deity/Fortification rows
        public const uint Fn_ListItmToggleSelect = 0x19D0C0;  // void __thiscall PickListItm::ToggleSelected()
        public const int VtSlot_ListItmNotify = 52;           // void __thiscall (int index, int x, int y): tells the list
        public const uint ListItm_Index = 0x104;
        public const uint ListItm_Selected = 0x120;           // bool

        public static bool IsListItm(uint el)
        {
            uint vt = Mem.U32(el);
            return vt != 0 && Mem.U32(vt + 4 * VtSlot_KeyHandler) == GameImage.Rva(Rva_ListItmKeyHandler);
        }

        // ---- CIwUISlider ----
        public const uint Fn_SliderSetValue = 0x9EC67;      // void __thiscall CIwUISlider::SetValue(short): clamps, fires OnSliderChanged
        public static readonly uint Hash_SliderValue = Hash("sliderValue");
        public static readonly uint Hash_SliderMin = Hash("sliderMin");
        public static readonly uint Hash_SliderMax = Hash("sliderMax");

        /// <summary>A short (int16) property's value, or <paramref name="fallback"/> when absent.</summary>
        public static int ShortProperty(uint el, uint hash, int fallback)
        {
            uint p = Property(el, hash);
            return p == 0 ? fallback : Mem.I16(p + Prop_Value);
        }

        // ---- CPersonModel (portraits in CPersonListView: ring, leader choosers) ----
        public const uint Person_Owner = 0x104;             // the list's selection object
        public const uint Person_Index = 0x108;             // this portrait's index in it
        public const uint Fn_PersonSelect = 0x19B5C0;       // void __thiscall PersonList::Select(int index): what a tap does
        public const uint Person_SortedIdsBegin = 0x120;    // each portrait's copy of the list's ids, in display order
        public const uint Person_SortedIdsEnd = 0x124;

        // ---- the clan's people (game data) ----
        public const uint G_People = 0x4B1278;              // our clan's record; its people array is at +0xE0 (lookup: 0x136EC0)
        public const uint People_Begin = 0xE0, People_End = 0xE4;
        public const uint PersonSize = 0x78;                // id N is entry N-1
        public const uint Person_Age = 0x00;                // short
        public const uint Person_NameBegin = 0x0C, Person_NameEnd = 0x10;   // std::string begin/end

        public const uint Reorganize_Ring = 0x1E0;          // ReorganizeController: short[7] person ids, -1 empty; [0] is the chief
        public const uint Fn_ReorganizeRingChecked = 0x1AD370;   // __thiscall (CIwUIElement* box, bool): add/remove per the box's state
        public const uint Fn_ReorganizeChiefChecked = 0x1ACE00;  // __thiscall (CIwUIElement* box, bool): make chief per the box's state

        /// <summary>The person id shown by a CPersonModel, or 0.</summary>
        public static int PersonId(uint model)
        {
            int index = Mem.I32(model + Person_Index);
            if (index < 0) return 0;
            uint ids = Mem.U32(model + Person_SortedIdsBegin), idsEnd = Mem.U32(model + Person_SortedIdsEnd);
            if (ids == 0 || ids + 2 * (uint)index >= idsEnd) return 0;
            return Mem.I16(ids + 2 * (uint)index);
        }

        /// <summary>"Leikan, age 49" for the person shown by a CPersonModel, or null.</summary>
        public static string PersonNameAge(uint model)
        {
            // The list is sorted by the chosen skill; the portrait keeps the sorted ids and its position.
            int index = Mem.I32(model + Person_Index);
            if (index < 0) return null;
            uint ids = Mem.U32(model + Person_SortedIdsBegin), idsEnd = Mem.U32(model + Person_SortedIdsEnd);
            if (ids == 0 || ids + 2 * (uint)index >= idsEnd) return null;
            int id = Mem.I16(ids + 2 * (uint)index);
            uint db = Mem.U32(GameImage.Rva(G_People));
            if (db == 0 || id <= 0) return null;
            uint begin = Mem.U32(db + People_Begin), end = Mem.U32(db + People_End);
            if (begin == 0 || (uint)id > (end - begin) / PersonSize) return null;
            uint person = begin + ((uint)id - 1) * PersonSize;
            uint nb = Mem.U32(person + Person_NameBegin), ne = Mem.U32(person + Person_NameEnd);
            if (nb == 0 || ne <= nb || ne - nb > 64) return null;
            string name = Mem.Utf8(nb, (int)(ne - nb));
            int age = Mem.I16(person + Person_Age);
            return age > 0 && age < 150 ? name + ", age " + age : name;
        }

        // ---- CIwUITextField ----
        public const uint Fn_TextFieldSetPressed = 0xABFD3; // void __thiscall CIwUITextField::SetPressed(bool): release opens the editor

        // ---- CIwUICheckbox (and the game's CCheckBox radio buttons) ----
        public const uint Fn_CheckboxSetChecked = 0x9D731; // void __thiscall CIwUICheckbox::SetChecked(bool): fires OnCheckboxChecked
        private const int VtSlot_CheckboxMarker = 29;
        private const uint Rva_CheckboxMarker = 0x9DB9E;
        public const uint CCheckBox_RadioFlag = 0x100;      // byte: a checked box cannot be unchecked by clicking it
        public const uint CCheckBox_UserTapped = 0x102;     // byte: set by a real tap; some handlers ignore changes without it
        public const uint CCheckBox_Selectable = 0x101;     // byte: 1 normally; 0 draws the box dimmed and it cannot be chosen (set by 0x101DB0)
        public static readonly uint Hash_Checked = Hash("checked");

        public static bool IsCheckbox(uint el)
        {
            uint vt = Mem.U32(el);
            return vt != 0 && Mem.U32(vt + 4 * VtSlot_CheckboxMarker) == GameImage.Rva(Rva_CheckboxMarker);
        }

        public static bool IsChecked(uint el)
        {
            uint p = Property(el, Hash_Checked);
            return p != 0 && Mem.U8(p + Prop_Value) != 0;
        }

        public static readonly uint Hash_ButtonUp = Hash("buttonUp");
        public static readonly uint Hash_Texture = Hash("texture");
        public const uint StyleProp_PropertySet = 0x20;     // CIwProperty<CIwUIStyle>: the style's CIwUIPropertySet*
        public const uint PropertySet_First = 0x18;         // first property of a CIwUIPropertySet

        /// <summary>Name hash of the texture a button draws when not pressed, or 0.</summary>
        public static uint ButtonUpTexture(uint el)
        {
            uint style = Property(el, Hash_ButtonUp);
            if (style == 0) return 0;
            uint set = Mem.U32(style + StyleProp_PropertySet);
            uint p = Mem.U32(set + PropertySet_First);
            for (int guard = 0; p != 0 && guard < 40; guard++)
            {
                if (Mem.U32(p + Prop_Hash) == Hash_Texture)
                {
                    uint tex = Mem.U32(p + Prop_Value);
                    return tex == 0 ? 0 : Mem.U32(tex + Managed_Hash);
                }
                p = Mem.U32(p + Prop_Next);
            }
            return 0;
        }

        /// <summary>Name hash of the texture an image shows (its "texture" property), or 0.</summary>
        public static uint ImageTexture(uint el)
        {
            uint p = Property(el, Hash_Texture);
            if (p == 0) return 0;
            uint tex = Mem.U32(p + Prop_Value);
            return tex == 0 ? 0 : Mem.U32(tex + Managed_Hash);
        }

        /// <summary>The "enabled" property; elements without one are enabled.</summary>
        public static bool IsEnabled(uint el)
        {
            uint p = Property(el, Hash_Enabled);
            return p == 0 || Mem.U8(p + Prop_Value) != 0;
        }

        /// <summary>IwHashString: djb2 over the lower-cased name.</summary>
        public static uint Hash(string s)
        {
            uint h = 5381;
            foreach (char c in s.ToLowerInvariant()) h = h * 33 + (byte)c;
            return h;
        }

        public static uint UIView => Mem.U32(GameImage.Rva(G_UIView));
        public static uint RootElement { get { uint v = UIView; return v == 0 ? 0 : v + View_RootElement; } }
        public static uint RootController => Mem.U32(GameImage.Rva(G_RootController));

        public static uint NameHash(uint el) => Mem.U32(el + Managed_Hash);
        public static uint Flags(uint el) => Mem.U32(el + El_Flags);
        public static bool IsVisible(uint el) => (Flags(el) & Flag_Visible) != 0;
        public static uint Parent(uint el) => Mem.U32(el + El_Parent);

        public static int ChildCount(uint el)
        {
            int n = Mem.I32(el + El_ChildCount);
            return n < 0 || n > 4096 ? 0 : n;
        }

        public static uint Child(uint el, int i) => Mem.U32(Mem.U32(el + El_Children) + (uint)(4 * i));

        /// <summary>Find a property by name hash in the element's property set.</summary>
        public static uint Property(uint el, uint hash)
        {
            uint p = Mem.U32(el + El_PropFirst);
            for (int guard = 0; p != 0 && guard < 128; guard++)
            {
                if (Mem.U32(p + Prop_Hash) == hash) return p;
                p = Mem.U32(p + Prop_Next);
            }
            return 0;
        }

        public static string StringProperty(uint el, uint hash)
        {
            uint p = Property(el, hash);
            if (p == 0) return null;
            uint v = Mem.U32(p + Prop_Value);
            return v == 0 ? null : Mem.Utf8(Mem.U32(v));
        }

        public static string Caption(uint el) => StringProperty(el, Hash_Caption);
    }
}
