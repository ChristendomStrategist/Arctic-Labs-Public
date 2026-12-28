using System;
using System.Collections.Generic;
using System.Text;

namespace VoiceOfTheFrontiers.Game
{
    /// <summary>
    /// Maps a live object's vtable pointer to its C++ class, and answers is-a
    /// questions. Built at attach from the running game's own MSVC RTTI (the
    /// same walk tools/gen_rtti_map.py does on the exe file), so it always
    /// matches the installed game version: everything the companion knows about
    /// "what kind of thing is this" comes from here.
    /// </summary>
    internal sealed class Rtti
    {
        // vtable RVA -> class name (a class has several vtables for its base interfaces).
        private readonly Dictionary<uint, string> _byVtable = new Dictionary<uint, string>();
        // class name -> its ancestors (self first), for is-a tests.
        private readonly Dictionary<string, HashSet<string>> _baseSet = new Dictionary<string, HashSet<string>>(StringComparer.Ordinal);

        public int VtableCount => _byVtable.Count;
        public int ClassCount => _baseSet.Count;

        /// <summary>
        /// Read the RTTI out of the game's image: type descriptors (".?AV...@@"),
        /// the complete object locators in .rdata that point at them, and the
        /// vtables (each preceded by a pointer to its locator).
        /// </summary>
        public static Rtti FromImage(GameImage im)
        {
            var sw = System.Diagnostics.Stopwatch.StartNew();
            var r = new Rtti();
            byte[] img = im.Img;
            uint b = im.Base;

            // 1. Type descriptors: [vfptr][spare][".?AV<name>@@\0"]; the name is at +8.
            var tds = new Dictionary<uint, string>();
            for (int i = 0; i + 8 < img.Length; i++)
            {
                if (img[i] != '.' || img[i + 1] != '?' || img[i + 2] != 'A' || (img[i + 3] != 'V' && img[i + 3] != 'U')) continue;
                int end = -1;
                for (int j = i + 4; j < img.Length && j <= i + 4 + 502; j++)
                    if (img[j] == 0) { end = j; break; }
                if (end < i + 7 || img[end - 1] != '@' || img[end - 2] != '@') continue;
                uint td = (uint)(i - 8);
                if (td >= im.DataLo && td < im.DataHi || td >= im.RdataLo && td < im.RdataHi)
                    tds[td] = Encoding.GetEncoding(28591).GetString(img, i, end - i);
                i = end;
            }

            // 2. Complete object locators in .rdata: signature 0, offset, cdOffset, pTypeDescriptor, pClassHierarchy.
            var colAt = new Dictionary<uint, (int off, string name)>();
            for (uint rva = im.RdataLo; rva + 20 <= im.RdataHi; rva += 4)
            {
                if (im.U32(rva) != 0) continue;
                uint ptd = im.U32(rva + 12), pch = im.U32(rva + 16);
                if (!tds.TryGetValue(ptd - b, out string mangled) || !im.InRdata(pch)) continue;
                string name = Demangle(mangled);
                colAt[b + rva] = ((int)im.U32(rva + 4), name);
                if (!r._baseSet.ContainsKey(name))
                {
                    var anc = Ancestors(im, pch, tds);
                    if (anc.Count > 0) r._baseSet[name] = new HashSet<string>(anc, StringComparer.Ordinal);
                }
            }

            // 3. Vtables: a .rdata dword pointing at a locator; the vtable starts just after it.
            for (uint rva = im.RdataLo; rva + 4 <= im.RdataHi; rva += 4)
                if (colAt.TryGetValue(im.U32(rva), out var col))
                    r._byVtable[rva + 4] = col.name;

            Log.Info($"RTTI read from the game: {r._byVtable.Count} vtables, {r._baseSet.Count} classes in {sw.ElapsedMilliseconds} ms");
            return r;
        }

        /// <summary>A class map given by hand (the self-test's made-up scenes): each class with its bases.</summary>
        internal static Rtti FromClasses(params (string cls, string[] bases)[] classes)
        {
            var r = new Rtti();
            foreach (var (cls, bases) in classes)
            {
                var set = new HashSet<string>(bases, StringComparer.Ordinal) { cls };
                r._baseSet[cls] = set;
            }
            return r;
        }

        /// <summary>A class hierarchy descriptor's base classes, demangled (self first).</summary>
        private static List<string> Ancestors(GameImage im, uint pchd, Dictionary<uint, string> tds)
        {
            var result = new List<string>();
            uint chd = pchd - im.Base;
            if (chd + 16 > im.Img.Length) return result;
            uint num = im.U32(chd + 8), pbase = im.U32(chd + 12);
            if (!im.InRdata(pbase) || num == 0 || num > 200) return result;
            uint arr = pbase - im.Base;
            for (uint i = 0; i < num; i++)
            {
                uint pbcd = im.U32(arr + 4 * i);
                if (!im.InRdata(pbcd)) continue;
                uint ptd = im.U32(pbcd - im.Base);   // a base class descriptor starts with its type descriptor
                if (tds.TryGetValue(ptd - im.Base, out string m)) result.Add(Demangle(m));
            }
            return result;
        }

        /// <summary>".?AVFoo@ns@@" is "ns::Foo" (plain classes; templates stay mangled).</summary>
        private static string Demangle(string mangled)
        {
            string body = mangled.Substring(4, mangled.Length - 6);
            if (body.Contains("?$") || body.Contains("@?")) return body;
            var parts = new List<string>(body.Split(new[] { '@' }, StringSplitOptions.RemoveEmptyEntries));
            parts.Reverse();
            return string.Join("::", parts);
        }

        /// <summary>Class name for a vtable RVA (exe-relative), or null if unknown.</summary>
        public string ClassOf(uint vtableRva) => _byVtable.TryGetValue(vtableRva, out string n) ? n : null;

        /// <summary>Read the object's vtable pointer, rebase, and name its class.</summary>
        public string ClassOfObject(GameProcess gp, uint obj)
        {
            if (obj == 0) return null;
            uint vt = gp.U32(obj);
            if (vt == 0) return null;
            return ClassOf(vt - gp.Base);
        }

        /// <summary>Does <paramref name="className"/> derive from (or equal) <paramref name="baseName"/>?</summary>
        public bool IsA(string className, string baseName)
        {
            if (className == null) return false;
            if (className == baseName) return true;
            return _baseSet.TryGetValue(className, out var set) && set.Contains(baseName);
        }

        public bool ObjectIsA(GameProcess gp, uint obj, string baseName) => IsA(ClassOfObject(gp, obj), baseName);

        /// <summary>Write the map in the format of tools/gen_rtti_map.py (diagnostics: compare with the tool).</summary>
        public void Dump(string path)
        {
            var sb = new StringBuilder();
            foreach (var kv in _byVtable) sb.Append(kv.Key.ToString("X8")).Append('\t').Append(kv.Value).Append('\n');
            System.IO.File.WriteAllText(path, sb.ToString());
        }

        /// <summary>The most specific / most useful name to show for a class (leaf name after ::).</summary>
        public static string Short(string full)
        {
            if (string.IsNullOrEmpty(full)) return full;
            int i = full.LastIndexOf(':');
            return i < 0 ? full : full.Substring(i + 1);
        }
    }
}
