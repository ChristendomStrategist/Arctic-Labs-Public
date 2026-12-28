using System;
using UnityEngine;
using UnityEngine.UI;

namespace DarkestSkies
{
    internal enum Role { Text, Heading, Button, Toggle, Slider, Choice, Edit, Dropdown, Link, Spin }

    /// <summary>One line of a screen: a piece of text or a control the player can use.</summary>
    internal class Item
    {
        public string Label = "";
        public Role Role = Role.Text;
        /// <summary>Extra text read after the label and state (a control's caption or explanation).</summary>
        public string Description = "";
        /// <summary>Live value (a slider's position, a choice's current option).</summary>
        public Func<string> State;
        /// <summary>The object a click goes to.</summary>
        public GameObject Go;
        /// <summary>The transform the item was found at, for grouping texts with their control.</summary>
        public Transform Root;
        public Action OnActivate;
        public Action OnSecondary;
        /// <summary>Left (-1) or Right (+1) on a slider or choice.</summary>
        public Action<int> OnAdjust;
        /// <summary>Space: longer detail (tooltips, requirements).</summary>
        public Func<string> Detail;
        public bool Disabled;
        /// <summary>Section heading this item belongs to (spoken when the cursor crosses into it).</summary>
        public string Group = "";
        /// <summary>Stable identity for keeping the cursor across rebuilds.</summary>
        public string Id = "";
        /// <summary>Text of an earlier page of a story, kept to read again: not part of what the screen says when it opens.</summary>
        public bool Past;

        /// <summary>The object behind the item: tells lines with the same words apart.</summary>
        public IntPtr Object { get { try { return Go != null ? Go.Pointer : Root != null ? Root.Pointer : IntPtr.Zero; } catch { return IntPtr.Zero; } } }

        public bool IsControl { get { return Role != Role.Text && Role != Role.Heading; } }

        public string RoleWord()
        {
            switch (Role)
            {
                case Role.Button: return "button";
                case Role.Toggle: return "check box";
                case Role.Slider: return "slider";
                case Role.Choice: return "choice";
                case Role.Edit: return "edit";
                case Role.Dropdown: return "drop-down";
                case Role.Link: return "link";
                case Role.Spin: return "spin button";
                case Role.Heading: return "heading";
                default: return "";
            }
        }

        public string StateText()
        {
            if (State == null) return "";
            try { return State() ?? ""; } catch (Exception e) { Log.Error("state " + Label, e); return ""; }
        }

        /// <summary>What the cursor says on landing: label, value, role, unavailable, description.</summary>
        public string Speak()
        {
            string state = StateText();
            string role = RoleWord();
            if (Role == Role.Text) return Label;
            string s = Speech.Join(Label, state, role, Disabled ? "unavailable" : "");
            if (!string.IsNullOrEmpty(Description)) s = Speech.EndSentence(s) + " " + Description;
            return s;
        }

        public void Activate()
        {
            if (OnActivate != null) { OnActivate(); return; }
            if (Go != null) Ui.Click(Go);
        }
    }
}
