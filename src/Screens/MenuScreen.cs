using System.Collections.Generic;
using System.Linq;
using Call911.General;
using Call911.Managers;
using UnityEngine;
using UnityEngine.UI;

namespace AccessibleOperator
{
    /// <summary>
    /// The main menu scene. With no window open: the desk's buttons, most of
    /// which are pictures without text, so they get names here. With a window
    /// open (career, free game, options...): that window's controls and texts.
    /// </summary>
    internal class MenuScreen : Screen, IHelp
    {
        private GameObject window;

        public override string Id { get { return "menu"; } }
        private static GUIMenuManager M { get { return Singleton<GUIMenuManager>.instance; } }

        public override bool IsActive()
        {
            var m = M;
            return m != null && m && m.gameObject.activeInHierarchy;
        }

        public string Help()
        {
            return "Up and Down move, Enter activates, Escape closes the open window. Letters jump to items.";
        }

        private static readonly Dictionary<string, string> WindowNames = new Dictionary<string, string>
        {
            { "CareerMode", "Career mode" }, { "CareerMode2", "Career mode" }, { "CareerWindow", "Career" },
            { "SingleGame", "Free game" }, { "OptionsWindow", "Options" }, { "CreditsWindow", "Credits" },
            { "AchievementsWindow", "Achievements" }, { "HelpPanel", "Help" }, { "DifficultyWindow", "Difficulty" },
        };

        private static readonly HashSet<string> NotWindows = new HashSet<string> { "VERSION", "WindowBackground", "Banner" };

        /// <summary>The open menu window: the topmost active child of the Windows canvas.</summary>
        private static GameObject OpenWindow()
        {
            var m = M;
            if (m == null) return null;
            var windows = m.transform.Find("Windows");
            if (windows == null) return null;
            for (int i = windows.childCount - 1; i >= 0; i--)
            {
                var c = windows.GetChild(i).gameObject;
                if (c.activeSelf && !NotWindows.Contains(c.name)) return c;
            }
            return null;
        }

        private static string WindowName(GameObject w)
        {
            string n;
            return WindowNames.TryGetValue(w.name, out n) ? n : Ui.Pretty(w.name);
        }

        public override string Title()
        {
            return window != null ? WindowName(window) : "Main menu";
        }

        // Picture buttons on the desk, by object name.
        private static readonly string[][] DeskButtons =
        {
            new[] { "0_Continue", null }, new[] { "1_Career", "Career" }, new[] { "2_SingleGame", "Free game" },
            new[] { "5_Options", "Options" }, new[] { "3_Achievements", "Achievements" }, new[] { "4_Info", "Information" },
            new[] { "7_Credits", "Credits" }, new[] { "6_Exit", "Exit game" },
        };

        protected override void Build(List<Item> items)
        {
            if (window != null)
            {
                if (window == M.careerWindow && M.cityWindow != null && M.cityWindow.ActiveContainer != null) BuildCities(items);
                else if (window == M.freeGameWindow && M.citiesList != null) BuildFreeGame(items);
                else if (window.GetComponentInChildren<Badge>() != null) BuildAchievements(items);
                else UiItems.Collect(window, items, true);
                return;
            }
            var m = M;
            foreach (var pair in DeskButtons)
            {
                var t = FindDeep(m.transform, pair[0]);
                if (t == null || !t.gameObject.activeInHierarchy) continue;
                var b = t.GetComponent<Button>();
                if (b == null) continue;
                string name = pair[1];
                var btn = b;
                items.Add(new Item(b, () => Speech.Join(name ?? Ui.Texts(btn.gameObject), btn.IsInteractable() ? "" : "unavailable"), () =>
                {
                    if (!btn.IsInteractable()) { Speech.Say("unavailable"); return; }
                    Ui.Click(btn.gameObject);
                }) { Go = b.gameObject });
            }
            var windows = m.transform.Find("Windows");
            var banner = windows != null ? windows.Find("Banner") : null;
            if (banner != null && banner.gameObject.activeInHierarchy && banner.GetComponent<Button>() != null)
                items.Add(UiItems.ForSelectable(banner.GetComponent<Button>()));
            var version = windows != null ? windows.Find("VERSION") : null;
            if (version != null)
            {
                var vt = version.GetComponent<Text>();
                if (vt != null) items.Add(new Item("version", () => Speech.Clean(vt.text).Replace("v:", "version")));
            }
        }

        // ---------- career city carousel: one city per page, picture arrows ----------

