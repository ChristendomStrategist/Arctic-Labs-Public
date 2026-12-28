using System;
using System.Reflection;
using Call911.GameLogic;
using Call911.General;
using Call911.Managers;
using Call911.Map;
using Call911.Police;
using Call911.Report;
using UnityEngine;
using UnityEngine.UI;

namespace AccessibleOperator
{
    /// <summary>
    /// The few private game fields the mod reads. Unity 5.4's Mono enforces
    /// member access in compiled code (FieldAccessException), so these go
    /// through reflection. The plugin compiles against the game's real
    /// Assembly-CSharp, so anything else private fails at build time.
    /// </summary>
    internal static class Priv
    {
        private static FieldInfo F(Type t, string name)
        {
            var f = t.GetField(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            if (f == null) Log.Error("missing private field " + t.Name + "." + name);
            return f;
        }

        private static T Get<T>(FieldInfo f, object o) where T : class
        {
            if (f == null || o == null) return null;
            return f.GetValue(o) as T;
        }

        private static readonly FieldInfo talkOptions = F(typeof(TalkDetailsPanel), "options");
        private static readonly FieldInfo gmMap = F(typeof(GameManager), "map");
        private static readonly FieldInfo tutText = F(typeof(TutorialManager), "text");
        private static readonly FieldInfo tutOk = F(typeof(TutorialManager), "buttonOK");
        private static readonly FieldInfo tutSkip = F(typeof(TutorialManager), "buttonSKIP");

        private static readonly System.Collections.Generic.Dictionary<string, MemberInfo> cache = new System.Collections.Generic.Dictionary<string, MemberInfo>();

        private static MemberInfo Find(Type t, string name, bool method)
        {
            string key = t.FullName + (method ? "()" : ".") + name;
            MemberInfo m;
            if (cache.TryGetValue(key, out m)) return m;
            const BindingFlags all = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
            m = method ? (MemberInfo)t.GetMethod(name, all, null, Type.EmptyTypes, null) : t.GetField(name, all);
            if (m == null) Log.Error("missing private member " + key);
            cache[key] = m;
            return m;
        }

        /// <summary>A private field by name, e.g. a [SerializeField] UI reference.</summary>
        public static T Field<T>(object o, string name) where T : class
        {
            if (o == null) return null;
            var f = Find(o.GetType(), name, false) as FieldInfo;
            return f == null ? null : f.GetValue(o) as T;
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

        private static readonly FieldInfo gmLastSpeed = F(typeof(GameManager), "lastTimeSpeed");

        /// <summary>The speed the player last picked; P pauses without touching it.</summary>
        public static float LastTimeSpeed(GameManager g)
        {
            try { return gmLastSpeed != null && g != null ? (float)gmLastSpeed.GetValue(g) : 1f; }
            catch { return 1f; }
        }

        public static Transform TalkOptions(TalkDetailsPanel p) { return Get<Transform>(talkOptions, p); }
        public static MapBase Map(GameManager g) { return Get<MapBase>(gmMap, g); }
        public static Text TutorialText(TutorialManager m) { return Get<Text>(tutText, m); }
        public static Button TutorialOk(TutorialManager m) { return Get<Button>(tutOk, m); }
        public static Button TutorialSkip(TutorialManager m) { return Get<Button>(tutSkip, m); }
    }
}
