namespace VoiceOfTheFrontiers.Game
{
    /// <summary>
    /// Field offsets inside cocos2d-x 2.2 objects, all recovered from the game's
    /// own vtable getter/setter bodies (e.g. getPositionX is <c>fld [ecx+0x28]</c>),
    /// so they are exact for this build rather than guessed from the headers.
    /// </summary>
    internal static class Cocos
    {
        // ---- CCNode ----
        public const uint CCObject_Size = 0x14;      // vtable, m_uID, m_nLuaID, m_uReference, m_uAutoReleaseCount
        public const uint Node_ScaleX = 0x1C;
        public const uint Node_ScaleY = 0x20;
        public const uint Node_VertexZ = 0x24;
        public const uint Node_PositionX = 0x28;
        public const uint Node_PositionY = 0x2C;
        public const uint Node_SkewX = 0x30;
        public const uint Node_SkewY = 0x34;
        public const uint Node_AnchorInPointsX = 0x38;
        public const uint Node_AnchorInPointsY = 0x3C;
        public const uint Node_AnchorX = 0x40;
        public const uint Node_AnchorY = 0x44;
        public const uint Node_ContentW = 0x48;
        public const uint Node_ContentH = 0x4C;
        public const uint Node_Tag = 0x9C;
        public const uint Node_ZOrder = 0xA0;
        public const uint Node_Children = 0xA4;      // CCArray*
        public const uint Node_Parent = 0xA8;        // CCNode* (weak)
        public const uint Node_UserData = 0xAC;
        public const uint Node_OrderOfArrival = 0xB8;
        public const uint Node_Running = 0xCC;       // bool
        public const uint Node_Visible = 0xD0;       // bool
        public const uint Node_IgnoreAnchor = 0xD1;  // bool m_bIgnoreAnchorPointForPosition (setter writes [ecx+0xd1])

        // ---- CCNodeRGBA (CCSprite, CCMenuItem, ...): CCRGBAProtocol at +0xE4 ----
        // getOpacity is [proto+4], getDisplayedOpacity [proto+5] (CCSprite vtable @+228).
        public const uint RGBA_DisplayedOpacity = 0xE9;

        // ---- CCArray -> ccArray {num, max, arr} ----
        public const uint Array_Data = 0x14;         // ccArray*
        public const uint CcArray_Num = 0x00;
        public const uint CcArray_Max = 0x04;
        public const uint CcArray_Arr = 0x08;        // CCObject**

        // ---- CCLabelBMFont ----
        // The CCLabelProtocol sub-object sits at +0xF8 (from the adjustor thunk
        // "add ecx,-0xF8"), and getString returns the c_str() of the std::string
        // at sub-object +0x28, i.e. object +0x120 (m_sInitialStringUTF8).
        public const uint LabelBMFont_StringUtf8 = 0x120;
        // CCRGBAProtocol sub-object at +0xFC; getDisplayedOpacity is byte [proto+0x59].
        public const uint LabelBMFont_DisplayedOpacity = 0x155;

        // ---- CCLabelAtlas: CCLabelProtocol at +0x128, getString -> std::string at proto+4 ----
        public const uint LabelAtlas_String = 0x12C;

        // ---- CCSprite: CCTextureProtocol at +0xF4; getTexture is [proto+0x34] ----
        public const uint Sprite_Texture = 0x128;    // CCTexture2D*
        public const uint Sprite_Rect = 0x12C;       // CCRect m_obRect {x,y,w,h} (points)

        // ---- CCMenuItem (vtable: isSelected [+0xF4], isEnabled [+0xF5]) ----
        public const uint MenuItem_Selected = 0xF4;
        public const uint MenuItem_Enabled = 0xF5;
        // The game added a hover tooltip to every menu item: a has-hover flag and
        // an STHover* (getter/setter pair at vtable slots 110-113).
        public const uint MenuItem_HasHover = 0xF6;
        public const uint MenuItem_Hover = 0xF8;     // STHover*
        public const uint MenuItem_Listener = 0xFC;  // CCObject* target of the click callback
        public const uint MenuItem_Selector = 0x100; // SEL_MenuHandler (code address)
        public const uint MenuItemSprite_Normal = 0x108;
        public const uint MenuItemSprite_Selected = 0x10C;
        public const uint MenuItemSprite_Disabled = 0x110;

