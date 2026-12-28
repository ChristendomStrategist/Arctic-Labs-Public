using System;
using System.Globalization;
using System.Text;

namespace TriviaTVI.UE
{
    /// <summary>Reads reflected property values. Addresses point at the value, except ReadBool (container).</summary>
    internal static unsafe class Values
    {
        private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        /// <summary>
        /// FText { TSharedRef&lt;ITextData&gt; TextData; uint32 Flags; }. The display string
        /// comes from ITextData's vtable slot 2 (FText::ToString does jmp [rax+10h]).
        /// </summary>
        public static string FText(IntPtr text)
        {
            if (text == IntPtr.Zero) return null;
            IntPtr data = *(IntPtr*)text;
            if (data == IntPtr.Zero) return "";
            IntPtr* vt = *(IntPtr**)data;
            if (vt == null) return "";
            IntPtr fs = ((delegate* unmanaged[Cdecl]<IntPtr, IntPtr>)vt[2])(data);
            return Mem.FString(fs);
        }

        public static UObj ReadObject(IntPtr at, PropInfo p)
        {
            switch (p.Type)
            {
                case "WeakObjectProperty":
                    return Objects.ResolveWeak(at);
                case "SoftObjectProperty":
                case "SoftClassProperty":
                    {
                        // TSoftObjectPtr: { FWeakObjectPtr; int Tag; FSoftObjectPath { FName Asset; FString Sub } }.
                        // The weak half stays empty until the game resolves it; the path names the object.
                        var w = Objects.ResolveWeak(at);
                        if (!w.IsNull) return w;
                        string path = SoftPath(at);
                        return string.IsNullOrEmpty(path) ? UObj.Null : Objects.FindPath(path);
                    }
                case "LazyObjectProperty":
                    return Objects.ResolveWeak(at);
                case "InterfaceProperty":
                case "ObjectProperty":
                case "ClassProperty":
                default:
                    {
                        IntPtr o = *(IntPtr*)at;
                        return o == IntPtr.Zero ? UObj.Null : new UObj(o);
                    }
            }
        }

        /// <summary>"/Game/Maps/Map.Map:PersistentLevel.Actor_2" from a TSoftObjectPtr at 'at'.</summary>
        public static string SoftPath(IntPtr at)
        {
            string asset = Names.Read((IntPtr)((byte*)at + 0x10));
            if (string.IsNullOrEmpty(asset) || asset == "None") return null;
            string sub = Mem.FString((IntPtr)((byte*)at + 0x18));
            return string.IsNullOrEmpty(sub) ? asset : asset + ":" + sub;
        }

        public static long ReadInteger(IntPtr at, PropInfo p)
        {
            switch (p.Type)
            {
                case "ByteProperty": return *(byte*)at;
                case "Int8Property": return *(sbyte*)at;
                case "Int16Property": return *(short*)at;
                case "UInt16Property": return *(ushort*)at;
                case "IntProperty": return *(int*)at;
                case "UInt32Property": return *(uint*)at;
                case "Int64Property": return *(long*)at;
                case "UInt64Property": return (long)*(ulong*)at;
                case "FloatProperty": return (long)*(float*)at;
                case "DoubleProperty": return (long)*(double*)at;
                case "EnumProperty": return p.Inner != null ? ReadInteger(at, p.Inner) : *(byte*)at;
                case "BoolProperty": return (*(byte*)at & p.BoolFieldMask) != 0 ? 1 : 0;
                default: return 0;
            }
        }

        public static double ReadNumber(IntPtr at, PropInfo p)
        {
            switch (p.Type)
            {
                case "FloatProperty": return *(float*)at;
                case "DoubleProperty": return *(double*)at;
                default: return ReadInteger(at, p);
            }
        }

        public static bool ReadBool(IntPtr container, PropInfo p)
        {
            byte* b = (byte*)container + p.Offset;
            if (p.Type == "BoolProperty") return (b[p.BoolByteOffset] & p.BoolFieldMask) != 0;
            return ReadInteger((IntPtr)b, p) != 0;
        }

        public static void WriteBool(IntPtr container, PropInfo p, bool v)
        {
            byte* b = (byte*)container + p.Offset + p.BoolByteOffset;
            if (v) *b |= p.BoolFieldMask; else *b &= (byte)~p.BoolFieldMask;
        }

