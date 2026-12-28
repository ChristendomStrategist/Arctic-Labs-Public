using System;
using System.Collections.Generic;
using System.Text;
using TriviaTVI.UE;

namespace TriviaTVI.Ui
{
    /// <summary>
    /// Walks UMG widget trees through reflection:
    ///   UUserWidget.WidgetTree -> UWidgetTree.RootWidget
    ///   UPanelWidget.Slots[]   -> UPanelSlot.Content
    ///   UWidgetSwitcher shows only ActiveWidgetIndex.
    /// </summary>
    internal static class Widgets
    {
        private static UObj _userWidgetClass, _panelClass, _switcherClass;
        private static List<UObj> _userWidgets = new List<UObj>();
        private static DateTime _userWidgetsAt = DateTime.MinValue;

        public static UObj UserWidgetClass => _userWidgetClass.IsNull ? (_userWidgetClass = Objects.FindClass("UserWidget")) : _userWidgetClass;
        public static UObj PanelClass => _panelClass.IsNull ? (_panelClass = Objects.FindClass("PanelWidget")) : _panelClass;
        public static UObj SwitcherClass => _switcherClass.IsNull ? (_switcherClass = Objects.FindClass("WidgetSwitcher")) : _switcherClass;

        /// <summary>All live user widget instances (cached; the full object scan is the expensive part).</summary>
        private static int _scans;

        public static List<UObj> AllUserWidgets(int maxAgeMs = 500)
        {
            if ((DateTime.Now - _userWidgetsAt).TotalMilliseconds > maxAgeMs)
            {
                var sw = System.Diagnostics.Stopwatch.StartNew();
                _userWidgets = Objects.InstancesOf(UserWidgetClass);
                _userWidgetsAt = DateTime.Now;
                if (++_scans % 200 == 1) Log.Debug($"user widget scan: {_userWidgets.Count} widgets, {sw.Elapsed.TotalMilliseconds:0.0} ms");
            }
            else
            {
                _userWidgets.RemoveAll(w => !w.IsLive);
            }
            return _userWidgets;
        }

        public static void Invalidate() => _userWidgetsAt = DateTime.MinValue;

        /// <summary>User widgets added to the viewport (top level), in object order.</summary>
        public static List<UObj> InViewport()
        {
            var list = new List<UObj>();
            foreach (var w in AllUserWidgets())
            {
                try
                {
                    if (w.IsLive && (bool)w.Call("IsInViewport")) list.Add(w);
                }
                catch (Exception ex) { Log.WarnOnce("inviewport", "IsInViewport failed: " + ex.Message); }
            }
            return list;
        }

        /// <summary>Visibility is not Collapsed/Hidden and the widget is not fully transparent.</summary>
        public static bool IsShown(UObj w) => IsShown(w, false);

        /// <param name="ignoreOpacity">A fully transparent button laid over artwork still takes clicks.</param>
        public static bool IsShown(UObj w, bool ignoreOpacity)
        {
            var vis = w.Prop("Visibility");
            if (vis != null)
            {
                long v;
                unsafe { v = Values.ReadInteger((IntPtr)((byte*)w.P + vis.Offset), vis); }
                if (v == 1 || v == 2) return false; // Collapsed, Hidden
            }
            if (!ignoreOpacity && w.Float("RenderOpacity", 1f) < 0.02f) return false;
            // Shrunk to nothing: the tutorial card closes by scaling itself to zero.
            var rt = w.Prop("RenderTransform");
            if (rt != null)
                unsafe
                {
                    float* scale = (float*)((byte*)w.P + rt.Offset + 8);   // FWidgetTransform.Scale
                    if (Math.Abs(scale[0]) < 0.01f || Math.Abs(scale[1]) < 0.01f) return false;
                }
            return true;
        }

        public static bool IsEnabled(UObj w) => w.Bool("bIsEnabled", true);

        public static UObj Root(UObj userWidget)
        {
            var tree = userWidget.Obj("WidgetTree");
            return tree.IsNull ? UObj.Null : tree.Obj("RootWidget");
        }

