using System;
using System.Collections.Generic;

namespace VoiceOfTheFrontiers.Game
{
    /// <summary>
    /// Walks the game's live cocos2d scene graph across the process boundary and
    /// builds a <see cref="UiNode"/> tree, resolving each node's class from RTTI,
    /// its box into the running scene's world space, and whatever that class
    /// carries for a reader: label text, sprite-frame name, button state and
    /// tooltip, table size. Reads are defensive: a torn read (the game freed a
    /// node mid-walk) drops that subtree, costing at most one snapshot, and can
    /// never affect the game.
    /// </summary>
    internal sealed class SceneReader
    {
        private const int MaxNodes = 8000;
        private const int MaxDepth = 48;
        private const int BigBlock = 0x1C0;     // covers every field we read from any node class
        private const int SmallBlock = 0xD4;    // CCNode only (fallback near the end of a heap region)

        private readonly GameProcess _gp;
        private readonly Rtti _rtti;
        public readonly SpriteFrames Frames;
        private readonly Dictionary<string, NodeKind> _kinds = new Dictionary<string, NodeKind>(StringComparer.Ordinal);
        private readonly Dictionary<string, bool> _skipKids = new Dictionary<string, bool>(StringComparer.Ordinal);
        private readonly byte[] _block = new byte[BigBlock];
        private int _sceneField = -1;   // cached director offset the running scene lives at
        private int _nodeCount;

        /// <summary>Design resolution (cocos points) of the last scene read — the coordinate space world points are in.</summary>
        public float DesignW { get; private set; } = 1751;
        public float DesignH { get; private set; } = 984;
        public int LastNodeCount => _nodeCount;

        public SceneReader(GameProcess gp, Rtti rtti)
        {
            _gp = gp; _rtti = rtti;
            Frames = new SpriteFrames(gp);
        }

        /// <summary>The CCScene currently displayed, or 0 if not found.</summary>
        public uint FindRunningScene()
        {
            _gp.ResolveStatics();
            uint dir = _gp.DirectorVar == 0 ? 0 : _gp.U32(_gp.DirectorVar);
            if (!GameProcess.Plausible(dir)) return 0;

            // Fast path: the offset found last time.
            if (_sceneField >= 0)
            {
                uint p = _gp.U32(dir + (uint)_sceneField);
                if (_rtti.ObjectIsA(_gp, p, "cocos2d::CCScene")) return p;
                _sceneField = -1;
            }

            // Scan director fields for a CCScene; prefer the visible one with children
            // (the running scene, over m_pNextScene during a transition).
            uint best = 0; int bestScore = -1;
            for (uint off = 0x18; off <= 0x160; off += 4)
            {
                uint p = _gp.U32(dir + off);
                if (!GameProcess.Plausible(p)) continue;
                if (!_rtti.ObjectIsA(_gp, p, "cocos2d::CCScene")) continue;
                int score = (_gp.U8(p + Cocos.Node_Visible) != 0 ? 1000 : 0) + ChildCount(p);
                if (score > bestScore) { bestScore = score; best = p; _sceneField = (int)off; }
            }
            if (best != 0) Log.Debug($"running scene {best:X8} at director+{_sceneField:X}");
            return best;
        }

        private int ChildCount(uint node)
        {
            uint arr = _gp.U32(node + Cocos.Node_Children);
            if (!GameProcess.Plausible(arr)) return 0;
            uint data = _gp.U32(arr + Cocos.Array_Data);
            if (!GameProcess.Plausible(data)) return 0;
            uint n = _gp.U32(data + Cocos.CcArray_Num);
            return n > 4000 ? 0 : (int)n;
        }

        /// <summary>Read the whole running scene into a UiNode tree (null if no scene).</summary>
        public UiNode ReadScene()
        {
            uint scene = FindRunningScene();
            if (scene == 0) return null;
            Frames.RefreshIfChanged();
            _nodeCount = 0;
            _hoverLayers.Clear();
            var root = ReadNode(scene, null, 0f, 0f, 1f, 1f, true, 0);
            if (root != null && root.WorldW > 0 && root.WorldH > 0)
            {
                DesignW = root.WorldW;
                DesignH = root.WorldH;
            }
            if (root != null) ApplyHoverRegistrations(root);
            return root;
        }

