using System;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using System.Reflection;
using Call911.GUI;
using Call911.GameLogic;
using Call911.General;
using Call911.Managers;
using Call911.Police;
using Call911.Report;
using HarmonyLib;
using UnityEngine;

namespace AccessibleOperator
{
    /// <summary>Harmony hooks that turn game events into speech.</summary>
    internal static class GameHooks
    {
        private static Harmony harmony;
        private static int ok, failed;

        public static void Apply(Harmony h)
        {
            harmony = h;
            Post(() => default(NewCallInd).newCall(null), "IncomingCall");
            Pre(() => default(GameManager).newCallFailed(null), "CallMissed");
            Pre(() => default(TalkDetailsPanel).printQuote(null, false, null, false), "Quote");
            Post(() => default(TalkDetailsPanel).getNext(), "AfterNext");
            Post(() => default(TalkDetailsPanel).actionHangup(), "Hangup");
            Post(() => default(TalkDetailsPanel).actionSetLocation(), "LocationFound");
            Post(() => default(GameManager).addReport(null), "NewReport");
            Pre(() => default(GameManager).CollectReport(null, null), "Resolved");
            Pre(() => default(GameManager).FailReport(null), "Failed");
            Post(() => default(PoliceBase).tellOnRadio(null, 0, false, null, false), "Radio");
            Pre(() => default(GameManager).SetTimeSpeedMx(0f, false), "SpeedBefore");
            Post(() => default(GameManager).SetTimeSpeedMx(0f, false), "SpeedAfter");
            Post(() => default(GameManager).startDuty(), "DutyStarted");
            Pre(() => default(GameManager).endDuty(), "DutyEnded");
            // An override: the expression form would name (and patch) EventElement's own method.
            PatchMethod(AccessTools.Method(typeof(SearchElement), "executeActionsOnEnd"), null, "SearchFound");
            Log.Info("game hooks: " + ok + " applied, " + failed + " failed");
        }

        private static void PatchMethod(MethodInfo m, string pre, string post)
        {
            try
            {
                if (m == null || m.DeclaringType == null) throw new MissingMethodException("hook target not found");
                if (post == "SearchFound" && m.DeclaringType != typeof(SearchElement)) throw new MissingMethodException("SearchElement no longer overrides " + m.Name);
                harmony.Patch(m,
                    prefix: pre != null ? new HarmonyMethod(typeof(GameHooks), pre) : null,
                    postfix: post != null ? new HarmonyMethod(typeof(GameHooks), post) : null);
                ok++;
            }
            catch (Exception e)
            {
                failed++;
                Log.Error("hook " + (m != null ? m.DeclaringType.Name + "." + m.Name : "?") + " -> " + (pre ?? post), e);
            }
        }

        private static void Post(Expression<Action> target, string patch) { Patch(target, null, patch); }
        private static void Pre(Expression<Action> target, string patch) { Patch(target, patch, null); }

        private static void Patch(Expression<Action> target, string pre, string post)
        {
            MethodInfo m = null;
            try
            {
                m = SymbolExtensions.GetMethodInfo(target);
                harmony.Patch(m,
                    prefix: pre != null ? new HarmonyMethod(typeof(GameHooks), pre) : null,
                    postfix: post != null ? new HarmonyMethod(typeof(GameHooks), post) : null);
                ok++;
            }
            catch (Exception e)
            {
                failed++;
                Log.Error("hook " + (m != null ? m.DeclaringType.Name + "." + m.Name : "?") + " -> " + (pre ?? post), e);
            }
        }

        private static void Safe(Action a, string where)
        {
            try { a(); } catch (Exception e) { Log.Error(where, e); }
        }

        // ---------- calls ----------

        private static void IncomingCall()
        {
            Safe(() => { Speech.Say("Incoming call. Space to answer."); }, "IncomingCall");
        }

        private static void CallMissed(Conversation c)
        {
            Safe(() => Speech.Say("Call missed."), "CallMissed");
        }

