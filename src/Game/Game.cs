using System;
using System.Collections.Generic;
using System.Linq;
using com.jutsugames.operator112.gamelogic.calls;
using com.jutsugames.operator112.gamelogic.incidents;
using com.jutsugames.operator112.managers;
using com.jutsugames.operator112.units;
using com.jutsugames.operator112.UI.ingame;
using HarmonyLib;
using UnityEngine;

namespace AccessibleOperatorII
{
    /// <summary>Game-wide per-frame work that is not tied to one screen.</summary>
    internal static class Game
    {
        private static Conversation tracedCall;
        private static bool tracedLocated;

        public static void Tick()
        {
            Tutorial.Tick();
            Auto.Tick();
            TraceLocation();
        }

        /// <summary>Location tracing runs by itself during a call: say when it finds the caller.</summary>
        private static void TraceLocation()
        {
            var c = Calls.Live();
            if (c != tracedCall)
            {
                tracedCall = c;
                tracedLocated = c != null && c.isLocationSet;
                return;
            }
            if (c == null || tracedLocated || !c.isLocationSet) return;
            tracedLocated = true;
            Speech.Queue(Calls.LocationState(c));
        }
    }

    /// <summary>Harmony hooks on game logic (announcements that come from events, not screens).</summary>
    internal static class GameHooks
    {
        public static void Apply(Harmony h)
        {
            var t = typeof(GameHooks);
            Patches.Postfix(h, typeof(NewIncidentsButtonsPanel), "ShowNewConversationButton", null, t, nameof(IncomingCall));
            Patches.PrefixOn(h, typeof(CallWindow), "PrintText", null, t, nameof(Line));
            Patches.PrefixOn(h, typeof(CallWindow), "EndConversation", null, t, nameof(EndCallBefore));
            Patches.Postfix(h, typeof(CallWindow), "EndConversation", null, t, nameof(EndCallAfter));
            Patches.Postfix(h, typeof(CallWindow), "GetNextConversationElementPart", null, t, nameof(OptionsShown));
            Patches.Postfix(h, typeof(NewIncidentsButtonsPanel), "NotifyNewScene", null, t, nameof(NewScene));
            Patches.PrefixOn(h, typeof(Scene), "SceneEndStart", null, t, nameof(SceneEnded));
            Patches.PrefixOn(h, typeof(Unit), "TellOnRadioRoutine", null, t, nameof(RadioBefore));
            Patches.Postfix(h, typeof(Unit), "TellOnRadioRoutine", null, t, nameof(RadioAfter));
            Patches.PrefixOn(h, typeof(RadioBar), "NewReport", null, t, nameof(RadioName));
            Patches.PrefixOn(h, typeof(RadioTooltip), "ShowRadioTooltip", null, t, nameof(RadioTooltipName));
            Patches.Postfix(h, typeof(GameManager), "StartDuty", null, t, nameof(DutyStarted));
            Patches.PrefixOn(h, typeof(GameManager), "EndDuty", null, t, nameof(DutyEnded));
        }

        private static void Safe(Action a, string where)
        {
            try { a(); } catch (Exception e) { Log.Error(where, e); }
        }

        // ---------- calls ----------

        private static void IncomingCall()
        {
            Safe(() =>
            {
                if (Calls.Live() != null) return;
                Speech.Say("Incoming call. Space answers.");
            }, "IncomingCall");
        }

        /// <summary>Last caller line, for R.</summary>
        public static string LastCallerLine = "";

