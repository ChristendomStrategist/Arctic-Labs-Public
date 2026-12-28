using System;
using System.Collections.Generic;
using System.Linq;
using TriviaTVI.UE;
using TriviaTVI.Ui;

namespace TriviaTVI.Game
{
    /// <summary>
    /// The keys the game lists in the corner of the screen ("Read Title 2", "Ask
    /// Classmate Q"). Each screen has its own list (NavRootWidget.PromptData).
    /// Select and Back are on nearly every screen and go without saying; the rest
    /// is spoken the first time a screen comes up, and again with F1.
    /// </summary>
    internal static class Prompts
    {
        internal struct Prompt { public string Text, Action, Key; }

        private static readonly HashSet<string> Said = new HashSet<string>();

        /// <summary>The prompts of a screen: its own list, or the ones drawn in it.</summary>
        public static unsafe List<Prompt> Of(UObj root)
        {
            var list = new List<Prompt>();
            if (root.IsNull) return list;
            var data = root.Obj("PromptData");
            var p = data.IsNull ? null : data.Prop("Data");
            if (p != null && p.Inner != null && !p.Inner.Struct.IsNull)
            {
                var name = Reflect.FindProp(p.Inner.Struct, "Name");
                var sprite = Reflect.FindProp(p.Inner.Struct, "SpriteData");
                var padOnly = Reflect.FindProp(p.Inner.Struct, "bGamepadOnly");
                var arr = new TArray((IntPtr)((byte*)data.P + p.Offset));
                for (int i = 0; i < arr.Num && name != null && sprite != null; i++)
                {
                    IntPtr at = arr.ElemAddr(i, p.Inner.ElementSize);
                    if (padOnly != null && Values.ReadBool(at, padOnly) && !Bindings.OnPad) continue;
                    var icon = Values.ReadObject((IntPtr)((byte*)at + sprite.Offset), sprite);
                    Add(list, Values.FText((IntPtr)((byte*)at + name.Offset)), icon.IsNull ? null : icon.Str("ActionName"), null);
                }
            }
            if (list.Count == 0)
                foreach (var d in Focus.Descendants(root, false))
                    if (d.IsA("ButtonPromptItem")) Add(list, d);
            // The answers have no list of their own: the question they belong to puts its keys on the bar.
            if (list.Count == 0 && !root.IsDefault && root.IsA("MultipleChoiceWidget"))
                foreach (var bar in Focus.InstancesOf("WBP_ButtonPromptBarView_C"))
                    if (Widgets.IsShown(bar))
                        foreach (var d in Focus.Descendants(bar, false))
                            if (d.IsA("ButtonPromptItem")) Add(list, d);
            return list;
        }

        private static void Add(List<Prompt> list, UObj item)
        {
            var t = item.Obj("ActionName");
            var icon = item.Obj("InputSpriteData");
            Add(list, t.IsNull ? null : Widgets.OwnText(t), icon.IsNull ? null : icon.Str("ActionName"), Bindings.IconKey(item));
        }

        private static void Add(List<Prompt> list, string text, string action, string key)
        {
            text = TextUtil.ForSpeech(text);
            if (string.IsNullOrEmpty(text) || list.Any(x => x.Text == text)) return;
            list.Add(new Prompt { Text = text, Action = action, Key = key ?? Bindings.Name(action) });
        }

        /// <summary>Select and Back (in the game's language: as the extras menu words them).</summary>
        private static bool Plain(Prompt p)
        {
            if (p.Action != "UIAccept" && p.Action != "UICancel" && p.Action != "GameplayAccept" && p.Action != "Accept" && p.Action != "Cancel") return false;
            if (p.Text == "Select" || p.Text == "Back") return true;
            foreach (var m in Of(Objects.DefaultOf(Objects.FindClass("WBP_MainMenuExtrasListVertical_C"))))
                if (m.Text == p.Text) return true;
            return false;
        }

        /// <summary>"Press 2 for Read Title, Q for Ask Classmate", or null.</summary>
        /// <param name="except">An action whose key is said elsewhere.</param>
        public static string Extra(UObj root, string except = null)
        {
            var parts = new List<string>();
            foreach (var p in Of(root))
            {
                if (string.IsNullOrEmpty(p.Key) || Plain(p) || except != null && p.Action == except) continue;
                // On the end screen Enter is for the button it is on; the credits behind it can wait.
                if (p.Action == "UIAccept" && root.ClassName == "WBP_FinishedScreenWidget_C") continue;
                // The movement prompt of the map and the number line is said in their own words.
                if (p.Action != null && p.Action.IndexOf("Axis", StringComparison.OrdinalIgnoreCase) >= 0) continue;
                parts.Add(p.Key + " for " + p.Text);
            }
            return parts.Count == 0 ? null : "Press " + string.Join(", ", parts);
        }

        /// <summary>The same, once for each kind of screen in a run of the game.</summary>
        public static string FirstTime(UObj root, string except = null)
        {
            string s = Extra(root, except);
            return s != null && First(root.ClassName + "|" + s) ? s : null;
        }

        public static bool First(string what) => Said.Add(what);
    }
}