        private readonly List<uint> _hoverLayers = new List<uint>();

        /// <summary>
        /// Plain HUD text ("9", "+10") gets its meaning from a tooltip registered
        /// with an ST2HoverLayer: two parallel CCArrays, the STHover objects at
        /// +0x124 and the nodes they describe at +0x128. Copy each tooltip's title
        /// and description onto the node it describes.
        /// </summary>
        private void ApplyHoverRegistrations(UiNode root)
        {
            if (_hoverLayers.Count == 0) return;
            var byAddr = new Dictionary<uint, (string title, string desc)>();
            var crew = new Dictionary<uint, (string name, string job, int slot, int hp, int morale)>();
            foreach (uint layer in _hoverLayers)
            {
                var hovers = ReadArray(_gp.U32(layer + Cocos.HoverLayer_Hovers));
                var targets = ReadArray(_gp.U32(layer + Cocos.HoverLayer_Targets));
                int n = Math.Min(hovers.Count, targets.Count);
                for (int i = 0; i < n; i++)
                {
                    if (_rtti.ObjectIsA(_gp, hovers[i], "STHoverCrew")) ReadCrewHover(hovers[i], crew);
                    string title = _gp.StdString(hovers[i] + Cocos.Hover_Title);
                    string desc = _gp.StdString(hovers[i] + Cocos.Hover_Desc);
                    if (!string.IsNullOrWhiteSpace(title) || !string.IsNullOrWhiteSpace(desc))
                        byAddr[targets[i]] = (title, desc);
                }
            }
            if (byAddr.Count == 0 && crew.Count == 0) return;
            foreach (var node in root.Descendants())
            {
                if (node.Kind != NodeKind.MenuItem && byAddr.TryGetValue(node.Addr, out var h))
                {
                    node.HoverTitle = h.title;
                    node.HoverDesc = h.desc;
                }
                if (crew.TryGetValue(node.Addr, out var c))
                {
                    node.CrewName = c.name; node.CrewJob = c.job; node.CrewSlot = c.slot;
                    node.CrewHp = c.hp; node.CrewMorale = c.morale;
                }
            }
        }

        /// <summary>
        /// A crew-combat position tooltip holds its side's fighters: a dictionary
        /// from slot index (0 = slot 1, the front) to an STCombatCharacterSprite,
        /// which points at the fighter's skeleton node and character model.
        /// </summary>
        private void ReadCrewHover(uint hover, Dictionary<uint, (string name, string job, int slot, int hp, int morale)> into)
        {
            uint dict = _gp.U32(hover + Cocos.HoverCrew_Characters);
            if (!GameProcess.Plausible(dict)) return;
            uint e = _gp.U32(dict + Cocos.Dict_Elements);
            var seen = new HashSet<uint>();
            byte[] elem = new byte[0x114];
            while (GameProcess.Plausible(e) && seen.Add(e) && seen.Count < 16)
            {
                if (_gp.Read(e, elem, elem.Length) != elem.Length) break;
                int slot = BitConverter.ToInt32(elem, 0x100);
                uint sprite = BitConverter.ToUInt32(elem, (int)Cocos.DictElem_Object);
                uint skel = _gp.U32(sprite + Cocos.CombatChar_Skeleton);
                uint model = _gp.U32(sprite + Cocos.CombatChar_Model);
                if (GameProcess.Plausible(skel) && GameProcess.Plausible(model) && !into.ContainsKey(skel))
                    into[skel] = (_gp.StdString(model + Cocos.CharModel_Name), _gp.StdString(model + Cocos.CharModel_Job), slot + 1,
                                  _gp.I32(model + Cocos.CharModel_Hp), _gp.I32(model + Cocos.CharModel_Morale));
                e = BitConverter.ToUInt32(elem, (int)Cocos.DictElem_Next);
            }
        }

