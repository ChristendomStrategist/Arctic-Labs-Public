using System;
using System.Collections.Generic;
using System.Linq;
using TriviaTVI.UE;
using TriviaTVI.Ui;

namespace TriviaTVI.Game
{
    /// <summary>
    /// The menu pages drawn on the studio display whose texts alone do not say what
    /// they mean: tables without their headings, pictures of locks, icons, tabs
    /// marked only by a colour. Each gets its title from the sign over the display,
    /// a label per item, the state of that item (locked, new, in use), and the line
    /// saying how the list is sorted or filtered and which keys change that.
    /// </summary>
    internal static class Boards
    {
        // ---- titles -------------------------------------------------------------------

        private static readonly HashSet<string> Signed = new HashSet<string>
        {
            "WBP_LeaderboardOverview_C", "WBP_LeaderboardDetail_C", "WBP_AchievementView_C", "WBP_Classmates_C",
            "WBP_AvatarConfigSelectionScreen_C", "WBP_AvatarConfigDetailScreen_C", "WBP_DeskCustomizer_C",
            "WBP_IconPicker_Screen_C", "WBP_AvatarTitlePicker_Screen_C", "WBP_ProgressionCarouselContainer_C",
        };

        /// <summary>The page is titled by the sign over the display ("Report Card").</summary>
        public static bool TitledBySign(UObj root) => Signed.Contains(root.ClassName);

        // ---- sorting, filters, tabs -------------------------------------------------------

        /// <summary>"Sorted by Grade", "Showing Locked": the column or tab that is lit, or null.</summary>
        public static string Tab(UObj root)
        {
            switch (root.ClassName)
            {
                case "WBP_LeaderboardOverview_C":
                    return Say("Sorted by ", Pick(root, root.Int("ActiveFilter"), "GradeText", "StreakText", "PointsText"));
                case "WBP_AchievementView_C":
                    return Say("Showing ", Pick(root, root.Int("ActiveFilter"), "AllText", "UnlockedText", "LockedText"));
                case "WBP_IconPicker_Screen_C":
                    return Say("Order: ", Pick(root, root.Int("CurrentSortingType"), "AlphabeticalText", "RecentlyUnlockedText"));
            }
            return null;
        }

        /// <summary>"Q and E change the order", for the pages that have tabs.</summary>
        public static string TabKeys(UObj root)
        {
            string what;
            switch (root.ClassName)
            {
                case "WBP_LeaderboardOverview_C":
                case "WBP_IconPicker_Screen_C": what = "change the order"; break;
                case "WBP_AchievementView_C": what = "change what is shown"; break;
                default:
                    if (!IsOptionsPage(root)) return null;
                    what = "switch tabs";
                    break;
            }
            string l = Bindings.Name("TabLeft"), r = Bindings.Name("TabRight");
            return l == null || r == null ? null : $"{l} and {r} {what}";
        }

        public static bool IsOptionsPage(UObj root) =>
            root.ClassName.StartsWith("WBP_Options", StringComparison.Ordinal) && !Focus.Shown("WBP_Options_C").IsNull;

        private static string Say(string before, string what) => string.IsNullOrEmpty(what) ? null : before + what;

        private static string Pick(UObj root, int index, params string[] names) =>
            index >= 0 && index < names.Length ? TextIn(root, names[index]) : null;

        // ---- items ------------------------------------------------------------------------

        /// <summary>What is said for a focused item in place of its texts, or null for the usual reading.</summary>
        public static List<string> Label(UObj item, UObj leaf)
        {
            var row = Up(item, "LeaderboardEntryWidget");
            if (!row.IsNull) return ReportRow(row);
            var slide = Up(item, "ProgressionSlide");
            if (!slide.IsNull) return ProgressSlide(slide);
            if (item.IsA("AchievementWidget")) return Achievement(item);
            if (item.ClassName == "WBP_IconSingleItem_C") return Icon(item);
            if (item.IsA("OptionControlBindingWidget")) return ControlRow(item);
            foreach (var w in new[] { item, leaf })
            {
                var list = Up(w, "WBP_TitlePickerCarousel_C");
                if (list.IsNull) list = Up(w, "WBP_TitlePickerCarousel_Inverted_C");
                if (!list.IsNull) return TitleWord(list);
            }
            return null;
        }

