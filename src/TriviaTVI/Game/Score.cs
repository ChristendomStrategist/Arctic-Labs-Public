using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using TriviaTVI.UE;
using TriviaTVI.Ui;

namespace TriviaTVI.Game
{
    /// <summary>
    /// The players' scores and cheats. The points earned for an answer pop up on
    /// the player's rail (WBP_SmallPlayerWidget_C "+" "100") as the rail is put
    /// in its GotPoints state; that is when the result is spoken, with the new
    /// total, and with the player's name when the game has more than one. F5
    /// reads the score and the cheats still available.
    /// </summary>
    internal static class Score
    {
        private static readonly Dictionary<IntPtr, string> ShownPoints = new Dictionary<IntPtr, string>();

        public static void Reset()
        {
            ShownPoints.Clear();
            RailStates.Clear();
            PointsSaid.Clear();
        }

        public static UObj MainPlayer()
        {
            var mgr = Objects.Instance("PlayerManagerSubSystem");
            if (mgr.IsNull) return UObj.Null;
            try { return mgr.Call("GetMainPlayer") is UObj p ? p : UObj.Null; } catch { return UObj.Null; }
        }

        public static int? Total(UObj player)
        {
            if (player.IsNull) return null;
            var stats = player.Obj("Stats");
            if (stats.IsNull) return null;
            try { return (int)Math.Round(Convert.ToSingle(stats.Call("GetScore"))); } catch { return null; }
        }

        // EPlayerWidgetState: a rail is put in GotPoints or NoPoints when the answers are shown.
        private const int Revealed = 7, GotPoints = 8, NoPoints = 9;
        private static readonly Dictionary<IntPtr, string> Revealing = new Dictionary<IntPtr, string>();

        /// <summary>
        /// What a player answered, " chose France": with the solution sighted players see
        /// everyone's pin on the map, icon on the line, or number beside their icon.
        /// </summary>
        private static unsafe string Chose(UObj rail, UObj player)
        {
            try
            {
                string what = null;
                if (Question.Asked == Question.Kind.Choice)
                {
                    if (Revealing.TryGetValue(rail.P, out var number)) Question.Answers.TryGetValue(number, out what);
                }
                else if (player.Obj("Stats") is var stats && !stats.IsNull && stats.Call("GetLastAnswer") is UObj a && !a.IsNull && !a.Bool("bJustPoints"))
                {
                    if (Question.Asked == Question.Kind.Line) what = NumberLine.Written(a.Float("LinearRangeSelectedValue"));
                    else if (a.Addr("LocationPickerNormalizedPosition") is var at && at != IntPtr.Zero) what = MapPicker.Called((((float*)at)[0], ((float*)at)[1]));
                }
                return string.IsNullOrEmpty(what) ? "" : " chose " + what;
            }
            catch (Exception ex) { Log.WarnOnce("chose", "what a player chose: " + ex.Message); return ""; }
        }
        private static readonly Dictionary<IntPtr, int> RailStates = new Dictionary<IntPtr, int>();
        private static readonly HashSet<IntPtr> PointsSaid = new HashSet<IntPtr>();

