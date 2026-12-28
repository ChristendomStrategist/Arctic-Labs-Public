using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;

namespace VI_Millionaire
{
    /// <summary>
    /// All access to the game's internals, cached and non-throwing.
    /// </summary>
    /// <remarks>
    /// The old code resolved <c>AccessTools.Field(typeof(UIController), "mQuestion")</c> on every
    /// frame, and several call sites did that resolution *outside* their try/catch — so a field
    /// the game renamed did not merely break the announcement, it threw a NullReferenceException
    /// out of the Harmony postfix and into <c>MainMenu.MoveInMenu</c>, breaking menu navigation
    /// for sighted players too.
    ///
    /// Everything here resolves once, caches the result including the misses, returns a default
    /// instead of throwing, and reports each distinct failure a single time. A field the game
    /// renames costs one feature, announced once in the log, and nothing else.
    /// </remarks>
    public static class GameReflect
    {
        private const BindingFlags AnyMember =
            BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;

        private static readonly Dictionary<string, Type> typeCache = new Dictionary<string, Type>();
        private static readonly Dictionary<string, FieldInfo> fieldCache = new Dictionary<string, FieldInfo>();
        private static readonly Dictionary<string, PropertyInfo> propertyCache = new Dictionary<string, PropertyInfo>();
        private static readonly Dictionary<string, MethodInfo> methodCache = new Dictionary<string, MethodInfo>();

        /// <summary>Clears the caches. Only needed if the game hot-reloads assemblies.</summary>
        public static void ClearCaches()
        {
            typeCache.Clear();
            fieldCache.Clear();
            propertyCache.Clear();
            methodCache.Clear();
        }

        // ---------------------------------------------------------------- types

        /// <summary>Finds a game type by name, or null. Never throws.</summary>
        /// <summary>Cumulative milliseconds spent resolving type names, for the startup report.</summary>
        public static double TypeLookupMillis { get; private set; }

        private static System.Reflection.Assembly gameAssembly;
        private static bool gameAssemblySearched;

        /// <summary>
        /// The game's own assembly, found once.
        /// </summary>
        /// <remarks>
        /// Every type the mod resolves lives here, so having the assembly turns a search into a
        /// lookup. Cached on having looked rather than on having found, so a build that somehow
        /// does not have it does not re-enumerate the AppDomain on every miss.
        /// </remarks>
        private static System.Reflection.Assembly GameAssembly()
        {
            if (gameAssemblySearched) return gameAssembly;
            gameAssemblySearched = true;

            try
            {
                System.Reflection.Assembly[] loaded = AppDomain.CurrentDomain.GetAssemblies();
                for (int i = 0; i < loaded.Length; i++)
                {
                    if (loaded[i].GetName().Name != "Assembly-CSharp") continue;
                    gameAssembly = loaded[i];
                    break;
                }
            }
            catch (Exception ex)
            {
                Log.Exception("GameReflect.GameAssembly", ex);
            }

            return gameAssembly;
        }

        /// <summary>
        /// Finds a game type by name, or null. Never throws.
        /// </summary>
        /// <remarks>
        /// The game's own assembly is asked first, and that is a startup optimisation rather than
        /// a tidy-up. <c>AccessTools.TypeByName</c> walks every type in every loaded assembly, and
        /// the mod resolves about two dozen distinct names while installing hooks — a measured
        /// launch spent most of a second in here before the game had drawn anything. Every one of
        /// those names is a class in <c>Assembly-CSharp</c>, where a direct lookup is a hash
        /// probe.
        ///
        /// <c>TypeByName</c> stays as the fallback: it is the one that copes with a namespaced or
        /// relocated type, and being slow on the rare miss costs nothing once the common case is
        /// a probe.
        /// </remarks>
        public static Type Type(string typeName)
        {
            if (string.IsNullOrEmpty(typeName)) return null;

            Type cached;
            if (typeCache.TryGetValue(typeName, out cached)) return cached;

            long started = System.Diagnostics.Stopwatch.GetTimestamp();
            Type resolved = null;

            try
            {
                System.Reflection.Assembly game = GameAssembly();
                if (game != null) resolved = game.GetType(typeName, false);

                if (resolved == null) resolved = AccessTools.TypeByName(typeName);
            }
            catch (Exception ex) { Log.Exception("GameReflect.Type(" + typeName + ")", ex); }

            TypeLookupMillis +=
                (System.Diagnostics.Stopwatch.GetTimestamp() - started) * 1000.0 / System.Diagnostics.Stopwatch.Frequency;

            typeCache[typeName] = resolved;
            if (resolved == null) Log.Debug("Game type not found: " + typeName);
            return resolved;
        }

