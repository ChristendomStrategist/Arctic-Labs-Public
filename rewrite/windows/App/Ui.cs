using System;
using System.Drawing;
using System.IO;
using System.Threading.Tasks;
using System.Windows.Forms;
using System.Windows.Forms.Automation;

// The app's dialogs: plain Windows Forms with the dialog role, so screen readers read their text when they open. The
// first button is the default (Enter) and has the focus. Escape dismisses without running an action.
namespace HearthstoneAccessApp
{
    internal static class Ui
    {
        internal const string Title = "Hearthstone Maccess";
        private static int ContentWidth => Math.Min(560, Math.Max(240, Screen.PrimaryScreen.WorkingArea.Width - 80));

        private static Form NewForm(string title)
        {
            return new Form
            {
                Text = title,
                AccessibleName = title,
                AccessibleRole = AccessibleRole.Dialog,
                FormBorderStyle = FormBorderStyle.FixedDialog,
                StartPosition = FormStartPosition.CenterScreen,
                MinimizeBox = false,
                MaximizeBox = false,
                ShowInTaskbar = true,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Font = SystemFonts.MessageBoxFont,
                TopMost = true,
            };
        }

        private static FlowLayoutPanel Column() =>
            new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, AutoSize = true, Padding = new Padding(12), WrapContents = false };

        private static Label Text(string text, int width = 560) =>
            new Label { Text = text, UseMnemonic = false, AutoSize = true, MaximumSize = new Size(Math.Min(width, ContentWidth), 0), Margin = new Padding(4, 4, 4, 12) };

        // A row of buttons; clicking one sets the answer and closes the form
        private static FlowLayoutPanel Buttons(Form form, string[] buttons, Action<string> chosen, out Button first, out Button last)
        {
            var row = new FlowLayoutPanel { FlowDirection = FlowDirection.LeftToRight, AutoSize = true, WrapContents = true, MaximumSize = new Size(ContentWidth + 8, 0) };
            first = null;
            last = null;
            foreach (var caption in buttons)
            {
                var button = new Button { Text = caption, UseVisualStyleBackColor = true, AutoSize = true, Margin = new Padding(4), MinimumSize = new Size(90, 28) };
                var answer = caption;
                button.Click += (s, e) => { chosen(answer); form.Close(); };
                row.Controls.Add(button);
                first = first ?? button;
                last = button;
            }
            return row;
        }

        internal static void Message(string text) => Ask(text, "OK");

        // The chosen button's text, or null if the window was closed
        internal static string Ask(string text, params string[] buttons)
        {
            string chosen = null;
            using (var form = NewForm(Title))
            {
                var layout = Column();
                layout.Controls.Add(Text(text));
                layout.Controls.Add(Buttons(form, buttons, a => chosen = a, out var first, out _));
                form.Controls.Add(layout);
                form.AcceptButton = first;
                // The last button can be an action, such as Open Log.
                form.KeyPreview = true;
                form.KeyDown += (s, e) =>
                {
                    if (e.KeyCode != Keys.Escape) return;
                    e.SuppressKeyPress = true;
                    form.Close();
                };
                form.Shown += (s, e) => { form.Activate(); first?.Focus(); };
                form.ShowDialog();
            }
            AppLog.Write($"asked: {FirstLine(text)} -> {chosen ?? "(closed)"}");
            return chosen;
        }

        // A text box to type in, with the question above it: (button, text), or null if cancelled (the last button)
        internal static Tuple<string, string> AskText(string text, string answer, params string[] buttons)
        {
            string chosen = null;
            string typed = answer ?? "";
            using (var form = NewForm(Title))
            {
                var layout = Column();
                var label = Text(text);
                layout.Controls.Add(label);
                var box = new TextBox { Text = answer ?? "", Width = ContentWidth, Margin = new Padding(4, 0, 4, 12), AccessibleName = FirstLine(text) };
                layout.Controls.Add(box);
                layout.Controls.Add(Buttons(form, buttons, a => { chosen = a; typed = box.Text; }, out var first, out var last));
                form.Controls.Add(layout);
                form.AcceptButton = first;
                form.CancelButton = last;
                form.Shown += (s, e) => { form.Activate(); box.Focus(); box.SelectAll(); };
                form.ShowDialog();
            }
            if (chosen == null || chosen == buttons[buttons.Length - 1] && buttons.Length > 1)
            {
                return null;
            }
            return Tuple.Create(chosen, typed);
        }

