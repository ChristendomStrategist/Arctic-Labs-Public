using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using TriviaTVI.UE;

namespace TriviaTVI.Game
{
    /// <summary>
    /// The keys and controller buttons of the game's input actions ("Zoom" is Z, or
    /// X on an Xbox controller), read from the preset picked on the Controls page, so
    /// they follow the player's own rebinding. The game shows the keys of whichever
    /// device was used last; the mod names the same ones.
    /// </summary>
    internal static class Bindings
    {
        private static Dictionary<string, string> _keys, _pad;
        private static readonly Regex Mapping = new Regex(@"ActionName=([^,}]+).*?KeyName=([^,}]+)");

        public static void Reset() { _keys = null; _pad = null; }

        private static DateTime _loadedAt;

        /// <summary>The player can pick another preset at any time: read anew when last read a while ago.</summary>
        private static void Fresh()
        {
            if (_keys == null || (DateTime.Now - _loadedAt).TotalSeconds > 5) Load();
        }

        // EInputDeviceType
        private const int Keyboard = 0, Ps4 = 2, Ps5 = 3, SwitchFirst = 4, SwitchLast = 7;

        public static int Device
        {
            get
            {
                var d = Objects.Instance("InputDeviceDetection");
                return d.IsNull ? Keyboard : d.Int("CurrentDeviceType");
            }
        }

        /// <summary>The player's last input came from a controller.</summary>
        public static bool OnPad => Device != Keyboard;

        /// <summary>"Z" for "Zoom"; null when the action has no keyboard key.</summary>
        public static string KeyFor(string action)
        {
            Fresh();
            return _keys.TryGetValue(action, out var k) ? k : null;
        }

        /// <summary>The key or button of an action on the device in use: "Enter", or "A".</summary>
        public static string Name(string action)
        {
            if (string.IsNullOrEmpty(action)) return null;
            int device = Device;
            Fresh();
            if (device != Keyboard && _pad.TryGetValue(action, out var b)) return ButtonName(b, device);
            return _keys.TryGetValue(action, out var k) ? k : null;
        }

        /// <summary>The key or button drawn on one of the game's input icons.</summary>
        public static string IconKey(UObj icon)
        {
            var data = icon.Obj("InputSpriteData");
            string byAction = data.IsNull ? null : Name(data.Str("ActionName"));
            if (OnPad && byAction != null) return byAction;
            var t = icon.Obj("KeyText");
            // Arrows, Enter, Escape and Space are pictures: the text under them is an old one.
            string shown = t.IsNull || !Ui.Widgets.IsShown(t) ? null : TextUtil.ForSpeech(Ui.Widgets.OwnText(t));
            return string.IsNullOrEmpty(shown) ? byAction : shown;
        }

        /// <summary>
        /// The key of a row on the Controls page. Letters and digits are texts there, but
        /// arrows, Enter, Escape, Space and every controller button are pictures. The
        /// row keeps its FKey in a field the game does not reflect.
        /// </summary>
        public static unsafe string KeyOfRow(UObj row)
        {
            string key = Names.Read((IntPtr)((byte*)row.P + 0x328));
            if (Regex.IsMatch(key, @"^[A-Za-z_][A-Za-z0-9_]{0,40}$") && key != "None")
                return key.StartsWith("Gamepad_", StringComparison.OrdinalIgnoreCase)
                    ? ButtonName(key, OnPad ? Device : 1) : Friendly(key);
            string shown = Boards.TextIn(row, "KeyText");
            return string.IsNullOrEmpty(shown) ? null : shown;
        }

        /// <summary>The key that accepts ("Enter", "A").</summary>
        public static string Accept => Name("UIAccept") ?? "Enter";

        /// <summary>What moves the pin, or the handle of the number line: the arrows, the keys the player gave instead, or the left stick.</summary>
        public static string Movers(bool sideways)
        {
            if (OnPad) return "The left stick";
            string l = Name("GameplayLeft") ?? "Left", r = Name("GameplayRight") ?? "Right", u = Name("GameplayUp") ?? "Up", d = Name("GameplayDown") ?? "Down";
            if (sideways) return l == "Left" && r == "Right" ? "Left and Right arrows" : $"{l} and {r}";
            return l == "Left" && r == "Right" && u == "Up" && d == "Down" ? "Arrows" : $"{u}, {d}, {l} and {r}";
        }

        private static string ButtonName(string key, int device)
        {
            bool ps = device == Ps4 || device == Ps5, nin = device >= SwitchFirst && device <= SwitchLast;
            switch (key)
            {
                case "Gamepad_FaceButton_Bottom": return ps ? "Cross" : nin ? "B" : "A";
                case "Gamepad_FaceButton_Right": return ps ? "Circle" : nin ? "A" : "B";
                case "Gamepad_FaceButton_Left": return ps ? "Square" : nin ? "Y" : "X";
                case "Gamepad_FaceButton_Top": return ps ? "Triangle" : nin ? "X" : "Y";
                case "Gamepad_LeftShoulder": return ps ? "L1" : nin ? "L" : "left bumper";
                case "Gamepad_RightShoulder": return ps ? "R1" : nin ? "R" : "right bumper";
                case "Gamepad_LeftTrigger": return ps ? "L2" : nin ? "ZL" : "left trigger";
                case "Gamepad_RightTrigger": return ps ? "R2" : nin ? "ZR" : "right trigger";
                case "Gamepad_LeftThumbstick": return "left stick click";
                case "Gamepad_RightThumbstick": return "right stick click";
                case "Gamepad_Special_Right": return ps ? "Options" : nin ? "Plus" : "Menu button";
                case "Gamepad_Special_Left": return ps ? "Touchpad" : nin ? "Minus" : "View button";
                case "Gamepad_DPad_Up": return "directional pad up";
                case "Gamepad_DPad_Down": return "directional pad down";
                case "Gamepad_DPad_Left": return "directional pad left";
                case "Gamepad_DPad_Right": return "directional pad right";
            }
            return TextUtil.Humanize(key.Replace("Gamepad_", ""));
        }