        /// <summary>True when the game exposes this type, i.e. the feature that needs it can run.</summary>
        public static bool HasType(string typeName)
        {
            return Type(typeName) != null;
        }

        /// <summary>
        /// Whether an object is of the named game type, or derives from it.
        /// </summary>
        /// <remarks>
        /// Every patch body opens with this. A name like <c>StartStep</c> may well be declared on
        /// a shared base class rather than on the screen we asked for, in which case our patch is
        /// attached to the base and runs for every screen in the game. Checking who the call was
        /// actually for is what keeps six different screen hooks from firing at once.
        /// </remarks>
        public static bool IsInstanceOf(object instance, string typeName)
        {
            if (instance == null) return false;

            Type expected = Type(typeName);
            if (expected == null) return false;

            return expected.IsInstanceOfType(instance);
        }

        // ---------------------------------------------------------------- members

        public static FieldInfo Field(Type type, string name)
        {
            if (type == null || string.IsNullOrEmpty(name)) return null;

            string key = type.FullName + "#" + name;
            FieldInfo cached;
            if (fieldCache.TryGetValue(key, out cached)) return cached;

            FieldInfo resolved = null;
            try
            {
                // Walk the hierarchy: AccessTools does this, but a struct pulled out of an array
                // may report a base type we have not seen before.
                for (Type t = type; t != null && resolved == null; t = t.BaseType)
                {
                    resolved = t.GetField(name, AnyMember);
                }
            }
            catch (Exception ex) { Log.Exception("GameReflect.Field(" + key + ")", ex); }

            // Deliberately not logged here. Plenty of what the mod reads is a property rather than
            // a field — Unity's `enabled` and the game's own auto-properties among them — and
            // GetMember tries the property next. Reporting the field miss made the verbose log
            // claim a member was missing when it had been found a line later.
            fieldCache[key] = resolved;
            return resolved;
        }

        public static PropertyInfo Property(Type type, string name)
        {
            if (type == null || string.IsNullOrEmpty(name)) return null;

            string key = type.FullName + "#" + name;
            PropertyInfo cached;
            if (propertyCache.TryGetValue(key, out cached)) return cached;

            PropertyInfo resolved = null;
            try
            {
                for (Type t = type; t != null && resolved == null; t = t.BaseType)
                {
                    resolved = t.GetProperty(name, AnyMember);
                }
            }
            catch (Exception ex) { Log.Exception("GameReflect.Property(" + key + ")", ex); }

            propertyCache[key] = resolved;
            return resolved;
        }

        public static MethodInfo Method(Type type, string name, Type[] parameters = null)
        {
            if (type == null || string.IsNullOrEmpty(name)) return null;

            string key = type.FullName + "#" + name + "#" + (parameters == null ? "*" : parameters.Length.ToString());
            MethodInfo cached;
            if (methodCache.TryGetValue(key, out cached)) return cached;

            MethodInfo resolved = null;
            try
            {
                for (Type t = type; t != null && resolved == null; t = t.BaseType)
                {
                    resolved = parameters == null
                        ? t.GetMethod(name, AnyMember)
                        : t.GetMethod(name, AnyMember, null, parameters, null);
                }
            }
            catch (AmbiguousMatchException)
            {
                Log.Debug("Ambiguous method " + key + "; specify parameter types.");
            }
            catch (Exception ex) { Log.Exception("GameReflect.Method(" + key + ")", ex); }

            methodCache[key] = resolved;
            if (resolved == null) Log.Debug("Method not found: " + key);
            return resolved;
        }

        // ---------------------------------------------------------------- values

        /// <summary>
        /// Reads an instance field or property. Returns <paramref name="fallback"/> on any failure.
        /// </summary>
        /// <remarks>
        /// The property fallback matters more here than it would in most code. The mod guesses
        /// member names against a build it cannot inspect, and a game that exposes, say,
        /// <c>mIsOnlineMode</c> as a property rather than a field would otherwise silently return
        /// the fallback forever — a whole feature off, with nothing above debug level to say so.
        /// </remarks>
        public static T Get<T>(object instance, string fieldName, T fallback = default(T))
        {
            if (instance == null) return fallback;

            object value = GetMember(instance, fieldName);
            if (value == null) return fallback;

            return Coerce(value, fallback);
        }

