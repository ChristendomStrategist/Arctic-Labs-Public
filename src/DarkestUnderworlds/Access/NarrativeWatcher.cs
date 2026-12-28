using System;
using System.Collections.Generic;
using System.Text;
using Godot;

namespace DarkestUnderworlds.Access
{
    /// <summary>
    /// Reads the story as it arrives. Every paragraph the game adds to a narrative panel is a
    /// new RichTextLabel ("T n", "Q n" quotes, "C n" your echoed choice) that fades in; the
    /// responses are ResponseButtons ("R n") that fade in afterwards. Each is spoken once, when
    /// it becomes visible, so the timing follows what a sighted player sees.
    /// </summary>
    internal static class NarrativeWatcher
    {
        private static readonly HashSet<ulong> Done = new HashSet<ulong>();
        private static readonly Dictionary<ulong, double> FirstSeen = new Dictionary<ulong, double>();
        private static readonly List<Node> ChoiceBatch = new List<Node>();
        private static double _batchStart;
        private static bool _textPending;
        private static Node _play;
        private static string _lastSidebar = "";
        private static string _lastNote = "";
        private static double _clock;

        /// <summary>The most recent paragraph spoken, for "read last" keys.</summary>
        public static Node LastText { get; private set; }

        public static void Reset()
        {
            Done.Clear();
            FirstSeen.Clear();
            ChoiceBatch.Clear();
            Waiting.Clear();
            _lastSidebar = "";
            _lastNote = "";
            LastText = null;
        }

        public static void Tick(Node play, double delta)
        {
            _clock += delta;
            if (play != _play)
            {
                Reset();
                _play = play;
            }
            if (play == null || !NodeUtil.Valid(play)) return;

            _textPending = false;
            foreach (Node contents in ContentsNodes(play))
            {
                ScanContents(contents);
                foreach (Node child in contents.GetChildren())
                    if (Done.Contains(child.GetInstanceId()) && NodeUtil.HasScript(child, "ResponseButton"))
                        WatchWaiting(child, child.GetInstanceId());
            }

            if (ChoiceBatch.Count > 0)
            {
                bool allShown = true;
                foreach (Node r in ChoiceBatch)
                    if (NodeUtil.Valid(r) && NodeUtil.EffectiveAlpha((CanvasItem)r) < 0.3f) allShown = false;
                // After a challenge's last play, say the result before what comes next.
                bool scorePending = Controller.CurrentScreen is ChallengeScreen cs && cs.ScoreCatchingUp;
                if ((allShown && !_textPending && !scorePending) || _clock - _batchStart > 2.5)
                    AnnounceChoices();
            }

            WatchSidebar(play);
        }

        private static Node _contentsFor;
        private static double _contentsAt = -10;
        private static readonly List<Node> ContentsCache = new List<Node>();

        /// <summary>
        /// The "Contents" boxes of every narrative panel under the story screen (the story's own,
        /// and the recruiting interview's). Looked up at most a few times a second.
        /// </summary>
        public static List<Node> ContentsNodes(Node play)
        {
            if (play != _contentsFor || _clock - _contentsAt > 0.5 || ContentsCache.Exists(c => !NodeUtil.Valid(c)))
            {
                _contentsFor = play;
                _contentsAt = _clock;
                ContentsCache.Clear();
                foreach (Node n in NodeUtil.Descendants(play))
                    if (NodeUtil.HasScript(n, "InteractivePanel"))
                    {
                        Node c = n.GetNodeOrNull("%Contents") ?? NodeUtil.FindByName(n, "Contents");
                        if (c != null) ContentsCache.Add(c);
                    }
            }
            return new List<Node>(ContentsCache);
        }

