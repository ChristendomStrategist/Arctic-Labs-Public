using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using TMPro;

namespace AccessibleOperatorII
{
    /// <summary>uGUI helpers: visibility, text, clicking, ordering.</summary>
    internal static class Ui
    {
        public static bool Alive(UnityEngine.Object o) { return o != null; }

        public static bool Active(GameObject go) { return go != null && go.activeInHierarchy; }
        public static bool Active(Component c) { return c != null && c.gameObject.activeInHierarchy; }

        /// <summary>Active and not hidden by a parent CanvasGroup with alpha 0.</summary>
        public static bool Visible(GameObject go)
        {
            if (go == null || !go.activeInHierarchy) return false;
            var t = go.transform;
            while (t != null)
            {
                var cg = t.GetComponent<CanvasGroup>();
                if (cg != null && cg.alpha <= 0.01f) return false;
                t = t.parent;
            }
            return true;
        }

        public static bool Visible(Component c) { return c != null && Visible(c.gameObject); }

        /// <summary>The string of a legacy Text or a TextMeshPro text, or null for anything else.</summary>
        public static string Raw(Component c)
        {
            var t = c as Text;
            if (t != null) return t.text;
            var m = c as TMP_Text;
            if (m != null) return m.text;
            return null;
        }

        public static bool IsText(Component c) { return c is Text || c is TMP_Text; }

        /// <summary>Every text component (legacy or TextMeshPro) under go, in hierarchy order.</summary>
        public static List<Graphic> TextComps(GameObject go, bool includeInactive = false)
        {
            var l = new List<Graphic>();
            if (go == null) return l;
            foreach (var g in go.GetComponentsInChildren<Graphic>(includeInactive))
                if (g is Text || g is TMP_Text) l.Add(g);
            return l;
        }

        /// <summary>All non-empty visible text in go and its children, in hierarchy order.</summary>
        public static string Texts(GameObject go, string sep = ", ", Component except = null)
        {
            if (go == null) return "";
            var sb = new StringBuilder();
            var seen = new HashSet<string>();
            foreach (var t in TextComps(go))
            {
                if (!t.enabled || except != null && t.transform.IsChildOf(except.transform)) continue;
                if (!Visible(t.gameObject)) continue;
                string s = Speech.Clean(Raw(t));
                if (s.Length == 0 || !seen.Add(s)) continue;
                if (sb.Length > 0) sb.Append(sep);
                sb.Append(s);
            }
            return sb.ToString();
        }

        public static string Text(Component t) { return t == null ? "" : Speech.Clean(Raw(t)); }

        public static string Text(Transform root, string path)
        {
            if (root == null) return "";
            var t = root.Find(path);
            if (t == null) return "";
            var g = t.GetComponent<Graphic>();
            if (g != null && IsText(g)) return Speech.Clean(Raw(g));
            return Texts(t.gameObject);
        }

        public static PointerEventData Ped()
        {
            var ped = new PointerEventData(EventSystem.current);
            ped.button = PointerEventData.InputButton.Left;
            return ped;
        }

        /// <summary>Sends a left click to go (Button, Toggle and any IPointerClickHandler).</summary>
        public static bool Click(GameObject go)
        {
            if (go == null) return false;
            Log.Write("CLICK", Path(go.transform));
            return ExecuteEvents.Execute(go, Ped(), ExecuteEvents.pointerClickHandler);
        }

        public static bool Click(Component c) { return c != null && Click(c.gameObject); }

        public static string Path(Transform t)
        {
            if (t == null) return "(null)";
            var parts = new List<string>();
            while (t != null) { parts.Add(t.name); t = t.parent; }
            parts.Reverse();
            return string.Join("/", parts.ToArray());
        }