        /// <summary>A short human-readable rendering of a value (for dumps and generic speech).</summary>
        public static string ToText(IntPtr at, PropInfo p, int depth = 0)
        {
            try
            {
                switch (p.Type)
                {
                    case "BoolProperty": return (*(byte*)((byte*)at + p.BoolByteOffset) & p.BoolFieldMask) != 0 ? "true" : "false";
                    case "ByteProperty":
                        if (!p.Enum.IsNull) return Reflect.EnumName(p.Enum, *(byte*)at);
                        return (*(byte*)at).ToString();
                    case "EnumProperty":
                        return Reflect.EnumName(p.Enum, ReadInteger(at, p));
                    case "Int8Property":
                    case "Int16Property":
                    case "UInt16Property":
                    case "IntProperty":
                    case "UInt32Property":
                    case "Int64Property":
                    case "UInt64Property":
                        return ReadInteger(at, p).ToString(Inv);
                    case "FloatProperty": return (*(float*)at).ToString("0.###", Inv);
                    case "DoubleProperty": return (*(double*)at).ToString("0.###", Inv);
                    case "NameProperty": return Names.Read(at);
                    case "StrProperty": return Mem.FString(at);
                    case "TextProperty": return FText(at);
                    case "ObjectProperty":
                    case "ClassProperty":
                    case "WeakObjectProperty":
                    case "SoftObjectProperty":
                    case "SoftClassProperty":
                    case "LazyObjectProperty":
                    case "InterfaceProperty":
                        {
                            var o = ReadObject(at, p);
                            if (o.IsNull && (p.Type == "SoftObjectProperty" || p.Type == "SoftClassProperty"))
                            {
                                string sp = SoftPath(at);
                                return sp == null ? "None" : "<unloaded " + sp + ">";
                            }
                            return o.IsNull ? "None" : o.Name + " (" + o.ClassName + ")";
                        }
                    case "StructProperty": return StructText(at, p.Struct, depth);
                    case "ArrayProperty":
                        {
                            var arr = new TArray(at);
                            if (depth > 1 || p.Inner == null) return $"[{arr.Num}]";
                            var sb = new StringBuilder();
                            sb.Append('[').Append(arr.Num).Append("] ");
                            int show = Math.Min(arr.Num, 8);
                            for (int i = 0; i < show; i++)
                            {
                                if (i > 0) sb.Append(", ");
                                sb.Append(ToText(arr.ElemAddr(i, p.Inner.ElementSize), p.Inner, depth + 1));
                            }
                            if (arr.Num > show) sb.Append(", ...");
                            return sb.ToString();
                        }
                    case "MapProperty":
                    case "SetProperty":
                        // TSparseArray: Data TArray then allocation flags; Num minus free count.
                        return "{" + (*(int*)((byte*)at + 8) - *(int*)((byte*)at + 0x34)) + "}";
                    case "MulticastInlineDelegateProperty":
                    case "MulticastDelegateProperty":
                        return $"<{new TArray(at).Num} bound>";
                    default:
                        return "<" + p.Type + ">";
                }
            }
            catch (Exception ex)
            {
                return "<error " + ex.GetType().Name + ">";
            }
        }

        public static string StructText(IntPtr at, UObj st, int depth)
        {
            string sn = st.Name;
            switch (sn)
            {
                case "Vector": return $"({F(at, 0)}, {F(at, 4)}, {F(at, 8)})";
                case "Rotator": return $"(P {F(at, 0)}, Y {F(at, 4)}, R {F(at, 8)})";
                case "Vector2D": return $"({F(at, 0)}, {F(at, 4)})";
                case "LinearColor": return $"rgba({F(at, 0)}, {F(at, 4)}, {F(at, 8)}, {F(at, 12)})";
                case "Color": return $"bgra({*(byte*)at}, {*((byte*)at + 1)}, {*((byte*)at + 2)}, {*((byte*)at + 3)})";
                case "Guid": return "guid";
            }
            if (depth > 1) return "{" + sn + "}";
            var sb = new StringBuilder("{");
            int n = 0;
            foreach (var m in Reflect.AllProps(st))
            {
                if (n++ > 0) sb.Append(", ");
                if (n > 12) { sb.Append("..."); break; }
                sb.Append(CleanMemberName(m.Name)).Append('=').Append(ToText((IntPtr)((byte*)at + m.Offset), m, depth + 1));
            }
            return sb.Append('}').ToString();
        }

        private static string F(IntPtr at, int off) => (*(float*)((byte*)at + off)).ToString("0.##", Inv);

        /// <summary>User-defined struct members are "Name_12_0123ABCD..."; keep "Name".</summary>
        public static string CleanMemberName(string n)
        {
            int u = n.IndexOf('_');
            if (u > 0 && n.Length > u + 33)
            {
                int u2 = n.IndexOf('_', u + 1);
                if (u2 > u && n.Length - u2 - 1 == 32) return n.Substring(0, u);
            }
            return n;
        }
    }
}