        /// <summary>
        /// Converts a boxed game value to the type the caller wants.
        /// </summary>
        /// <remarks>
        /// A strict <c>is T</c> test is too brittle for reflected game state: an index stored as
        /// a <c>short</c> or an enum, read as an <c>int</c>, would fall back to -1 and the cursor
        /// would never sync. Numeric widening and enums are bridged; anything genuinely unrelated
        /// still returns the fallback.
        /// </remarks>
        private static T Coerce<T>(object value, T fallback)
        {
            if (value is T) return (T)value;

            try
            {
                Type target = typeof(T);
                if (target.IsEnum) return (T)Enum.ToObject(target, Convert.ToInt64(value));

                if (value.GetType().IsEnum && (target == typeof(int) || target == typeof(long)))
                {
                    return (T)Convert.ChangeType(Convert.ToInt64(value), target);
                }

                if (value is IConvertible && typeof(IConvertible).IsAssignableFrom(target))
                {
                    return (T)Convert.ChangeType(value, target);
                }
            }
            catch
            {
                // A value that will not convert is not an error worth reporting: it just means
                // this member is not the one we were looking for.
            }

            return fallback;
        }

        /// <summary>Reads a static field on a named game type.</summary>
        public static T GetStatic<T>(string typeName, string fieldName, T fallback = default(T))
        {
            Type type = Type(typeName);
            if (type == null) return fallback;

            FieldInfo field = Field(type, fieldName);
            if (field == null) return fallback;

            try
            {
                object value = field.GetValue(null);
                return value == null ? fallback : Coerce(value, fallback);
            }
            catch (Exception ex)
            {
                Log.Exception("GameReflect.GetStatic(" + typeName + "." + fieldName + ")", ex);
                return fallback;
            }
        }

        /// <summary>Reads a field or, failing that, a property of the same name.</summary>
        public static object GetMember(object instance, string name)
        {
            if (instance == null) return null;
            Type type = instance.GetType();

            FieldInfo field = Field(type, name);
            if (field != null)
            {
                try { return field.GetValue(instance); }
                catch (Exception ex) { Log.Exception("GameReflect.GetMember.field(" + name + ")", ex); return null; }
            }

            PropertyInfo property = Property(type, name);
            if (property != null && property.CanRead)
            {
                try { return property.GetValue(instance, null); }
                catch (Exception ex) { Log.Exception("GameReflect.GetMember.property(" + name + ")", ex); return null; }
            }

            // Neither a field nor a property: now it really is missing, and worth one line.
            Log.Debug("Member not found: " + type.Name + "#" + name);
            return null;
        }

        /// <summary>Writes an instance field, or a settable property. False if neither worked.</summary>
        public static bool Set(object instance, string fieldName, object value)
        {
            if (instance == null) return false;
            Type type = instance.GetType();

            FieldInfo field = Field(type, fieldName);
            if (field != null)
            {
                try
                {
                    field.SetValue(instance, ConvertFor(field.FieldType, value));
                    return true;
                }
                catch (Exception ex)
                {
                    Log.Exception("GameReflect.Set.field(" + fieldName + ")", ex);
                    return false;
                }
            }

            PropertyInfo property = Property(type, fieldName);
            if (property == null || !property.CanWrite) return false;

            try
            {
                property.SetValue(instance, ConvertFor(property.PropertyType, value), null);
                return true;
            }
            catch (Exception ex)
            {
                Log.Exception("GameReflect.Set.property(" + fieldName + ")", ex);
                return false;
            }
        }

        /// <summary>Widens or narrows a value to the member's own type before writing it.</summary>
        private static object ConvertFor(Type target, object value)
        {
            if (value == null || target == null) return value;
            if (target.IsInstanceOfType(value)) return value;

            try
            {
                if (target.IsEnum) return Enum.ToObject(target, Convert.ToInt64(value));
                if (value is IConvertible) return Convert.ChangeType(value, target);
            }
            catch
            {
                // Fall through and let SetValue report the real problem.
            }