        public static void Tick()
        {
            Medals();
            var order = Focus.Shown("WBP_PlayerOrderWidget_C");
            if (order.IsNull) { ShownPoints.Clear(); RailStates.Clear(); PointsSaid.Clear(); return; }
            var rails = Focus.Descendants(order, false).Where(d => d.ClassName == "WBP_SmallPlayerWidget_C").ToList();
            bool named = rails.Count > 1;
            foreach (var rail in rails)
            {
                var sp = rail.Prop("CurrentState");
                int state = sp == null ? -1 : (int)Values.ReadInteger(rail.Addr("CurrentState"), sp);
                // Shown all the way down: the popup is hidden by its parent, keeping its last "150".
                var points = UObj.Null;
                foreach (var d in Focus.Descendants(rail, false)) if (d.Name == "Points") { points = d; break; }
                string text = points.IsNull ? "" : TextUtil.ForSpeech(Widgets.OwnText(points));
                ShownPoints.TryGetValue(rail.P, out var was);
                ShownPoints[rail.P] = text;
                RailStates.TryGetValue(rail.P, out int before);
                RailStates[rail.P] = state;
                if (state != before || text != was) Log.Info($"rail {rail.Name} state {before}->{state} points '{text}'");

                if (state < Revealed) Revealing.Remove(rail.P);
                if (state == Revealed)
                    foreach (var d in Focus.Descendants(rail, false))
                        if (d.Name == "Indicator_Number") { Revealing[rail.P] = TextUtil.ForSpeech(Widgets.OwnText(d))?.Trim().TrimEnd('.'); break; }

                // Points are news once each time the rail is put in GotPoints; the rail
                // comes back between questions still showing the last ones.
                if (state != GotPoints) PointsSaid.Remove(rail.P);
                var player = rail.Obj("Player");
                string who = named ? FirstName(player) : null;
                if (state == GotPoints && !string.IsNullOrEmpty(text) && PointsSaid.Add(rail.P))
                {
                    int? total = Total(player.IsNull ? MainPlayer() : player);
                    if (string.IsNullOrEmpty(who)) Speech.Add($"Plus {text} points." + (total.HasValue ? $" Score {total.Value}." : ""));
                    else
                        foreach (var p in TeamOf(order, player))
                        {
                            total = Total(p);
                            Speech.Add($"{FirstName(p)}{(p == player ? Chose(rail, player) : "")}, plus {text} points" + (total.HasValue ? $", score {total.Value}." : "."));
                        }
                }
                // With one player the host's reaction says it; with more, who missed it.
                else if (state == NoPoints && before != NoPoints && !string.IsNullOrEmpty(who))
                    Speech.Add($"{Faces.List(TeamOf(order, player).Select(FirstName).ToList())}{Chose(rail, player)}, no points.");
            }
        }

        /// <summary>
        /// Everyone who gets this player's points: a party rule's team has its icons in
        /// one group at the side of the screen, and one answer for all of its players.
        /// </summary>
        private static List<UObj> TeamOf(UObj order, UObj player)
        {
            foreach (var group in Focus.Descendants(order, false))
            {
                if (!group.IsA("PlayerGroupWidget")) continue;
                var team = Focus.Descendants(group, false).Where(d => d.IsA("SmallPlayerWidget")).Select(d => d.Obj("Player")).Where(p => !p.IsNull).Distinct().ToList();
                if (!team.Contains(player)) continue;
                team.Remove(player);
                team.Insert(0, player);
                return team;
            }
            return new List<UObj> { player };
        }

        private static int Group(UObj player)
        {
            try { return Convert.ToInt32(player.Call("GetGroup")); } catch { return 0; }
        }

        /// <summary>The player's name as their desk shows it ("Standard Gamer"; GetFirstName says "Standard").</summary>
        public static string NameOf(UObj player) => FirstName(player);

        private static string FirstName(UObj player)
        {
            if (player.IsNull) return null;
            foreach (var fn in new[] { "GetName", "GetFirstName" })
            {
                try
                {
                    string s = TextUtil.ForSpeech(player.Call(fn) as string);
                    if (!string.IsNullOrEmpty(s)) return s;
                }
                catch { }
            }
            return null;
        }

        private static readonly HashSet<IntPtr> MedalsSaid = new HashSet<IntPtr>();

        /// <summary>
        /// The medals shown one after another at the end of a game ("Smarter than a
        /// 2nd Grader", "Speed Reader"): each is spoken as it comes up.
        /// </summary>
        private static void Medals()
        {
            var medals = Focus.InstancesOf("WBP_MedalWidget_C");
            if (medals.Count == 0) { MedalsSaid.Clear(); return; }
            // Names are said only when the game had more than one player (the end
            // screen's placeholder medals carry stand-in names of their own).
            bool named = AllPlayers().Count > 1;
            foreach (var m in medals)
            {
                if (MedalsSaid.Contains(m.P) || !Widgets.IsShown(m)) continue;
                var enter = FindNamed(m, "TweenPanel_EnterExit");
                if (!enter.IsNull && !Widgets.IsShown(enter)) continue;
                string title = TextOf(m, "CategoryText");
                if (string.IsNullOrEmpty(title)) continue;
                MedalsSaid.Add(m.P);
                string who = named ? TextOf(m, "PlayerFirstNameText") : null;
                Speech.Add(string.IsNullOrEmpty(who) ? $"Medal: {title}." : $"{who}, medal: {title}.");
            }
        }

