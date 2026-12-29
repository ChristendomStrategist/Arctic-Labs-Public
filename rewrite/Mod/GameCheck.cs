using System;
using System.IO;
using System.Threading;
using HearthstoneAccess.Core;

namespace HearthstoneAccess
{
    // Does this mod still match this version of Hearthstone? A game update can change methods the mod calls while its
    // hooks still match: the calls fail, popups go unread and the menus lock. Three signs, one said per session:
    // - an update that didn't finish (InstallState): Hearthstone still has the game file an earlier version of the mod
    //   prepared. Said first, since its answer (the app) also fixes the others.
    // - game-check.txt, written by the installer (Mac and Windows) after it checked every game method and field the mod
    //   uses against the game file: "missing N" on its first line, then the list.
    // - while playing, a missing game method, field or type in any error the mod logs.
    internal static class GameCheck
    {
        private static volatile bool s_mismatchSeen;
        private static bool s_said;

        // The install check, worked out in the background at start-up (reading the game file takes a moment)
        private static volatile bool s_installChecked;
        private static volatile string s_unfinishedFrom;
        private static bool s_startDue;
        private static int s_startDueAt;

        // From Entry.Start, on the main thread (the paths need Unity)
        internal static void StartInstallCheck()
        {
            try
            {
                var accessibility = Paths.Accessibility;
                var gameFile = typeof(global::GameState).Assembly.Location;
                if (string.IsNullOrEmpty(gameFile) || !File.Exists(gameFile))
                {
                    gameFile = Path.Combine(UnityEngine.Application.dataPath, "Managed", "Assembly-CSharp.dll");
                }
                ThreadPool.QueueUserWorkItem(_ =>
                {
                    string from = null;
                    try
                    {
                        from = InstallState.UnfinishedUpdate(accessibility, gameFile, Entry.Version);
                    }
                    catch (Exception e)
                    {
                        ModLog.Info("install check failed: " + e.Message);
                    }
                    finally
                    {
                        s_unfinishedFrom = from;
                        s_installChecked = true;
                    }
                });
            }
            catch (Exception e)
            {
                ModLog.Info("install check not started: " + e.Message);
                s_installChecked = true;
            }
        }

        // From ModLog.Error, on any thread: a missing game method, field or type, whether the runtime found it
        // (MissingMethodException...) or the mod's own lookups by name did (Reflect: "game names: field X.Y not
        // found").
        internal static void NoteError(string message)
        {
            if (!s_mismatchSeen && message != null && (message.Contains("MissingMethodException") || message.Contains("MissingFieldException")
                || message.Contains("TypeLoadException") || message.Contains("MissingMemberException")
                || (message.StartsWith("game names: ") && message.Contains(" not found"))))
            {
                s_mismatchSeen = true;
            }
        }

        // The startup checks found missing game names or required hooks
        internal static void NoteMissingBindings()
        {
            s_mismatchSeen = true;
        }

        // How many game names the installer found missing (0 when the file is missing or unreadable)
        internal static int MissingAtInstall()
        {
            try
            {
                var path = Path.Combine(Paths.ModFolder, "game-check.txt");
                if (!File.Exists(path))
                {
                    return 0;
                }
                var first = File.ReadAllText(path).Split(new[] { (char)10 }, 2)[0].Trim();
                return first.StartsWith("missing ") && int.TryParse(first.Substring(8).Trim(), out var n) ? n : 0;
            }
            catch (Exception)
            {
                return 0;
            }
        }

        // After the "loaded" greeting (atStart), then every frame (cheap): the start-up signs once the install check is
        // done (nearly always before the greeting; at most 10 seconds after it), then the in-play sign
        internal static string Check(bool atStart)
        {
            if (s_said)
            {
                return null;
            }
            if (atStart)
            {
                s_startDue = true;
                s_startDueAt = Environment.TickCount;
            }
            if (s_startDue)
            {
                if (!s_installChecked && unchecked(Environment.TickCount - s_startDueAt) < 10000)
                {
                    return null;
                }
                s_startDue = false;
                var from = s_installChecked ? s_unfinishedFrom : null;
                if (from != null)
                {
                    s_said = true;
                    ModLog.Important($"Hearthstone has the game file from {(from.Length > 0 ? from : "an earlier version")}, not the one prepared for {Entry.Version}: the update didn't finish putting it into the game (it waits in Accessibility/mod)");
                    return from.Length > 0
                        ? Text.Get("ACCESSIBILITY_REWRITE_UPDATE_UNFINISHED",
                            "Hearthstone Maccess didn't finish updating. Hearthstone still has the game file from version {0}, so some things won't work. Press F3 and choose Repair Hearthstone Maccess.", from)
                        : Text.Get("ACCESSIBILITY_REWRITE_UPDATE_UNFINISHED_EARLIER",
                            "Hearthstone Maccess didn't finish updating. Hearthstone still has the game file from an earlier version, so some things won't work. Press F3 and choose Repair Hearthstone Maccess.");
                }
                int missing = MissingAtInstall();
                if (missing > 0)
                {
                    s_said = true;
                    ModLog.Important($"the installer found {missing} game names the mod uses missing in this version of Hearthstone (game-check.txt)");
                    return MismatchText();
                }
                return null;
            }
            if (!s_mismatchSeen)
            {
                return null;
            }
            s_said = true;
            ModLog.Important("a game member or required hook the mod uses is missing in this version of Hearthstone");
            return MismatchText();
        }

        private static string MismatchText() => Text.Get("ACCESSIBILITY_REWRITE_GAME_MISMATCH",
            "Parts of Hearthstone Maccess don't match this version of Hearthstone yet, so some things may not work. Check for a newer version in the mod options, F3");
    }
}
