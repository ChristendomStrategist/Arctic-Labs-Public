using System;
using System.Runtime.InteropServices;

namespace VI_Millionaire
{
    /// <summary>
    /// Keeps MelonLoader's console window out of the player's way.
    /// </summary>
    /// <remarks>
    /// The loader opens a console beside the game. For a sighted modder that is where the log is;
    /// for the player this mod is written for it is a second window in the alt-tab list that never
    /// says anything they can use, sitting between them and the game.
    ///
    /// MelonLoader can suppress it itself — <c>hide_console</c> in <c>UserData/Loader.cfg</c>, or
    /// the matching <c>--melonloader.hideconsole</c> launch option — and that is the better
    /// mechanism, because it takes effect before the console is ever shown. It is also a file the
    /// player has to find and edit, which is exactly the kind of chore this mod exists to remove.
    /// So the setting is honoured here as well, and the install notes point at the loader's own
    /// flag for anyone who would rather set it there.
    ///
    /// Nothing is lost by hiding it. <c>MelonLoader/Latest.log</c> is written either way, and it
    /// has been the only diagnostic channel this mod has ever actually been debugged from.
    /// </remarks>
    internal static class ConsoleWindow
    {
        private const int SW_HIDE = 0;

        [DllImport("kernel32.dll")]
        private static extern IntPtr GetConsoleWindow();

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool ShowWindow(IntPtr window, int command);

        /// <summary>
        /// Hides the console if the player has asked for that.
        /// </summary>
        /// <remarks>
        /// Everything here is allowed to fail quietly. A console that will not hide is a cosmetic
        /// disappointment; an exception thrown out of <c>OnInitializeMelon</c> before Tolk has
        /// been started would take the whole mod down with it, and the player would lose speech
        /// entirely over a window.
        /// </remarks>
        public static void ApplyPreference()
        {
            if (!AccessSettings.HideConsole) return;

            try
            {
                IntPtr window = GetConsoleWindow();
                if (window == IntPtr.Zero)
                {
                    // No console attached, which is the normal state when the loader was already
                    // told to hide it. Nothing to do and nothing wrong.
                    Log.Debug("No console window to hide.");
                    return;
                }

                ShowWindow(window, SW_HIDE);
                Log.Info("Console hidden. The log is still written to MelonLoader/Latest.log.");
            }
            catch (Exception ex)
            {
                Log.Exception("ConsoleWindow.ApplyPreference", ex);
            }
        }
    }
}