        private static void Line(CallWindow __instance, string text, ConversationElement.SpeakerType speakerType, AudioClip aClip, bool register)
        {
            Safe(() =>
            {
                string line = Calls.CleanLine(text, __instance.currentConv);
                if (line.Length == 0 || !line.Any(char.IsLetterOrDigit)) line = "(silence)";
                if (speakerType == ConversationElement.SpeakerType.OPERATOR)
                {
                    bool chose = Calls.PlayerChose;
                    Calls.PlayerChose = false;
                    // The player's own pick was spoken when chosen.
                    if (chose) Log.Write("VOICE", "You: " + line);
                    else Speech.Queue("You: " + line);
                    return;
                }
                LastCallerLine = line;
                bool voiced = aClip != null;
                if (!voiced || Settings.ReadVoicedLines.Value) Speech.Queue(line);
                else Log.Write("VOICE", line);
            }, "Line");
        }

        private static Conversation ending;
        private static bool endingPicked;

        private static void EndCallBefore(CallWindow __instance)
        {
            ending = __instance.currentConv;
            endingPicked = __instance.IsCurrentCallPickedUp;
        }

        private static void EndCallAfter(CallWindow __instance)
        {
            Safe(() =>
            {
                var c = ending;
                ending = null;
                // Still finishing (tracing the location first): it ends on a later call.
                if (c == null || __instance.currentConv == c) return;
                if (endingPicked)
                {
                    string where = c.isLocationSet ? "" : "Location not found.";
                    Speech.Queue(Speech.Join("Call ended.", where));
                }
                else Speech.Queue("Call missed.");
            }, "EndCall");
        }

        private static void OptionsShown(CallWindow __instance)
        {
            Safe(() =>
            {
                string s = Calls.OptionsText();
                if (s.Length > 0) Speech.Queue(s);
            }, "OptionsShown");
        }

        // ---------- incidents ----------

        private static void NewScene(Scene scene)
        {
            Safe(() =>
            {
                if (!Settings.SceneEvents.Value || scene == null || scene.IncidentScene == null) return;
                if (scene.IncidentScene.dontNotify) return;
                // A call's own scene appears when its location is found; that is announced with the call.
                if (scene.IncidentScene.isCallerScene && Calls.Live() != null) return;
                announced = scene;
                announcedAt = Time.realtimeSinceStartup;
                // A major fire's area is marked (SceneInteraction) only after this notice: look a moment later.
                Later.Run(() =>
                {
                    if (scene == null || scene.Ended) return;
                    if (GameInfo.BigFire(scene))
                        Speech.Queue(Speech.Join("New burning area", GameInfo.Title(scene), "needs units with water", GameInfo.Address(scene), GameInfo.FireSize(scene)));
                    else
                        Speech.Queue(Speech.Join("New incident", GameInfo.Title(scene),
                            GameInfo.Unreachable(scene) ? "units cannot be sent" : GameInfo.Services(scene.SceneTypeView), GameInfo.Moving(scene), GameInfo.Address(scene), GameInfo.VipDistance(scene)));
                }, 2, "new-scene");
            }, "NewScene");
        }

        private static Scene announced;
        private static float announcedAt;

        public static bool JustAnnounced(Scene s)
        {
            return s != null && s == announced && Time.realtimeSinceStartup - announcedAt < 3f;
        }

        private static void SceneEnded(Scene __instance, IncidentScene.SolveType solveType)
        {
            Safe(() =>
            {
                if (!Settings.SceneEvents.Value || __instance == null || __instance.Ended || __instance.IncidentScene == null) return;
                string what;
                // A major fire is a set of burning areas that go out, merge and split as it spreads.
                if (GameInfo.BigFire(__instance))
                {
                    if (solveType == IncidentScene.SolveType.SOLVED || solveType == IncidentScene.SolveType.IGNORED)
                        Speech.Queue(Speech.Join("Fire out", GameInfo.Title(__instance), GameInfo.Address(__instance), GameInfo.FireSize(__instance) + " left"));
                    return;
                }
                switch (solveType)
                {
                    case IncidentScene.SolveType.SOLVED: what = "Resolved"; break;
                    // Someone fleeing who reached the edge of the map.
                    case IncidentScene.SolveType.TIMEOUT: what = __instance.sceneMovement != null ? "Got away" : "Timed out"; break;
                    case IncidentScene.SolveType.NO_REACTION: what = "No response, incident lost"; break;
                    case IncidentScene.SolveType.BURNED: what = "Burned down"; break;
                    case IncidentScene.SolveType.IGNORED: what = "Ignored"; break;
                    default: return;
                }
                Speech.Queue(Speech.Join(what, GameInfo.Title(__instance), GameInfo.Address(__instance)));
            }, "SceneEnded");
        }