        private List<uint> ReadArray(uint ccArray)
        {
            var result = new List<uint>();
            if (!GameProcess.Plausible(ccArray)) return result;
            uint data = _gp.U32(ccArray + Cocos.Array_Data);
            if (!GameProcess.Plausible(data)) return result;
            uint count = _gp.U32(data + Cocos.CcArray_Num);
            uint items = _gp.U32(data + Cocos.CcArray_Arr);
            if (count == 0 || count > 2000 || !GameProcess.Plausible(items)) return result;
            var raw = _gp.ReadBytes(items, (int)count * 4);
            if (raw == null) return result;
            for (int i = 0; i < count; i++) result.Add(BitConverter.ToUInt32(raw, i * 4));
            return result;
        }

        private NodeKind KindOf(string cls)
        {
            if (cls == null) return NodeKind.Other;
            if (_kinds.TryGetValue(cls, out var k)) return k;
            if (_rtti.IsA(cls, "cocos2d::CCLabelBMFont") || _rtti.IsA(cls, "cocos2d::CCLabelAtlas")) k = NodeKind.Label;
            else if (_rtti.IsA(cls, "cocos2d::CCMenuItem")) k = NodeKind.MenuItem;
            else if (_rtti.IsA(cls, "cocos2d::extension::CCTableView")) k = NodeKind.Table;
            else if (_rtti.IsA(cls, "cocos2d::extension::CCScrollView")) k = NodeKind.Scroll;
            else if (_rtti.IsA(cls, "cocos2d::extension::CCTableViewCell")) k = NodeKind.Cell;
            else if (_rtti.IsA(cls, "cocos2d::extension::CCControlSlider")) k = NodeKind.Slider;
            else if (_rtti.IsA(cls, "STECheckbox")) k = NodeKind.Checkbox;
            else if (_rtti.IsA(cls, "STHover") || _rtti.IsA(cls, "ST2HoverLayer")) k = NodeKind.Hover;
            else if (_rtti.IsA(cls, "CCGTextWriterWidget")) k = NodeKind.TextWriter;
            else if (_rtti.IsA(cls, "cocos2d::CCSprite")) k = NodeKind.Sprite;
            else k = NodeKind.Other;
            _kinds[cls] = k;
            return k;
        }

        /// <summary>Classes whose children are never content: label glyphs, tooltips, particles, skeletons.</summary>
        private bool SkipsChildren(string cls, NodeKind kind, UiNode parent)
        {
            if (kind == NodeKind.Label || kind == NodeKind.Hover) return true;
            if (cls == null) return false;
            if (!_skipKids.TryGetValue(cls, out bool skip))
            {
                skip = _rtti.IsA(cls, "cocos2d::CCParticleSystem");
                _skipKids[cls] = skip;
            }
            if (skip) return true;
            // The nine slices of a CCScale9Sprite live in a private batch node.
            if (parent?.Class != null && parent.Class.EndsWith("CCScale9Sprite", StringComparison.Ordinal)
                && cls.EndsWith("CCSpriteBatchNode", StringComparison.Ordinal)) return true;
            return false;
        }

