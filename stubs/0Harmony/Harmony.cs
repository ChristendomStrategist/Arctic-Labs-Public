// Compile-only stub. See ../README.md.
using System;
using System.Reflection;

namespace HarmonyLib
{
    [AttributeUsage(AttributeTargets.Class | AttributeTargets.Method, AllowMultiple = true)]
    public class HarmonyAttribute : Attribute { }

    [AttributeUsage(AttributeTargets.Class | AttributeTargets.Method, AllowMultiple = true)]
    public class HarmonyPatch : HarmonyAttribute
    {
        public HarmonyPatch() { }
        public HarmonyPatch(Type declaringType) { }
        public HarmonyPatch(Type declaringType, string methodName) { }
        public HarmonyPatch(Type declaringType, string methodName, params Type[] argumentTypes) { }
        public HarmonyPatch(string methodName) { }
        public HarmonyPatch(string methodName, params Type[] argumentTypes) { }
    }

    [AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
    public class HarmonyPrefix : HarmonyAttribute { }

    [AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
    public class HarmonyPostfix : HarmonyAttribute { }

    [AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
    public class HarmonyFinalizer : HarmonyAttribute { }

    [AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
    public class HarmonyPriority : HarmonyAttribute { public HarmonyPriority(int prio) { } }

    [AttributeUsage(AttributeTargets.Method)]
    public class HarmonyTargetMethod : HarmonyAttribute { }

    [AttributeUsage(AttributeTargets.Method)]
    public class HarmonyTargetMethods : HarmonyAttribute { }

    [AttributeUsage(AttributeTargets.Method)]
    public class HarmonyPrepare : HarmonyAttribute { }

    public static class Priority
    {
        public const int Last = 0;
        public const int VeryLow = 100;
        public const int Low = 200;
        public const int LowerThanNormal = 300;
        public const int Normal = 400;
        public const int HigherThanNormal = 500;
        public const int High = 600;
        public const int VeryHigh = 700;
        public const int First = 800;
    }

    public class HarmonyMethod
    {
        public HarmonyMethod() { }
        public HarmonyMethod(MethodInfo method, int priority = -1, string[] before = null, string[] after = null, bool? debug = null) { }
        public HarmonyMethod(Type methodType, string methodName, Type[] argumentTypes = null) { }
        public MethodInfo method;
        public int priority = -1;
    }

    public class Harmony
    {
        public Harmony(string id) { }
        public string Id { get; }
        public void PatchAll() { }
        public void PatchAll(Assembly assembly) { }
        public void UnpatchSelf() { }
        public MethodInfo Patch(MethodBase original, HarmonyMethod prefix = null, HarmonyMethod postfix = null,
            HarmonyMethod transpiler = null, HarmonyMethod finalizer = null, HarmonyMethod ilmanipulator = null) => null;
    }

    public static class AccessTools
    {
        public const BindingFlags all =
            BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance |
            BindingFlags.Static | BindingFlags.GetField | BindingFlags.SetField |
            BindingFlags.GetProperty | BindingFlags.SetProperty;

        public static Type TypeByName(string name) => null;
        public static Type Inner(Type type, string name) => null;
        public static FieldInfo Field(Type type, string name) => null;
        public static FieldInfo DeclaredField(Type type, string name) => null;
        public static PropertyInfo Property(Type type, string name) => null;
        public static PropertyInfo DeclaredProperty(Type type, string name) => null;
        public static MethodInfo Method(Type type, string name, Type[] parameters = null, Type[] generics = null) => null;
        public static MethodInfo DeclaredMethod(Type type, string name, Type[] parameters = null, Type[] generics = null) => null;
        public static MethodInfo PropertyGetter(Type type, string name) => null;
        public static MethodInfo PropertySetter(Type type, string name) => null;
    }
}

// The real 0Harmony.dll shipped with MelonLoader still carries Harmony 1.x's legacy `Harmony`
// namespace alongside `HarmonyLib`. That makes the bare name `Harmony` ambiguous between a
// namespace and a type, which the mod only discovered when it was first built against the real
// assembly. Reproducing the namespace here means the stub build catches it too, instead of
// letting an un-qualified `Harmony` compile locally and fail for whoever builds it for real.
namespace Harmony
{
    internal static class LegacyNamespaceMarker
    {
    }
}