        /// <summary>Last caller line, for R.</summary>
        public static string LastCallerLine = "";

        private static readonly System.Text.RegularExpressions.Regex DotRun = new System.Text.RegularExpressions.Regex(@"(\s*\.){3,}");

        private static void Quote(TalkDetailsPanel __instance, string text, bool red, AudioClip aclip, bool register)
        {
            Safe(() =>
            {
                string line = Speech.Clean(text);
                if (line.Length == 0) return;
                // The game writes pauses as dots (". . . . . ."): a lone run is silence, a run inside a line a pause.
                line = Speech.Clean(DotRun.Replace(line, "..."));
                if (!line.Any(char.IsLetterOrDigit)) line = "(silence)";
                bool chose = Conversations.PlayerChose;
                Conversations.PlayerChose = false;
                if (red) LastCallerLine = line;
                bool read = aclip == null || Settings.ReadVoicedLines.Value;
                if (red)
                {
                    if (read) Speech.Say(line);
                    else Log.Write("VOICE", line);
                }
                else if (!chose)
                {
                    // The player's own pick was already spoken when chosen; read only lines the game picked.
                    if (read) Speech.Say("You: " + line);
                    else Log.Write("VOICE", "You: " + line);
                }
            }, "Quote");
        }

        private static void AfterNext(TalkDetailsPanel __instance)
        {
            Safe(() => Conversations.OptionsShown(__instance), "AfterNext");
        }

        private static void Hangup(TalkDetailsPanel __instance)
        {
            Safe(() => Speech.Queue("Call ended."), "Hangup");
        }

        private static void LocationFound(TalkDetailsPanel __instance)
        {
            Safe(() =>
            {
                var ri = __instance.conversation.reportInstance;
                Speech.Queue("Location: " + Speech.Clean(ri.address));
            }, "LocationFound");
        }

        // ---------- incidents ----------

        private static void NewReport(ReportBase __result)
        {
            Safe(() =>
            {
                // The game's result, not its argument: a search incident comes back as its search
                // area, while the argument becomes the hidden target (announced when found).
                var ri = __result != null ? __result.reportInstance : null;
                if (!Settings.SceneEvents.Value || ri == null || ri.ofType.type == "search") return;
                if (ri.conversation != null) return; // calls are announced as calls
                Speech.Queue("New incident: " + Speech.Join(GameInfo.SearchWord(ri), GameInfo.ReportType(ri), GameInfo.Address(ri)));
            }, "NewReport");
        }

        /// <summary>A search found its target: a new incident appears in the list (Search and Rescue).</summary>
        private static void SearchFound(SearchElement __instance)
        {
            Safe(() =>
            {
                var rb = __instance != null ? __instance.searchedReport : null;
                if (rb == null || rb.reportInstance == null) return;
                var ri = rb.reportInstance;
                Speech.Queue("Search found " + Speech.Join(GameInfo.ReportType(ri), "near " + Speech.Clean(ri.address))
                    + ". It is in the incidents list; the units that searched go there.");
            }, "SearchFound");
        }

        private static void Resolved(ReportBase report, PoliceBase who)
        {
            Safe(() =>
            {
                if (!Settings.SceneEvents.Value || report == null || report.reportInstance == null) return;
                Speech.Queue("Resolved: " + Speech.Join(GameInfo.ReportType(report.reportInstance), Speech.Clean(report.reportInstance.address)));
            }, "Resolved");
        }

        private static void Failed(ReportInstance report)
        {
            Safe(() =>
            {
                if (!Settings.SceneEvents.Value || report == null) return;
                string why;
                switch (report.wayResolved)
                {
                    case ReportInstance.ResolveType.IGNORED: why = "ignored"; break;
                    case ReportInstance.ResolveType.TIMEOUT: why = "too late"; break;
                    case ReportInstance.ResolveType.NOREACTION: why = "no response"; break;
                    default: why = "failed"; break;
                }
                // A call nobody answered has no incident type or address yet.
                if (GameInfo.CallInProgress(report) || report.ofType == null) { Speech.Queue("Unanswered call dropped."); return; }
                Speech.Queue(Speech.Join("Incident " + why, GameInfo.ReportType(report), Speech.Clean(report.address)));
            }, "Failed");
        }