        // Transform passed down as (ox,oy,sx,sy): worldPoint = (ox + local.x*sx, oy + local.y*sy).
        private UiNode ReadNode(uint addr, UiNode parent, float pox, float poy, float psx, float psy, bool parentVisible, int depth)
        {
            if (_nodeCount++ > MaxNodes || depth > MaxDepth) return null;
            byte[] block = _block;
            int got = _gp.Read(addr, block, BigBlock);
            if (got != BigBlock)
            {
                got = _gp.Read(addr, block, SmallBlock);
                if (got != SmallBlock) return null;
            }
            bool big = got == BigBlock;

            float F(uint o) => BitConverter.ToSingle(block, (int)o);
            uint U(uint o) => BitConverter.ToUInt32(block, (int)o);

            uint vt = U(0);
            string cls = _rtti.ClassOf(vt - _gp.Base);
            var kind = KindOf(cls);

            float scaleX = F(Cocos.Node_ScaleX), scaleY = F(Cocos.Node_ScaleY);
            float posX = F(Cocos.Node_PositionX), posY = F(Cocos.Node_PositionY);
            float apX = F(Cocos.Node_AnchorInPointsX), apY = F(Cocos.Node_AnchorInPointsY);
            float w = F(Cocos.Node_ContentW), h = F(Cocos.Node_ContentH);
            bool visible = block[Cocos.Node_Visible] != 0;
            // Full-screen layers and scenes set ignoreAnchorPointForPosition: their
            // anchor is treated as (0,0) for positioning, so don't subtract it.
            bool ignoreAnchor = block[Cocos.Node_IgnoreAnchor] != 0;

            // this node's local space -> world (child transform), exactly as
            // CCNode::nodeToParentTransform does it (no rotation/skew in this UI):
            // position, plus the anchor when ignoreAnchorPointForPosition is set,
            // minus the anchor scaled. With scale 1 the anchor terms cancel for
            // ignore-anchor layers; the zoomed map layer (scale 0.5) is where
            // they don't — dropping them put every map object 438 units off.
            float csx = psx * scaleX, csy = psy * scaleY;
            float lx = posX - apX * scaleX + (ignoreAnchor ? apX : 0f);
            float ly = posY - apY * scaleY + (ignoreAnchor ? apY : 0f);
            float cox = pox + psx * lx;
            float coy = poy + psy * ly;

            var node = new UiNode
            {
                Addr = addr,
                Class = cls,
                Kind = kind,
                Tag = (int)U(Cocos.Node_Tag),
                ZOrder = (int)U(Cocos.Node_ZOrder),
                Visible = visible,
                VisibleChain = parentVisible && visible,
                ScaleX = csx,
                ScaleY = csy,
                WorldX = cox + csx * (w / 2f),
                WorldY = coy + csy * (h / 2f),
                WorldW = w * csx,
                WorldH = h * csy,
                Parent = parent,
            };

            if (big) ReadKindFields(node, kind, cls, block);
            if (kind == NodeKind.Hover && cls != null && _rtti.IsA(cls, "ST2HoverLayer")) _hoverLayers.Add(addr);
            if (big && cls == "cocos2d::CCTMXTiledMap")
            {
                node.TmxCols = (int)F(Cocos.TmxMap_MapSize); node.TmxRows = (int)F(Cocos.TmxMap_MapSize + 4);
                node.TmxTileW = F(Cocos.TmxMap_TileSize); node.TmxTileH = F(Cocos.TmxMap_TileSize + 4);
            }
            if (cls != null && _rtti.IsA(cls, "STRegionMap"))
            {
                uint ship = _gp.U32(addr + Cocos.RegionMap_Ship);
                if (_rtti.ObjectIsA(_gp, ship, "STMapShipSprite"))
                {
                    node.ShipCol = _gp.I32(ship + Cocos.MapShip_TileCol);
                    node.ShipRow = _gp.I32(ship + Cocos.MapShip_TileRow);
                    node.ShipNode = _gp.U32(ship + Cocos.MapShip_Skeleton);
                }
            }

            if (!SkipsChildren(cls, kind, parent))
            {
                uint arr = U(Cocos.Node_Children);
                if (GameProcess.Plausible(arr))
                {
                    uint data = _gp.U32(arr + Cocos.Array_Data);
                    if (GameProcess.Plausible(data))
                    {
                        uint count = _gp.U32(data + Cocos.CcArray_Num);
                        uint items = _gp.U32(data + Cocos.CcArray_Arr);
                        if (count > 0 && count <= 4000 && GameProcess.Plausible(items))
                        {
                            var ptrs = _gp.ReadBytes(items, (int)count * 4);
                            if (ptrs != null)
                                for (int i = 0; i < count; i++)
                                {
                                    uint child = BitConverter.ToUInt32(ptrs, i * 4);
                                    if (!GameProcess.Plausible(child)) continue;
                                    var cn = ReadNode(child, node, cox, coy, csx, csy, node.VisibleChain, depth + 1);
                                    if (cn != null) node.Children.Add(cn);
                                }
                        }
                    }
                }
            }

            if (kind == NodeKind.MenuItem)
            {
                // Name the item by the image it shows normally (its children are the images).
                foreach (var c in node.Children)
                    if (c.Addr == node.NormalImage) { node.Frame = c.Frame; break; }
                if (node.Frame == null)
                    foreach (var c in node.Children)
                        if (c.Frame != null) { node.Frame = c.Frame; break; }
            }
            return node;
        }