        private static string TextOf(UObj w, string name)
        {
            var t = FindNamed(w, name);
            return t.IsNull ? null : TextUtil.ForSpeech(Widgets.OwnText(t));
        }

        /// <summary>The players of this game.</summary>
        public static List<UObj> AllPlayers()
        {
            var mgr = Objects.Instance("PlayerManagerSubSystem");
            if (mgr.IsNull) return new List<UObj>();
            var list = mgr.ObjArray("Players");
            list.RemoveAll(p => p.IsNull || !p.IsLive);
            return list;
        }

        private static UObj FindNamed(UObj w, string name)
        {
            foreach (var d in Focus.Descendants(w, true)) if (d.Name == name) return d;
            return UObj.Null;
        }

        /// <summary>From the first grade's sign to the main menu: the game keeps the last scores after that.</summary>
        public static bool InGame;

        /// <summary>F5: the score of everyone who plays, the grade, the party rule and the cheats left.</summary>
        public static string Status()
        {
            if (!InGame) return "No game in progress.";
            var players = AllPlayers();
            if (players.Count == 0) { var main = MainPlayer(); if (!main.IsNull) players.Add(main); }
            if (players.Count == 0) return "No game in progress.";
            var parts = new List<string>();
            if (players.Count == 1)
            {
                int? total = Total(players[0]);
                if (total.HasValue) parts.Add("Score " + total.Value.ToString(CultureInfo.InvariantCulture));
            }
            string grade = CurrentGrade();
            if (!string.IsNullOrEmpty(grade)) parts.Add(grade);
            string rule = CurrentRule();
            if (!string.IsNullOrEmpty(rule)) parts.Add("Special rule: " + rule);
            if (players.Count == 1) parts.Add(CheatsLeft(players[0]));
            else
                // Highest score first, as the game's own table has it.
                foreach (var p in players.OrderByDescending(p => Total(p) ?? 0))
                    parts.Add($"{FirstName(p)}, {Total(p) ?? 0}{Team(p)}. {CheatsLeft(p)}");
            return TextUtil.Sentences(parts);
        }

        private static string CheatsLeft(UObj player)
        {
            var left = new List<string>();
            foreach (var (cheat, name) in new[] { (4, "copy"), (3, "ask the class"), (5, "new question") })
            {
                try { if (!(player.Call("HasCheatBeenUsed", (byte)cheat) is bool used && used)) left.Add(name); }
                catch { }
            }
            return left.Count == 0 ? "No cheats left" : "Cheats left: " + string.Join(", ", left);
        }

        /// <summary>", team 2" while a party rule has the players in teams.</summary>
        private static string Team(UObj player)
        {
            int g = Group(player);
            return g > 0 ? ", team " + g : "";
        }

        /// <summary>The party rule in force, in the game's words, or null.</summary>
        private static string CurrentRule()
        {
            foreach (var data in Focus.InstancesOf("GameData"))
            {
                var rule = data.Obj("ActiveModifier");
                if (!rule.IsNull && rule.IsLive) return Displays.Rule(rule);
            }
            return null;
        }

        /// <summary>"1st Grade", from the question display or the subject board.</summary>
        private static string CurrentGrade()
        {
            foreach (var cls in new[] { "WBP_QuestionTextWidget_C", "WBP_PickSubjectWidget_C" })
            {
                var w = Focus.Shown(cls);
                if (w.IsNull) continue;
                foreach (var t in Focus.TextsIn(w, true))
                    if (t.Name.StartsWith("GradeText", StringComparison.Ordinal))
                    {
                        string s = TextUtil.ForSpeech(Widgets.OwnText(t));
                        if (!string.IsNullOrEmpty(s)) return s;
                    }
            }
            return null;
        }
    }
}