        /// <summary>Screen-space rect (bottom-left origin) of a RectTransform.</summary>
        public static Rect ScreenRect(RectTransform rt)
        {
            var corners = new Vector3[4];
            rt.GetWorldCorners(corners);
            Camera cam = null;
            var canvas = rt.GetComponentInParent<Canvas>();
            if (canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay) cam = canvas.worldCamera;
            Vector2 a = RectTransformUtility.WorldToScreenPoint(cam, corners[0]);
            Vector2 b = RectTransformUtility.WorldToScreenPoint(cam, corners[2]);
            return Rect.MinMaxRect(Mathf.Min(a.x, b.x), Mathf.Min(a.y, b.y), Mathf.Max(a.x, b.x), Mathf.Max(a.y, b.y));
        }

        /// <summary>Reading order: rows top to bottom, then left to right.</summary>
        public static int ReadingOrder(Rect a, Rect b)
        {
            float tol = Mathf.Min(a.height, b.height) * 0.5f;
            if (Mathf.Abs(a.yMax - b.yMax) > Mathf.Max(tol, 4f)) return b.yMax.CompareTo(a.yMax);
            return a.xMin.CompareTo(b.xMin);
        }

        /// <summary>
        /// Reading order: rows top to bottom, left to right within a row. An
        /// element belongs to the row of the topmost element whose vertical
        /// span holds its centre, so a button sits before the description
        /// beside it even when the description starts higher.
        /// </summary>
        public static List<T> InReadingOrder<T>(List<KeyValuePair<Rect, T>> entries)
        {
            var byTop = new List<KeyValuePair<Rect, T>>(entries);
            byTop.Sort((a, b) => b.Key.yMax.CompareTo(a.Key.yMax));
            var rows = new List<List<KeyValuePair<Rect, T>>>();
            var anchors = new List<Rect>();
            foreach (var e in byTop)
            {
                float cy = e.Key.center.y;
                int row = -1;
                for (int i = 0; i < anchors.Count; i++)
                {
                    // Only side-by-side things of similar height share a row; a tall text
                    // block beside a list must not pull small controls out of order.
                    float big = Mathf.Max(anchors[i].height, e.Key.height), small = Mathf.Min(anchors[i].height, e.Key.height);
                    if (cy >= anchors[i].yMin && cy <= anchors[i].yMax && big <= small * 4f) { row = i; break; }
                }
                if (row < 0) { rows.Add(new List<KeyValuePair<Rect, T>>()); anchors.Add(e.Key); row = rows.Count - 1; }
                rows[row].Add(e);
            }
            var result = new List<T>();
            foreach (var r in rows)
            {
                r.Sort((a, b) => a.Key.xMin.CompareTo(b.Key.xMin));
                foreach (var e in r) result.Add(e.Value);
            }
            return result;
        }

        public static bool OnScreen(RectTransform rt)
        {
            var r = ScreenRect(rt);
            return r.xMax > 0 && r.yMax > 0 && r.xMin < UnityEngine.Screen.width && r.yMin < UnityEngine.Screen.height && r.width > 1 && r.height > 1;
        }

        public static string Pretty(string objectName)
        {
            if (string.IsNullOrEmpty(objectName)) return "";
            string n = objectName.Replace("(Clone)", "").Replace("_", " ").Trim();
            var sb = new StringBuilder();
            for (int i = 0; i < n.Length; i++)
            {
                char c = n[i];
                if (i > 0 && char.IsUpper(c) && char.IsLower(n[i - 1])) sb.Append(' ');
                sb.Append(c);
            }
            string s = sb.ToString();
            if (s.StartsWith("bt ", StringComparison.OrdinalIgnoreCase)) s = s.Substring(3);
            s = System.Text.RegularExpressions.Regex.Replace(s, @"\s+(btn|button)$", "", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
            if (s.StartsWith("btn ", StringComparison.OrdinalIgnoreCase)) s = s.Substring(4);
            return s.Replace("Button", "").Trim().ToLowerInvariant();
        }

        public static T Find<T>(Transform root, string path) where T : Component
        {
            if (root == null) return null;
            var t = root.Find(path);
            return t == null ? null : t.GetComponent<T>();
        }
    }
}