            return value;
        }

        /// <summary>Calls a parameterless instance method. Returns false if it could not be called.</summary>
        public static bool Invoke(object instance, string methodName, params object[] args)
        {
            if (instance == null) return false;

            MethodInfo method = Method(instance.GetType(), methodName);
            if (method == null) return false;

            try
            {
                method.Invoke(instance, args == null || args.Length == 0 ? null : args);
                return true;
            }
            catch (Exception ex)
            {
                Log.Exception("GameReflect.Invoke(" + methodName + ")", ex);
                return false;
            }
        }

        /// <summary>Calls a method and returns its result, or <paramref name="fallback"/>.</summary>
        public static T InvokeResult<T>(object instance, string methodName, T fallback = default(T), params object[] args)
        {
            if (instance == null) return fallback;

            MethodInfo method = Method(instance.GetType(), methodName);
            if (method == null) return fallback;

            try
            {
                object value = method.Invoke(instance, args == null || args.Length == 0 ? null : args);
                if (value is T) return (T)value;
                if (typeof(T) == typeof(int) && value != null && value.GetType().IsEnum)
                    return (T)(object)Convert.ToInt32(value);
                return fallback;
            }
            catch (Exception ex)
            {
                Log.Exception("GameReflect.InvokeResult(" + methodName + ")", ex);
                return fallback;
            }
        }

        // ---------------------------------------------------------------- arrays

        /// <summary>
        /// Reads an array or list field as an <see cref="IList"/>, so callers do not have to know
        /// the element type. Returns null rather than an empty list, so "missing" and "empty"
        /// stay distinguishable.
        /// </summary>
        public static IList GetList(object instance, string fieldName)
        {
            if (instance == null) return null;

            try { return GetMember(instance, fieldName) as IList; }
            catch (Exception ex) { Log.Exception("GameReflect.GetList(" + fieldName + ")", ex); return null; }
        }

        /// <summary>One element of a list field, or null when out of range.</summary>
        public static object GetListItem(object instance, string fieldName, int index)
        {
            IList list = GetList(instance, fieldName);
            if (list == null || index < 0 || index >= list.Count) return null;

            try { return list[index]; }
            catch (Exception ex) { Log.Exception("GameReflect.GetListItem(" + fieldName + ")", ex); return null; }
        }

        public static int ListCount(object instance, string fieldName)
        {
            IList list = GetList(instance, fieldName);
            return list == null ? 0 : list.Count;
        }

        // ---------------------------------------------------------------- text

        /// <summary>
        /// The displayed string of whatever a UI text field turns out to be.
        /// </summary>
        /// <remarks>
        /// The game mixes <c>UnityEngine.UI.Text</c> with TextMeshPro components, and the old
        /// question reader hand-coded a chain of guesses ("mText", "text", "mString") that only
        /// covered some of them. Anything exposing a readable <c>text</c> member works here,
        /// which covers Text, TMP_Text, TextMeshProUGUI and a plain string alike.
        /// </remarks>
        public static string TextOf(object component)
        {
            if (component == null) return "";

            string direct = component as string;
            if (direct != null) return MenuHelper.Clean(direct);

            UnityEngine.UI.Text unityText = component as UnityEngine.UI.Text;
            if (unityText != null)
            {
                try { return MenuHelper.Clean(unityText.text); }
                catch { return ""; }
            }

            object value = GetMember(component, "text");
            if (value == null) value = GetMember(component, "m_text");
            if (value == null) value = GetMember(component, "mText");

            return value == null ? "" : MenuHelper.Clean(value.ToString());
        }

        /// <summary>Reads a named text component off an object and returns its string.</summary>
        public static string TextField(object instance, string fieldName)
        {
            return TextOf(GetMember(instance, fieldName));
        }

        /// <summary>
        /// Whether a Unity object still exists.
        /// </summary>
        /// <remarks>
        /// Unity overloads <c>==</c> so a destroyed object compares equal to null while the
        /// managed reference is still very much non-null. Anything holding a game object as
        /// <c>object</c> — which every screen's <c>host</c> field does, so that the mod need not
        /// reference the game assembly — therefore sees a plain reference comparison and believes
        /// a destroyed screen is alive forever. This is the check that tells the difference.
        /// </remarks>
        public static bool Alive(object candidate)
        {
            if (ReferenceEquals(candidate, null)) return false;

            UnityEngine.Object unityObject = candidate as UnityEngine.Object;
            if (ReferenceEquals(unityObject, null)) return true;

            // The Unity overload, deliberately: this is the destroyed check.
            return unityObject != null;
        }

