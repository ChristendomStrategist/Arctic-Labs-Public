using System;
using System.Collections.Generic;
using System.Reflection;

namespace HearthstoneAccess
{
    // Private members of the game's objects, by name, for what the game has no public way to ask or do. Every name used
    // this way is in game-names.txt: build.sh checks them against the game, and the startup check
    // checks them against the game that's running. A missing one is logged once and gives nothing, so a game
    // update costs only what used it.
    internal static class Reflect
    {
        private const BindingFlags All = BindingFlags.Instance | BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public;

        private static readonly Dictionary<(Type, string), FieldInfo> s_fields = new Dictionary<(Type, string), FieldInfo>();
        private static readonly Dictionary<(Type, string, int), MethodInfo> s_methods = new Dictionary<(Type, string, int), MethodInfo>();

        // ---- Fields

        private static FieldInfo FindField(Type type, string name)
        {
            var key = (type, name);
            if (!s_fields.TryGetValue(key, out var field))
            {
                for (var t = type; t != null && field == null; t = t.BaseType)
                {
                    field = t.GetField(name, All | BindingFlags.DeclaredOnly);
                }
                s_fields[key] = field;
                if (field == null)
                {
                    ModLog.Error($"game names: field {type.Name}.{name} not found");
                }
            }
            return field;
        }

        // Whether a game type still has a field: a check that a game update could break by renaming one falls back
        // instead of waiting for ever
        internal static bool HasField(Type type, string name) => type != null && FindField(type, name) != null;

        internal static T Field<T>(this object obj, string name)
        {
            if (obj == null)
            {
                return default(T);
            }
            var field = FindField(obj.GetType(), name);
            return field != null ? (T)field.GetValue(obj) : default(T);
        }

        internal static void SetField(this object obj, string name, object value)
        {
            FindField(obj.GetType(), name)?.SetValue(obj, value);
        }

        internal static T StaticField<T>(Type type, string name)
        {
            var field = FindField(type, name);
            return field != null ? (T)field.GetValue(null) : default(T);
        }

        // ---- Methods

        // By name and parameter count (-1: any). Never throws: Type.GetMethod throws when a game update adds a second
        // method of the same name, and in a static field's initializer that would break the whole class it's in.
        internal static MethodInfo FindMethod(Type type, string name, int parameters = -1)
        {
            try
            {
                var key = (type, name, parameters);
                if (s_methods.TryGetValue(key, out var method))
                {
                    return method;
                }
                for (var t = type; t != null && method == null; t = t.BaseType)
                {
                    foreach (var m in t.GetMethods(All | BindingFlags.DeclaredOnly))
                    {
                        if (m.Name == name && (parameters < 0 || m.GetParameters().Length == parameters))
                        {
                            method = m;
                            break;
                        }
                    }
                }
                s_methods[key] = method;
                if (method == null)
                {
                    ModLog.Error($"game names: method {type.Name}.{name} ({parameters} arguments) not found");
                }
                return method;
            }
            catch (Exception e)
            {
                ModLog.Error($"game names: method {type?.Name}.{name} not found: {e.Message}");
                return null;
            }
        }

        // A private property, or one the game doesn't let others read
        internal static T Property<T>(this object obj, string name)
        {
            return obj != null && FindMethod(obj.GetType(), "get_" + name, 0)?.Invoke(obj, null) is T value ? value : default(T);
        }

        // A property whose setter the game keeps to itself
        internal static void SetProperty(this object obj, string name, object value)
        {
            FindMethod(obj.GetType(), "set_" + name, 1)?.Invoke(obj, new[] { value });
        }

        internal static object Call(object target, string name, params object[] args)
        {
            return FindMethod(target.GetType(), name, args.Length)?.Invoke(target, args);
        }

        internal static object CallStatic(Type type, string name, params object[] args)
        {
            return FindMethod(type, name, args.Length)?.Invoke(null, args);
        }
    }
}
