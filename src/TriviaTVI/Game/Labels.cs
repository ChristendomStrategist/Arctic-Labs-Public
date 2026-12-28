using System;
using System.Collections.Generic;
using TriviaTVI.UE;
using TriviaTVI.Ui;

namespace TriviaTVI.Game
{
    /// <summary>Items whose texts alone do not say what they are (pictures, carousels).</summary>
    internal static class Labels
    {
        public static string Special(UObj item, UObj leaf)
        {
            // A carousel of pictures (desk frames, covers, bobbleheads) focused as a
            // whole: the slide in the middle is the one chosen.
            foreach (var w in new[] { item, leaf })
            {
                if (w.IsNull || !w.IsA("Carousel")) continue;
                string name = DataName(w.Obj("ActiveSlide"));
                if (name != null) return name;
            }
            // A slide focused by itself carries its item's data; its carousel names the column ("Cover").
            foreach (var w in new[] { item, leaf })
            {
                string name = DataName(w);
                if (name == null) continue;
                for (var o = w.Outer; !o.IsNull; o = o.Outer)
                    if (o.IsA("Carousel"))
                    {
                        string column = TextUtil.ForSpeech(o.Str("FrameName"));
                        return string.IsNullOrEmpty(column) ? name : name + ", " + column;
                    }
                return name;
            }
            return null;
        }

        /// <summary>"3 of 6" in one of the game's carousels.</summary>
        public static string CarouselPosition(UObj carousel)
        {
            int count = carousel.ObjArray("CarouselData").Count;
            if (count <= 1) return null;
            int index = carousel.Int("CurrentIndex");
            index = ((index % count) + count) % count;
            return (index + 1) + " of " + count;
        }

        /// <summary>Per class: where a struct with a VisibleName sits, or null.</summary>
        private static readonly Dictionary<IntPtr, (int offset, PropInfo name)?> NameAt = new Dictionary<IntPtr, (int, PropInfo)?>();

        /// <summary>The VisibleName of the item data a slide shows (FDeskCover "Life & Science 1").</summary>
        private static string DataName(UObj w)
        {
            if (w.IsNull) return null;
            var cls = w.Class;
            if (!NameAt.TryGetValue(cls.P, out var at))
            {
                at = null;
                foreach (var p in Reflect.AllProps(cls))
                {
                    if (p.Type != "StructProperty" || p.Struct.IsNull) continue;
                    var vn = Reflect.FindProp(p.Struct, "VisibleName");
                    if (vn == null) continue;
                    at = (p.Offset, vn);
                    break;
                }
                NameAt[cls.P] = at;
            }
            if (at == null) return null;
            unsafe
            {
                string s = TextUtil.ForSpeech(Values.ToText((IntPtr)((byte*)w.P + at.Value.offset + at.Value.name.Offset), at.Value.name));
                return string.IsNullOrEmpty(s) || s == "None" ? null : s;
            }
        }
    }
}
