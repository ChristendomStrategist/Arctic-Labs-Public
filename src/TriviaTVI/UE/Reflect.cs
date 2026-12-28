using System;
using System.Collections.Generic;

namespace TriviaTVI.UE
{
    /// <summary>
    /// One FProperty (4.27 FField layout):
    ///   FField:    0x08 FFieldClass* Class, 0x10 Owner, 0x20 Next, 0x28 FName Name, 0x30 Flags
    ///   FProperty: 0x38 ArrayDim, 0x3C ElementSize, 0x40 PropertyFlags, 0x4C Offset_Internal
    ///   subclass data from 0x78 (Struct / PropertyClass / Inner / Enum / bool masks)
    /// FFieldClass has its FName at 0x00 ("IntProperty", "StructProperty", ...).
    /// </summary>
    internal sealed class PropInfo
    {
        public IntPtr Field;
        public string Name;
        public string Type;          // FFieldClass name, e.g. "ObjectProperty"
        public int Offset;
        public int ElementSize;
        public int ArrayDim;
        public ulong Flags;
        public UObj Struct;          // StructProperty
        public UObj PropertyClass;   // ObjectProperty & co
        public UObj Enum;            // ByteProperty (optional) / EnumProperty
        public PropInfo Inner;       // ArrayProperty / SetProperty element, EnumProperty underlying
        public PropInfo Value;       // MapProperty value (Inner = key)
        public UObj Signature;       // delegate signature function
        public byte BoolByteOffset, BoolFieldMask;

        public const ulong CPF_Parm = 0x80;
        public const ulong CPF_OutParm = 0x100;
        public const ulong CPF_ReturnParm = 0x400;
        public const ulong CPF_ReferenceParm = 0x8000000;
        public const ulong CPF_ConstParm = 0x2;

        public bool IsParm => (Flags & CPF_Parm) != 0;
        public bool IsReturn => (Flags & CPF_ReturnParm) != 0;
        public bool IsOut => (Flags & CPF_OutParm) != 0 && (Flags & CPF_ConstParm) == 0;

        public override string ToString() => $"{Type} {Name} @0x{Offset:X} ({ElementSize})";
    }

    internal static unsafe class Reflect
    {
        private static readonly Dictionary<(IntPtr, string), PropInfo> PropCache = new Dictionary<(IntPtr, string), PropInfo>();
        private static readonly Dictionary<(IntPtr, string), UObj> FuncCache = new Dictionary<(IntPtr, string), UObj>();
        private static readonly Dictionary<IntPtr, PropInfo> FieldCache = new Dictionary<IntPtr, PropInfo>();
        private static readonly Dictionary<IntPtr, List<PropInfo>> OwnPropsCache = new Dictionary<IntPtr, List<PropInfo>>();

        public static string FieldClassName(IntPtr field)
        {
            IntPtr fc = *(IntPtr*)((byte*)field + 0x08);
            return fc == IntPtr.Zero ? "?" : Names.Read(fc);
        }

        public static PropInfo Describe(IntPtr field)
        {
            if (field == IntPtr.Zero) return null;
            if (FieldCache.TryGetValue(field, out var cached)) return cached;
            byte* f = (byte*)field;
            var p = new PropInfo
            {
                Field = field,
                Name = Names.Read((IntPtr)(f + 0x28)),
                Type = FieldClassName(field),
                ArrayDim = *(int*)(f + 0x38),
                ElementSize = *(int*)(f + 0x3C),
                Flags = *(ulong*)(f + 0x40),
                Offset = *(int*)(f + 0x4C),
            };
            FieldCache[field] = p;
            switch (p.Type)
            {
                case "StructProperty": p.Struct = new UObj(*(IntPtr*)(f + 0x78)); break;
                case "ObjectProperty":
                case "WeakObjectProperty":
                case "LazyObjectProperty":
                case "SoftObjectProperty":
                case "ClassProperty":
                case "SoftClassProperty":
                case "InterfaceProperty":
                    p.PropertyClass = new UObj(*(IntPtr*)(f + 0x78)); break;
                case "ByteProperty": p.Enum = new UObj(*(IntPtr*)(f + 0x78)); break;
                case "EnumProperty":
                    p.Inner = Describe(*(IntPtr*)(f + 0x78));
                    p.Enum = new UObj(*(IntPtr*)(f + 0x80));
                    break;
                case "ArrayProperty":
                case "SetProperty":
                    p.Inner = Describe(*(IntPtr*)(f + 0x78)); break;
                case "MapProperty":
                    p.Inner = Describe(*(IntPtr*)(f + 0x78));
                    p.Value = Describe(*(IntPtr*)(f + 0x80));
                    break;
                case "BoolProperty":
                    p.BoolByteOffset = *(f + 0x79);
                    p.BoolFieldMask = *(f + 0x7B);
                    break;
                case "DelegateProperty":
                case "MulticastDelegateProperty":
                case "MulticastInlineDelegateProperty":
                case "MulticastSparseDelegateProperty":
                    p.Signature = new UObj(*(IntPtr*)(f + 0x78)); break;
            }
            return p;
        }

