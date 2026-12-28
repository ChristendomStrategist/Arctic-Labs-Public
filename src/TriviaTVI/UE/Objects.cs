using System;
using System.Collections.Generic;

namespace TriviaTVI.UE
{
    /// <summary>
    /// GUObjectArray (4.27 FUObjectArray):
    ///   0x10 FUObjectItem** Objects (chunks of 65536), 0x24 int NumElements.
    /// FUObjectItem is 0x18 bytes: { UObject* Object; int Flags; int ClusterRootIndex; int SerialNumber; }.
    /// </summary>
    internal static unsafe class Objects
    {
        private const int ChunkSize = 64 * 1024;
        private const int ItemSize = 0x18;
        private const int PendingKill = 1 << 29;
        private const int Unreachable = 1 << 28;

        private static readonly Dictionary<string, UObj> ClassCache = new Dictionary<string, UObj>();
        private static readonly Dictionary<string, UObj> PathCache = new Dictionary<string, UObj>();

        public static int Count => *(int*)((byte*)Globals.GUObjectArray + 0x24);
        private static IntPtr* Chunks => *(IntPtr**)((byte*)Globals.GUObjectArray + 0x10);

        private static byte* Item(int i)
        {
            IntPtr chunk = Chunks[i / ChunkSize];
            if (chunk == IntPtr.Zero) return null;
            return (byte*)chunk + (long)(i % ChunkSize) * ItemSize;
        }

        public static UObj At(int i)
        {
            if (i < 0 || i >= Count) return UObj.Null;
            byte* it = Item(i);
            if (it == null) return UObj.Null;
            IntPtr o = *(IntPtr*)it;
            if (o == IntPtr.Zero) return UObj.Null;
            int flags = *(int*)(it + 8);
            if ((flags & (PendingKill | Unreachable)) != 0) return UObj.Null;
            return new UObj(o);
        }

        public static bool IsLive(IntPtr p)
        {
            if (!Mem.Plausible(p)) return false;
            int idx = *(int*)((byte*)p + 0x0C);
            if (idx < 0 || idx >= Count) return false;
            byte* it = Item(idx);
            if (it == null || *(IntPtr*)it != p) return false;
            return (*(int*)(it + 8) & (PendingKill | Unreachable)) == 0;
        }

        /// <summary>Weak pointer { int ObjectIndex; int ObjectSerialNumber } -> object, or null if gone.</summary>
        public static UObj ResolveWeak(IntPtr weak)
        {
            int idx = *(int*)weak;
            int serial = *(int*)((byte*)weak + 4);
            if (serial == 0 || idx < 0 || idx >= Count) return UObj.Null;
            byte* it = Item(idx);
            if (it == null || *(int*)(it + 0x10) != serial) return UObj.Null;
            if ((*(int*)(it + 8) & (PendingKill | Unreachable)) != 0) return UObj.Null;
            return new UObj(*(IntPtr*)it);
        }

        /// <summary>Sanity check: item i holds an object whose InternalIndex is i.</summary>
        public static bool Validate()
        {
            try
            {
                int n = Count;
                if (n < 1000 || n > 4_000_000) { Log.Warn($"GUObjectArray count implausible: {n}"); return false; }
                int ok = 0;
                for (int i = 0; i < 200; i++)
                {
                    var o = At(i);
                    if (!o.IsNull && o.Index == i) ok++;
                }
                var first = At(0);
                Log.Info($"GUObjectArray: {n} objects, {ok}/200 self-consistent, [0]={first.FullName}");
                return ok > 150;
            }
            catch (Exception ex)
            {
                Log.Exception("Objects.Validate", ex);
                return false;
            }
        }

        public static IEnumerable<UObj> All()
        {
            int n = Count;
            for (int i = 0; i < n; i++)
            {
                var o = At(i);
                if (!o.IsNull) yield return o;
            }
        }

        /// <summary>A native or blueprint class by short name ("GameEngine", "BP_Pump_C").</summary>
        private static readonly Dictionary<string, DateTime> ClassMisses = new Dictionary<string, DateTime>();

