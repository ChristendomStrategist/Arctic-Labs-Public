// Compile-only stub. See ../README.md.
using System;

namespace UnityEngine
{
    public class Object
    {
        public string name { get; set; }
        public static T FindObjectOfType<T>() where T : Object => null;
        public static T[] FindObjectsOfType<T>() where T : Object => new T[0];
        public static Object FindObjectOfType(Type type) => null;
        public static Object[] FindObjectsOfType(Type type) => new Object[0];
        public static implicit operator bool(Object o) => !ReferenceEquals(o, null);
        public static bool operator ==(Object a, Object b) => ReferenceEquals(a, b);
        public static bool operator !=(Object a, Object b) => !ReferenceEquals(a, b);
        public override bool Equals(object o) => ReferenceEquals(this, o);
        public override int GetHashCode() => base.GetHashCode();
    }

    public class Component : Object
    {
        public GameObject gameObject { get; }
        public Transform transform { get; }
    }

    public class Behaviour : Component { public bool enabled { get; set; } public bool isActiveAndEnabled { get; } }
    public class MonoBehaviour : Behaviour { }
    public class Transform : Component { }
    public class RectTransform : Transform { }

    public class GameObject : Object
    {
        public bool activeInHierarchy { get; }
        public bool activeSelf { get; }
        public T GetComponent<T>() => default(T);
        public Component GetComponent(Type t) => null;
        public T[] GetComponentsInChildren<T>(bool includeInactive) => new T[0];
        public static GameObject Find(string n) => null;
    }

    public struct Color
    {
        public float r, g, b, a;
        public Color(float r, float g, float b, float a) { this.r = r; this.g = g; this.b = b; this.a = a; }
        public static Color white => new Color(1f, 1f, 1f, 1f);
    }

    public static class Time
    {
        public static float realtimeSinceStartup => 0f;
        public static float unscaledTime => 0f;
        public static int frameCount => 0;
    }

    public struct Vector2
    {
        public float x, y;
        public Vector2(float x, float y) { this.x = x; this.y = y; }
    }

    public static class Mathf
    {
        public static int RoundToInt(float f) => (int)Math.Round(f);
        public static int Clamp(int v, int lo, int hi) => v < lo ? lo : (v > hi ? hi : v);
        public static float Clamp01(float v) => v < 0f ? 0f : (v > 1f ? 1f : v);
        public static float Abs(float f) => Math.Abs(f);
    }

    public static class Application
    {
        public static string dataPath => "";
        public static string persistentDataPath => "";
    }

    public static class Debug
    {
        public static void Log(object m) { }
        public static void LogWarning(object m) { }
        public static void LogError(object m) { }
    }
}

namespace UnityEngine.SceneManagement
{
    public struct Scene { public string name { get; } public int buildIndex { get; } }
}

namespace UnityEngine
{
    public struct Rect
    {
        public float x, y, width, height;
        public Rect(float x, float y, float width, float height) { this.x = x; this.y = y; this.width = width; this.height = height; }
    }

    public class GUIContent { public GUIContent(string text) { } }
    public class GUIStyle { }

    public static class GUI
    {
        public static Color color { get; set; }
        public static void Box(Rect position, string text) { }
        public static void Label(Rect position, string text) { }
        public static void DrawTexture(Rect position, object image) { }
    }
}