        /// <summary>Properties declared directly on this struct (not inherited), in declaration order.</summary>
        public static List<PropInfo> OwnProps(UObj st)
        {
            if (OwnPropsCache.TryGetValue(st.P, out var list)) return list;
            list = new List<PropInfo>();
            int guard = 0;
            for (IntPtr f = st.ChildProperties; f != IntPtr.Zero && guard++ < 4096; f = *(IntPtr*)((byte*)f + 0x20))
                list.Add(Describe(f));
            OwnPropsCache[st.P] = list;
            return list;
        }

        /// <summary>All properties including inherited ones, base class first.</summary>
        public static List<PropInfo> AllProps(UObj st)
        {
            var chain = new List<UObj>();
            for (var s = st; !s.IsNull && chain.Count < 64; s = s.Super) chain.Add(s);
            var all = new List<PropInfo>();
            for (int i = chain.Count - 1; i >= 0; i--) all.AddRange(OwnProps(chain[i]));
            return all;
        }

        public static PropInfo FindProp(UObj st, string name)
        {
            if (st.IsNull) return null;
            var key = (st.P, name);
            if (PropCache.TryGetValue(key, out var hit)) return hit;
            PropInfo found = null;
            for (var s = st; !s.IsNull && found == null; s = s.Super)
            {
                foreach (var p in OwnProps(s))
                {
                    if (p.Name == name) { found = p; break; }
                }
            }
            // Blueprint variables carry a GUID suffix in cooked builds only when
            // renamed; fall back to a prefix match "Name_" for those.
            if (found == null)
            {
                for (var s = st; !s.IsNull && found == null; s = s.Super)
                    foreach (var p in OwnProps(s))
                        if (p.Name.StartsWith(name + "_", StringComparison.Ordinal) && p.Name.Length > name.Length + 20) { found = p; break; }
            }
            PropCache[key] = found;
            return found;
        }

        /// <summary>UFunctions declared directly on this class.</summary>
        public static IEnumerable<UObj> OwnFunctions(UObj cls)
        {
            int guard = 0;
            for (var f = cls.Children; !f.IsNull && guard++ < 8192; f = f.NextField)
            {
                string cn = f.ClassName;
                if (cn == "Function" || cn == "DelegateFunction" || cn == "SparseDelegateFunction") yield return f;
            }
        }

        public static UObj FindFunction(UObj cls, string name)
        {
            if (cls.IsNull) return UObj.Null;
            var key = (cls.P, name);
            if (FuncCache.TryGetValue(key, out var hit)) return hit;
            UObj found = UObj.Null;
            for (var c = cls; !c.IsNull && found.IsNull; c = c.Super)
                foreach (var f in OwnFunctions(c))
                    if (f.Name == name) { found = f; break; }
            FuncCache[key] = found;
            return found;
        }

        /// <summary>Parameters of a UFunction (CPF_Parm), in order, return value included.</summary>
        public static List<PropInfo> Params(UObj func)
        {
            var list = new List<PropInfo>();
            foreach (var p in OwnProps(func))
                if (p.IsParm) list.Add(p);
            return list;
        }

        // ---- enums ---------------------------------------------------------------

        private static readonly Dictionary<IntPtr, List<(string, long)>> EnumCache = new Dictionary<IntPtr, List<(string, long)>>();

        /// <summary>UEnum names: TArray&lt;TPair&lt;FName, int64&gt;&gt; at 0x40.</summary>
        public static List<(string name, long value)> EnumEntries(UObj en)
        {
            if (en.IsNull) return new List<(string, long)>();
            if (EnumCache.TryGetValue(en.P, out var list)) return list;
            list = new List<(string, long)>();
            var arr = new TArray(Mem.Add(en.P, 0x40));
            for (int i = 0; i < arr.Num && i < 4096; i++)
            {
                IntPtr e = arr.ElemAddr(i, 16);
                string n = Names.Read(e);
                int sep = n.LastIndexOf("::", StringComparison.Ordinal);
                if (sep >= 0) n = n.Substring(sep + 2);
                list.Add((n, *(long*)((byte*)e + 8)));
            }
            EnumCache[en.P] = list;
            return list;
        }

        public static string EnumName(UObj en, long value)
        {
            foreach (var (n, v) in EnumEntries(en))
                if (v == value) return n;
            return value.ToString();
        }

        public static long EnumValue(UObj en, string name)
        {
            foreach (var (n, v) in EnumEntries(en))
                if (string.Equals(n, name, StringComparison.OrdinalIgnoreCase)) return v;
            return -1;
        }
    }
}
