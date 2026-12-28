using System;
using System.Collections.Generic;
using System.Text;
using Il2CppInterop.Runtime;
using Il2CppInterop.Runtime.InteropTypes;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace DarkestSkies
{
    /// <summary>
    /// Helpers over Unity UI under IL2CPP. Two IL2CPP rules apply throughout:
    /// a component's C# type is the proxy type it was fetched as, so the real
    /// class name comes from GetIl2CppType(); and "as" casts do not work across
    /// the boundary, so TryCast is used instead.
    /// </summary>
    internal static class Ui
    {
        public static string TypeName(Component c)
        {
            try { return c.GetIl2CppType().Name; } catch { return "?"; }
        }

        public static T As<T>(Il2CppObjectBase o) where T : Il2CppObjectBase
        {
            if (o == null) return null;
            try { return o.TryCast<T>(); } catch { return null; }
        }

        /// <summary>The raw string of a text component on go, or null.</summary>
        public static string Raw(GameObject go)
        {
            if (go == null) return null;
            var tmp = U.Get<TMP_Text>(go);
            if (tmp != null) return tmp.text;
            var txt = U.Get<Text>(go);
            if (txt != null) return txt.text;
            return null;
        }

        /// <summary>The text of a text component on go, cleaned, or "".</summary>
        public static string Text(GameObject go)
        {
            return Speech.Clean(Raw(go));
        }

        /// <summary>
        /// Visible text components under t, in hierarchy order, cleaned and with
        /// repeats removed. Inactive objects, disabled components and texts in a
        /// faded-out CanvasGroup are skipped.
        /// </summary>
        public static List<string> Texts(Transform t, bool visibleOnly = true)
        {
            var result = new List<string>();
            if (t == null) return result;
            var seen = new HashSet<string>();
            foreach (var g in U.InChildren<Graphic>(t, false))
            {
                if (g == null || !g.enabled) continue;
                string raw = Raw(g.gameObject);
                if (raw == null) continue;
                if (visibleOnly && !Visible(g.gameObject)) continue;
                string s = Speech.Clean(raw);
                if (s.Length == 0 || !seen.Add(s)) continue;
                result.Add(s);
            }
            return result;
        }

        public static string JoinedTexts(Transform t)
        {
            return Speech.Join(Texts(t).ToArray());
        }

        /// <summary>Active in the hierarchy and not inside a CanvasGroup faded to nothing.</summary>
        public static bool Visible(GameObject go)
        {
            if (go == null || !go.activeInHierarchy) return false;
            var t = go.transform;
            while (t != null)
            {
                var cg = U.Get<CanvasGroup>(t);
                if (cg != null && cg.enabled && cg.alpha <= 0.01f) return false;
                t = t.parent;
            }
            return true;
        }

        /// <summary>Screen-space rectangle of a RectTransform (origin bottom left).</summary>
        public static Rect ScreenRect(RectTransform rt)
        {
            var corners = new Vector3[4];
            var arr = new Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppStructArray<Vector3>(4);
            rt.GetWorldCorners(arr);
            for (int i = 0; i < 4; i++) corners[i] = arr[i];
            Camera cam = null;
            var canvas = U.InParent<Canvas>(rt);
            if (canvas != null)
            {
                var root = canvas.rootCanvas;
                if (root != null && root.renderMode != RenderMode.ScreenSpaceOverlay) cam = root.worldCamera;
            }
            Vector2 a = RectTransformUtility.WorldToScreenPoint(cam, corners[0]);
            Vector2 b = RectTransformUtility.WorldToScreenPoint(cam, corners[2]);
            return Rect.MinMaxRect(Math.Min(a.x, b.x), Math.Min(a.y, b.y), Math.Max(a.x, b.x), Math.Max(a.y, b.y));
        }

        public static Rect ScreenRect(GameObject go)
        {
            var rt = U.Get<RectTransform>(go);
            return rt != null ? ScreenRect(rt) : new Rect();
        }

        /// <summary>A left click through the event system, the way a mouse click arrives.</summary>
        public static bool Click(GameObject go)
        {
            if (go == null) return false;
            Log.Write("CLICK", Path(go.transform));
            var es = EventSystem.current;
            try
            {
                var data = new PointerEventData(es);
                data.button = PointerEventData.InputButton.Left;
                data.clickCount = 1;
                data.position = ScreenRect(go).center;
                ExecuteEvents.Execute<IPointerEnterHandler>(go, data, ExecuteEvents.pointerEnterHandler);
                ExecuteEvents.Execute<IPointerDownHandler>(go, data, ExecuteEvents.pointerDownHandler);
                ExecuteEvents.Execute<IPointerUpHandler>(go, data, ExecuteEvents.pointerUpHandler);
                bool handled = ExecuteEvents.Execute<IPointerClickHandler>(go, data, ExecuteEvents.pointerClickHandler);
                if (!handled)
                    handled = ExecuteEvents.Execute<ISubmitHandler>(go, new BaseEventData(es), ExecuteEvents.submitHandler);
                return handled;
            }
            catch (Exception e)
            {
                Log.Error("click " + go.name, e);
                var b = U.Get<Button>(go);
                if (b != null) { b.onClick.Invoke(); return true; }
                return false;
            }
        }

        /// <summary>Moves the pointer off a control again, so hover tooltips close.</summary>
        public static void Unhover(GameObject go)
        {
            if (go == null) return;
            try
            {
                var data = new PointerEventData(EventSystem.current);
                ExecuteEvents.Execute<IPointerExitHandler>(go, data, ExecuteEvents.pointerExitHandler);
            }
            catch (Exception e) { Log.Error("unhover", e); }
        }

        /// <summary>Hover: sends pointer enter, which opens most of the game's tooltips.</summary>
        public static void Hover(GameObject go)
        {
            if (go == null) return;
            try
            {
                var data = new PointerEventData(EventSystem.current);
                data.position = ScreenRect(go).center;
                ExecuteEvents.Execute<IPointerEnterHandler>(go, data, ExecuteEvents.pointerEnterHandler);
            }
            catch (Exception e) { Log.Error("hover", e); }
        }

        public static void Select(GameObject go)
        {
            try
            {
                var es = EventSystem.current;
                if (es != null) es.SetSelectedGameObject(go);
            }
            catch (Exception e) { Log.Error("select", e); }
        }

        public static GameObject Selected()
        {
            try
            {
                var es = EventSystem.current;
                return es != null ? es.currentSelectedGameObject : null;
            }
            catch { return null; }
        }

        /// <summary>Path with each step's sibling index ("Container#2/SliderField(Clone)#1"), so twins differ.
        /// depth limits it to the last few steps.</summary>
        public static string IdPath(Transform t, int depth = 64)
        {
            var parts = new List<string>();
            while (t != null && depth-- > 0) { parts.Add(t.name + "#" + t.GetSiblingIndex()); t = t.parent; }
            parts.Reverse();
            return string.Join("/", parts);
        }

        public static string Path(Transform t)
        {
            var parts = new List<string>();
            while (t != null) { parts.Add(t.name); t = t.parent; }
            parts.Reverse();
            return string.Join("/", parts);
        }

        /// <summary>A selectable that the player could use right now.</summary>
        public static bool Usable(Selectable s)
        {
            return s != null && s.isActiveAndEnabled && s.IsInteractable() && Visible(s.gameObject);
        }

        /// <summary>Role word spoken after a control's label.</summary>
        public static string Role(Selectable s, out string state)
        {
            state = "";
            if (s == null) return "";
            var tg = s.TryCast<Toggle>();
            if (tg != null) { state = tg.isOn ? "on" : "off"; return "toggle"; }
            var sl = s.TryCast<Slider>();
            if (sl != null)
            {
                state = sl.wholeNumbers ? ((int)sl.value).ToString() : Percent(sl);
                return "slider";
            }
            var dd = s.TryCast<TMP_Dropdown>();
            if (dd != null)
            {
                state = dd.options.Count > dd.value && dd.value >= 0 ? Speech.Clean(dd.options[dd.value].text) : "";
                return "drop-down";
            }
            var dd2 = s.TryCast<Dropdown>();
            if (dd2 != null)
            {
                state = dd2.options.Count > dd2.value && dd2.value >= 0 ? Speech.Clean(dd2.options[dd2.value].text) : "";
                return "drop-down";
            }
            var inp = s.TryCast<TMP_InputField>();
            if (inp != null) { state = inp.text; return "edit"; }
            var inp2 = s.TryCast<InputField>();
            if (inp2 != null) { state = inp2.text; return "edit"; }
            if (s.TryCast<Scrollbar>() != null) return "scroll bar";
            return "button";
        }

        private static string Percent(Slider sl)
        {
            float range = sl.maxValue - sl.minValue;
            if (range <= 0) return sl.value.ToString("0.##");
            return Mathf.RoundToInt((sl.value - sl.minValue) / range * 100f) + " percent";
        }

        /// <summary>Spoken label of a selectable: its own texts, else its name.</summary>
        public static string Label(Selectable s)
        {
            if (s == null) return "";
            string text = JoinedTexts(s.transform);
            if (text.Length > 0) return text;
            return Humanize(s.gameObject.name);
        }

        /// <summary>"btn_NewGame (1)" -> "New Game".</summary>
        public static string Humanize(string name)
        {
            if (string.IsNullOrEmpty(name)) return "";
            name = System.Text.RegularExpressions.Regex.Replace(name, @"\(\d+\)|\(Clone\)", "");
            name = System.Text.RegularExpressions.Regex.Replace(name, @"^(btn|button|Button|Btn|tgl|Toggle)[_ ]?", "");
            name = name.Replace('_', ' ');
            name = System.Text.RegularExpressions.Regex.Replace(name, "([a-z])([A-Z])", "$1 $2");
            return name.Trim();
        }
    }
}