        private static City CurrentCity(CityWindow cw)
        {
            var c = cw.ActiveContainer;
            int p = Mathf.Clamp(cw.currentPage, 0, c.childCount - 1);
            return c.childCount > 0 ? c.GetChild(p).GetComponent<City>() : null;
        }

        private static Button CityButton(City city, string child)
        {
            var t = city.transform.Find(child);
            return t != null && t.gameObject.activeInHierarchy ? t.GetComponent<Button>() : null;
        }

        private static string CityLabel(CityWindow cw, City city)
        {
            string n = city.name != null ? city.name.text : city.cityName;
            bool fresh = n.EndsWith("*");
            n = Speech.Clean(n.TrimEnd('*'));
            bool locked = city.lockedImage != null && city.lockedImage.gameObject.activeInHierarchy;
            return Speech.Join(n, fresh ? "new" : "", locked ? "locked" : "",
                (cw.currentPage + 1) + " of " + cw.pageCount + ". Left and Right change city");
        }

        private void BuildCities(List<Item> items)
        {
            var cw = M.cityWindow;
            var city = CurrentCity(cw);
            if (city == null) return;
            var start = CityButton(city, "Start");
            items.Add(new Item("city", () => CityLabel(cw, city), () => { if (start != null) Ui.Click(start.gameObject); })
            {
                Adjust = dir =>
                {
                    int to = Mathf.Clamp(cw.currentPage + dir, 0, cw.pageCount - 1);
                    if (to == cw.currentPage) return dir < 0 ? "First city" : "Last city";
                    cw.SetPage(to);
                    Refresh();
                    return CityLabel(cw, CurrentCity(cw));
                }
            });
            if (city.description != null) items.Add(new Item("desc", () => Speech.Clean(city.description.text)));
            foreach (var name in new[] { "Unlock", "Reset", "Start", "Back" })
            {
                var b = CityButton(city, name);
                if (b != null) items.Add(UiItems.ForSelectable(b));
            }
        }

        // ---------- free game: every downloaded city, not just the ones scrolled into view ----------

        private void BuildFreeGame(List<Item> items)
        {
            // Two columns (search and city list left, the chosen city's picture right) defeat
            // the generic reading order, so this window is laid out by name.
            var list = M.citiesList;
            var w = window.transform;
            var used = new HashSet<Object>();
            System.Action<Selectable> add = sel =>
            {
                if (sel == null || !sel.gameObject.activeInHierarchy || used.Contains(sel)) return;
                used.Add(sel);
                items.Add(UiItems.ForSelectable(sel));
            };
            var title = FindDeep(w, "0_Tittle");
            if (title != null && title.GetComponent<Text>() != null) { var tt = title.GetComponent<Text>(); items.Add(new Item("title", () => Speech.Clean(tt.text))); }
            add(w.GetComponentInChildren<InputField>());
            var find = FindDeep(w, "Find");
            if (find != null) add(find.GetComponent<Button>());
            add(w.GetComponentInChildren<Toggle>());
            var cities = list.GetComponentsInChildren<CityButton>(false);
            if (cities.Length == 0) items.Add(new Item("nocities", () => "No cities downloaded. Type a city name in the search field and choose Download."));
            foreach (var cb in cities) AddCity(items, cb);
            var img = Singleton<CityImage>.instance;
            if (img != null && img.text != null) { var it = img.text; items.Add(new Item("chosen", () => Speech.Clean(it.text))); }
            foreach (var name in new[] { "COD", "RandomCity", "Start", "6_Back" })
            {
                var t = FindDeep(w, name);
                if (t != null) add(t.GetComponent<Button>());
            }
            // Anything else the window gains later.
            foreach (var it in Ui.InReadingOrder(UiItems.Entries(window, false, go => go.transform.IsChildOf(list))))
                if (!used.Contains(it.Key as Object)) items.Add(it);
        }

        /// <summary>
        /// A grid of badges, each a name above its condition; read as one item each,
        /// with whether it is earned (the game lights earned badges up).
        /// </summary>
        private void BuildAchievements(List<Item> items)
        {
            var w = window.transform;
            var title = FindDeep(w, "0_Tittle");
            var tt = title != null ? title.GetComponent<Text>() : null;
            var badges = window.GetComponentsInChildren<Badge>(false);
            int earned = 0;
            foreach (var b in badges) if (Earned(b)) earned++;
            int got = earned, all = badges.Length;
            items.Add(new Item("title", () => Speech.Join(tt != null ? Speech.Clean(tt.text) : "Achievements", got + " of " + all + " earned")));
            foreach (var b in badges)
            {
                var badge = b;
                items.Add(new Item(badge, () =>
                {
                    string city = "";
                    var c = badge.transform.GetComponentsInChildren<Text>(false);
                    foreach (var t in c) if (t.name == "CityText") city = Speech.Clean(t.text);
                    return Speech.Join(Speech.Clean(badge.title.text), Earned(badge) ? "earned" : "not earned",
                        badge.description != null ? Speech.Clean(badge.description.text) : "", city);
                }));
            }
            var back = FindDeep(w, "6_Back");
            if (back != null && back.GetComponent<Button>() != null) items.Add(UiItems.ForSelectable(back.GetComponent<Button>()));
        }

