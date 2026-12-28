using System;
using System.Collections.Generic;
using System.Reflection;

namespace AccessibleOperatorII
{
    /// <summary>
    /// Private game members, by reflection. The plugin compiles against the
    /// game's real assemblies, so anything private must come through here;
    /// a missing member is logged once and reads as null/default.
    /// </summary>
    internal static class Priv
    {
        private const BindingFlags All = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
        private static readonly Dictionary<string, MemberInfo> cache = new Dictionary<string, MemberInfo>();

        private static MemberInfo Find(Type t, string name, bool method)
        {
            string key = t.FullName + (method ? "()" : ".") + name;
            MemberInfo m;
            if (cache.TryGetValue(key, out m)) return m;
            for (var c = t; c != null && m == null; c = c.BaseType)
            {
                if (method) m = c.GetMethod(name, All | BindingFlags.DeclaredOnly, null, Type.EmptyTypes, null);
                else
                {
                    m = c.GetField(name, All | BindingFlags.DeclaredOnly);
                    if (m == null) m = c.GetProperty(name, All | BindingFlags.DeclaredOnly);
                }
            }
            if (m == null) Log.Error("missing private member " + key);
            cache[key] = m;
            return m;
        }

        private static object Read(object o, Type t, string name)
        {
            var m = Find(t, name, false);
            try
            {
                if (m is FieldInfo f) return f.GetValue(o);
                if (m is PropertyInfo p) return p.GetValue(o, null);
            }
            catch (Exception e) { Log.Error("read " + name, e.InnerException ?? e); }
            return null;
        }

        /// <summary>A private field or property by name, e.g. a [SerializeField] UI reference.</summary>
        public static T Field<T>(object o, string name) where T : class
        {
            if (o == null) return null;
            return Read(o, o.GetType(), name) as T;
        }

        /// <summary>A private value-type field or property, or def.</summary>
        public static T Value<T>(object o, string name, T def = default(T))
        {
            if (o == null) return def;
            object v = Read(o, o.GetType(), name);
            return v is T ? (T)v : def;
        }

        /// <summary>A private static field or property of t.</summary>
        public static T Static<T>(Type t, string name) where T : class
        {
            return Read(null, t, name) as T;
        }

        public static void Set(object o, string name, object value)
        {
            if (o == null) return;
            var m = Find(o.GetType(), name, false);
            try
            {
                if (m is FieldInfo f) f.SetValue(o, value);
                else if (m is PropertyInfo p) p.SetValue(o, value, null);
            }
            catch (Exception e) { Log.Error("set " + name, e.InnerException ?? e); }
        }

        /// <summary>Call a private parameterless method. False if it is missing or threw.</summary>
        public static bool Call(object o, string name)
        {
            if (o == null) return false;
            var m = Find(o.GetType(), name, true) as MethodInfo;
            if (m == null) return false;
            try { m.Invoke(o, null); return true; }
            catch (Exception e) { Log.Error("call " + name, e.InnerException ?? e); return false; }
        }

        /// <summary>Call a private method with arguments (matched by name and count).</summary>
        public static object Invoke(object o, string name, params object[] args)
        {
            if (o == null) return null;
            for (var c = o.GetType(); c != null; c = c.BaseType)
            {
                foreach (var m in c.GetMethods(All | BindingFlags.DeclaredOnly))
                {
                    if (m.Name != name || m.GetParameters().Length != args.Length) continue;
                    try { return m.Invoke(o, args); }
                    catch (Exception e) { Log.Error("invoke " + name, e.InnerException ?? e); return null; }
                }
            }
            Log.Error("missing private method " + o.GetType().FullName + "." + name + "/" + args.Length);
            return null;
        }
    }
}