        /// <summary>The place in a list when the widgets around the item do not tell it.</summary>
        public static string Position(UObj item, UObj leaf)
        {
            foreach (var w in new[] { item, leaf })
            {
                var list = Up(w, "Carousel");
                if (!list.IsNull) return Labels.CarouselPosition(list);
            }
            var dialog = Up(item, "UserDialogWidget");
            if (dialog.IsNull) return null;
            // Yes and No sit in boxes of their own, side by side.
            var buttons = Focus.Descendants(dialog, false).Where(d => d.IsA("BasicButton")).ToList();
            int i = buttons.IndexOf(item);
            return i >= 0 && buttons.Count > 1 ? (i + 1) + " of " + buttons.Count : null;
        }

        /// <summary>
        /// What the item belongs to, said when it changes: the icon's category, the
        /// heading over a group of options, which of the two words of a title.
        /// </summary>
        public static string Group(UObj root, UObj item, UObj leaf)
        {
            if (item.IsNull) return null;
            var cat = Up(item, "WBP_IconCategory_C");
            if (!cat.IsNull) return TextIn(cat, "CategoryTitle");
            foreach (var w in new[] { item, leaf })
            {
                if (!Up(w, "WBP_TitlePickerCarousel_C").IsNull) return "First word";
                if (!Up(w, "WBP_TitlePickerCarousel_Inverted_C").IsNull) return "Second word";
            }
            return root.ClassName.StartsWith("WBP_Options", StringComparison.Ordinal) ? Heading(root, item) : null;
        }

        /// <summary>The nearest heading above an option ("Game Control Mappings").</summary>
        private static string Heading(UObj root, UObj item)
        {
            for (var w = item; !w.IsNull && w != root; )
            {
                var panel = w.Obj("Slot").Obj("Parent");
                if (panel.IsNull)
                {
                    // The root of a user widget: go on from the user widget itself.
                    var owner = w.Outer.Outer;
                    if (owner.IsNull || !owner.IsA(Widgets.UserWidgetClass)) return null;
                    w = owner;
                    continue;
                }
                var kids = Widgets.Children(panel);
                for (int i = kids.IndexOf(w) - 1; i >= 0; i--)
                {
                    if (!kids[i].IsA("TextBlock") || !Widgets.IsShown(kids[i])) continue;
                    if (kids[i].Name.IndexOf("Title", StringComparison.OrdinalIgnoreCase) < 0) continue;
                    string s = TextUtil.ForSpeech(Widgets.OwnText(kids[i]));
                    if (!string.IsNullOrEmpty(s)) return s;
                }
                w = panel;
            }
            return null;
        }

        /// <summary>What the game shows with a picture on the item: a padlock, a "new" badge, greyed out.</summary>
        public static List<string> States(UObj item, UObj leaf)
        {
            var list = new List<string>();
            if (item.IsNull) return list;
            if (item.IsA("OptionControlBindingWidget") && item.Bool("bIsLocked")) list.Add("locked, cannot be changed");
            else if (item.IsA("MultiStateNavUserWidget") && item.Int("State") == 1 || !Widgets.IsEnabled(item)
                     || leaf.IsA("NavButton") && !Widgets.IsEnabled(leaf)) list.Add("unavailable");
            var data = UnlockableOf(item);
            if (!data.IsNull && !item.IsA("AchievementWidget"))
            {
                // The icon picker draws no padlocks: every icon in it can be taken.
                if (item.ClassName != "WBP_IconSingleItem_C" && Locked(data)) list.Add("locked");
                else if (Flag(data, "IsNew")) list.Add("new");
            }
            if (!list.Contains("new") && !list.Contains("locked") && HasNewBadge(item)) list.Add("new");
            return list;
        }

