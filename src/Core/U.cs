using System.Collections.Generic;
using Il2CppInterop.Runtime;
using Il2CppInterop.Runtime.InteropTypes;
using UnityEngine;

namespace DarkestSkies
{
    /// <summary>
    /// Component lookups by Il2CppType. The generic Unity overloads
    /// (GetComponentInChildren&lt;T&gt; and friends) are "unstripped" managed
    /// copies in the interop and fail at runtime with a constraint violation, so
    /// the mod always goes through the Type overloads and TryCast.
    /// </summary>
    internal static class U
    {
        public static T Get<T>(GameObject go) where T : Il2CppObjectBase
        {
            if (go == null) return null;
            var c = go.GetComponent(Il2CppType.Of<T>());
            return c == null ? null : c.TryCast<T>();
        }

        public static T Get<T>(Component c) where T : Il2CppObjectBase
        {
            return c == null ? null : Get<T>(c.gameObject);
        }

        public static List<T> All<T>(GameObject go) where T : Il2CppObjectBase
        {
            var list = new List<T>();
            if (go == null) return list;
            foreach (var c in go.GetComponents(Il2CppType.Of<T>()))
            {
                var t = c == null ? null : c.TryCast<T>();
                if (t != null) list.Add(t);
            }
            return list;
        }

        public static List<T> InChildren<T>(Component root, bool includeInactive = false) where T : Il2CppObjectBase
        {
            var list = new List<T>();
            if (root == null) return list;
            foreach (var c in root.GetComponentsInChildren(Il2CppType.Of<T>(), includeInactive))
            {
                var t = c == null ? null : c.TryCast<T>();
                if (t != null) list.Add(t);
            }
            return list;
        }

        public static T FirstInChildren<T>(Component root, bool includeInactive = false) where T : Il2CppObjectBase
        {
            if (root == null) return null;
            var c = root.GetComponentInChildren(Il2CppType.Of<T>(), includeInactive);
            return c == null ? null : c.TryCast<T>();
        }

        public static T InParent<T>(Component c) where T : Il2CppObjectBase
        {
            if (c == null) return null;
            var p = c.GetComponentInParent(Il2CppType.Of<T>());
            return p == null ? null : p.TryCast<T>();
        }

        /// <summary>A T on c's object or any ancestor, active or not, enabled or not.</summary>
        public static bool InParentAny<T>(Component c) where T : Il2CppObjectBase
        {
            if (c == null) return false;
            var type = Il2CppType.Of<T>();
            for (var t = c.transform; t != null; t = t.parent)
                if (t.GetComponent(type) != null) return true;
            return false;
        }

        /// <summary>Every live (active and enabled) object of type T.</summary>
        public static List<T> Find<T>() where T : Il2CppObjectBase
        {
            var list = new List<T>();
            foreach (var o in Object.FindObjectsOfType(Il2CppType.Of<T>()))
            {
                var t = o == null ? null : o.TryCast<T>();
                if (t != null) list.Add(t);
            }
            return list;
        }

        public static T FindOne<T>() where T : Il2CppObjectBase
        {
            var o = Object.FindObjectOfType(Il2CppType.Of<T>());
            return o == null ? null : o.TryCast<T>();
        }

        /// <summary>The same native object (proxies differ, pointers do not).</summary>
        public static bool Same(Il2CppObjectBase a, Il2CppObjectBase b)
        {
            if (a == null || b == null) return a == null && b == null;
            return a.Pointer == b.Pointer;
        }
    }
}