        /// <summary>Direct children of a widget (switchers: only the active one unless 'all').</summary>
        public static List<UObj> Children(UObj w, bool all = false)
        {
            var list = new List<UObj>();
            if (w.IsNull) return list;
            if (w.IsA(UserWidgetClass))
            {
                var r = Root(w);
                if (!r.IsNull) list.Add(r);
                return list;
            }
            if (!w.IsA(PanelClass)) return list;
            var slots = w.ObjArray("Slots");
            int active = -1;
            if (!all && w.IsA(SwitcherClass)) active = w.Int("ActiveWidgetIndex", 0);
            for (int i = 0; i < slots.Count; i++)
            {
                if (active >= 0 && i != active) continue;
                var c = slots[i].IsNull ? UObj.Null : slots[i].Obj("Content");
                if (!c.IsNull) list.Add(c);
            }
            return list;
        }

        /// <summary>The text a widget shows itself (not its children's).</summary>
        public static string OwnText(UObj w)
        {
            if (w.IsA("TextBlock")) return TextOf(w);
            if (w.IsA("RichTextBlock")) return w.Str("Text");
            if (w.IsA("EditableTextBox") || w.IsA("EditableText") || w.IsA("MultiLineEditableTextBox"))
            {
                string t = w.Str("Text");
                return string.IsNullOrEmpty(t) ? w.Str("HintText") : t;
            }
            return null;
        }

        /// <summary>
        /// What a TextBlock shows. A text bound to a function in the designer
        /// keeps its designer text in Text (the end of game points screen says
        /// "2nd Grade Set, Atterrissage parfait, 230.000" there while it shows
        /// "Kindergarten Set, Eli's Experiment, 2,550"): for those GetText asks
        /// the binding.
        /// </summary>
        public static unsafe string TextOf(UObj t)
        {
            // FScriptDelegate: FWeakObjectPtr { int32 index, int32 serial }, FName function.
            IntPtr d = t.Addr("TextDelegate");
            if (d != IntPtr.Zero && ((int*)d)[1] != 0 && ((int*)d)[2] != 0)
            {
                try { if (t.Call("GetText") is string s) return s; }
                catch (Exception ex) { Log.WarnOnce("gettext", "TextBlock.GetText failed: " + ex.Message); }
            }
            return t.Str("Text");
        }

        /// <summary>Indented tree for the dev 'dump ui' command.</summary>
        public static string DumpTree(UObj root, bool includeHidden)
        {
            var sb = new StringBuilder();
            Dump(sb, root, 0, includeHidden, new HashSet<IntPtr>());
            return sb.ToString();
        }

        private static void Dump(StringBuilder sb, UObj w, int depth, bool includeHidden, HashSet<IntPtr> seen)
        {
            if (w.IsNull || depth > 60 || !seen.Add(w.P)) return;
            bool shown = IsShown(w);
            if (!shown && !includeHidden) return;
            sb.Append(' ', depth * 2).Append(w.ClassName).Append(' ').Append(w.Name);
            if (!shown) sb.Append(" (hidden)");
            if (!IsEnabled(w)) sb.Append(" (disabled)");
            string t = OwnText(w);
            if (!string.IsNullOrEmpty(t)) sb.Append(" \"").Append(t.Replace("\r", "").Replace("\n", "\\n")).Append('"');
            if (w.IsA("CheckBox")) sb.Append(" checked=").Append(w.Str("CheckedState"));
            if (w.IsA("Slider")) sb.Append(" value=").Append(w.Str("Value"));
            if (w.IsA("ProgressBar")) sb.Append(" percent=").Append(w.Str("Percent"));
            if (w.IsA("ComboBoxString")) sb.Append(" selected=\"").Append(w.Str("SelectedOption")).Append('"');
            if (w.IsA("SpinBox")) sb.Append(" value=").Append(w.Str("Value"));
            if (w.IsA(SwitcherClass)) sb.Append(" active=").Append(w.Int("ActiveWidgetIndex"));
            if (w.IsA("Button") || w.IsA("CheckBox"))
            {
                var ev = w.Prop("OnClicked") ?? w.Prop("OnCheckStateChanged");
                if (ev != null) unsafe { sb.Append(" bound=").Append(new TArray((IntPtr)((byte*)w.P + ev.Offset)).Num); }
            }
            sb.AppendLine();
            foreach (var c in Children(w, includeHidden)) Dump(sb, c, depth + 1, includeHidden, seen);
        }
    }
}
