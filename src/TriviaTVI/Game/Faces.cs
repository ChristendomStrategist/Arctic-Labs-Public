using System;
using System.Collections.Generic;
using System.Linq;
using TriviaTVI.UE;
using TriviaTVI.Ui;

namespace TriviaTVI.Game
{
    /// <summary>
    /// Who a round picture stands for. The cheats show what the classmates answered
    /// with their faces: beside an answer, as pins on a map, as marks on the number
    /// line. The other players' answers are shown the same way.
    /// </summary>
    internal static class Faces
    {
        /// <summary>The name of the classmate or player a picture shows, or null.</summary>
        public static string NameOf(UObj texture)
        {
            if (texture.IsNull) return null;
            foreach (var data in Focus.InstancesOf("CharacterData"))
            {
                if (data.Obj("ProfilePic") != texture && data.Obj("CheatIcon") != texture && Ask(data, "GetCharaterIcon") as UObj? != texture) continue;
                if (Ask(data, "GetTitle") is string s && !string.IsNullOrWhiteSpace(s)) return Proper(s);
                break;
            }
            foreach (var player in Score.AllPlayers())
                if (Ask(player, "GetPicture_Implementation") as UObj? == texture) return Score.NameOf(player);
            // "T_Icon_Cheat_Isak"
            string n = texture.Name;
            int cut = n.LastIndexOf('_');
            return n.StartsWith("T_Icon_Cheat_", StringComparison.Ordinal) && cut > 0 ? TextUtil.Humanize(n.Substring(cut + 1)) : null;
        }

        private static object Ask(UObj o, string fn)
        {
            try { return o.Call(fn); }
            catch (Exception ex) { Log.WarnOnce("face" + fn, $"{o.ClassName}.{fn}: {ex.Message}"); return null; }
        }

        /// <summary>The person a widget with a face in it stands for, or null.</summary>
        public static string NameIn(UObj widget)
        {
            foreach (var d in Focus.Descendants(widget, true))
            {
                if (!d.IsA("Image")) continue;
                string name = NameOf(TextureOf(d));
                if (name != null) return name;
            }
            return null;
        }

        /// <summary>The texture an Image widget shows: its brush's own, or its material's.</summary>
        private static unsafe UObj TextureOf(UObj image)
        {
            var brush = image.Prop("Brush");
            if (brush == null || brush.Struct.IsNull) return UObj.Null;
            var res = Reflect.FindProp(brush.Struct, "ResourceObject");
            if (res == null) return UObj.Null;
            var o = Values.ReadObject((IntPtr)((byte*)image.P + brush.Offset + res.Offset), res);
            if (o.IsNull || !o.IsA("MaterialInstance")) return o;
            var p = o.Prop("TextureParameterValues");
            if (p == null || p.Inner == null || p.Inner.Struct.IsNull) return UObj.Null;
            var value = Reflect.FindProp(p.Inner.Struct, "ParameterValue");
            if (value == null) return UObj.Null;
            var arr = new TArray((IntPtr)((byte*)o.P + p.Offset));
            for (int i = 0; i < arr.Num; i++)
            {
                var t = Values.ReadObject((IntPtr)((byte*)arr.ElemAddr(i, p.Inner.ElementSize) + value.Offset), value);
                if (!t.IsNull && NameOf(t) != null) return t;
            }
            return UObj.Null;
        }

        /// <summary>"ISAK" as a name: a synthesizer may spell capitals out.</summary>
        private static string Proper(string s)
        {
            s = TextUtil.ForSpeech(s);
            return s.Any(char.IsLower) ? s : System.Globalization.CultureInfo.InvariantCulture.TextInfo.ToTitleCase(s.ToLowerInvariant());
        }

        /// <summary>"Isak and Halima chose Oregon"; "2 answers, Oregon" when the faces have no names.</summary>
        public static string Chose(List<string> who, string what) =>
            List(who) + (who.Any(w => w.IndexOf("answer", StringComparison.Ordinal) >= 0) ? ", " : " chose ") + what;

        /// <summary>"Isak and Halima", "Isak, Ava and Halima".</summary>
        public static string List(List<string> names) =>
            names.Count <= 1 ? names.FirstOrDefault() : string.Join(", ", names.Take(names.Count - 1)) + " and " + names[names.Count - 1];
    }
}