        private static void ScanContents(Node contents)
        {
            if (!NodeUtil.IsShown(contents, 0.01f)) return;
            bool waitingForEarlier = false;
            foreach (Node child in contents.GetChildren())
            {
                ulong id = child.GetInstanceId();
                if (Done.Contains(id)) continue;
                if (child is RichTextLabel label && IsParagraph(label))
                {
                    int turn = Turn(label);
                    if (turn == -999)
                    {
                        // history restored (a recruiting candidate's interview so far)
                        Done.Add(id);
                        Log.Debug("para " + label.Name + " is history, not read");
                        continue;
                    }
                    if (!FirstSeen.ContainsKey(id))
                    {
                        FirstSeen[id] = _clock;
                        Log.Debug("para " + label.Name + " seen, alpha " + NodeUtil.EffectiveAlpha(label).ToString("0.00") +
                                  (waitingForEarlier ? ", after an unread one" : ""));
                    }
                    // Lines added together can finish fading in out of order; keep the story's
                    // order, unless a line never shows (then stop holding the rest back).
                    bool stuck = _clock - FirstSeen[id] > 1.5;
                    if (NodeUtil.EffectiveAlpha(label) < 0.4f && !stuck)
                    {
                        _textPending = true; // responses wait until the text before them is read
                        waitingForEarlier = true;
                        continue;
                    }
                    if (waitingForEarlier) continue;
                    Done.Add(id);
                    string text = NodeUtil.Text(label);
                    if (text.Length == 0)
                    {
                        Log.Debug("para " + label.Name + " has no text");
                        continue;
                    }
                    LastText = label;
                    Controller.NoteRead(label);
                    // "C" lines are your hero's (or a teammate's) words: the response you just picked,
                    // which confirms it, but also lines the story gives you after Continue.
                    if (Settings.AutoRead) Speech.Output(text, Controller.TakeInterrupt());
                    else Log.Info("story: " + text);
                }
                else if (NodeUtil.HasScript(child, "ResponseButton"))
                {
                    if (Widgets.IsContinue(child)) { Done.Add(id); continue; }
                    WatchWaiting(child, id);
                    if (!ChoiceBatch.Contains(child))
                    {
                        if (ChoiceBatch.Count == 0) _batchStart = _clock;
                        ChoiceBatch.Add(child);
                    }
                }
                else if (NodeUtil.HasScript(child, "Note"))
                {
                    string t = NodeUtil.IsShown(child, 0.3f) ? NodeUtil.Text(child.GetNodeOrNull("Margins/Label")) : "";
                    if (t != _lastNote)
                    {
                        _lastNote = t;
                        if (t.Length > 0) Speech.Output(t, Controller.TakeInterrupt());
                    }
                }
                else if (child.Name == "PlayerInfo" || NodeUtil.HasScript(child, "PlayerInfo") || NodeUtil.HasScript(child, "InputBox"))
                {
                    if (!NodeUtil.IsShown(child, 0.3f)) continue;
                    Done.Add(id);
                    Speech.Output(DescribeForm(child), Controller.TakeInterrupt());
                    LineEdit field = NodeUtil.FindDescendant<LineEdit>(child);
                    if (field != null) Controller.NoteRead(field);
                }
                else if (child.Name == "GameOver" || child.GetNodeOrNull("Review") != null)
                {
                    if (!NodeUtil.IsShown(child, 0.3f)) continue;
                    Done.Add(id);
                    var items = ItemCollector.Collect(child);
                    var sb = new StringBuilder("The game is over.");
                    foreach (Item it in items) sb.Append(' ').Append(it.Speak()).Append('.');
                    Speech.Output(sb.ToString(), false);
                }
            }
        }

        private static readonly Dictionary<ulong, bool> Waiting = new Dictionary<ulong, bool>();

        /// <summary>
        /// Proceed-style buttons wait, disabled, until something else is done (a full team, a name,
        /// an answer typed into a text box). Say when one becomes available; sighted players see it
        /// light up.
        /// </summary>
        private static void WatchWaiting(Node response, ulong id)
        {
            bool explicitEnable = NodeUtil.GetBool(response, "requireExplicitEnable");
            // A text box's Proceed is enabled by the fade-in like any response, then follows what
            // is typed; only changes right after a key are the player's doing.
            bool textBox = !explicitEnable && response.Name == "R -1" && HasInputBox(response.GetParent());
            if (!explicitEnable && !textBox) return;
            Button b = Widgets.ButtonOf(response);
            if (b == null) return;
            bool disabled = b.Disabled;
            if (Waiting.TryGetValue(id, out bool was) && was != disabled && (explicitEnable || Controller.SinceUserKey < 0.5))
            {
                if (!disabled) Speech.Output(TextUtil.Join(Widgets.ResponseText(response), "now available"), false);
                else if (textBox) Speech.Output(TextUtil.Join(Widgets.ResponseText(response)), false);
            }
            Waiting[id] = disabled;
        }

