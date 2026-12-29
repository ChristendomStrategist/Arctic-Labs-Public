using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HearthstoneAccess.Core;

namespace HearthstoneAccess
{
    // Install-time hooks (Patcher/Hooks.cs, Mod/hooks.txt): the patcher adds calls to
    // HearthstoneAccessBootstrap.CallPrefix/CallPostfix in the listed game methods. Here the mod plugs its handlers
    // into the bootstrap and dispatches by hook ID. Detailed traces are opt-in.
    internal static class Hooks
    {
        // Prefix: return true to skip the game's original method
        private static readonly Dictionary<string, Func<object, object[], bool>> s_prefixes = new Dictionary<string, Func<object, object[], bool>>();
        private static readonly Dictionary<string, Action<object, object[], object>> s_postfixes = new Dictionary<string, Action<object, object[], object>>();
        private static readonly Dictionary<string, int> s_prefixRuns = new Dictionary<string, int>();
        private static readonly Dictionary<string, int> s_postfixRuns = new Dictionary<string, int>();
        private static readonly object s_lock = new object();
        private static HashSet<string> s_installedIds;
        private static volatile bool s_connected;

        // When the game last showed an error message on screen (spoken by the gameplay-error hook)
        internal static float LastGameErrorAt = -100f;

        internal static bool GameErrorJustSpoken => UnityEngine.Time.realtimeSinceStartup - LastGameErrorAt < 1f;

        // The mod's own handlers for the hooks in hooks.txt
        internal static void RegisterAll(Core.ISpeech speech)
        {
            Postfix("scene-next-mode", (instance, args, result) => ModLog.Info("game: next scene requested: " + args[0]));
            // The red error text the game shows in the middle of the screen ("Not enough mana", "Play rejected"...)
            Postfix("gameplay-error", (instance, args, result) =>
            {
                if (MatchHooks.Active)
                {
                    var text = args[0] as string;
                    // The game says "Too late! Your turn is over." for every
                    // move the server refuses; with time left on the turn clock, say what really happened
                    if (DetailHooks.RejectedWhileTurnGoing && text == GameStrings.Get("GAMEPLAY_ERROR_PLAY_REJECTED"))
                    {
                        text = Text.Get("ACCESSIBILITY_REWRITE_GAMEPLAY_NOT_ACCEPTED", "The game didn't accept that. Try again.");
                    }
                    DetailHooks.RejectedWhileTurnGoing = false;
                    Ui.Output(MatchPlay.Get(), text);
                    LastGameErrorAt = UnityEngine.Time.realtimeSinceStartup;
                    return;
                }
                var message = Game.GameBinding.CleanText(args[0] as string);
                if (!string.IsNullOrEmpty(message))
                {
                    LastGameErrorAt = UnityEngine.Time.realtimeSinceStartup;
                    speech.Say(message, true);
                }
            });
        }

        internal static bool IsInstalled(string id) => s_connected && s_installedIds.Contains(id);

        internal static void Prefix(string id, Func<object, object[], bool> handler)
        {
            lock (s_lock)
            {
                s_prefixes[id] = handler;
            }
        }

        // The bootstrap's PrefixResult (bootstrap version 3): what a skipped non-void method returns
        private static FieldInfo s_prefixResult;

        // For a prefix handler: skip the game's method and have it return this value (of the method's return type).
        // Returns true, so a handler can end with "return Hooks.SkipWith(value);". Without the field (an older
        // bootstrap) the method still returns its type's default.
        internal static bool SkipWith(object value)
        {
            s_prefixResult?.SetValue(null, value);
            return true;
        }

        internal static bool CanSupplyResults => s_connected && s_prefixResult != null;

        internal static void Postfix(string id, Action<object, object[], object> handler)
        {
            lock (s_lock)
            {
                s_postfixes[id] = handler;
            }
        }

        // Runs something for a hook or a frame: what goes wrong is logged and never reaches the game, and so is work
        // that held a frame up noticeably
        internal static void Guard(string what, Action action)
        {
            bool timing = ModLog.DiagnosticsEnabled;
            long start = timing ? System.Diagnostics.Stopwatch.GetTimestamp() : 0;
            int collections = timing ? GC.CollectionCount(0) : 0;
            try
            {
                action();
            }
            catch (Exception e)
            {
                ModLog.Error($"{what} failed: {e}");
            }
            if (!timing) return;
            long ms = (System.Diagnostics.Stopwatch.GetTimestamp() - start) * 1000 / System.Diagnostics.Stopwatch.Frequency;
            if (ms >= 50)
            {
                // A garbage collection (the game's memory cleaned up) holds everything up for a moment, wherever it lands
                string why = GC.CollectionCount(0) != collections ? " (a garbage collection ran meanwhile)" : "";
                ModLog.Info($"[timing] the mod's {what} took {ms} ms{why}");
            }
        }

