using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;

namespace TypeToContinueAccess
{
    /// <summary>
    /// Follows the game frame by frame and says what a sighted player sees: the text to type, the
    /// block counter, the lights, what stands behind you when you look back, and the end screens.
    /// It reads only what is drawn; where the follower is while your back is turned stays with the
    /// game's own whispers and steps.
    /// </summary>
    internal static class Corridor
    {
        private static WorldManager wm;
        public static Player P;
        public static bool AutoType;

        private static int made, left, block, lastSaid;
        private static bool typing, lightsOff, flying, god, dead, won, stats, wasLooking, seen, rushing, pushing, coffin;
        private static float lookedFor, autoNext;
        private static int winFrame, shown;
        private static readonly HashSet<string> winSaid = new HashSet<string>();
        private static bool firstScene = true;

        public static void Tick()
        {
            if (wm == null || P == null)
            {
                wm = U.FindOne<WorldManager>();
                P = wm == null ? null : wm.player;
                if (P == null) { HeldKeys.Tick(false); return; }
                Entered();
            }
            HeldKeys.Tick(true);
            // Typing first: its letters must come before anything the same frame brings.
            Typing();
            End();
            if (!dead && !won)
            {
                Blocks();
                Lights();
                if (P.isStuck && !coffin) { coffin = true; Speech.Say("You have reached the coffin at the end."); }
                if (!coffin) Look();
            }
            if (P.godMode != god) { god = P.godMode; Speech.Say(god ? "God mode on. This is the game's own F1 key: nothing stops you to type, press F1 again to play normally." : "God mode off."); }
            // The game changes the volume after this mod's turn; at either end it changes nothing, which is worth hearing too.
            if (Keys.Down.Contains(KeyCode.LeftBracket) || Keys.Down.Contains(KeyCode.RightBracket))
                Later.Run(() => { if (wm != null) Speech.Say("Volume " + Mathf.RoundToInt(wm.volume * 100f) + " percent"); }, 2, "volume");
            Held.Tick();
            Commands();
            if (Pilot) Fly();
        }

        /// <summary>Dev mode only: walks, types and looks back by itself, so a whole run can be read from the log.</summary>
        public static bool Pilot;
        private static float lookUntil;
        private static void Fly()
        {
            // Faster than life only where the game keeps up with it.
            Time.timeScale = P.isAutoFlying || P.isSuperWalk || Block >= 36 && Block < 41 || Block > 76 && Block < 81 || Block > 90 ? 1f : 3f;
            var c = wm.chaser;
            float gap = P.transform.position.z - c.corridorPosition;
            if (c.gameObject.activeInHierarchy && !typing && gap < 6f && Time.time > lookUntil + 0.8f) lookUntil = Time.time + 1.2f;
            if (Time.time < lookUntil && !c.constantRun) { DevKeys.Held.Remove(KeyCode.W); DevKeys.Held.Add(KeyCode.S); }
            else { DevKeys.Held.Remove(KeyCode.S); DevKeys.Held.Add(KeyCode.W); }
        }

        private static void Entered()
        {
            // The title prompt may have been made before the first look: keep it as new.
            made = -1; Held.Forget();
            left = 0; side = 0; block = 0; lastSaid = 0;
            typing = lightsOff = flying = dead = won = stats = wasLooking = seen = rushing = pushing = coffin = false;
            god = P.godMode; winSaid.Clear(); shown = 0;
            Log.Info("scene entered, block " + block);
        }

        private static int Block { get { return wm.GetCurrentSection(); } }

        // ---- typing ----

        private static string Text { get { return P.hintText ?? ""; } }
        private static int At { get { return Text.Length - P.hintTextLeft; } }