        /// <summary>The item is behind a padlock: Enter does nothing on it.</summary>
        public static bool IsLocked(UObj item)
        {
            if (item.IsNull) return false;
            if (item.IsA("OptionControlBindingWidget")) return item.Bool("bIsLocked");
            var data = UnlockableOf(item);
            return !data.IsNull && item.IsA("ClassmateButton") && Locked(data);
        }

        private static UObj UnlockableOf(UObj item)
        {
            foreach (var name in new[] { "ClassmateData", "Data", "IconData" })
            {
                if (item.Prop(name) == null) continue;
                var o = item.Obj(name);
                if (!o.IsNull && o.IsA("UnlockableDataAsset")) return o;
            }
            return UObj.Null;
        }

        private static bool Locked(UObj unlockable) => !Flag(unlockable, "IsUnlocked", true);

        private static bool Flag(UObj o, string fn, bool otherwise = false)
        {
            var ctx = Player.Controller;
            if (o.IsNull || ctx.IsNull) return otherwise;
            try { return o.Call(fn, ctx) is bool b ? b : otherwise; }
            catch (Exception ex) { Log.WarnOnce("flag" + fn + o.ClassName, $"{o.ClassName}.{fn}: {ex.Message}"); return otherwise; }
        }

        private static bool HasNewBadge(UObj item)
        {
            foreach (var d in Focus.Descendants(item, false))
                if (d.ClassName == "WBP_NewItemWidget_C" && !Focus.FirstOf(d, "Image").IsNull) return true;
            return false;
        }

        // ---- one label per kind of item ---------------------------------------------------

        /// <summary>"Academic Figure, place 1, Grade none, Streak 0, Points 0".</summary>
        private static List<string> ReportRow(UObj row)
        {
            var parts = new List<string>();
            var button = row.Obj("WBP_MainMenuButton_Chunky");
            if (!button.IsNull) parts.AddRange(Focus.Strings(button));
            string place = TextIn(row, "Position");
            if (!string.IsNullOrEmpty(place)) parts.Add("place " + place.TrimEnd('.'));
            var root = Up(row, "LeaderboardOverview");
            foreach (var (text, head, word) in new[] { ("GradeText", "GradeText", "Grade"), ("StreakText", "StreakText", "Streak"), ("TotalPoitnsText", "PointsText", "Points") })
            {
                string v = TextIn(row, text);
                if (string.IsNullOrEmpty(v)) continue;
                string h = root.IsNull ? null : TextIn(root, head);
                parts.Add((string.IsNullOrEmpty(h) ? word : h) + " " + None(v));
            }
            return parts;
        }

        /// <summary>"Gameplay Left, key Left": what the key is drawn as may be a picture.</summary>
        public static List<string> ControlRow(UObj row)
        {
            string key = Bindings.KeyOfRow(row);
            var parts = new List<string>
            {
                TextIn(row, "OptionNameText"),
                key == null ? "no key" : row.Bool("bIsKeyboard") ? "key " + key : key,
            };
            // "Change?", on the row that is focused.
            var hint = row.Obj("HintText");
            if (!hint.IsNull && Widgets.IsShown(hint) && !row.Bool("bIsLocked")) parts.Add(TextIn(row, "HintText"));
            parts.RemoveAll(string.IsNullOrEmpty);
            return parts;
        }

        /// <summary>A dash stands for "nothing yet".</summary>
        private static string None(string v) => v == "-" || v == "–" || v == "—" ? "none" : v;

        private static List<string> Achievement(UObj w)
        {
            var parts = new List<string> { TextIn(w, "Title"), Flag(w.Obj("AchievementData"), "IsUnlocked") ? "unlocked" : "locked", TextIn(w, "Desc")?.TrimEnd('.') };
            parts.RemoveAll(string.IsNullOrEmpty);
            return parts;
        }

        private static List<string> Icon(UObj w)
        {
            var parts = new List<string>();
            var data = w.Obj("IconData");
            string title = data.IsNull ? null : TextUtil.ForSpeech(data.Str("Title"));
            if (string.IsNullOrEmpty(title) && !data.IsNull) title = TextUtil.Humanize(data.Str("ID"));
            parts.Add(string.IsNullOrEmpty(title) ? "Icon" : title);
            var box = w.Obj("AlreadyInUseBox");
            if (!box.IsNull && Widgets.IsShown(box)) parts.Add(Sentence(TextIn(w, "AlreadyInUseText")) ?? "already in use");
            return parts;
        }