        public static UObj FindClass(string name)
        {
            if (ClassCache.TryGetValue(name, out var c) && c.IsLive && c.Name == name) return c;
            // A blueprint class may not be loaded yet; don't rescan every tick for it.
            if (ClassMisses.TryGetValue(name, out var missedAt) && (DateTime.Now - missedAt).TotalSeconds < 3) return UObj.Null;
            ClassMisses.Remove(name);
            int id = Names.Find(name);
            if (id < 0) { ClassMisses[name] = DateTime.Now; return UObj.Null; }
            foreach (var o in All())
            {
                if (o.NameId != id || o.NameNumber != 0) continue;
                string cn = o.ClassName;
                if (cn == "Class" || cn == "BlueprintGeneratedClass" || cn == "WidgetBlueprintGeneratedClass" ||
                    cn == "AnimBlueprintGeneratedClass")
                {
                    ClassCache[name] = o;
                    return o;
                }
            }
            ClassMisses[name] = DateTime.Now;
            return UObj.Null;
        }

        private static UObj FindClassSlow(string name)
        {
            foreach (var o in All())
            {
                string cn = o.ClassName;
                if ((cn == "Class" || cn == "BlueprintGeneratedClass" || cn == "WidgetBlueprintGeneratedClass" ||
                     cn == "AnimBlueprintGeneratedClass") && o.Name == name)
                {
                    ClassCache[name] = o;
                    return o;
                }
            }
            return UObj.Null;
        }

        /// <summary>A struct/enum/class/function object by full path ("/Script/Engine.Actor").</summary>
        public static UObj FindPath(string path)
        {
            if (PathCache.TryGetValue(path, out var c) && c.IsLive) return c;
            int dot = path.LastIndexOfAny(new[] { '.', ':' });
            string shortName = dot >= 0 ? path.Substring(dot + 1) : path;
            // "Generator2_3" is stored as the entry "Generator2" with instance number 4.
            int id = Names.Find(shortName);
            int baseId = -1;
            var m = System.Text.RegularExpressions.Regex.Match(shortName, @"^(.+)_(0|[1-9][0-9]*)$");
            if (m.Success) baseId = Names.Find(m.Groups[1].Value);
            if (id < 0 && baseId < 0) return UObj.Null;
            foreach (var o in All())
            {
                if (o.NameId != id && o.NameId != baseId) continue;
                if (o.PathName == path) { PathCache[path] = o; return o; }
            }
            return UObj.Null;
        }

        /// <summary>Live, non-default instances of a class (and its subclasses).</summary>
        public static List<UObj> InstancesOf(UObj cls)
        {
            var list = new List<UObj>();
            if (cls.IsNull) return list;
            foreach (var o in All())
            {
                if (o.IsDefault) continue;
                if (o.IsA(cls) && !IsTemplate(o)) list.Add(o);
            }
            return list;
        }

        public static UObj FirstInstanceOf(UObj cls)
        {
            if (cls.IsNull) return UObj.Null;
            foreach (var o in All())
            {
                if (o.IsDefault) continue;
                if (o.IsA(cls) && !IsTemplate(o)) return o;
            }
            return UObj.Null;
        }

        /// <summary>
        /// A design-time copy living inside a class (a widget blueprint's WidgetTree
        /// template, a component template): its outer chain reaches a UClass.
        /// Runtime instances hang off the game instance, a world or a live widget.
        /// </summary>
        public static bool IsTemplate(UObj o)
        {
            int guard = 0;
            for (var outer = o.Outer; !outer.IsNull && guard++ < 32; outer = outer.Outer)
            {
                string cn = outer.ClassName;
                if (cn == "Class" || cn.EndsWith("GeneratedClass", StringComparison.Ordinal)) return true;
                if (cn == "Package") return false;
            }
            return false;
        }

        private static readonly Dictionary<string, (UObj obj, DateTime at)> InstanceCache = new Dictionary<string, (UObj, DateTime)>();

        /// <summary>
        /// First live instance of a class by name, cached: the full object scan runs
        /// only when the cached instance died, and at most every two seconds.
        /// </summary>
        public static UObj Instance(string className)
        {
            if (InstanceCache.TryGetValue(className, out var c))
            {
                if (!c.obj.IsNull && c.obj.IsLive) return c.obj;
                if ((DateTime.Now - c.at).TotalSeconds < 2) return UObj.Null;
            }
            var o = FirstInstanceOf(FindClass(className));
            InstanceCache[className] = (o, DateTime.Now);
            return o;
        }

        public static void ForgetInstances() => InstanceCache.Clear();

        /// <summary>The class default object ("Default__X") of a class.</summary>
        public static UObj DefaultOf(UObj cls)
        {
            if (cls.IsNull) return UObj.Null;
            string want = "Default__" + cls.Name;
            int id = Names.Find(want);
            foreach (var o in All())
            {
                if (id >= 0 && o.NameId != id) continue;
                if (o.Class == cls && (o.Flags & UObj.RF_ClassDefaultObject) != 0) return o;
            }
            return UObj.Null;
        }
    }
}