        private static bool Earned(Badge b)
        {
            return b.lightEffects != null && b.lightEffects.activeSelf;
        }

        private void AddCity(List<Item> items, CityButton cb)
        {
            var c = cb;
            var label = c.GetComponentInChildren<Text>();
            bool open = c.optionWindow != null && c.optionWindow.activeSelf;
            items.Add(new Item(c, () => Speech.Join(label != null ? Speech.Clean(label.text) : c.cityName, open ? "options open" : ""),
                () => Ui.Click(c.gameObject))
            {
                Go = c.gameObject,
                // Left/Right open the city's options (delete map, delete save, update), the game's arrow button.
                Adjust = dir =>
                {
                    bool isOpen = c.optionWindow != null && c.optionWindow.activeSelf;
                    if ((dir > 0) == isOpen) return isOpen ? "options already open" : "options closed";
                    if (c.arrowButton != null) Ui.Click(c.arrowButton.gameObject);
                    Refresh();
                    return c.optionWindow != null && c.optionWindow.activeSelf ? "options open, below" : "options closed";
                }
            });
            if (!open) return;
            foreach (var b in new[] { c.deleteMap, c.deleteSaveButt, c.update, c.upload })
                if (b != null && b.gameObject.activeInHierarchy) items.Add(UiItems.ForSelectable(b));
        }

        private static Transform FindDeep(Transform root, string name)
        {
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
                if (t.name == name) return t;
            return null;
        }

        public override void Enter()
        {
            window = OpenWindow();
            // A check left over from before a game was started would read the
            // menu's own labels (the version) as something a button revealed.
            pendingTexts = null;
            base.Enter();
        }

        public override void Tick()
        {
            var w = OpenWindow();
            if (w != window)
            {
                window = w;
                Index = 0;
                CancelSettle();
                pendingTexts = null;
                Refresh();
                Speech.Say(TitleAndCurrent(Title()));
            }
            base.Tick();
        }

        private HashSet<string> pendingTexts;
        private float textCheckAt;

        /// <summary>Remember the window's texts so whatever the button reveals (a help page, a city description) can be read.</summary>
        protected override void ActivateCurrent()
        {
            pendingTexts = new HashSet<string>(Items.Where(i => i.Activate == null).Select(i => i.Text()));
            textCheckAt = Time.realtimeSinceStartup + 0.35f;
            base.ActivateCurrent();
        }

        private void CheckNewTexts()
        {
            if (pendingTexts == null || Time.realtimeSinceStartup < textCheckAt) return;
            var before = pendingTexts;
            pendingTexts = null;
            Refresh();
            foreach (var it in Items.Where(i => i.Activate == null))
            {
                string t = it.Text();
                if (t.Length > 0 && !before.Contains(t)) Speech.Queue(t);
            }
        }

        protected override bool HandleKeys()
        {
            CheckNewTexts();
            if (Keys.Take(KeyCode.Escape) || Keys.Take(KeyCode.Backspace))
            {
                if (window == null) { Speech.Say("Main menu. Use Exit game to quit."); return true; }
                CloseWindow(window);
                return true;
            }
            return base.HandleKeys();
        }

        /// <summary>Press the window's own close or back button; failing that, close it the way the game does.</summary>
        private static void CloseWindow(GameObject w)
        {
            var close = w.GetComponentsInChildren<Button>(false).FirstOrDefault(b =>
            {
                string n = b.name.ToLowerInvariant();
                return b.IsInteractable() && (n.Contains("close") || n.Contains("back") || n.Contains("cancel") || n.Contains("exit") || n == "x");
            });
            if (close != null) { Ui.Click(close.gameObject); return; }
            var m = M;
            if (m.backgroundWindow != null && m.backgroundWindow.activeSelf) m.changeStateWindow(w);
            else w.SetActive(false);
            if (!w.activeSelf && m.backgroundWindow != null) m.backgroundWindow.SetActive(false);
        }
    }
}