        // ---------- radio ----------

        private static Unit radioUnit;
        private static string radioName, radioParam;
        private static readonly Dictionary<string, float> radioSaidAt = new Dictionary<string, float>();

        private static RadioMessage radioMsg;

        private static void RadioBefore(Unit __instance, RadioMessage message, string messageParameter)
        {
            radioMsg = message;
            radioUnit = __instance;
            radioParam = messageParameter;
            radioName = null;
        }

        private static readonly Dictionary<string, string> VoiceOnlyTexts = new Dictionary<string, string>
        {
            // Usually followed by the "stuck" message itself, which is then dropped as a repeat.
            { "stuckInSnow", "stuck" },
        };

        private static void RadioName(string messageName)
        {
            if (radioUnit != null && radioName == null) radioName = messageName;
        }

        private static void RadioTooltipName(string messageName, string messageParameter)
        {
            if (radioUnit != null && radioName == null)
            {
                radioName = messageName;
                if (radioParam == null) radioParam = messageParameter;
            }
        }

        private static void RadioAfter(Unit __instance)
        {
            Safe(() =>
            {
                var u = radioUnit;
                string name = radioName, param = radioParam;
                radioUnit = null; radioName = null; radioParam = null;
                if (u == null) return;
                // A call for help gets a full report, also with radio messages off.
                if (Support.Handle(u, radioMsg != null ? radioMsg.id : "")) return;
                // "Spotted Robbery" from the unit that is at or driving to that robbery is no news.
                bool spotted = radioMsg != null && radioMsg.id == "spotted";
                if (spotted && param != null)
                {
                    var own = GameInfo.Target(u);
                    string id = own != null ? own.GetIncidentId() : "";
                    if (own != null && param == GameInfo.L("incident." + id + "." + id))
                    {
                        Log.Write("QUIET", GameInfo.UnitName(u) + ": spotted its own incident, " + param);
                        return;
                    }
                }
                if (name == null)
                {
                    var m = radioMsg;
                    Log.Write("RADIO", GameInfo.UnitName(u) + ": (no text shown) " + (m != null ? m.id + " tooltip=" + m.useTooltip + " bar=" + m.useRadioBar + " voice=" + m.useVoice : "?"));
                    // Voice-only calls that change what a unit can do borrow the words of a message that has them.
                    string borrow;
                    if (m == null || !VoiceOnlyTexts.TryGetValue(m.id ?? "", out borrow)) return;
                    name = borrow;
                }
                string text = GameInfo.L("text.radio." + name);
                if (text.Length == 0) text = GameInfo.L("text.radio." + name + "_short");
                if (text.Length == 0) { Log.Write("RADIO", "no text for " + name); return; }
                if (param != null) { try { text = string.Format(text, param); } catch { } }
                string msg = GameInfo.UnitName(u) + ": " + Speech.Clean(text);
                float now = Time.realtimeSinceStartup, at;
                if (radioSaidAt.TryGetValue(msg, out at) && now - at < (spotted ? 60f : 5f)) { Log.Write("QUIET", msg); return; }
                radioSaidAt[msg] = now;
                if (radioSaidAt.Count > 200)
                    foreach (var k in radioSaidAt.Where(p => now - p.Value > 60f).Select(p => p.Key).ToList()) radioSaidAt.Remove(k);
                RadioLog.Add(msg);
                if (Settings.RadioMessages.Value) Speech.Queue(msg);
                else Log.Write("RADIO", msg);
            }, "Radio");
        }