        private static void Typing()
        {
            bool now = P.isTyping && P.hintTextLeft > 0;
            if (now && (made != Patches.Made || !typing))
            {
                made = Patches.Made; typing = true; left = P.hintTextLeft;
                if (Patches.First + Patches.Second != Text) { Patches.First = Text; Patches.Second = ""; }
                string rows = Prompt.Rows(Patches.First, Patches.Second);
                if (Text == "Type to Continue")
                {
                    Speech.Say((firstScene ? Plugin.Name + ". F2 for the keys. " : "") + "The start. Type: " + rows);
                    firstScene = false;
                }
                else Held.Say("Type: " + rows);
                wrongPending = false;
                return;
            }
            if (!now)
            {
                if (typing) { typing = false; wrongPending = false; if (Block <= 0 && !dead) Speech.Say("Hold W or Up arrow to walk."); }
                return;
            }
            bool moved = P.hintTextLeft != left;
            if (moved)
            {
                Held.Forget();
                left = P.hintTextLeft;
                wrongPending = false;
                int i = At;
                if (Settings.TypingGuide.Value == Guide.Letters) Speech.Say(Prompt.CharName(Text[i]));
                else if (Settings.TypingGuide.Value == Guide.Words)
                {
                    if (Text[i] == ' ') { if (i + 1 < Text.Length && Text[i + 1] == ' ') Speech.Say("space"); }
                    else if (Text[i - 1] == ' ' || i == Patches.First.Length) Speech.Say(Prompt.Describe(Prompt.WordAt(i >= Patches.First.Length ? Text : Patches.First, i)));
                }
            }
            else if (wrongPending)
            {
                // The game answers a key after this mod's turn in the frame, so a key that moved nothing is judged one frame later.
                wrongPending = false;
                string need = Prompt.CharName(Text[At]);
                Speech.Say(wrongSpace && At == Patches.First.Length ? "No space. " + need : need);
            }
            // When the text has moved on in this very frame, the key was the right one.
            if (!moved) foreach (var k in Keys.Down)
            {
                if (!(k >= KeyCode.A && k <= KeyCode.Z || k >= KeyCode.Alpha0 && k <= KeyCode.Alpha9 || k == KeyCode.Space || k == KeyCode.Period || k == KeyCode.Comma
                    || k == KeyCode.Minus || k == KeyCode.Quote || k == KeyCode.Semicolon || k == KeyCode.Slash || k >= KeyCode.Keypad0 && k <= KeyCode.KeypadPlus)) continue;
                wrongPending = true;
                wrongSpace = k == KeyCode.Space;
            }
            if ((AutoType || Pilot) && Time.time > autoNext) { autoNext = Time.time + 0.08f; P.PassHintCharacter(); }
        }
        private static bool wrongPending, wrongSpace;

        /// <summary>What is left to type, row by row.</summary>
        private static string Rest()
        {
            int i = At, n = Patches.First.Length;
            string row = i < n ? Patches.First : Patches.Second, after = i < n ? Patches.Second : "";
            if (i >= n) i -= n;
            // Part of a word is not a word: spell it out to its end, then go on as usual.
            if (i > 0 && row[i] != ' ' && row[i - 1] != ' ')
            {
                string piece = Prompt.WordAt(row, i);
                string rest = Prompt.Rows(row.Substring(i + piece.Length).Trim(), after);
                return Prompt.Spell(piece) + (rest == "" ? "" : ". Then: " + rest);
            }
            return Prompt.Rows(row.Substring(i), after);
        }

        // ---- what is on screen ----

        private static void Blocks()
        {
            int b = Shown();
            if (P.isAutoFlying != flying)
            {
                flying = P.isAutoFlying;
                Speech.Queue(flying ? "You are rushing forward by yourself." : "You slow down.");
            }
            if (P.isSuperWalk != pushing)
            {
                pushing = P.isSuperWalk;
                Speech.Queue(pushing ? "You can run now. Keep holding W." : "You can only walk slowly now. Keep holding W.");
            }
            bool s = wm.gameStatScreen != null && wm.gameStatScreen.gameObject.activeInHierarchy;
            if (s != stats)
            {
                stats = s;
                if (s) Later.Run(() => Held.Queue(Stats()), 2, "stats");
            }
            if (b == block) return;
            block = b;
            int every = Settings.BlockCallouts.Value;
            if (every > 0 && b > 0 && b != lastSaid && b % (flying || pushing ? System.Math.Max(every, 10) : every) == 0) { lastSaid = b; Speech.Queue("Block " + b); }
        }

        /// <summary>The number on the counter, which changes a step later than the place it counts.</summary>
        private static int Shown()
        {
            string t = wm.counterText.text;
            int n;
            return t != null && t.StartsWith("Block ") && int.TryParse(t.Substring(6), out n) ? n : 0;
        }

        private static string Stats() { return "Your best: " + wm.gameStatScreen.maxBlockText.text.Replace("---", "none") + ". Times finished: " + wm.gameStatScreen.completesText.text + "."; }

        /// <summary>The texts showing in an object, top to bottom.</summary>
        private static string Screen(GameObject go)
        {
            var list = U.InChildren<TMP_Text>(go.transform).Where(t => t.alpha > 0.05f && t.text.Any(char.IsLetterOrDigit)).ToList();
            return Speech.Sentences(list.OrderByDescending(t => Mathf.Round(t.transform.position.y * 10f)).ThenBy(t => t.transform.position.x).Select(t => t.text));
        }

