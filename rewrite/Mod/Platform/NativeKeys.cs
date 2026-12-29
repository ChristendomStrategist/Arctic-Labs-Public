using System;
using System.Runtime.InteropServices;
using UnityEngine;

namespace HearthstoneAccess
{
    // Some key combinations never reach the game window on a Mac (macOS uses Control+Tab to move between controls, so
    // Unity doesn't see it as a key press). This reads the keyboard's state straight from macOS once a frame so the
    // Windows keys work too. Only while Hearthstone is the active app.
    internal static class NativeKeys
    {
        private const string CoreGraphics = "/System/Library/Frameworks/CoreGraphics.framework/CoreGraphics";

        [DllImport(CoreGraphics)]
        private static extern bool CGEventSourceKeyState(int stateId, ushort key);

        private const ushort Tab = 0x30, LeftControl = 0x3B, RightControl = 0x3E,
            LeftOption = 0x3A, RightOption = 0x3D, LeftShift = 0x38, RightShift = 0x3C,
            LeftCommand = 0x37, RightCommand = 0x36;

        private static bool Held(ushort left, ushort right) => CGEventSourceKeyState(0, left) || CGEventSourceKeyState(0, right);

        private static bool s_failed, s_tabWasDown, s_controlTab, s_logged;
        private static int s_frame = -1;

        // Called once a frame
        internal static void Frame()
        {
            if (s_failed || Time.frameCount == s_frame || Application.platform != RuntimePlatform.OSXPlayer)
            {
                return;
            }
            s_frame = Time.frameCount;
            s_controlTab = false;
            try
            {
                // Track the edge even when the chord belongs to VoiceOver.
                // Releasing Option first must never synthesize Control+Tab.
                bool tab = CGEventSourceKeyState(0, Tab);
                bool pressed = tab && !s_tabWasDown;
                s_tabWasDown = tab;
                if (pressed && !ModOptionsPopup.MacKeys && !Input.GetKeyDown(KeyCode.Tab) && Application.isFocused
                    && !Platform.UnityKeys.SystemModifier
                    && !Input.GetKey(KeyCode.LeftShift) && !Input.GetKey(KeyCode.RightShift)
                    && !Input.GetKey(KeyCode.LeftCommand) && !Input.GetKey(KeyCode.RightCommand)
                    && Held(LeftControl, RightControl) && !Held(LeftOption, RightOption)
                    && !Held(LeftShift, RightShift) && !Held(LeftCommand, RightCommand))
                {
                    s_controlTab = true;
                    if (!s_logged)
                    {
                        s_logged = true;
                        ModLog.Info("native keys: Control+Tab read from macOS (the game didn't get it)");
                    }
                }
            }
            catch (Exception e)
            {
                s_failed = true;
                ModLog.Info("native keys: can't read the keyboard from macOS: " + e.Message);
            }
        }

        // Control+Tab pressed this frame without the game seeing it
        internal static bool ControlTabPressed => s_controlTab;
    }
}