        // Runs after a game method, or before it (which runs all the same)
        internal static void After(string id, Action<object, object[], object> handler) => Postfix(id, (i, a, r) => Guard(id, () => handler(i, a, r)));

        internal static void Before(string id, Action<object, object[]> handler) => Prefix(id, (i, a) =>
        {
            Guard(id, () => handler(i, a));
            return false;
        });

        // The hooks of a list that the game file doesn't have
        internal static bool AllInstalled(string[] ids, out string missing)
        {
            missing = string.Join(", ", ids.Where(id => !IsInstalled(id)).ToArray());
            return missing.Length == 0;
        }

        internal static void Connect()
        {
            try
            {
                var boot = typeof(GameState).Assembly.GetType("HearthstoneAccessBootstrap");
                if (boot == null)
                {
                    ModLog.Error("hooks: the game file has no bootstrap");
                    return;
                }
                var list = boot.GetField("Hooks", BindingFlags.Public | BindingFlags.Static)?.GetRawConstantValue() as string;
                var installed = string.IsNullOrEmpty(list) ? new string[0] : list.Split(',');
                s_installedIds = new HashSet<string>(installed, StringComparer.Ordinal);
                var prefixField = boot.GetField("Prefix", BindingFlags.Public | BindingFlags.Static);
                var postfixField = boot.GetField("Postfix", BindingFlags.Public | BindingFlags.Static);
                if (prefixField == null || postfixField == null)
                {
                    ModLog.Error("hooks: the game file needs a newer bootstrap");
                    return;
                }
                s_prefixResult = boot.GetField("PrefixResult", BindingFlags.Public | BindingFlags.Static);
                var prefixMethod = typeof(Hooks).GetMethod(nameof(OnPrefix), BindingFlags.NonPublic | BindingFlags.Static);
                var postfixMethod = typeof(Hooks).GetMethod(nameof(OnPostfix), BindingFlags.NonPublic | BindingFlags.Static);
                prefixField.SetValue(null, Delegate.CreateDelegate(prefixField.FieldType, prefixMethod));
                postfixField.SetValue(null, Delegate.CreateDelegate(postfixField.FieldType, postfixMethod));
                s_connected = true;
                ModLog.Important($"hooks connected: {installed.Length} installed");
                if (ModLog.DiagnosticsEnabled) ModLog.Info("installed hooks: " + string.Join(", ", installed));
            }
            catch (Exception e)
            {
                ModLog.Error("hooks: couldn't connect: " + e.Message);
            }
        }

        private static T GetHandler<T>(Dictionary<string, T> handlers, string id, Dictionary<string, int> runs)
        {
            int n = 0;
            T handler;
            lock (s_lock)
            {
                handlers.TryGetValue(id, out handler);
                if (ModLog.DiagnosticsEnabled)
                {
                    runs.TryGetValue(id, out n);
                    if (n < 3) runs[id] = ++n;
                    else n = 0;
                }
            }
            if (n != 0)
            {
                string suffix = runs == s_prefixRuns ? ":prefix" : "";
                ModLog.Info($"hook {id}{suffix} ran (run {n})");
            }
            return handler;
        }

        private static bool OnPrefix(string id, object instance, object[] args)
        {
            if (!s_connected)
            {
                return false;
            }
            var handler = GetHandler(s_prefixes, id, s_prefixRuns);
            if (handler == null)
            {
                return false;
            }
            // A supplied result only ever reaches the method that's being skipped right now
            s_prefixResult?.SetValue(null, null);
            try
            {
                bool skip = handler(instance, args);
                if (!skip)
                {
                    s_prefixResult?.SetValue(null, null);
                }
                return skip;
            }
            catch (Exception e)
            {
                s_prefixResult?.SetValue(null, null);
                ModLog.Error($"hook {id} prefix failed: {e}");
                return false;
            }
        }

        private static void OnPostfix(string id, object instance, object[] args, object result)
        {
            if (!s_connected)
            {
                return;
            }
            var handler = GetHandler(s_postfixes, id, s_postfixRuns);
            if (handler == null)
            {
                return;
            }
            try
            {
                handler(instance, args, result);
            }
            catch (Exception e)
            {
                ModLog.Error($"hook {id} postfix failed: {e}");
            }
        }
    }
}