        // ---- STHover (the game's tooltip): title and description std::strings ----
        public const uint Hover_Title = 0xF4;
        public const uint Hover_Desc = 0x10C;

        // ---- ST2HoverLayer: tooltips registered for plain nodes (HUD text) ----
        public const uint HoverLayer_Hovers = 0x124;   // CCArray of STHover*
        public const uint HoverLayer_Targets = 0x128;  // CCArray of the CCNode* each describes (same order)

        // ---- STHoverCrew (crew combat position tooltip): slot -> STCombatCharacterSprite ----
        public const uint HoverCrew_Characters = 0x160;   // CCDictionary, int keys 0-3 = slots 1-4 of one side
        public const uint CombatChar_Skeleton = 0x40;     // the character's spine::SkeletonAnimation node
        public const uint CombatChar_Model = 0x6C;        // STEGameCharacterModel*
        public const uint CharModel_Name = 0x3C;          // std::string
        public const uint CharModel_Job = 0x114;          // std::string (empty for enemies)
        public const uint CharModel_Hp = 0xC8;            // current hit points (matches the tooltip's "HP (66/100)")
        public const uint CharModel_Morale = 0xCC;        // current morale

        // ---- CCTMXTiledMap: m_tMapSize (tiles) then m_tTileSize (points) ----
        public const uint TmxMap_MapSize = 0xE4;
        public const uint TmxMap_TileSize = 0xEC;

        // ---- STRegionMapScene -> STMapShipSprite (a data object, not a node) ----
        public const uint RegionMap_Ship = 0x1F0;          // STMapShipSprite*
        public const uint MapShip_TileCol = 0x14;          // ship's tile column
        public const uint MapShip_TileRow = 0x18;          // ship's tile row (from the top)
        public const uint MapShip_Skeleton = 0x40;         // the ship's spine::SkeletonAnimation node

        // ---- CCScrollView ----
        public const uint ScrollView_Direction = 0x11C;   // 0 horizontal, 1 vertical, 2 both
        public const uint ScrollView_Container = 0x12C;   // CCNode* (its position is the scroll offset)
        public const uint ScrollView_ViewW = 0x160;
        public const uint ScrollView_ViewH = 0x164;

        // ---- CCTableView ----
        public const uint TableView_FillOrder = 0x194;    // 0 top-down, 1 bottom-up
        public const uint TableView_CellPosBegin = 0x19C; // std::vector<float> m_vCellsPositions (count+1 entries)
        public const uint TableView_CellPosEnd = 0x1A0;
        public const uint TableView_CellsUsed = 0x1A8;
        public const uint TableView_DataSource = 0x1B0;

        // ---- CCControlSlider (getters at vtable slots 131/133/135) ----
        public const uint Slider_Value = 0x134;
        public const uint Slider_Min = 0x138;
        public const uint Slider_Max = 0x13C;

        // ---- CCTableViewCell: CCSortableObject vtable at +0xE4, then m_uIdx ----
        public const uint TableCell_Idx = 0xE8;

        // ---- CCDirector / CCSpriteFrameCache singletons ----
        // Their static pointers are found in the running image at attach
        // (GameImage.FindStatics): game updates move them (v3.4.59 had the director
        // at RVA 0x85BD1C, the frame cache at 0x85BD14).
        public const uint FrameCache_Frames = 0x14;       // CCDictionary* name -> CCSpriteFrame
        public const uint SpriteFrame_Rect = 0x38;        // CCRect m_obRect (points)
        public const uint SpriteFrame_Texture = 0x58;     // CCTexture2D*

        // ---- CCDictionary (uthash): m_pElements at +0x14; element {char key[256]; int iKey; obj; UT_hash_handle hh} ----
        public const uint Dict_Elements = 0x14;
        public const uint DictElem_Object = 0x104;
        public const uint DictElem_HashTable = 0x108;     // hh.tbl
        public const uint DictElem_Next = 0x110;          // hh.next (element pointer)
        public const uint UtHashTable_NumItems = 0x0C;

        // ---- CCEGLView ----
        public const uint EglView_Hwnd = 0x6C;       // WindowProc reads [esi+0x6c] as the HWND
        public const uint EglView_FrameZoom = 0x88;  // m_fFrameZoomFactor (WindowProc divides client coords by it)
        public const uint EglView_ScreenW = 0x60;    // design/frame width used with FrameZoom
    }
}