        // ---------- duty ----------

        private static void DutyStarted() { Safe(() => { RadioLog.Lines.Clear(); Support.Clear(); Speech.Queue("Duty started."); }, "DutyStarted"); }
        private static void DutyEnded() { Safe(() => Speech.Queue("Duty over."), "DutyEnded"); }
    }

    /// <summary>Recent radio traffic, newest first, for review.</summary>
    internal static class RadioLog
    {
        public static readonly List<string> Lines = new List<string>();
        public static void Add(string s)
        {
            Lines.Insert(0, s);
            if (Lines.Count > 40) Lines.RemoveAt(Lines.Count - 1);
        }
    }

    /// <summary>Dev-channel commands beyond the generic ones.</summary>
    internal static class Debugging
    {
        public static bool Run(string cmd, string arg)
        {
            switch (cmd)
            {
                case "state":
                    Log.Write("CMD ", "screen=" + ScreenManager.CurrentName);
                    return true;
                case "money":
                    { int m; if (int.TryParse(arg, out m)) com.jutsugames.operator112.gamelogic.LevelDataHelper.AddMoney(m); Log.Write("CMD ", "money " + GameInfo.Gm.levelData.Money); return true; }
                case "cutscene":
                    // Dev only: play a cutscene by name (cutscene_walkin, cutscene_walkin_short, ...) to test subtitles.
                    com.jutsugames.operator112.animation.Cutscenes.RunCutscene(arg.Length > 0 ? arg : "cutscene_walkin_short");
                    Log.Write("CMD ", "cutscene " + arg);
                    return true;
                case "vip":
                    // Dev only: the VIP route distance of every open incident.
                    foreach (var s in GameInfo.Scenes()) Log.Write("CMD ", "vip? " + GameInfo.Title(s) + " -> " + GameInfo.VipDistance(s));
                    return true;
                case "support":
                {
                    // Dev only: "support polreq" makes the first unit at a scene radio that request; alone, lists the open ones.
                    if (arg.Length > 0)
                    {
                        var who = GameInfo.Units().FirstOrDefault(x => GameInfo.AtScene(x) != null);
                        var lib = MonoBehaviourSingleton<com.jutsugames.operator112.gamelogic.ScriptableObjectLibrary>.instance;
                        if (who == null) Log.Write("CMD ", "no unit at a scene");
                        else who.TellOnRadio(lib.radioMessageLibrary.GetMessage(arg));
                    }
                    foreach (var r in Support.Open()) Log.Write("CMD ", "request: " + Support.Short(r));
                    return true;
                }
                case "tutorial":
                    // Dev only: shows a tutorial message by its id, without marking it as seen.
                    if (Tutorial.M != null) Tutorial.M.StartTutorialFromConsole(arg);
                    return true;
                case "incident":
                    // Dev only: starts an incident by the id in the game's Incidents files, in the first unit's district.
                    foreach (var u in GameInfo.Units().Take(1))
                        GameInfo.Gm.StartCoroutine(GameInfo.Gm.IncidentSpawner.SpawnIncidentAt(arg, u.transform.position,
                            new com.jutsugames.utilities.templates.CoroutineResponse<com.jutsugames.operator112.gamelogic.incidents.Incident>()));
                    return true;
                case "places":
                    // Dev only: where the first unit can be sent.
                    foreach (var u in GameInfo.Units().Take(1))
                        foreach (var d in Destinations.For(u)) Log.Write("CMD ", "place: " + Destinations.Text(d, u));
                    return true;
                case "autoplay":
                    Auto.On = arg != "off";
                    Auto.Lazy = arg == "lazy";
                    Log.Write("CMD ", "autoplay " + (Auto.On ? "on" : "off"));
                    return true;
                case "duty":
                    Log.Write("CMD ", Speech.Join("mode " + (GameInfo.Gm != null ? GameInfo.Gm.GameMode.ToString() : "none"),
                        GameInfo.SpeedName(), "ringing " + Calls.Ringing(), "live " + (Calls.Live() != null),
                        "options " + Calls.OptionsText()));
                    foreach (var s in GameInfo.Scenes()) Log.Write("CMD ", "scene: " + GameInfo.SceneLine(s));
                    foreach (var u in GameInfo.Units()) Log.Write("CMD ", "unit: " + GameInfo.UnitLine(u) + (GameInfo.CantGo(u).Length > 0 ? " [" + GameInfo.CantGo(u) + "]" : ""));
                    return true;
            }
            return false;
        }
    }

