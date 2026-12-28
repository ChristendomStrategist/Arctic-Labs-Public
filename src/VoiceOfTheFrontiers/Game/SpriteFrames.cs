using System;
using System.Collections.Generic;
using System.Text;

namespace VoiceOfTheFrontiers.Game
{
    /// <summary>
    /// Names a sprite by the sprite-sheet frame it shows. A CCSprite keeps only
    /// its texture and texture rectangle, but the game's CCSpriteFrameCache maps
    /// every loaded frame name ("btn_newgame_normal.png") to that same
    /// texture+rectangle, so reading the cache once gives a reverse lookup. This
    /// is what turns the game's many image-only buttons into named ones.
    /// </summary>
    internal sealed class SpriteFrames
    {
        private readonly GameProcess _gp;
        private readonly Dictionary<Key, string> _byRect = new Dictionary<Key, string>();
        private uint _loadedCount = uint.MaxValue;
        private uint _cacheAddr;

        public int Count => _byRect.Count;

        public SpriteFrames(GameProcess gp) { _gp = gp; }

        private struct Key : IEquatable<Key>
        {
            public uint Tex; public int X, Y, W, H;
            public bool Equals(Key o) => Tex == o.Tex && X == o.X && Y == o.Y && W == o.W && H == o.H;
            public override bool Equals(object o) => o is Key k && Equals(k);
            public override int GetHashCode() => unchecked((int)Tex * 31 + X * 7919 + Y * 104729 + W * 131 + H);
        }

        private static Key MakeKey(uint tex, float x, float y, float w, float h) =>
            new Key { Tex = tex, X = (int)Math.Round(x), Y = (int)Math.Round(y), W = (int)Math.Round(w), H = (int)Math.Round(h) };

        public string Lookup(uint texture, float x, float y, float w, float h)
        {
            if (texture == 0 || w <= 0 || h <= 0) return null;
            return _byRect.TryGetValue(MakeKey(texture, x, y, w, h), out string n) ? n : null;
        }

        /// <summary>Reload the cache if the game has loaded or dropped sprite sheets since last time. Cheap when nothing changed.</summary>
        public void RefreshIfChanged()
        {
            uint cache = _gp.FrameCacheVar == 0 ? 0 : _gp.U32(_gp.FrameCacheVar);
            if (!GameProcess.Plausible(cache)) return;
            uint dict = _gp.U32(cache + Cocos.FrameCache_Frames);
            if (!GameProcess.Plausible(dict)) return;
            uint first = _gp.U32(dict + Cocos.Dict_Elements);
            if (!GameProcess.Plausible(first)) return;
            uint tbl = _gp.U32(first + Cocos.DictElem_HashTable);
            uint count = GameProcess.Plausible(tbl) ? _gp.U32(tbl + Cocos.UtHashTable_NumItems) : 0;
            if (count == _loadedCount && cache == _cacheAddr) return;
            Load(first, count);
            _cacheAddr = cache;
        }

        private void Load(uint first, uint expected)
        {
            var sw = System.Diagnostics.Stopwatch.StartNew();
            _byRect.Clear();
            var seen = new HashSet<uint>();
            byte[] elem = new byte[0x114];
            byte[] frame = new byte[0x5C];
            uint e = first;
            int n = 0;
            while (GameProcess.Plausible(e) && seen.Add(e) && n < 200000)
            {
                if (_gp.Read(e, elem, elem.Length) != elem.Length) break;
                uint obj = BitConverter.ToUInt32(elem, (int)Cocos.DictElem_Object);
                int keyLen = Array.IndexOf(elem, (byte)0, 0, 256);
                if (keyLen > 0 && GameProcess.Plausible(obj) && _gp.Read(obj, frame, frame.Length) == frame.Length)
                {
                    uint tex = BitConverter.ToUInt32(frame, (int)Cocos.SpriteFrame_Texture);
                    float x = BitConverter.ToSingle(frame, (int)Cocos.SpriteFrame_Rect);
                    float y = BitConverter.ToSingle(frame, (int)Cocos.SpriteFrame_Rect + 4);
                    float w = BitConverter.ToSingle(frame, (int)Cocos.SpriteFrame_Rect + 8);
                    float h = BitConverter.ToSingle(frame, (int)Cocos.SpriteFrame_Rect + 12);
                    var k = MakeKey(tex, x, y, w, h);
                    string name = Encoding.UTF8.GetString(elem, 0, keyLen);
                    // Prefer the "_normal" name when two frames share one image (normal/pressed often do).
                    if (!_byRect.TryGetValue(k, out string had) || (name.Contains("_normal") && !had.Contains("_normal")))
                        _byRect[k] = name;
                }
                n++;
                e = BitConverter.ToUInt32(elem, (int)Cocos.DictElem_Next);
            }
            _loadedCount = expected;
            Log.Info($"sprite frames loaded: {n} elements ({_byRect.Count} distinct images, expected {expected}) in {sw.ElapsedMilliseconds} ms");
        }
    }
}
