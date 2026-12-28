using System;
using Godot;
using Godot.NativeInterop;

namespace DarkestUnderworlds
{
    /// <summary>
    /// The mod's one node, a child of the scene root. It receives every frame and every
    /// input event first (it is the last child of the root, and Godot hands _input to the
    /// newest nodes first), so the mod can take keys before the game's GUI sees them.
    ///
    /// Godot normally learns about _Process/_Input overrides from code its C# source
    /// generator writes. This DLL is built without that generator, so the one piece it
    /// needs is written by hand: HasGodotClassMethod tells the base Node dispatcher that
    /// this class implements _Input and _Process.
    /// </summary>
    internal class AccessNode : Node
    {
        private static readonly StringName InputName = "_Input";
        private static readonly StringName ShortcutInputName = "_ShortcutInput";
        private static readonly StringName ProcessName = "_Process";
        private static readonly StringName ReadyName = "_Ready";

        public override void _Ready()
        {
            SetProcess(true);
            SetProcessInput(true);
            SetProcessShortcutInput(true);
        }

        /// <summary>
        /// Runs after the focused control has seen the key and before any other button's shortcut.
        /// Godot buttons do not consume Enter, so Enter on a focused button would also fire the
        /// story's Continue (whose shortcut is Enter); the mod stops that here.
        /// </summary>
        public override void _ShortcutInput(InputEvent @event)
        {
            try
            {
                if (Controller.SwallowShortcut(@event))
                    GetViewport()?.SetInputAsHandled();
            }
            catch (Exception ex) { Log.Exception("ShortcutInput", ex); }
        }

        public override void _Process(double delta)
        {
            try { Controller.Tick(this, delta); }
            catch (Exception ex) { Log.Exception("Tick", ex); }
        }

        public override void _Input(InputEvent @event)
        {
            try
            {
                if (Controller.OnInput(@event))
                    GetViewport()?.SetInputAsHandled();
            }
            catch (Exception ex) { Log.Exception("Input", ex); }
        }

        protected override bool HasGodotClassMethod(in godot_string_name method)
        {
            if (method == InputName || method == ShortcutInputName || method == ProcessName || method == ReadyName) return true;
            return base.HasGodotClassMethod(in method);
        }
    }
}