        /// <summary>The chosen word of a title; the list shows its neighbours too.</summary>
        private static List<string> TitleWord(UObj list)
        {
            var root = Up(list, "WBP_AvatarTitlePicker_Screen_C");
            bool first = list.ClassName == "WBP_TitlePickerCarousel_C";
            var data = root.IsNull ? UObj.Null : root.Obj(first ? "CurrentNameBeginning" : "CurrentNameEnding");
            string word = data.IsNull ? null : TextUtil.ForSpeech(data.Str("Title"));
            if (string.IsNullOrEmpty(word))
            {
                var slide = list.Obj("ActiveSlide");
                word = slide.IsNull ? null : string.Join(" ", Focus.Strings(slide));
            }
            if (string.IsNullOrEmpty(word)) return null;
            var parts = new List<string> { word };
            var used = root.IsNull ? UObj.Null : root.Obj("AlreadyInUseWrapper");
            if (!used.IsNull && Widgets.IsShown(used)) parts.Add(Sentence(TextIn(root, "AlreadyInUseText")) ?? "already in use");
            return parts;
        }

        /// <summary>"Kai Surfs Up!, Kindergarten Set, locked, 1,500 points needed".</summary>
        private static unsafe List<string> ProgressSlide(UObj slide)
        {
            var set = SetOf(slide, "PointsToUnlockData", out int points);
            if (set.IsNull) return null;
            var parts = new List<string> { TextUtil.ForSpeech(set.Str("Title")), TextUtil.ForSpeech(set.Str("Tag")) };
            if (Flag(set, "IsUnlocked")) parts.Add("unlocked");
            else
            {
                parts.Add("locked");
                var active = slide.Obj("PointsGrp_Active");
                string now = TextIn(slide, "CurrentPoints");
                string need = points.ToString("N0", System.Globalization.CultureInfo.InvariantCulture);
                parts.Add(!active.IsNull && Widgets.IsShown(active) && !string.IsNullOrEmpty(now) && now != need
                    ? $"{now} of {need} points" : $"needs {need} points");
            }
            parts.RemoveAll(string.IsNullOrEmpty);
            return parts;
        }

        /// <summary>FPointsToUnlockSet { int32 PointsToUnlock; ProgressionSet* }.</summary>
        private static unsafe UObj SetOf(UObj w, string prop, out int points)
        {
            points = 0;
            var p = w.Prop(prop);
            if (p == null || p.Struct.IsNull) return UObj.Null;
            var n = Reflect.FindProp(p.Struct, "PointsToUnlock");
            var s = Reflect.FindProp(p.Struct, "ProgressionSet");
            if (n == null || s == null) return UObj.Null;
            byte* at = (byte*)w.P + p.Offset;
            points = *(int*)(at + n.Offset);
            return Values.ReadObject((IntPtr)(at + s.Offset), s);
        }

        // ---- whole pages ------------------------------------------------------------------