        // ---------- units ----------

        /// <summary>When each radio message was last spoken.</summary>
        private static readonly Dictionary<string, float> radioSaidAt = new Dictionary<string, float>();

        /// <summary>
        /// How long the same message stays quiet. "isaw" ("Spotted X") is a map
        /// bubble the game shows each time a passing unit sees an incident, so
        /// one unit repeats it every few seconds while it is near.
        /// </summary>
        private static float RadioQuietFor(string textid) { return textid == "isaw" ? 60f : 4f; }

        private static void Radio(PoliceBase __instance, string textid, string value, bool registerOnNews)
        {
            Safe(() =>
            {
                if (textid == "choose" || !GameInfo.InDuty) return;
                // "Spotted Heart attack" from a unit already sent there, or working there, is no news.
                if (textid == "isaw" && !string.IsNullOrEmpty(value))
                {
                    var own = GameInfo.AtScene(__instance) ?? GameInfo.Target(__instance);
                    if (own != null && own.reportInstance != null && own.reportInstance.ofType != null
                        && string.Equals(own.reportInstance.ofType.name, value, StringComparison.OrdinalIgnoreCase))
                    {
                        Log.Write("QUIET", GameInfo.UnitCode(__instance.squad) + " spotted its own incident " + value);
                        return;
                    }
                }
                // Calls for help are spoken in full even with radio chatter off.
                if (Support.Handle(__instance, textid, registerOnNews)) return;
                if (!Settings.RadioMessages.Value) return;
                string text = GameInfo.L("teamsvoices." + textid);
                if (!string.IsNullOrEmpty(value)) text = text.Replace("{1}", value);
                string msg = GameInfo.UnitCode(__instance.squad) + ": " + Speech.Clean(text);
                // Keyed by message, not just the last one: two units taking turns
                // ("Unit 2: Spotted..., Unit 5: Spotted..., Unit 2: ...") got past a last-message check.
                float now = Time.realtimeSinceStartup, at;
                if (radioSaidAt.TryGetValue(msg, out at) && now - at < RadioQuietFor(textid)) { Log.Write("QUIET", msg); return; }
                radioSaidAt[msg] = now;
                if (radioSaidAt.Count > 200)
                {
                    foreach (var k in radioSaidAt.Where(p => now - p.Value > 60f).Select(p => p.Key).ToList())
                        radioSaidAt.Remove(k);
                }
                RadioLog.Add(msg);
                Speech.Queue(msg);
            }, "Radio");
        }

        // ---------- time ----------

        private static float speedBefore;

        private static void SpeedBefore(GameManager __instance) { speedBefore = __instance.getTimeMultiplexer(); }

        private static void SpeedAfter(GameManager __instance, float mx)
        {
            Safe(() =>
            {
                float now = __instance.getTimeMultiplexer();
                if (now == speedBefore || !__instance.dutyMode) return;
                // Only the player's own P, Z and X: calls and prompts change the speed all the time.
                if (Time.frameCount - KeyGate.SpeedKeyFrame > 1) return;
                Speech.Say(GameInfo.Speed(now));
            }, "Speed");
        }

        private static void DutyStarted() { Safe(() => { Support.Clear(); Speech.Queue("Duty started."); }, "DutyStarted"); }
        private static void DutyEnded() { Safe(() => Speech.Say("Duty over."), "DutyEnded"); }
    }

    /// <summary>Recent radio traffic, newest first, for review.</summary>
    internal static class RadioLog
    {
        public static readonly List<string> Lines = new List<string>();
        public static void Add(string s)
        {
            Lines.Insert(0, s);
            if (Lines.Count > 30) Lines.RemoveAt(Lines.Count - 1);
        }
    }
}
