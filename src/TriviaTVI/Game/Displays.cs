using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using TriviaTVI.UE;
using TriviaTVI.Ui;

namespace TriviaTVI.Game
{
    /// <summary>
    /// What the studio display shows between the questions: the grade coming up, the
    /// score table after a round, a party rule, how a game ended. Nothing there can be
    /// focused, so it is spoken as it comes up, after the line being said. The display
    /// names the widget it shows (StudioDisplayWidget.CurrentWidget).
    /// </summary>
    internal static class Displays
    {
        private static readonly Dictionary<IntPtr, (string key, DateTime since, bool said)> Seen = new Dictionary<IntPtr, (string, DateTime, bool)>();
        private static List<string> _last = new List<string>();

        public static void Reset()
        {
            Seen.Clear();
            _last.Clear();
        }

        public static void Tick()
        {
            foreach (var display in Focus.InstancesOf("StudioDisplayWidget"))
            {
                var w = display.Obj("CurrentWidget");
                bool up = !w.IsNull && w.IsLive && Widgets.IsShown(w) && w != Screens.Root && w != Pages.Open;
                var lines = up ? LinesOf(w) : new List<string>();
                string key = up ? w.P.ToString("X") + "|" + string.Join("|", lines) : "";
                if (!Seen.TryGetValue(display.P, out var was) || was.key != key)
                {
                    Seen[display.P] = (key, DateTime.Now, false);
                    continue;
                }
                // Numbers count up and tables fill in row by row: read once they hold still.
                if (was.said || (DateTime.Now - was.since).TotalMilliseconds < 700) continue;
                Seen[display.P] = (key, was.since, true);
                if (lines.Count == 0) continue;
                Log.Info($"display {w.ClassName}: {string.Join(" | ", lines)}");
                // A new game: the classmates are introduced anew.
                if (w.ClassName == "WBP_GameSetup_C") Introduced.Clear();
                if (w.ClassName == "WBP_GradeIntro_C") Score.InGame = true;
                if (!Spoken.Contains(w.ClassName)) continue;
                _last = lines;
                string text = TextUtil.Sentences(lines);
                // The classmate's card comes back with every question of the grade.
                if (w.ClassName == "WBP_ClassmateProfileScreen_C" && !Introduced.Add(text)) continue;
                if (text == _lastText && (DateTime.Now - _lastAt).TotalSeconds < 20) continue;
                _lastText = text;
                _lastAt = DateTime.Now;
                Speech.Add(text);
            }
        }

        private static readonly HashSet<string> Introduced = new HashSet<string>();
        private static string _lastText;
        private static DateTime _lastAt;

        /// <summary>Screens spoken as they come up; the others have readers of their own, or say nothing new.</summary>
        private static readonly HashSet<string> Spoken = new HashSet<string>
        {
            "WBP_GradeIntro_C", "WBP_CurrentScoreWidget_New_C", "WBP_WinLoseScreen_C", "WBP_ModifierExplanationScreen_C",
            "WBP_ClassmateProfileScreen_C",
        };

        /// <summary>What the display showed last, for the reading keys when nothing else is up.</summary>
        public static List<string> Lines() => new List<string>(_last);

        private static List<string> LinesOf(UObj w)
        {
            switch (w.ClassName)
            {
                case "WBP_CurrentScoreWidget_New_C": return Standings(w);
                case "WBP_ModifierExplanationScreen_C":
                    // The host explains it aloud, over a little animation.
                    string rule = Boards.TextIn(w, "ModifierName"), more = Rule(w.Obj("Modifier"));
                    return new List<string> { "Special rule: " + rule, more == rule ? null : more }.Where(s => !string.IsNullOrEmpty(s)).ToList();
                // The classmate who sits beside the players this grade, and the subject they are best at.
                case "WBP_ClassmateProfileScreen_C":
                    string subject = string.Join(" ", new[] { Boards.TextIn(w, "SubjectText1"), Boards.TextIn(w, "SubjectText2") }.Where(s => !string.IsNullOrEmpty(s)));
                    return Distinct(new[] { TextUtil.Join(Boards.TextIn(w, "NameTag"), subject, Boards.TextIn(w, "GradeText")) });
                case "WBP_GradeIntro_C":
                    return Distinct(new[] { Boards.TextIn(w, "GradeText"), Boards.TextIn(w, "Points") });
                default: return Distinct(Focus.Strings(w));
            }
        }

        /// <summary>The score table: "Place 1, Academic Figure, 300 points".</summary>
        private static List<string> Standings(UObj w)
        {
            var rows = new List<(int place, string text)>();
            // Up to three players stand side by side as their desks, more are listed in rows.
            foreach (var row in Focus.Descendants(w, false))
            {
                if (!row.IsA("AvatarWidget")) continue;
                string name = Boards.TextIn(row, "Name");
                if (string.IsNullOrEmpty(name))
                    name = string.Join(" ", new[] { Boards.TextIn(row, "FirstName"), Boards.TextIn(row, "LastName") }.Where(s => !string.IsNullOrEmpty(s)));
                if (string.IsNullOrEmpty(name)) continue;
                string score = Boards.TextIn(row, "PlayerScore_1") ?? Boards.TextIn(row, "PlayerScore"), place = Boards.TextIn(row, "PlaceBadgeText");
                rows.Add((int.TryParse(place?.TrimEnd('.'), out int p) ? p : 99, TextUtil.Join(string.IsNullOrEmpty(place) ? null : "Place " + place.TrimEnd('.'),
                    name.TrimEnd(',', ' '), string.IsNullOrEmpty(score) ? null : score + " points")));
            }
            if (rows.Count == 1) return new List<string> { System.Text.RegularExpressions.Regex.Replace(rows[0].text, @"^Place \d+, ", "") };
            // The desks stand with the first place in the middle.
            return rows.Count > 0 ? rows.OrderBy(r => r.place).Select(r => r.text).ToList() : Distinct(Focus.Strings(w));
        }

        /// <summary>What a party rule means, in the game's words.</summary>
        public static string Rule(UObj modifier) => modifier.IsNull ? null : TextUtil.ForSpeech(modifier.Str("Description"));

        private static List<string> Distinct(IEnumerable<string> texts)
        {
            var list = new List<string>();
            foreach (var t in texts) if (!string.IsNullOrEmpty(t) && !list.Contains(t)) list.Add(t);
            return list;
        }
    }
}