        /// <summary>
        /// The texts of a page that are not its focused item, or null for the usual
        /// reading of every text. 'full' lists the items as well (read the whole screen).
        /// </summary>
        public static List<string> Lines(UObj root, bool full)
        {
            var lines = new List<string>();
            switch (root.ClassName)
            {
                case "WBP_LeaderboardOverview_C":
                    Add(lines, Tab(root));
                    if (full) foreach (var w in root.ObjArray("AllWidgets")) if (Live(w)) Add(lines, string.Join(", ", ReportRow(w)));
                    return lines;
                case "WBP_AchievementView_C":
                    Add(lines, Tab(root));
                    if (!root.Obj("NotUnlockedYetGrp").IsNull && Widgets.IsShown(root.Obj("NotUnlockedYetGrp"))) Add(lines, TextIn(root, "NothingUnlocked"));
                    if (full) foreach (var w in root.ObjArray("AllWidgets")) if (Live(w)) Add(lines, string.Join(", ", Achievement(w)));
                    return lines;
                case "WBP_IconPicker_Screen_C":
                    Add(lines, Tab(root));
                    if (full)
                        foreach (var d in Focus.Descendants(root, false))
                        {
                            if (d.ClassName == "WBP_IconCategory_C") Add(lines, TextIn(d, "CategoryTitle"));
                            else if (d.ClassName == "WBP_IconSingleItem_C") Add(lines, string.Join(", ", Icon(d).Concat(States(d, d))));
                        }
                    return lines;
                case "WBP_AvatarTitlePicker_Screen_C":
                    Add(lines, string.Join(" ", new[] { "CurrentNameBeginning", "CurrentNameEnding" }
                        .Select(n => root.Obj(n)).Where(d => !d.IsNull).Select(d => TextUtil.ForSpeech(d.Str("Title")))));
                    return lines;
                case "WBP_DeskCustomizer_C":
                    if (full)
                        foreach (var n in new[] { "WBP_DeskFrameCarousel", "WBP_DeskCoverCarousel", "WBP_DeskDecorationCarousel" })
                        {
                            var c = root.Obj(n);
                            if (!c.IsNull) Add(lines, Labels.Special(c, c) is string s ? TextUtil.ForSpeech(c.Str("FrameName")) + ": " + s : null);
                        }
                    return lines;
                case "WBP_ProgressionCarouselContainer_C":
                    if (full)
                        foreach (var d in Focus.Descendants(root, false))
                            if (d.IsA("ProgressionSlide") && ProgressSlide(d) is List<string> p) Add(lines, string.Join(", ", p));
                    return lines;
                case "WBP_Classmates_C": return ReportCardOfClassmate(root, full);
                case "WBP_LeaderboardDetail_C": return ReportCard(root);
                case "WBP_ProgressionSetDetailView_C": return SetContents(root);
                case "WBP_CreditsView_C": return Credits(root);
                case "WBP_UserKeyDialog_C": return KeyDialog(root);
                case "WBP_PlayerChooseSubjectWidget_C":
                case "WBP_PlayerTurnWidget_C": return Turn(root);
                case "WBP_FinishedScreenWidget_C": return root.Bool("bCreditsDone") ? null : ShortCredits(root.Obj("WBP_ShortendedCreditsWidget"));
                case "WBP_SumUpPlayerPoints_C": return SumUp(root);
                case "WBP_UnlockedItemView_C":
                    // Goes on by itself to the next thing the set gives, under another heading:
                    // "New Classmate:", then "New Desk Parts:".
                    Add(lines, TextIn(root, "SetTag"));
                    Add(lines, (TextIn(root, "Title")?.TrimEnd(':', ' ') ?? "New") + ": " + string.Join(", ", SetItems(root)));
                    return lines;
                case "WBP_UnlockedSetCompleteView_C":
                    if (SetItems(root) is List<string> got && got.Count > 0) Add(lines, "Unlocked: " + string.Join(", ", got));   // an open padlock beside the list
                    return lines;
                case "WBP_AddPointsUI_C":
                    // The bar is still filling when the screen comes up: where it will stop, not where it is.
                    Add(lines, TextIn(root, "Tag"));
                    if (root.Float("CurrentMaxValue") > 0) Add(lines, $"{Number(root.Float("CurrentTotal"))} of {Number(root.Float("CurrentMaxValue"))} points");
                    return lines;
            }
            return null;
        }

        private static string Number(double n) => Math.Round(n).ToString("N0", System.Globalization.CultureInfo.InvariantCulture);