    /// <summary>
    /// Dev only ("autoplay"): answers calls with the last option and sends the best
    /// free unit to each incident nobody reacted to, through the mod's own choices,
    /// so a test can reach the end of a duty.
    /// </summary>
    internal static class Auto
    {
        public static bool On;
        /// <summary>One unit per incident, then stop and pause at the first call for help, to look at it.</summary>
        public static bool Lazy;
        private static float next, optionsSince = -1, tutorialSince = -1;

        public static void Tick()
        {
            if (!On || !GameInfo.InDuty) return;
            float now = Time.realtimeSinceStartup;
            // Scenario messages pause the game until OK: give a reader time to hear them, then go on.
            if (Tutorial.PanelShown && Tutorial.FocusButton == null && Tutorial.M.confirmButton != null && Tutorial.M.confirmButton.gameObject.activeInHierarchy)
            {
                if (tutorialSince < 0) tutorialSince = now;
                else if (now - tutorialSince > 2f) { Log.Write("AUTO", "ok tutorial"); Ui.Click(Tutorial.M.confirmButton.gameObject); tutorialSince = -1; }
                return;
            }
            tutorialSince = -1;
            if (com.jutsugames.operator112.gamelogic.TimeController.Paused) return;
            if (now < next) return;
            next = now + 1f;
            if (Lazy && Calls.Live() == null && Support.Open().Count > 0)
            {
                On = false;
                com.jutsugames.operator112.gamelogic.TimeController.TogglePause();
                Log.Write("AUTO", "stopped at " + Support.Short(Support.Open()[0]));
                return;
            }
            if (Calls.Ringing() && Calls.Live() == null) { Log.Write("AUTO", "answer"); Calls.Answer(); return; }
            if (Calls.Live() == null && GameInfo.CurrentSpeed() != com.jutsugames.operator112.gamelogic.TimeController.TimeSpeeds.FOUR)
                com.jutsugames.operator112.gamelogic.TimeController.SetTimeSpeed4();
            var opts = Calls.Options();
            if (opts.Count > 0)
            {
                if (optionsSince < 0) optionsSince = now;
                else if (now - optionsSince > 1.5f) { Log.Write("AUTO", "choose " + opts.Count); Calls.Choose(opts.Count); optionsSince = -1; }
                return;
            }
            optionsSince = -1;
            foreach (var s in GameInfo.Scenes())
            {
                if (s.Ended || s.tag == null || Priv.Value(s.tag, "hidden", false) || GameInfo.Unreachable(s)) continue;
                var helping = DutyScreen.Helping(s);
                var open = GameInfo.OpenNeeds(s, helping);
                bool fresh = !s.playerReacted && helping.Count == 0;
                if (!fresh && (Lazy || open.Count == 0)) continue;
                var u = DutyScreen.DispatchCandidates(s).FirstOrDefault(x => GameInfo.Free(x) && GameInfo.CantGo(x).Length == 0 && !helping.Contains(x) && (fresh && open.Count == 0 || open.Contains(x.Squad.Type)));
                if (u == null) continue;
                Log.Write("AUTO", "send " + GameInfo.UnitName(u) + " to " + GameInfo.Title(s));
                GameInfo.Gm.SelectUnit(u, null);
                s.tag.RightMouseButtonClick();
                return;
            }
        }
    }
}
