using System;
using System.Collections.Generic;
using Godot;

namespace DarkestUnderworlds
{
    /// <summary>Scene-tree helpers: what is really on screen, and what a node says.</summary>
    internal static class NodeUtil
    {
        /// <summary>
        /// Visible in the tree and not faded out. The game hides a lot by tweening modulate.a to 0
        /// rather than setting visible = false, so both have to be checked.
        /// </summary>
        public static bool IsShown(Node node, float minAlpha = 0.05f)
        {
            if (node is not CanvasItem ci || !GodotObject.IsInstanceValid(ci)) return false;
            if (!ci.IsVisibleInTree()) return false;
            return EffectiveAlpha(ci) >= minAlpha;
        }

        public static float EffectiveAlpha(CanvasItem ci)
        {
            // Self-modulate only tints what the node draws itself; a bare Control or a container
            // draws nothing of its own (the feedback dialog's root is transparent that way, while
            // everything in it shows).
            float a = ci is Container || ci.GetType() == typeof(Control) ? 1f : ci.SelfModulate.A;
            Node n = ci;
            while (n is CanvasItem c)
            {
                a *= c.Modulate.A;
                n = n.GetParent();
            }
            return a;
        }

        public static string ScriptPath(Node node)
        {
            try
            {
                Variant v = node.GetScript();
                if (v.VariantType != Variant.Type.Object) return null;
                var s = v.AsGodotObject() as Resource;
                return s?.ResourcePath;
            }
            catch { return null; }
        }

        /// <summary>"ResponseButton" for res://UI/Widgets/ResponseButton.gd; null without a script.</summary>
        public static string ScriptName(Node node)
        {
            string p = ScriptPath(node);
            if (string.IsNullOrEmpty(p)) return null;
            int slash = p.LastIndexOf('/');
            string f = slash >= 0 ? p.Substring(slash + 1) : p;
            int dot = f.LastIndexOf('.');
            return dot > 0 ? f.Substring(0, dot) : f;
        }

        public static bool HasScript(Node node, string name) =>
            string.Equals(ScriptName(node), name, StringComparison.Ordinal);

        /// <summary>The raw (BBCode) text a control shows, or null.</summary>
        public static string RawText(Node node)
        {
            switch (node)
            {
                case RichTextLabel r: return r.Text;
                case Label l: return l.Text;
                case LineEdit e: return e.Text;
                case TextEdit t: return t.Text;
                case Button b: return b.Text;
                default: return null;
            }
        }

        /// <summary>
        /// Speakable text of a control, or "". Plain Labels wrap by hand ("Eternal\nCity", "to\nsucceed"),
        /// so their line breaks are spaces; RichTextLabel breaks separate lines of text.
        /// </summary>
        public static string Text(Node node)
        {
            string raw = RawText(node) ?? "";
            if (node is Label) raw = raw.Replace("\n", " ");
            return TextUtil.ForSpeech(raw);
        }

        public static IEnumerable<Node> Descendants(Node root)
        {
            if (root == null) yield break;
            var stack = new Stack<Node>();
            stack.Push(root);
            while (stack.Count > 0)
            {
                Node n = stack.Pop();
                yield return n;
                int count = n.GetChildCount();
                for (int i = count - 1; i >= 0; i--) stack.Push(n.GetChild(i));
            }
        }

        public static T FindDescendant<T>(Node root, Func<T, bool> match = null) where T : Node
        {
            foreach (Node n in Descendants(root))
                if (n is T t && (match == null || match(t))) return t;
            return null;
        }

        public static Node FindByName(Node root, string name)
        {
            foreach (Node n in Descendants(root))
                if (n.Name == name) return n;
            return null;
        }

        /// <summary>Walks up to the nearest ancestor (or self) with the given script.</summary>
        public static Node AncestorWithScript(Node node, string scriptName)
        {
            for (Node n = node; n != null; n = n.GetParent())
                if (HasScript(n, scriptName)) return n;
            return null;
        }

        public static bool IsAncestorOf(Node ancestor, Node node)
        {
            if (ancestor == null || node == null) return false;
            return ancestor == node || ancestor.IsAncestorOf(node);
        }

        public static Variant GetProp(GodotObject o, string name)
        {
            try { return o.Get(name); } catch { return default; }
        }

        public static string GetString(GodotObject o, string name)
        {
            Variant v = GetProp(o, name);
            return v.VariantType == Variant.Type.String || v.VariantType == Variant.Type.StringName ? v.AsString() : null;
        }

        public static int GetInt(GodotObject o, string name, int fallback = 0)
        {
            Variant v = GetProp(o, name);
            return v.VariantType == Variant.Type.Int || v.VariantType == Variant.Type.Float ? v.AsInt32() : fallback;
        }

        public static bool GetBool(GodotObject o, string name)
        {
            Variant v = GetProp(o, name);
            return v.VariantType == Variant.Type.Bool && v.AsBool();
        }

        public static Node GetNodeProp(GodotObject o, string name)
        {
            Variant v = GetProp(o, name);
            return v.VariantType == Variant.Type.Object ? v.AsGodotObject() as Node : null;
        }

        public static bool Valid(GodotObject o) => o != null && GodotObject.IsInstanceValid(o);
    }
}