        /// <summary>
        /// Whether a menu screen is genuinely the one the player is looking at.
        /// </summary>
        /// <remarks>
        /// The game calls <c>StartStep</c> on menus it is only preparing, not showing — running
        /// the mod's open path on those announced the shop over the top of the first-launch
        /// language picker, on a fresh install, before the player had touched anything.
        ///
        /// Every menu derives from <c>MenuStep</c>, which answers <c>IsRunning()</c>, so that is
        /// the authority when it exists. Anything else falls back to whether it is drawn, and a
        /// host that offers neither is assumed live rather than silently suppressed.
        /// </remarks>
        public static bool IsLive(object host)
        {
            if (!Alive(host)) return false;

            // Being drawn is the test that matters. IsRunning() alone is not it: on this game it
            // reports whether the step's own coroutine is still going, which finishes as soon as
            // the screen has animated in — so trusting it closed the difficulty screen while the
            // player was sitting on it, and the mod then flapped open and shut every frame.
            if (IsVisible(host)) return true;

            // A step that says it is running counts as live even before the object is drawn,
            // which covers the frame or two while a screen is coming up.
            MethodInfo isRunning = Method(host.GetType(), "IsRunning");
            if (isRunning == null) return false;

            try
            {
                object value = isRunning.Invoke(host, null);
                return value is bool && (bool)value;
            }
            catch (Exception ex)
            {
                Log.Exception("GameReflect.IsLive", ex);
                return false;
            }
        }

        /// <summary>
        /// Whether a UI element is actually on screen. Used to tell a removed answer from a
        /// present one after the fifty-fifty lifeline.
        /// </summary>
        public static bool IsVisible(object component)
        {
            if (!Alive(component)) return false;

            UnityEngine.UI.Graphic graphic = component as UnityEngine.UI.Graphic;
            if (!ReferenceEquals(graphic, null))
            {
                try
                {
                    if (!graphic.enabled) return false;
                    if (graphic.color.a <= 0.05f) return false;
                    return GameObjectActive(graphic.gameObject);
                }
                catch { return false; }
            }

            // A plain GameObject answers with its own active state. Without this it fell through
            // to the "no enabled member, assume visible" branch at the bottom and every panel the
            // game had switched off reported itself as on screen.
            UnityEngine.GameObject asGameObject = component as UnityEngine.GameObject;
            if (!ReferenceEquals(asGameObject, null)) return GameObjectActive(asGameObject);

            UnityEngine.Behaviour behaviour = component as UnityEngine.Behaviour;
            if (!ReferenceEquals(behaviour, null))
            {
                try
                {
                    if (!behaviour.enabled) return false;
                    return GameObjectActive(behaviour.gameObject);
                }
                catch { return false; }
            }

            object enabled = GetMember(component, "enabled");
            if (enabled is bool) return (bool)enabled;

            return true;
        }

        /// <summary>
        /// True when the owning object is alive and active. A destroyed game object counts as
        /// not visible, which the old null check read as "visible" because of Unity's fake null.
        /// </summary>
        private static bool GameObjectActive(UnityEngine.GameObject go)
        {
            if (ReferenceEquals(go, null)) return true;
            if (go == null) return false;

            try { return go.activeInHierarchy; }
            catch { return false; }
        }

        /// <summary>Finds the one live instance of a game component, or null.</summary>
        public static UnityEngine.Object FindActive(string typeName)
        {
            Type type = Type(typeName);
            if (type == null) return null;

            try
            {
                UnityEngine.Object[] found = UnityEngine.Object.FindObjectsOfType(type);
                if (found == null) return null;

                for (int i = 0; i < found.Length; i++)
                {
                    UnityEngine.Component component = found[i] as UnityEngine.Component;
                    if (component == null) continue;

                    UnityEngine.GameObject go = component.gameObject;
                    if (go != null && go.activeInHierarchy) return found[i];
                }

                return null;
            }
            catch (Exception ex)
            {
                Log.Exception("GameReflect.FindActive(" + typeName + ")", ex);
                return null;
            }
        }
    }
}