        private static unsafe void Load()
        {
            _keys = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            _pad = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            _loadedAt = DateTime.Now;
            try { LoadPresets(); } catch (Exception ex) { Log.Exception("Bindings.Presets", ex); }
            try
            {
                // Actions the preset leaves out, and the time before the settings are loaded.
                var settings = Objects.DefaultOf(Objects.FindClass("InputSettings"));
                var p = settings.IsNull ? null : settings.Prop("ActionMappings");
                if (p == null) return;
                var arr = new TArray((IntPtr)((byte*)settings.P + p.Offset));
                for (int i = 0; i < arr.Num; i++)
                {
                    var m = Mapping.Match(Values.StructText(arr.ElemAddr(i, p.Inner.ElementSize), p.Inner.Struct, 0));
                    if (m.Success) Put(m.Groups[1].Value.Trim(), m.Groups[2].Value.Trim());
                }
            }
            catch (Exception ex) { Log.Exception("Bindings", ex); }
            string all = Describe();
            if (all == _logged) return;
            _logged = all;
            Log.Info("keys: " + all);
        }

        private static string _logged;

        /// <summary>
        /// The presets of the Controls page (GameSettings.InputPresets): the one picked for
        /// the keyboard and the one picked for the first controller. The engine's own
        /// InputSettings keep what the game shipped with, not what is in force.
        /// </summary>
        private static unsafe void LoadPresets()
        {
            var settings = LiveSettings();
            var p = settings.IsNull ? null : settings.Prop("InputPresets");
            if (p == null || p.Inner == null || p.Inner.Struct.IsNull) return;
            var presets = new TArray((IntPtr)((byte*)settings.P + p.Offset));
            var actions = Reflect.FindProp(p.Inner.Struct, "ActionMappings");
            if (actions == null || actions.Inner == null || presets.Num == 0) return;
            var name = Reflect.FindProp(actions.Inner.Struct, "ActionName");
            var keys = Reflect.FindProp(actions.Inner.Struct, "ActionMappings");
            if (name == null || keys == null || keys.Inner == null) return;

            int keyboard = settings.Int("KeyboardPresetID"), pad = 0;
            var pads = settings.Prop("ControllerToPresetID");
            if (pads != null)
            {
                var ids = new TArray((IntPtr)((byte*)settings.P + pads.Offset));
                if (ids.Num > 0) pad = *(int*)ids.ElemAddr(0, 4);
            }
            foreach (var (index, forPad) in new[] { (keyboard, false), (pad, true) })
            {
                var preset = presets.ElemAddr(index >= 0 && index < presets.Num ? index : 0, p.Inner.ElementSize);
                var list = new TArray((IntPtr)((byte*)preset + actions.Offset));
                for (int i = 0; i < list.Num; i++)
                {
                    var a = list.ElemAddr(i, actions.Inner.ElementSize);
                    string action = Names.Read((IntPtr)((byte*)a + name.Offset));
                    var bound = new TArray((IntPtr)((byte*)a + keys.Offset));
                    for (int k = 0; k < bound.Num; k++)
                    {
                        // FKey starts with its name.
                        string key = Names.Read(bound.ElemAddr(k, keys.Inner.ElementSize));
                        if (IsPad(key) == forPad) Put(action, key);
                    }
                }
            }
        }

        private static UObj LiveSettings()
        {
            var game = Objects.Instance("AdvancedGameInstance");
            if (game.IsNull) return UObj.Null;
            try { return game.Call("GetSettings") is UObj s ? s : UObj.Null; } catch { return UObj.Null; }
        }

        private static bool IsPad(string key) => key.StartsWith("Gamepad_", StringComparison.OrdinalIgnoreCase);

        /// <summary>The first key found for an action counts.</summary>
        private static void Put(string action, string key)
        {
            if (IsPad(key)) { if (!_pad.ContainsKey(action)) _pad[action] = key; }
            else if (IsKeyboard(key) && !_keys.ContainsKey(action)) _keys[action] = Friendly(key);
        }

        /// <summary>Everything in force, for the log.</summary>
        private static string Describe()
        {
            var parts = new List<string>();
            foreach (var a in _keys) parts.Add($"{a.Key}={a.Value}");
            parts.Add("pad:");
            foreach (var a in _pad) parts.Add($"{a.Key}={a.Value}");
            return string.Join(", ", parts);
        }

        private static bool IsKeyboard(string key)
        {
            foreach (var p in new[] { "Gamepad", "Mouse", "LeftMouse", "RightMouse", "Steam", "Vive", "Oculus", "MotionController", "Mixed", "Valve", "Touch", "Android", "Gesture", "PS4", "XboxOne", "Switch" })
                if (key.StartsWith(p, StringComparison.OrdinalIgnoreCase)) return false;
            return key != "None";
        }

        private static readonly string[] Digits = { "Zero", "One", "Two", "Three", "Four", "Five", "Six", "Seven", "Eight", "Nine" };

        private static string Friendly(string key)
        {
            switch (key)
            {
                case "SpaceBar": return "Space";
                case "BackSpace": return "Backspace";
                case "Add": return "Plus";
                case "Subtract": return "Minus";
            }
            int d = Array.IndexOf(Digits, key);
            return d >= 0 ? d.ToString() : TextUtil.Humanize(key);
        }
    }
}