        private static void Lights()
        {
            if (wm.areLightsOff == lightsOff) return;
            lightsOff = wm.areLightsOff;
            Speech.Queue(lightsOff ? "The lights go out." : "The lights come back.");
        }

        // ---- looking back ----

        /// <summary>
        /// Looking back always gets an answer. It can also turn up in front, after a long stare:
        /// that is said as soon as it can be seen there.
        /// </summary>
        private static void Look()
        {
            var head = Positions.headPosition;
            float dir = head == null ? 0f : head.forward.z;
            int view = dir < -0.8f ? -1 : dir > 0.8f ? 1 : 0;
            if (view != side) { side = view; wasLooking = false; lookedFor = 0f; }
            if (view == 0) return;
            float d;
            bool rush, see = Sees(view, out d, out rush);
            string where = view < 0 ? "behind you" : "in front of you";
            if (!wasLooking)
            {
                // A moment for the head to finish turning, so a quick flick is not cut short by a stale answer.
                lookedFor += Time.deltaTime;
                if (lookedFor < 0.05f) return;
                wasLooking = true; seen = see; rushing = rush;
                if (see) Speech.Say(Seen(where, d, rush));
                else if (view < 0) Speech.Say("Nothing behind you.");
                return;
            }
            if (rush && !rushing && see && seen) Speech.Say("It is running at you!");
            else if (see != seen) Speech.Say(see ? Seen(where, d, rush) : "It is gone.");
            rushing = rush; seen = see;
        }
        private static int side;
        private static bool red;

        private static string Seen(string where, float d, bool rush) { return (red ? "Something glowing red is running at you, " : rush ? "It is running at you, " : "It stands " + where + ", ") + Metres(d) + "."; }

        private static string Metres(float d) { int m = Mathf.Max(1, Mathf.RoundToInt(d)); return m == 1 ? "1 metre away" : m + " metres away"; }

        /// <summary>The follower as drawn, on the side looked at: false while it is switched off or its body is hidden.</summary>
        private static bool Sees(int view, out float distance, out bool rush)
        {
            float z = P.transform.position.z;
            var c = wm.chaser;
            distance = 0f; rush = red = false;
            if (c != null && c.gameObject.activeInHierarchy && c.body != null && c.body.activeInHierarchy && (c.corridorPosition - z) * view > 0f)
            {
                distance = Mathf.Abs(z - c.corridorPosition); rush = c.constantRun;
                return true;
            }
            // The last one glows red and never stops for a look; the game leaves its body field empty.
            var g = wm.plague;
            if (g != null && g.gameObject.activeInHierarchy && (g.body == null || g.body.activeInHierarchy) && (g.corridorPosition - z) * view > 0f)
            {
                distance = Mathf.Abs(z - g.corridorPosition); rush = red = true;
                return true;
            }
            return false;
        }

        // ---- the ends ----

        private static void End()
        {
            bool d = wm.deathCanvas != null && wm.deathCanvas.activeInHierarchy;
            if (d && !dead)
            {
                dead = true;
                Held.Say("It got you, in block " + Block + ". Press Enter to try again.");
            }
            bool w = wm.winCanvas != null && wm.winCanvas.activeInHierarchy;
            if (!w) return;
            if (!won) { won = true; winFrame = Time.frameCount; Speech.Silence(); }
            if (Time.frameCount < winFrame + 5) return;   // the game hides the lines a moment after it shows the screen
            // The end text fades in line by line.
            foreach (var t in U.InChildren<TMP_Text>(wm.winCanvas.transform))
                if (t.alpha > 0.3f && !string.IsNullOrWhiteSpace(t.text) && t.text.Any(char.IsLetterOrDigit) && winSaid.Add(t.Pointer + t.text)) { Speech.Queue(Speech.EndSentence(t.text)); shown++; }
            if (shown == wm.winCanvas.GetComponent(Il2CppInterop.Runtime.Il2CppType.Of<WinScreenController>()).TryCast<WinScreenController>().parts.Length) { shown = -1; Speech.Queue("Press Enter to start again."); }
        }

        // ---- the mod's keys ----

        private const string Help = "While a text is up: type it. Capitals do not matter, and there is no space to type between the two parts. "
            + "Up arrow, the whole text. Down arrow, what is left. Left arrow, what is left, spelled. Right arrow, the next character. "
            + "While walking: hold W or Up arrow to walk. Hold S or Down arrow to look back. A and D look left and right. "
            + "Any time: Tab, read the screen again. F3, the block counter. F4, what is said while you type. F5, how often the block is said. "
            + "Left and right bracket, volume. Enter, start again after the end. Escape closes the game at once.";