        /// <summary>
        /// After a game everyone's points are added up one after the other, and multiplied
        /// in Exam mode: said as one sum, not as the numbers flying by.
        /// </summary>
        private static List<string> SumUp(UObj root)
        {
            var lines = new List<string>();
            // The screen's own list gets shorter as each player's points are added.
            var players = Score.AllPlayers();
            if (players.Count == 0) players = root.ObjArray("Players").Where(p => !p.IsNull && p.IsLive).ToList();
            if (players.Count == 0) return lines;
            double sum = players.Sum(p => (double)(Score.Total(p) ?? 0));
            string s = "Points of this game: " + (players.Count == 1 ? Number(sum)
                : string.Join(", ", players.Select(p => Score.NameOf(p) + " " + Number(Score.Total(p) ?? 0))) + ", together " + Number(sum));
            var times = root.Obj("MultiplyWidget");
            float factor = times.IsNull || !times.IsLive ? 1 : times.Float("Factor");
            if (factor > 1) s += $". Times {factor.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture)} in Exam mode: {Number(sum * factor)}";
            lines.Add(s);
            return lines;
        }

        /// <summary>"Choice 1 | Copy Cheat. Press any button you like or Escape to cancel.": the key is a picture in the sentence.</summary>
        private static List<string> KeyDialog(UObj root)
        {
            var lines = new List<string>();
            foreach (var d in Focus.Descendants(root, false))
            {
                if (d.IsA("HorizontalBox"))
                {
                    var words = new List<string>();
                    foreach (var c in Widgets.Children(d))
                        if (Widgets.IsShown(c)) words.Add(c.IsA("InputIconWidget") ? Bindings.IconKey(c) ?? Bindings.Name("UICancel") : TextUtil.ForSpeech(Widgets.OwnText(c)));
                    Add(lines, string.Join(" ", words.Where(w => !string.IsNullOrEmpty(w))));
                }
                else if (d.IsA("TextBlock") && !d.Obj("Slot").Obj("Parent").IsA("HorizontalBox") && Owner(d) == root) Add(lines, Widgets.OwnText(d));
            }
            return lines;
        }

        private static bool Live(UObj w) => !w.IsNull && w.IsLive && Widgets.IsShown(w);

        private static void Add(List<string> lines, string s)
        {
            s = TextUtil.ForSpeech(s);
            if (!string.IsNullOrEmpty(s)) lines.Add(s);
        }

        /// <summary>
        /// The card beside the classmates shows the one last opened with Enter, not
        /// the one the focus is on, so it says whose it is.
        /// </summary>
        private static List<string> ReportCardOfClassmate(UObj root, bool full)
        {
            var lines = new List<string>();
            if (full)
                foreach (var d in Focus.Descendants(root, false))
                    if (d.IsA("ClassmateButton")) Add(lines, string.Join(", ", new[] { TextIn(d, "ClassmateName") }.Concat(States(d, d))));
            var card = root.Obj("DetailWidget");
            if (card.IsNull || !Widgets.IsShown(card)) return lines;
            var body = Screens.GenericLines(card, null, full ? 60 : 14, full ? 4000 : 700);
            string name = TextIn(card, "Name");
            body.RemoveAll(l => l == name || l == TextIn(card, "Name_Shadow"));
            if (body.Count == 0) return lines;
            if (!string.IsNullOrEmpty(name)) Add(lines, name + "'s report card:");
            lines.AddRange(body);
            return lines;
        }