        private static bool HasInputBox(Node contents)
        {
            if (contents == null) return false;
            foreach (Node c in contents.GetChildren())
                if (NodeUtil.HasScript(c, "InputBox") && !c.IsQueuedForDeletion()) return true;
            return false;
        }

        public static bool IsParagraph(Node n)
        {
            // Every line of story carries a ChoiceIdentifier child named "ID". Its own name ("T 12",
            // "Q 13", "C 14") cannot be trusted: the number repeats, and Godot then renames the new
            // line to "@RichTextLabel@123".
            if (n is not RichTextLabel) return false;
            Node id = n.GetNodeOrNull("ID");
            if (id != null && NodeUtil.HasScript(id, "ChoiceIdentifier")) return true;
            string name = n.Name;
            return name.Length > 2 && (name.StartsWith("T ") || name.StartsWith("Q ") || name.StartsWith("C "));
        }

        private static int Turn(Node label)
        {
            Node id = label.GetNodeOrNull("ID");
            return id == null ? 0 : NodeUtil.GetInt(id, "turn", 0);
        }

        private static void AnnounceChoices()
        {
            var sb = new StringBuilder();
            int count = 0;
            foreach (Node r in ChoiceBatch)
            {
                Done.Add(r.GetInstanceId());
                if (!NodeUtil.Valid(r) || !r.IsInsideTree()) continue;
                count++;
                if (sb.Length > 0) sb.Append(' ');
                string t = Widgets.ResponseText(r);
                sb.Append(t);
                if (!EndsSentence(t)) sb.Append('.');
            }
            ChoiceBatch.Clear();
            if (count == 0) return;
            if (Settings.AutoRead) Speech.Output(sb.ToString(), Controller.TakeInterrupt());
        }

        /// <summary>The current responses, for F6.</summary>
        public static string ChoicesText(Node play)
        {
            var sb = new StringBuilder();
            foreach (Node contents in ContentsNodes(play))
            {
                if (!NodeUtil.IsShown(contents, 0.01f)) continue;
                foreach (Node child in contents.GetChildren())
                {
                    if (!NodeUtil.HasScript(child, "ResponseButton") || Widgets.IsContinue(child)) continue;
                    if (NodeUtil.EffectiveAlpha((CanvasItem)child) < 0.3f) continue;
                    if (sb.Length > 0) sb.Append(' ');
                    string t = Widgets.ResponseText(child);
                    sb.Append(t);
                    if (!EndsSentence(t)) sb.Append('.');
                }
            }
            return sb.ToString();
        }

        private static bool EndsSentence(string t) =>
            t.Length > 0 && ".?!…:;\"”’".IndexOf(t[t.Length - 1]) >= 0;

        private static void WatchSidebar(Node play)
        {
            Node sidebar = play.GetNodeOrNull("TextContainer/SidebarContainer");
            string text = "";
            if (sidebar != null && NodeUtil.IsShown(sidebar, 0.3f))
                text = NodeUtil.Text(play.GetNodeOrNull("%SidebarText") ?? NodeUtil.FindByName(sidebar, "SidebarText"));
            if (text == _lastSidebar) return;
            _lastSidebar = text;
            if (text.Length > 0 && Settings.AutoRead) Speech.Output(text, false);
        }

        private static string DescribeForm(Node form)
        {
            var items = ItemCollector.Collect(form);
            var sb = new StringBuilder();
            foreach (Item it in items)
            {
                if (sb.Length > 0) sb.Append(". ");
                sb.Append(it.Speak());
            }
            return sb.ToString();
        }
    }
}