        private static void Commands()
        {
            if (Keys.Take(KeyCode.F2)) Speech.Say(Help);
            if (Keys.Take(KeyCode.F3)) Speech.Say(wm.counterText.text);
            if (Keys.Take(KeyCode.F4))
            {
                var g = (Guide)(((int)Settings.TypingGuide.Value + 1) % 3);
                Settings.TypingGuide.Value = g;
                Speech.Say(g == Guide.Letters ? "Says each next character." : g == Guide.Words ? "Says each next word." : "Speaks only after a wrong key.");
            }
            if (Keys.Take(KeyCode.F5))
            {
                int n = Settings.BlockCallouts.Value;
                n = n == 5 ? 1 : n == 1 ? 0 : 5;
                Settings.BlockCallouts.Value = n;
                Speech.Say(n == 0 ? "Blocks are not said." : n == 1 ? "Says every block." : "Says every fifth block.");
            }
            if (Keys.Take(KeyCode.Tab)) Speech.Say(Again());
            if (!typing) return;
            if (Keys.Take(KeyCode.UpArrow)) Speech.Say(Prompt.Rows(Patches.First, Patches.Second));
            if (Keys.Take(KeyCode.DownArrow)) Speech.Say(Rest());
            if (Keys.Take(KeyCode.LeftArrow)) Speech.Say(Prompt.Spell(Text.Substring(At)));
            if (Keys.Take(KeyCode.RightArrow)) Speech.Say(Prompt.CharName(Text[At]));
        }

        private static string Again()
        {
            if (won) return Screen(wm.winCanvas) + " Press Enter to start again.";
            if (dead) return "It got you, in block " + Block + ". Press Enter to try again.";
            string s = typing ? "Type: " + Rest() + ". " : "";
            s += wm.counterText.text + ".";
            if (stats) s += " " + Stats();
            if (lightsOff) s += " The lights are out.";
            return s;
        }

        /// <summary>Dev mode only: brings the last creature early.</summary>
        public static void Plague() { if (wm.plague.gameObject.activeInHierarchy) wm.PushPlagueBack(); else wm.ReleasePlague(); }

        public static string State()
        {
            if (wm == null || P == null) return "no scene";
            var c = wm.chaser; var g = wm.plague; float z = P.transform.position.z;
            return "fps=" + (1f / Mathf.Max(0.0001f, Time.smoothDeltaTime / Mathf.Max(0.01f, Time.timeScale))).ToString("0") + " managedMB=" + System.GC.GetTotalMemory(false) / 1048576 + " res=" + UnityEngine.Screen.width + "x" + UnityEngine.Screen.height + " block=" + Block + " z=" + z.ToString("0.0") + " len=" + wm.corridor.sectionLength + " speed=" + P.speedMult.ToString("0.00") + " walk=" + P.Movement.walkSpeed + " sprint=" + P.Movement.sprintSpeed
                + " text='" + P.hintText + "' left=" + P.hintTextLeft + " typing=" + P.isTyping + " stuckLeft=" + P.isStuckLookingLeft + " fly=" + P.isAutoFlying + " super=" + P.isSuperWalk + " dead=" + P.isDead
                + " diff=" + P.difficulty + " look=" + (Positions.headPosition == null ? "?" : Positions.headPosition.forward.ToString())
                + " chaser=" + c.gameObject.activeInHierarchy + " at " + (z - c.corridorPosition).ToString("0.0") + " visible=" + c.isVisible + " body=" + c.body.activeInHierarchy + " frozen=" + c.isFrozen + " till=" + c.frozenTillLookedAt
                + " rush=" + c.constantRun + " stare=" + c.stareTimer.ToString("0.0") + "/" + c.counterStareTime + " grace=" + c.graceTimer.ToString("0.0")
                + " whisper=" + c.whisperSource.volume.ToString("0.00") + " plague=" + g.gameObject.activeInHierarchy + " at " + (z - g.corridorPosition).ToString("0.0") + " pbody=" + (g.body == null ? "null" : g.body.name + " " + g.body.activeInHierarchy) + " pvis=" + g.isVisible + " prush=" + g.constantRun + " pfroz=" + g.isFrozen + " record=" + wm.highScore + " wins=" + wm.beatenCount;
        }
    }
}