        private void ReadKindFields(UiNode node, NodeKind kind, string cls, byte[] block)
        {
            uint U(uint o) => BitConverter.ToUInt32(block, (int)o);
            float F(uint o) => BitConverter.ToSingle(block, (int)o);

            switch (kind)
            {
                case NodeKind.Label:
                    if (_rtti.IsA(cls, "cocos2d::CCLabelBMFont"))
                    {
                        node.Text = _gp.StdString(node.Addr + Cocos.LabelBMFont_StringUtf8) ?? "";
                        node.Opacity = block[Cocos.LabelBMFont_DisplayedOpacity];
                    }
                    else
                        node.Text = _gp.StdString(node.Addr + Cocos.LabelAtlas_String) ?? "";
                    break;

                case NodeKind.Sprite:
                    node.Opacity = block[Cocos.RGBA_DisplayedOpacity];
                    node.Frame = Frames.Lookup(U(Cocos.Sprite_Texture),
                        F(Cocos.Sprite_Rect), F(Cocos.Sprite_Rect + 4), F(Cocos.Sprite_Rect + 8), F(Cocos.Sprite_Rect + 12));
                    break;

                case NodeKind.MenuItem:
                    node.Opacity = block[Cocos.RGBA_DisplayedOpacity];
                    node.Selected = block[Cocos.MenuItem_Selected] != 0;
                    node.Enabled = block[Cocos.MenuItem_Enabled] != 0;
                    node.Listener = U(Cocos.MenuItem_Listener);
                    node.Selector = U(Cocos.MenuItem_Selector);
                    node.NormalImage = U(Cocos.MenuItemSprite_Normal);
                    node.DisabledImage = U(Cocos.MenuItemSprite_Disabled);
                    uint hover = U(Cocos.MenuItem_Hover);
                    if (block[Cocos.MenuItem_HasHover] != 0 && GameProcess.Plausible(hover))
                    {
                        node.HoverTitle = _gp.StdString(hover + Cocos.Hover_Title);
                        node.HoverDesc = _gp.StdString(hover + Cocos.Hover_Desc);
                        node.HoverClass = _rtti.ClassOfObject(_gp, hover);
                    }
                    break;

                case NodeKind.Table:
                    {
                        uint b = U(Cocos.TableView_CellPosBegin), e = U(Cocos.TableView_CellPosEnd);
                        if (GameProcess.Plausible(b) && e >= b && e - b < 400000)
                        {
                            node.CellCount = Math.Max(0, (int)((e - b) / 4) - 1);
                            int n = (int)((e - b) / 4);
                            if (n > 0 && n <= 5000)
                            {
                                var raw = _gp.ReadBytes(b, n * 4);
                                if (raw != null)
                                {
                                    node.CellPositions = new float[n];
                                    for (int i = 0; i < n; i++) node.CellPositions[i] = BitConverter.ToSingle(raw, i * 4);
                                }
                            }
                        }
                        node.FillOrder = (int)U(Cocos.TableView_FillOrder);
                        goto case NodeKind.Scroll;
                    }
                case NodeKind.Scroll:
                    node.Direction = (int)U(Cocos.ScrollView_Direction);
                    node.Container = U(Cocos.ScrollView_Container);
                    node.ViewW = F(Cocos.ScrollView_ViewW) * node.ScaleX;
                    node.ViewH = F(Cocos.ScrollView_ViewH) * node.ScaleY;
                    break;

                case NodeKind.Cell:
                    node.CellIdx = (int)U(Cocos.TableCell_Idx);
                    break;

                case NodeKind.Slider:
                    node.SliderValue = F(Cocos.Slider_Value);
                    node.SliderMin = F(Cocos.Slider_Min);
                    node.SliderMax = F(Cocos.Slider_Max);
                    break;
            }
        }
    }
}