        /// <summary>A desk's report card: grade, subjects, then the statistics.</summary>
        private static List<string> ReportCard(UObj root)
        {
            var lines = new List<string>();
            var who = root.Obj("WBP_ScoreAvatarWidget_Big");
            if (!who.IsNull) Add(lines, string.Join(" ", new[] { TextIn(who, "FirstName"), TextIn(who, "LastName") }.Where(s => !string.IsNullOrEmpty(s))));
            bool locked = Shown(root, "ScaleBox_Lock");
            string grade = TextIn(root, "OverallGradeText");
            Add(lines, "Overall grade: " + (locked || string.IsNullOrEmpty(grade) ? "locked" : None(grade)));
            string right = TextIn(root, "CorrectAnswersText"), total = TextIn(root, "TotalQuestionsText");
            if (!string.IsNullOrEmpty(total)) Add(lines, $"Correct answers: {right?.TrimEnd('/', ' ')} of {total.TrimStart('/', ' ')}");
            var rows = Focus.Descendants(root, false).ToList();
            var said = new HashSet<string>(lines);
            foreach (var d in rows)
            {
                if (!d.IsA("SubjectLeaderboardEntry")) continue;
                string g = TextIn(d, "Grade"), c = TextIn(d, "CorrectAnswersText"), t = TextIn(d, "TotalAnswersText");
                Add(lines, $"{TextIn(d, "StageName")}: {(Shown(d, "ScaleBox_Lock") || string.IsNullOrEmpty(g) ? "locked" : "grade " + None(g))}, {c?.TrimEnd('/', ' ')} of {t?.TrimStart('/', ' ')} correct");
            }
            // What is left are captions ("Answer 10 questions to unlock your grades") and the statistics.
            foreach (var d in rows)
            {
                if (d.ClassName == "WBP_StatLeaderboardEntry_C") Add(lines, TextIn(d, "Title")?.TrimEnd(':') + ": " + None(TextIn(d, "Value") ?? "-"));
                else if (d.IsA("TextBlock") && Owner(d) == root)
                {
                    string n = d.Name;
                    if (n == "OverallGradeText" || n == "CorrectAnswersText" || n == "TotalQuestionsText") continue;
                    string s = TextUtil.ForSpeech(Widgets.OwnText(d));
                    if (!string.IsNullOrEmpty(s) && s.Length > 1 && said.Add(s)) Add(lines, s);
                }
            }
            return lines;
        }

        private static List<string> SetItems(UObj root) => Focus.Descendants(root, false).Where(d => d.ClassName == "WBP_UnlockedSetListItem_C")
            .Select(d => TextIn(d, "ItemText")).Where(s => !string.IsNullOrEmpty(s)).ToList();

        /// <summary>
        /// The points and unlock screens after a game go on by themselves: their texts are
        /// watched all the time, and Continue greying out in between is not news.
        /// </summary>
        public static bool RunsByItself(UObj root) => root.ClassName == "WBP_AddPointsUI_C" || root.ClassName == "WBP_UnlockedItemView_C";

        /// <summary>What a set of the Permanent Record gives: "Kai", "Octopus Sushi Desk".</summary>
        private static List<string> SetContents(UObj root)
        {
            var lines = new List<string>();
            foreach (var d in Focus.Descendants(root, false))
            {
                if (d.ClassName != "WBP_UnlockedSetListItem_C") continue;
                string s = string.Join(" ", new[] { TextIn(d, "PrefixText"), TextIn(d, "ItemText") }.Where(x => !string.IsNullOrEmpty(x)));
                var data = d.Obj("Data");
                if (!data.IsNull) s += Locked(data) ? ", locked" : ", unlocked";
                Add(lines, s);
            }
            return lines;
        }

        /// <summary>
        /// "Positive Greaser, choose a subject. P1", or with a party rule's teams
        /// "Positive Greaser team, choose a subject. Positive Greaser P1 and Nice Mom P3":
        /// the team is drawn as its players' icons, with "P1" and "P3" under them.
        /// </summary>
        private static List<string> Turn(UObj root)
        {
            var lines = new List<string>();
            string name = TextIn(root, "PlayerNameText"), what = null;
            // The class has no variable for this text.
            foreach (var d in Focus.Descendants(root, false))
                if (d.Name == "TurnText") { what = TextUtil.ForSpeech(Widgets.OwnText(d)); break; }
            if (string.IsNullOrEmpty(name) || string.IsNullOrEmpty(what)) return null;
            var group = root.Obj("Team_Grp");
            bool team = !group.IsNull && Widgets.IsShown(group);
            string divider = TextIn(root, team ? "Divider_Team" : "Divider");
            Add(lines, name + (string.IsNullOrEmpty(divider) ? ", " : char.IsLetter(divider[0]) ? " " + divider + " " : divider + " ") + what);
            if (!team) { Add(lines, TextIn(root, "PlayerIndex")); return lines; }
            var players = Score.AllPlayers();
            var who = new List<string>();
            foreach (var t in Focus.TextsIn(root.Obj("PlayerIndexGroupBox"), true))
            {
                string p = TextUtil.ForSpeech(Widgets.OwnText(t));
                if (string.IsNullOrEmpty(p)) continue;
                string called = p.Length > 1 && int.TryParse(p.Substring(1), out int n) && n >= 1 && n <= players.Count ? Score.NameOf(players[n - 1]) : null;
                who.Add(called == null ? p : called + " " + p);
            }
            // A team of one has its "P2" where a single player has it.
            if (who.Count == 0) who.Add(TextIn(root, "PlayerIndex"));
            Add(lines, who.Count < 2 ? string.Join("", who) : string.Join(", ", who.Take(who.Count - 1)) + " and " + who[who.Count - 1]);
            return lines;
        }

