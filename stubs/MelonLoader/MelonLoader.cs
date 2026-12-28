// Compile-only stub. See ../README.md.
using System;

namespace MelonLoader
{
    [AttributeUsage(AttributeTargets.Assembly, AllowMultiple = true)]
    public class MelonInfoAttribute : Attribute
    {
        public MelonInfoAttribute(Type type, string name, string version, string author = null, string downloadLink = null) { }
    }

    [AttributeUsage(AttributeTargets.Assembly, AllowMultiple = true)]
    public class MelonGameAttribute : Attribute
    {
        public MelonGameAttribute(string developer = null, string gameName = null) { }
    }

    [AttributeUsage(AttributeTargets.Assembly, AllowMultiple = false)]
    public class MelonColorAttribute : Attribute { public MelonColorAttribute() { } }

    public static class MelonLogger
    {
        public static void Msg(string txt) { }
        public static void Msg(object obj) { }
        public static void Warning(string txt) { }
        public static void Warning(object obj) { }
        public static void Error(string txt) { }
        public static void Error(object obj) { }
        public static void Error(string txt, Exception ex) { }
    }

    public abstract class MelonBase
    {
        public HarmonyLib.Harmony HarmonyInstance { get; }
        public virtual void OnInitializeMelon() { }
        public virtual void OnDeinitializeMelon() { }
        public virtual void OnUpdate() { }
        public virtual void OnLateUpdate() { }
        public virtual void OnFixedUpdate() { }
        public virtual void OnGUI() { }
        public virtual void OnApplicationQuit() { }
        public virtual void OnPreferencesLoaded() { }
        public virtual void OnPreferencesSaved() { }
    }

    public abstract class MelonMod : MelonBase
    {
        public virtual void OnSceneWasLoaded(int buildIndex, string sceneName) { }
        public virtual void OnSceneWasInitialized(int buildIndex, string sceneName) { }
        public virtual void OnSceneWasUnloaded(int buildIndex, string sceneName) { }
    }

    public class MelonPreferences_Entry<T>
    {
        public T Value { get; set; }
        public T DefaultValue { get; }
        public string Identifier { get; }
        public string DisplayName { get; }
    }

    public class MelonPreferences_Category
    {
        public string Identifier { get; }
        public MelonPreferences_Entry<T> CreateEntry<T>(string identifier, T default_value,
            string display_name = null, string description = null, bool is_hidden = false,
            bool dont_save_default = false) => new MelonPreferences_Entry<T>();
        public void SetFilePath(string filepath) { }
        public void SaveToFile(bool printmsg = true) { }
    }

    public static class MelonPreferences
    {
        public static MelonPreferences_Category CreateCategory(string identifier, string display_name = null)
            => new MelonPreferences_Category();
        public static MelonPreferences_Category GetCategory(string identifier) => null;
        public static void Save() { }
        public static void Load() { }
    }
}
