using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace TriviaTVI.UE
{
    /// <summary>Writes the reflection data (classes, structs, enums, functions) as text, for reverse engineering.</summary>
    internal static class Dumper
    {
        private static readonly HashSet<string> TypeClasses = new HashSet<string>
        {
            "Class", "BlueprintGeneratedClass", "WidgetBlueprintGeneratedClass", "AnimBlueprintGeneratedClass",
            "ScriptStruct", "UserDefinedStruct", "Enum", "UserDefinedEnum",
        };

        /// <summary>filter: substring of the path; "game" = everything outside /Script/ engine modules plus /Script/FifthGrader.</summary>
        public static string DumpSdk(string filter, string outPath)
        {
            var types = new List<(string path, UObj o)>();
            foreach (var o in Objects.All())
            {
                if (!TypeClasses.Contains(o.ClassName)) continue;
                string path = o.PathName;
                if (!Matches(path, filter)) continue;
                types.Add((path, o));
            }
            types.Sort((a, b) => string.CompareOrdinal(a.path, b.path));
            using (var w = new StreamWriter(outPath, false, new UTF8Encoding(false)))
            {
                w.WriteLine($"// {types.Count} types matching '{filter}'");
                foreach (var (path, o) in types)
                {
                    try { WriteType(w, path, o); }
                    catch (Exception ex) { w.WriteLine($"// {path}: {ex.GetType().Name} {ex.Message}"); w.WriteLine(); }
                }
            }
            return $"{types.Count} types -> {outPath}";
        }

        private static bool Matches(string path, string filter)
        {
            if (filter == "game")
                return !path.StartsWith("/Script/", StringComparison.Ordinal) || path.StartsWith("/Script/FifthGrader", StringComparison.Ordinal);
            if (filter == "all") return true;
            return path.IndexOf(filter, StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static void WriteType(StreamWriter w, string path, UObj o)
        {
            string cn = o.ClassName;
            if (cn == "Enum" || cn == "UserDefinedEnum")
            {
                w.WriteLine($"enum {o.Name}  // {path}");
                foreach (var (n, v) in Reflect.EnumEntries(o)) w.WriteLine($"    {n} = {v}");
                // User-defined enums keep display names in a TMap; the raw names are NewEnumeratorN.
                w.WriteLine();
                return;
            }
            string kind = cn.EndsWith("Struct") ? "struct" : "class";
            var sup = o.Super;
            w.WriteLine($"{kind} {o.Name} : {(sup.IsNull ? "-" : sup.Name)}  // {path}  size 0x{o.PropertiesSize:X}");
            foreach (var p in Reflect.OwnProps(o))
                w.WriteLine($"    +0x{p.Offset:X4} {TypeName(p)} {p.Name}{(p.ArrayDim > 1 ? "[" + p.ArrayDim + "]" : "")}");
            if (kind == "class")
            {
                foreach (var f in Reflect.OwnFunctions(o))
                    w.WriteLine("    " + FunctionSig(f));
            }
            w.WriteLine();
        }

        public static string FunctionSig(UObj f)
        {
            var ps = Reflect.Params(f);
            string ret = "void";
            var args = new List<string>();
            foreach (var p in ps)
            {
                if (p.IsReturn) { ret = TypeName(p); continue; }
                string mod = (p.Flags & PropInfo.CPF_OutParm) != 0 ? ((p.Flags & PropInfo.CPF_ConstParm) != 0 ? "const& " : "out ") : "";
                args.Add(mod + TypeName(p) + " " + p.Name);
            }
            return $"fn {ret} {f.Name}({string.Join(", ", args)})  [0x{f.FunctionFlags:X}]";
        }

        private static string N(UObj o) => o.IsNull ? "?" : o.Name;

        public static string TypeName(PropInfo p)
        {
            if (p == null) return "?";
            switch (p.Type)
            {
                case "StructProperty": return "F" + N(p.Struct);
                case "ObjectProperty": return N(p.PropertyClass) + "*";
                case "ClassProperty": return "TSubclassOf<" + N(p.PropertyClass) + ">";
                case "WeakObjectProperty": return "TWeak<" + N(p.PropertyClass) + ">";
                case "SoftObjectProperty": return "TSoft<" + N(p.PropertyClass) + ">";
                case "SoftClassProperty": return "TSoftClass<" + N(p.PropertyClass) + ">";
                case "InterfaceProperty": return "TScriptInterface<" + N(p.PropertyClass) + ">";
                case "ArrayProperty": return "TArray<" + (p.Inner == null ? "?" : TypeName(p.Inner)) + ">";
                case "SetProperty": return "TSet<" + (p.Inner == null ? "?" : TypeName(p.Inner)) + ">";
                case "MapProperty": return "TMap<" + (p.Inner == null ? "?" : TypeName(p.Inner)) + ", " + (p.Value == null ? "?" : TypeName(p.Value)) + ">";
                case "ByteProperty": return p.Enum.IsNull ? "uint8" : N(p.Enum);
                case "EnumProperty": return p.Enum.IsNull ? "enum" : N(p.Enum);
                case "BoolProperty": return "bool";
                case "IntProperty": return "int32";
                case "FloatProperty": return "float";
                case "StrProperty": return "FString";
                case "NameProperty": return "FName";
                case "TextProperty": return "FText";
                case "MulticastInlineDelegateProperty":
                case "MulticastSparseDelegateProperty":
                case "MulticastDelegateProperty":
                case "DelegateProperty":
                    return p.Type.Replace("Property", "") + "<" + N(p.Signature) + ">";
                default: return p.Type.Replace("Property", "");
            }
        }

        /// <summary>Every property of a live object with its current value.</summary>
        /// <summary>One property's value, or the error: a bad pointer in one field must not end the dump.</summary>
        [System.Runtime.ExceptionServices.HandleProcessCorruptedStateExceptions, System.Security.SecurityCritical]
        private static unsafe string SafeText(UObj o, PropInfo p)
        {
            try { return Values.ToText((IntPtr)((byte*)o.P + p.Offset), p); }
            catch (Exception ex) { return "<" + ex.GetType().Name + ">"; }
        }

        public static string DescribeObject(UObj o, bool inherited = true)
        {
            var sb = new StringBuilder();
            sb.AppendLine($"{o.FullName}  #{o.Index}  {Mem.Hex(o.P)}  flags 0x{o.Flags:X}");
            var chain = new List<UObj>();
            for (var c = o.Class; !c.IsNull; c = c.Super) chain.Add(c);
            foreach (var c in chain)
            {
                if (!inherited && c != o.Class) break;
                var own = Reflect.OwnProps(c);
                if (own.Count == 0) continue;
                sb.AppendLine($"  -- {c.Name}");
                foreach (var p in own)
                {
                    string v = SafeText(o, p);
                    if (v != null && v.Length > 300) v = v.Substring(0, 300) + "...";
                    sb.AppendLine($"    {p.Name} ({TypeName(p)}) = {v}");
                }
            }
            return sb.ToString();
        }
    }
}