        // A list to choose from: the chosen item, or null for the cancel button (or Escape)
        internal static string Choose(string[] items, string prompt, string ok, string cancel, int selected = 0,
            Task<Release> check = null, string updateItem = null)
        {
            string chosen = null;
            using (var form = NewForm(Title))
            using (var timer = new Timer { Interval = 200 })
            {
                var layout = Column();
                layout.Controls.Add(Text(prompt));
                var list = new ListBox { Width = ContentWidth, Font = form.Font, HorizontalScrollbar = true, Margin = new Padding(4, 0, 4, 12), AccessibleName = FirstLine(prompt), IntegralHeight = false };
                list.Height = Math.Min(Screen.PrimaryScreen.WorkingArea.Height / 2,
                    Math.Min(20, Math.Max(4, items.Length + (check == null ? 0 : 1))) * list.ItemHeight + SystemInformation.HorizontalScrollBarHeight + 6);
                list.Items.AddRange(items);
                if (items.Length > 0)
                {
                    list.SelectedIndex = Math.Max(0, Math.Min(selected, items.Length - 1));
                }
                layout.Controls.Add(list);
                if (check != null)
                {
                    var news = Text("");
                    news.LiveSetting = AutomationLiveSetting.Polite;
                    layout.Controls.Add(news);
                    timer.Tick += (s, e) =>
                    {
                        if (!check.IsCompleted) return;
                        timer.Stop();
                        if (check.Result?.Available != true || list.Items.Contains(updateItem)) return;
                        // Never move the keyboard from the player's choice to an incoming update.
                        var current = list.SelectedItem;
                        list.Items.Insert(0, updateItem);
                        list.SelectedItem = current;
                        news.Text = $"Hearthstone Maccess {check.Result.Version} is available.";
                    };
                    timer.Start();
                }
                layout.Controls.Add(Buttons(form, new[] { ok, cancel }, a => { if (a == ok) chosen = list.SelectedItem as string; }, out var first, out var last));
                list.DoubleClick += (s, e) => first.PerformClick();
                form.Controls.Add(layout);
                form.AcceptButton = first;
                form.CancelButton = last;
                form.Shown += (s, e) => { form.Activate(); list.Focus(); };
                form.ShowDialog();
            }
            return chosen;
        }

        internal static void ReadFile(string title, string file)
        {
            try
            {
                string content;
                using (var input = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                {
                    const int limit = 1024 * 1024;
                    bool tail = input.Length > limit;
                    if (tail) input.Seek(-limit, SeekOrigin.End);
                    using (var reader = new StreamReader(input))
                    {
                        if (tail) reader.ReadLine();
                        content = (tail ? $"Showing the last part of {file}.\n\n" : "") + reader.ReadToEnd();
                    }
                }
                Document(title, content);
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                Message("Couldn't open this file. " + e.Message);
            }
        }

        // Keep long reports, logs and the read me searchable by line and easy to copy.
        internal static void Document(string title, string text)
        {
            using (var form = NewForm(title))
            {
                var layout = Column();
                var box = new TextBox {
                    ReadOnly = true, Multiline = true, ScrollBars = ScrollBars.Vertical, Width = ContentWidth,
                    Height = Math.Min(360, Screen.PrimaryScreen.WorkingArea.Height / 2), AccessibleName = title,
                    Text = text.Replace("\r\n", "\n").Replace("\n", Environment.NewLine)
                };
                layout.Controls.Add(box);
                layout.Controls.Add(Buttons(form, new[] { "Back" }, a => { }, out var back, out _));
                form.Controls.Add(layout);
                form.CancelButton = back;
                form.Shown += (s, e) => { form.Activate(); box.Focus(); box.Select(0, 0); };
                form.ShowDialog();
            }
        }

        private static string FirstLine(string text)
        {
            var line = (text ?? "").Split('\n')[0].Trim();
            return line.Length > 120 ? line.Substring(0, 117) + "..." : line;
        }

        // Runs work while a small window says what's happening
        // The window closes when the work is done: a timer on the window's own thread checks every fifth of a second
        // (before, a callback from the work closed it, and a window that missed it stayed open for good)
        internal static T Wait<T>(string what, Func<T> work) => Wait(what, report => work());

        internal static T Wait<T>(string what, Func<Action<string>, T> work)
        {
            T result = default(T);
            Exception failure = null;
            AppLog.Write("start: " + what);
            var started = DateTime.Now;
            using (var form = NewForm(what + ", please wait"))
            using (var timer = new Timer { Interval = 200 })
            {
                form.ControlBox = false;
                var layout = Column();
                var stage = Text(what + ".", 460);
                stage.LiveSetting = AutomationLiveSetting.Polite;
                layout.Controls.Add(stage);
                string pending = null;
                var throttle = System.Diagnostics.Stopwatch.StartNew();
                layout.Controls.Add(new ProgressBar
                {
                    Style = ProgressBarStyle.Marquee,
                    Width = Math.Min(ContentWidth, 460), Height = 12, Margin = new Padding(4),
                    AccessibleName = what, TabStop = false
                });
                form.Controls.Add(layout);
                Task task = null;
                timer.Tick += (s, e) =>
                {
                    if (task != null && task.IsCompleted)
                    {
                        timer.Stop();
                        form.Close();
                    }
                    else if (throttle.ElapsedMilliseconds >= 1200)
                    {
                        // Combine short stages. A screen reader should hear the current one once.
                        string next = System.Threading.Interlocked.Exchange(ref pending, null);
                        if (next == null || next == stage.Text) return;
                        stage.Text = next;
                        throttle.Restart();
                    }
                };
                form.Shown += (s, e) =>
                {
                    task = Task.Run(() =>
                    {
                        try
                        {
                            result = work(message => System.Threading.Interlocked.Exchange(ref pending, message));
                        }
                        catch (Exception ex)
                        {
                            failure = ex;
                        }
                    });
                    timer.Start();
                };
                form.ShowDialog();
                // Closed some other way (Alt+F4): wait for the work anyway, it can't be stopped half way
                task?.Wait();
            }
            AppLog.Write($"done: {what} ({(DateTime.Now - started).TotalSeconds:0.0} s){(failure != null ? ", failed: " + failure.Message : "")}");
            if (failure != null)
            {
                throw failure;
            }
            return result;
        }
    }
}