        /// <summary>"Hosts: Claudia, Theodore", on the credits after a game.</summary>
        private static List<string> ShortCredits(UObj credits)
        {
            var lines = new List<string>();
            if (credits.IsNull) return lines;
            string heading = null;
            var names = new List<string>();
            void Flush()
            {
                if (names.Count > 0) Add(lines, (heading == null ? "" : heading + ": ") + string.Join(", ", names));
                names.Clear();
            }
            foreach (var t in Focus.TextsIn(credits, true))
            {
                string s = TextUtil.ForSpeech(Widgets.OwnText(t));
                if (string.IsNullOrEmpty(s) || s == "Credits") continue;
                if (t.Name == "EntryText") { names.Add(s); continue; }
                Flush();
                heading = s;
            }
            Flush();
            return lines;
        }

        /// <summary>The credits as they roll, read from the widgets: "Producer: Name".</summary>
        private static List<string> Credits(UObj root)
        {
            var lines = new List<string>();
            var body = root.Obj("WBP_ExtendedCredits");
            if (body.IsNull) return lines;
            string role = null;
            void Walk(UObj w, int depth)
            {
                if (w.IsNull || depth > 60 || !Widgets.IsShown(w)) return;
                if (w.ClassName == "WBP_CreditsNameRoleSet_C")
                {
                    string r = TextIn(w, "RoleTitle"), n = TextIn(w, "creditName");
                    if (!string.IsNullOrEmpty(r)) role = r;
                    Add(lines, string.IsNullOrEmpty(n) ? r : string.IsNullOrEmpty(role) ? n : role + ": " + n);
                    return;
                }
                if (w.IsA("TextBlock") || w.IsA("RichTextBlock"))
                {
                    role = null;
                    string s = TextUtil.ForSpeech(Widgets.OwnText(w));
                    if (!string.IsNullOrEmpty(s) && (lines.Count == 0 || lines[lines.Count - 1] != s)) lines.Add(s);
                    return;
                }
                foreach (var c in Widgets.Children(w)) Walk(c, depth + 1);
            }
            Walk(body, 0);
            return lines;
        }

        // ---- helpers ----------------------------------------------------------------------

        /// <summary>The nearest widget of a class at or around w.</summary>
        public static UObj Up(UObj w, string cls)
        {
            for (var o = w; !o.IsNull; o = o.Outer) if (o.IsA(cls)) return o;
            return UObj.Null;
        }

        /// <summary>The user widget a widget was designed in.</summary>
        private static UObj Owner(UObj w)
        {
            for (var o = w.Outer; !o.IsNull; o = o.Outer) if (o.IsA(Widgets.UserWidgetClass)) return o;
            return UObj.Null;
        }

        private static bool Shown(UObj w, string prop)
        {
            var o = w.Obj(prop);
            return !o.IsNull && Widgets.IsShown(o);
        }

        /// <summary>The text of a named text block of a widget, shown or not.</summary>
        public static string TextIn(UObj w, string prop)
        {
            if (w.IsNull) return null;
            var t = w.Obj(prop);
            return t.IsNull ? null : TextUtil.ForSpeech(Widgets.OwnText(t));
        }

        /// <summary>"ALREADY IN USE" as words: a synthesizer may spell capitals out.</summary>
        private static string Sentence(string s)
        {
            if (string.IsNullOrEmpty(s)) return null;
            return s.Any(char.IsLower) ? s : s.ToLowerInvariant();
        }
    }
}
