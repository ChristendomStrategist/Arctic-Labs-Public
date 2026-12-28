using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using VoiceOfTheFrontiers.Access;
using VoiceOfTheFrontiers.Game;
using VoiceOfTheFrontiers.Input;

namespace VoiceOfTheFrontiers
{
    /// <summary>
    /// "VoiceOfTheFrontiers.exe --selftest &lt;folder&gt;": plays made-up ship and crew
    /// battles (built from the words the game shows) through the real model and
    /// controller, without the game, and logs what a player would hear to
    /// &lt;folder&gt;\VoiceOfTheFrontiers.log, plus the item lists. Nothing is clicked
    /// (there is no game window) and nothing is spoken aloud.
    /// </summary>
    internal static class SelfTest
    {
        private static uint _addr = 0x10000000;
        private static Rtti _rtti;

        public static int Run(string dir)
        {
            Directory.CreateDirectory(dir);
            Log.Init(dir);
            Log.Info("=== self-test ===");
            _rtti = Rtti.FromClasses(
                ("cocos2d::CCScene", new string[0]),
                ("STCombatShip", new[] { "STLayer", "cocos2d::CCLayer" }),
                ("STCombatCrew", new[] { "STLayer", "cocos2d::CCLayer" }),
                ("STCombatResolutionVictoryCrew", new[] { "STCombatResolutionBaseCrew", "STCombatResoBase", "STLayerCommandList", "STLayer", "cocos2d::CCLayer" }),
                ("STStatusCrewList", new[] { "STLayer", "cocos2d::CCLayer" }),
                ("STZone", new[] { "STLayer", "cocos2d::CCLayer" }),
                ("STWorldList", new[] { "STLayer", "cocos2d::CCLayer" }),
                ("STWorldOrbit", new[] { "STLayer", "cocos2d::CCLayer" }));
            int failures = 0;
            try { failures += Ship(dir); } catch (Exception ex) { Log.Exception("ship self-test", ex); failures++; }
            try { failures += Crew(dir); } catch (Exception ex) { Log.Exception("crew self-test", ex); failures++; }
            try { failures += Victory(dir); } catch (Exception ex) { Log.Exception("victory self-test", ex); failures++; }
            try { failures += Letters(dir); } catch (Exception ex) { Log.Exception("letters self-test", ex); failures++; }
            try { failures += Back(dir); } catch (Exception ex) { Log.Exception("back self-test", ex); failures++; }
            Log.Info(failures == 0 ? "SELFTEST PASSED" : $"SELFTEST FAILED: {failures}");
            return failures == 0 ? 0 : 1;
        }

        // ------------------------------------------------------------------ scene building

        private static UiNode Node(UiNode parent, string cls, NodeKind kind, float x, float y, float w, float h)
        {
            var n = new UiNode { Addr = _addr += 0x40, Class = cls, Kind = kind, WorldX = x, WorldY = y, WorldW = w, WorldH = h, Visible = true, VisibleChain = true, Parent = parent };
            parent?.Children.Add(n);
            return n;
        }

        private static UiNode Label(UiNode parent, string text, float x, float y) =>
            Set(Node(parent, "cocos2d::CCLabelBMFont", NodeKind.Label, x, y, Math.Max(10, text.Length * 9), 20), text);

        private static UiNode Set(UiNode n, string text) { n.Text = text; return n; }

        private static UiNode Button(UiNode menu, string title, string desc, float x, float y, float w = 90, float h = 60)
        {
            var b = Node(menu, "cocos2d::CCMenuItemSprite", NodeKind.MenuItem, x, y, w, h);
            b.HoverTitle = title; b.HoverDesc = desc; b.Frame = "btn_generic_normal.png";
            return b;
        }

        private static UiNode Sprite(UiNode parent, string frame, float x, float y, float w = 20, float h = 20)
        {
            var s = Node(parent, "cocos2d::CCSprite", NodeKind.Sprite, x, y, w, h);
            s.Frame = frame;
            return s;
        }

        /// <summary>A weapon card: its picture, five range stars (left = range 5) and its state icons.</summary>
        private static UiNode Card(UiNode cell, float x, string weapon, string stars, params string[] states)
        {
            var card = Node(cell, "cocos2d::CCNode", NodeKind.Other, x, 70, 0, 0);
            Sprite(card, "ui_card_bg.png", x, 70, 90, 110);
            Sprite(card, weapon, x, 85, 60, 40);
            for (int i = 0; i < stars.Length; i++)
                Sprite(card, "ui_combat_rangefinder_ship_" + (stars[i] == 'r' ? "red" : stars[i] == 'o' ? "orange" : "gray") + ".png", x - 30 + 15 * i, 35, 10, 10);
            foreach (var s in states) Sprite(card, s, x + 30, 110);
            return card;
        }

        private static ScreenModel Model(UiNode scene) => ScreenModel.Build(scene, _rtti, 1751, 984);

        // ------------------------------------------------------------------ ship combat

        private sealed class ShipScene
        {
            public UiNode Scene, Screen, Title, Reactor, Table, Cell;
            public UiNode OurHull, OurArmor, EnemyHull, EnemyCaptain, Banner, Advance;
            public UiNode CmdMenu;
            public List<UiNode> Cards = new List<UiNode>();
        }

        private static ShipScene BuildShip()
        {
            var s = new ShipScene();
            s.Scene = Node(null, "cocos2d::CCScene", NodeKind.Other, 875, 492, 1751, 984);
            s.Screen = Node(s.Scene, "STCombatShip", NodeKind.Other, 875, 492, 1751, 984);
            s.Title = Label(s.Screen, "Turn 1", 875, 950);

            var ours = Node(s.Screen, "cocos2d::CCNode", NodeKind.Other, 250, 700, 0, 0);
            Label(ours, "Captain Solys (Level 6)", 250, 900);
            Label(ours, "Guardian Interceptor with 8/8 Reactor Pts", 250, 870);
            s.OurArmor = Label(ours, "29% Armor", 150, 820);
            s.OurHull = Label(ours, "1950/1950 Hull", 250, 820);
            Label(ours, "28% Shield", 350, 820);
            Label(ours, "111 Avg Morale", 150, 790);
            Label(ours, "Engine 100%", 250, 790);
            Label(ours, "15 Speed", 350, 790);
            Label(ours, "120 HP", 150, 760);
            Label(ours, "165 HP", 250, 760);

            var enemy = Node(s.Screen, "cocos2d::CCNode", NodeKind.Other, 1500, 700, 0, 0);
            s.EnemyCaptain = Label(enemy, "Explorer Daen (Level 2, -3 Hostility)", 1500, 900);
            Label(enemy, "Paladin Cruiser with 8/8 Reactor Pts", 1500, 870);
            Label(enemy, "Engine 100%", 1400, 820);
            s.EnemyHull = Label(enemy, "1500/1500 Hull", 1500, 820);
            Label(enemy, "22% Armor", 1600, 820);
            Label(enemy, "18 Speed", 1400, 790);
            Label(enemy, "93 Avg Morale", 1500, 790);
            Label(enemy, "17% Shield", 1600, 790);
            // (The game draws the moves in the enemy's panel.)
            var moves = Node(enemy, "cocos2d::CCMenu", NodeKind.Other, 217, 68, 0, 0);
            Button(moves, "Escape", "Attempt to slip out of enemy scan range for 4 Reactor Points.", 150, 68);
            s.Advance = Button(moves, "Advance", "Close range to 4 for 4 Reactor Points.", 250, 68);

            var panel = Node(s.Screen, "cocos2d::CCNode", NodeKind.Other, 800, 150, 0, 0);
            s.Reactor = Label(panel, "8/8 Reactor Pts", 600, 200);
            s.CmdMenu = Node(panel, "cocos2d::CCMenu", NodeKind.Other, 800, 154, 0, 0);
            Button(s.CmdMenu, "Fire Weapons", "Fire as many weapons as you can by using available Reactor points", 702, 154);
            Button(s.CmdMenu, "Repeat Firing Orders", "Attempt to fire the exact same weapons that were fired last turn.", 798, 154);
            Button(s.CmdMenu, "Choose Talent", "Use one of your crew of officer's Talents to your tactical advantage.", 896, 154);
            Button(s.CmdMenu, "Fighters", "Launch fighters from your bays and execute daring commands", 994, 154);
            s.Table = Node(panel, "cocos2d::extension::CCTableView", NodeKind.Table, 900, 70, 900, 130);
            s.Table.CellCount = 1;
            s.Cell = Node(s.Table, "cocos2d::extension::CCTableViewCell", NodeKind.Cell, 900, 70, 0, 0);
            s.Cell.CellIdx = 0;
            s.Cards.Add(Card(s.Cell, 500, "ship_comp_weapon_torps.png", "roggg", "talent_selected.png"));   // (the game's highlight: not read)
            s.Cards.Add(Card(s.Cell, 620, "ship_comp_weapon_torps.png", "roggg"));
            Sprite(s.Cards[1], "ship_comp_damage_overlay.png", 620, 72, 60, 8);   // 8 of the picture's 40: 20% damaged
            s.Cards.Add(Card(s.Cell, 740, "ship_comp_weapon_torps.png", "roggg"));
            s.Cards.Add(Card(s.Cell, 860, "ship_comp_weapon_railgun.png", "gorog", "shipcombat_outofrange.png"));
            s.Cards.Add(Card(s.Cell, 980, "ship_comp_weapon_lance.png", "ggoro", "shipcombat_outofrange.png"));
            var paging = Node(panel, "cocos2d::CCMenu", NodeKind.Other, 1400, 70, 0, 0);
            Button(paging, "Page Up", "Scroll up in Grid", 1400, 100, 40, 40);
            Button(paging, "Page Down", "Scroll down in grid", 1400, 40, 40, 40);
            Label(panel, "1/1", 1400, 70);

            var bar = Node(s.Screen, "cocos2d::CCMenu", NodeKind.Other, 1500, 46, 0, 0);
            Button(bar, "End Turn", "Finish giving order and commence the Turn.", 1300, 46);
            Button(bar, "Combat Log", "Review the detailed blow-by-blow of every combat turn", 1539, 46);
            Button(bar, "Ship Status", "Review the current health and status of your ship and crew in detail", 1620, 46);
            Button(bar, "Consult Officers", "Ask officers for advice on combat operations and what to do next", 1700, 46);
            var en = Node(s.Screen, "cocos2d::CCMenu", NodeKind.Other, 1300, 500, 0, 0);
            Button(en, "Enemy ship", null, 1300, 500, 200, 150);
            return s;
        }

        private static int Ship(string dir)
        {
            int fail = 0;
            var s = BuildShip();
            var m = Model(s.Scene);
            DumpItems(m, Path.Combine(dir, "items.ship.txt"));
            fail += Expect(m.CombatStatus == "Turn 1, range 5, 8 of 8 reactor points", "status line: " + m.CombatStatus);
            fail += Expect(m.TreeItems.Count > 0 && m.TreeItems[0].Label == m.CombatStatus, "status first");
            fail += Expect(m.TreeItems.Count > 1 && m.TreeItems[1].Label == "Fire Weapons", "Fire Weapons second: " + m.TreeItems.ElementAtOrDefault(1)?.Label);
            fail += Expect(m.Items.All(i => i.Label != "Page Up" && i.Label != "1/1"), "one-page paging dropped");
            fail += Expect(m.TreeItems.Any(i => i.Kind == ItemKind.Group && i.Label.StartsWith("Our ship, Guardian Interceptor: hull 1950 of 1950")), "our ship group");
            fail += Expect(m.TreeItems.Any(i => i.Kind == ItemKind.Group && i.Label.StartsWith("Enemy, Paladin Cruiser: hull 1500 of 1500")), "enemy group");
            fail += Expect(m.GridKind == "Weapons", "card row is weapons");
            var torp = m.Items.FirstOrDefault(i => i.Kind == ItemKind.Cell);
            fail += Expect(torp?.Label == "torpedoes. optimal range 5, fires at ranges 4 and 5", "weapon card, highlight not read: " + torp?.Label);
            var torp2 = m.Items.Where(i => i.Kind == ItemKind.Cell).ElementAtOrDefault(1);
            fail += Expect(torp2?.Label == "torpedoes, 20% damaged. optimal range 5, fires at ranges 4 and 5", "damaged card: " + torp2?.Label);
            fail += Expect(m.DefaultItem == torp, "a turn starts on the first weapon in range");
            var rail = m.Items.Where(i => i.Kind == ItemKind.Cell).ElementAtOrDefault(3);
            fail += Expect(rail?.Label == "railgun, out of range. optimal range 3, fires at ranges 2 to 4", "railgun card: " + rail?.Label);
            var adv = m.TreeItems.FindIndex(i => i.Label == "Advance");
            var end = m.TreeItems.FindIndex(i => i.Label == "End Turn");
            fail += Expect(adv > 0 && end == adv + 1 && m.TreeItems[adv].Depth == 0, "moves at the top level, then End Turn");

            // ---- through the controller
            var reader = new SceneReader(null, _rtti);
            var c = new AccessController(null, _rtti, reader, new GameWindow(0));
            int mark = Mark();
            Ticks(c, s.Scene, 4);
            var said = Speech(mark);
            fail += Expect(said.Any(l => l.StartsWith("! Ship combat. Turn 1, range 5, 8 of 8 reactor points. Our ship, Guardian Interceptor")), "screen announced with the battle summary");
            fail += Expect(said.Any(l => l.StartsWith("+ torpedoes. optimal range 5, fires at ranges 4 and 5, 1 of 5")), "focus starts on the first weapon, its place without row 1 of 1: " + string.Join(" | ", said));

            mark = Mark();
            Key(c, Vks.Up); Key(c, Vks.Up); Key(c, Vks.Up);
            Key(c, Vks.Down); Key(c, Vks.Down); Key(c, Vks.Down); Key(c, Vks.Up); Key(c, Vks.Up); Key(c, Vks.Up);
            said = Speech(mark);
            fail += Expect(said.Any(l => l.Contains("Weapons, 5 items, expanded")), "weapons group");
            fail += Expect(said.Count(l => l.Contains("Fire as many weapons")) == 1, "a description is read once: " + string.Join(" | ", said));

            Thread.Sleep(1300);   // past the new screen's grace
            // Fire Weapons: three torpedoes become selected.
            mark = Mark();
            Key(c, Vks.Enter);   // (Fire Weapons; no game window: nothing is clicked)
            foreach (var card in s.Cards.Take(3)) Sprite(card, "icon_prop_checkmark.png", card.WorldX - 30, 110);
            Set(s.Reactor, "2/8 Reactor Pts");
            Ticks(c, s.Scene, 4);
            said = Speech(mark);
            fail += Expect(said.Any(l => l == "+ 3 firing"), "three firing at once: " + string.Join(" | ", said));
            fail += Expect(said.Any(l => l == "+ 2 of 8 reactor points"), "reactor points");

            // Control+Enter ends the turn.
            mark = Mark();
            Key(c, Vks.Enter, ctrl: true);
            fail += Expect(Lines(mark).Any(l => l.Contains("activate 'End Turn'")), "control Enter presses End Turn");

            // Turn 2: the game rebuilds its readouts; ours and the enemy's change.
            mark = Mark();
            foreach (var card in s.Cards.Take(3)) card.Children.RemoveAll(k => k.Frame == "icon_prop_checkmark.png");
            Set(s.Reactor, "8/8 Reactor Pts");
            Set(s.Title, "Turn 2");
            s.Banner = Label(s.Screen, "TURN 2", 875, 600);
            Set(s.OurHull, "1930/1950 Hull");
            Set(s.OurArmor, "19% Armor");
            Set(s.EnemyHull, "1380/1500 Hull");
            Set(s.EnemyCaptain, "Explorer Daen (Level 2, -5 Hostility)");
            Ticks(c, s.Scene, 7);
            said = Speech(mark);
            fail += Expect(said.Any(l => l == "+ Our ship: hull 1930 of 1950 (-20), armor 19% (-10)"), "our readouts with whose and by how much: " + string.Join(" | ", said));
            fail += Expect(said.Any(l => l == "+ Enemy: hostility -5 (-2), hull 1380 of 1500 (-120)"), "enemy readouts");
            fail += Expect(said.Any(l => l.StartsWith("+ TURN 2") || l.StartsWith("+ Turn 2")), "turn said");
            fail += Expect(!said.Any(l => l.Contains("no longer")), "the new turn's cleared weapons not read");
            fail += Expect(said.LastOrDefault()?.StartsWith("+ torpedoes") == true, "back on the first weapon after the news: " + said.LastOrDefault());

            // Letters: the card row first (its cards, round to the first), then the rest of the screen.
            mark = Mark();
            Key(c, 'R');
            Key(c, 'T');
            Key(c, 'E');
            Key(c, 'E');
            said = Speech(mark);
            fail += Expect(said.Count == 4 && said[0].StartsWith("! railgun") && said[1].StartsWith("! torpedoes. optimal range 5") && said[1].Contains("1 of 5"),
                           "letters on the card row, round to the first card: " + string.Join(" | ", said));
            fail += Expect(said.Count == 4 && said[2].StartsWith("! Escape") && said[3].StartsWith("! End Turn"),
                           "a letter no card starts with goes on to the screen's controls: " + string.Join(" | ", said));
            mark = Mark();
            Key(c, 'Q');
            fail += Expect(Speech(mark).Count == 0, "no match: nothing said");
            Key(c, Vks.Back);
            fail += Expect(Speech(mark).Any(l => l == "! Nothing to go back to."), "Backspace in a battle: nothing to go back to");
            // Only inside a closed group: it is opened. Then the group you are in comes first.
            mark = Mark();
            Key(c, 'G'); Key(c, 'H'); Key(c, 'H'); Key(c, 'H'); Key(c, 'H');
            said = Speech(mark);
            fail += Expect(said.Count == 5 && said[0].StartsWith("! Guardian Interceptor with 8/8 Reactor Pts") && said[0].Contains("level 2"),
                           "a letter reaches into a closed group: " + string.Join(" | ", said));
            fail += Expect(said.Count == 5 && said[1].StartsWith("! Hull 1930 of 1950") && said[2].StartsWith("! HP 120") && said[3].StartsWith("! HP 165") && said[4].StartsWith("! Hull 1930 of 1950"),
                           "the group you are in first, round within it: " + string.Join(" | ", said));
            c.FocusByLabel("torpedoes");

            // Choose Talent: the card row shows talents.
            mark = Mark();
            c.FocusByLabel("Choose Talent");
            Key(c, Vks.Enter);
            s.Cell.Children.Clear();
            s.Cards.Clear();
            var t1 = Card(s.Cell, 500, "talent_pilot_evasivemaneuvers_small.png", "ooooo");
            Label(t1, "x1", 520, 40);
            Sprite(t1, "talent_selected.png", 470, 110);
            var t2 = Card(s.Cell, 620, "talent_gunner_elusivebarrage_small.png", "ooroo");
            Label(t2, "x2", 640, 40);
            Ticks(c, s.Scene, 3);
            said = Speech(mark);
            fail += Expect(said.Any(l => l.StartsWith("! Talents. ") && l.Contains(", x1, selected. usable at ranges 1 to 5")), "talents shown and focused, name before state: " + string.Join(" | ", said));
            DumpItems(Model(s.Scene), Path.Combine(dir, "items.ship.talents.txt"));

            // Tab goes round the groups.
            mark = Mark();
            Key(c, Vks.Tab); Key(c, Vks.Tab); Key(c, Vks.Tab);
            said = Speech(mark);
            fail += Expect(said.Count == 3 && said[2].Contains("Talents"), "tab wraps around the groups: " + string.Join(" | ", said));

            mark = Mark();
            Key(c, Vks.F5);
            fail += Expect(Speech(mark).Any(l => l.Contains("Turn 2, range 5, 8 of 8 reactor points. Our ship, Guardian Interceptor: hull 1930 of 1950")), "F5 reads the battle");
            return fail;
        }

        // ------------------------------------------------------------------ crew combat

        private static UiNode Fighter(UiNode screen, string name, string job, int slot, bool ours, int hp, int morale)
        {
            float x = ours ? 700 - slot * 150 : 1050 + slot * 150;
            var f = Node(screen, "spine::SkeletonAnimation", NodeKind.Other, x, 400, 100, 200);
            f.CrewName = name; f.CrewJob = job; f.CrewSlot = slot; f.CrewHp = hp; f.CrewMorale = morale;
            var menu = Node(screen, "cocos2d::CCMenu", NodeKind.Other, x, 400, 0, 0);
            var pos = Button(menu, null, null, x, 400, 200, 300);
            pos.Frame = null; pos.Opacity = 255;
            return f;
        }

        private static int Crew(string dir)
        {
            int fail = 0;
            var scene = Node(null, "cocos2d::CCScene", NodeKind.Other, 875, 492, 1751, 984);
            var screen = Node(scene, "STCombatCrew", NodeKind.Other, 875, 492, 1751, 984);
            var turn = Label(screen, "Turn 1", 875, 950);
            var actor = Label(screen, "Apollo Essing", 875, 900);
            var acting = Label(screen, "Acting on Initiative 18", 875, 870);
            Fighter(screen, "Apollo Essing", "Navigator", 1, true, 77, 96);
            Fighter(screen, "Mi'Tana Falston", "Soldier", 2, true, 89, 67);
            var kenji = Fighter(screen, "Ken-Ji Neahtim", "Swordsman", 1, false, 35, 73);
            Fighter(screen, "Clarice Mykial", "Pistoleer", 2, false, 57, 69);
            var nav = Node(screen, "cocos2d::CCMenu", NodeKind.Other, 100, 600, 0, 0);
            Button(nav, "Auto-Combat", "Allow the AI to run your team.", 92, 125);
            Button(nav, "Surrender", "Give up the fight.", 92, 300);
            Button(nav, "View Combat Log", null, 92, 200);
            var table = Node(screen, "cocos2d::extension::CCTableView", NodeKind.Table, 875, 120, 600, 160);
            table.CellCount = 2;
            string[] talents = { "move", "default shoot talent" };
            var talentLabels = new UiNode[2];
            for (int i = 0; i < 2; i++)
            {
                var cell = Node(table, "cocos2d::extension::CCTableViewCell", NodeKind.Cell, 875, 160 - 60 * i, 0, 0);
                cell.CellIdx = i;
                Sprite(cell, "ui_card_bg.png", 875, 160 - 60 * i, 580, 50);
                talentLabels[i] = Label(cell, talents[i], 700, 160 - 60 * i);
                if (i == 1)
                    foreach (var (dot, k) in new[] { "gray", "blue", "blue", "blue", "red", "red", "red", "gray" }.Select((d, k) => (d, k)))
                        Sprite(cell, "ui_combat_rangefinder_" + dot + ".png", 900 + 12 * k, 100, 10, 10);
            }
            var m = Model(scene);
            DumpItems(m, Path.Combine(dir, "items.crew.txt"));
            fail += Expect(m.CombatStatus == "Turn 1. Your turn: Apollo Essing", "crew status: " + m.CombatStatus);
            fail += Expect(m.TreeItems.Any(i => i.Kind == ItemKind.Group && i.Label == "Apollo Essing's talents"), "talents group named for the fighter");
            fail += Expect(m.TreeItems.LastOrDefault()?.Label == "Surrender", "Surrender last");
            var pos = m.Items.FirstOrDefault(i => i.Fighter != null);
            fail += Expect(pos?.Label?.StartsWith("Our slot 1: Apollo Essing, HP 77, morale 96, navigator") == true, "fighter line: " + pos?.Label);

            var reader = new SceneReader(null, _rtti);
            var c = new AccessController(null, _rtti, reader, new GameWindow(0));
            int mark = Mark();
            Ticks(c, scene, 4);
            var said = Speech(mark);
            fail += Expect(said.Any(l => l.StartsWith("! Crew combat. Turn 1. Your turn: Apollo Essing")), "crew screen announced: " + string.Join(" | ", said));
            Thread.Sleep(1300);

            // The enemy acts: a hit on Ken-Ji is told with whose and how much.
            mark = Mark();
            Set(actor, "Ken-Ji Neahtim");
            Set(acting, "Acting on Initiative 12");
            kenji.CrewHp = 11;
            Ticks(c, scene, 4);
            said = Speech(mark);
            fail += Expect(said.Any(l => l == "+ Enemy turn: Ken-Ji Neahtim"), "enemy turn: " + string.Join(" | ", said));
            fail += Expect(said.Any(l => l == "+ Enemy Ken-Ji Neahtim: HP 11 (-24)"), "enemy hit");
            fail += Expect(!said.Any(l => l.Contains("Acting on Initiative")), "initiative line folded in");

            // Our turn: focus goes to the talents; a talent then aims at the first enemy it hits.
            mark = Mark();
            Set(actor, "Mi'Tana Falston");
            Set(acting, "Acting on Initiative 16");
            Ticks(c, scene, 4);
            said = Speech(mark);
            fail += Expect(said.Any(l => l == "+ Your turn: Mi'Tana Falston"), "our turn: " + string.Join(" | ", said));
            fail += Expect(said.Any(l => l.StartsWith("+ move")), "focus on the first talent");
            mark = Mark();
            Key(c, Vks.Down);
            Key(c, Vks.Enter);
            said = Speech(mark);
            fail += Expect(said.Any(l => l.StartsWith("+ Choose a target: Enemy slot 1: Ken-Ji Neahtim, HP 11")), "aims at the first enemy: " + string.Join(" | ", said));
            fail += Expect(said.Any(l => l.Contains("default shoot talent. use from slots 1 to 3, hits enemy slots 1 to 3")), "talent reach read after its name");

            // The talent row refilling for the next fighter is not a result; a blow's word
            // ("Miss") floats over the fighter it fell on, and says whose.
            mark = Mark();
            Set(talentLabels[1], "bladestrike talent");
            var miss = Label(screen, "Miss", 1200, 380);
            Ticks(c, scene, 4);
            said = Speech(mark);
            fail += Expect(!said.Any(l => l.Contains("bladestrike")), "talent row refill not read: " + string.Join(" | ", said));
            fail += Expect(said.Any(l => l == "+ Miss, enemy Ken-Ji Neahtim"), "miss names the fighter: " + string.Join(" | ", said));

            // The actor's name is shown only briefly; F5 still says whose turn it is.
            Set(actor, ""); Set(acting, ""); miss.VisibleChain = false;
            Ticks(c, scene, 2);
            mark = Mark();
            Key(c, Vks.F5);
            said = Speech(mark);
            fail += Expect(said.Any(l => l.Contains("Your turn: Mi'Tana Falston")), "F5 keeps the actor: " + string.Join(" | ", said));

            // Ken-Ji falls, then leaves the field: said once.
            mark = Mark();
            kenji.CrewHp = 0;
            Ticks(c, scene, 2);
            kenji.VisibleChain = false;
            Ticks(c, scene, 2);
            said = Speech(mark);
            fail += Expect(said.Count(l => l.Contains("Ken-Ji Neahtim is down")) == 1, "down once: " + string.Join(" | ", said));
            return fail;
        }

        // ------------------------------------------------------------------ driving

        // ------------------------------------------------------------------ a battle's outcome

        private static int Victory(string dir)
        {
            int fail = 0;
            var scene = Node(null, "cocos2d::CCScene", NodeKind.Other, 875, 492, 1751, 984);
            var screen = Node(scene, "STCombatResolutionVictoryCrew", NodeKind.Other, 875, 492, 1751, 984);
            Label(screen, "VICTORY IN BATTLE, CAPTAIN!", 875, 930);
            Label(screen, "Our combat crew was victorious. We may choose up to 2 boarding aftermath effects.", 822, 751);
            Label(screen, "What are your orders, Captain?", 905, 649);
            Label(screen, "$10.0k", 64, 53);
            var table = Node(screen, "cocos2d::extension::CCTableView", NodeKind.Table, 500, 350, 700, 500);
            table.CellCount = 3;
            string[] rows = { "Depart. We retreat to our ship.", "Sabotage Enemy Ship. Their cabin is near.", "Panic Enemy Crew. Their crew is terrified." };
            var rowLabels = new UiNode[3];
            for (int i = 0; i < 3; i++)
            {
                var cell = Node(table, "STLayerCommandListCell", NodeKind.Cell, 500, 521 - 110 * i, 0, 0);
                cell.CellIdx = i;
                rowLabels[i] = Label(cell, rows[i], 500, 521 - 110 * i);
            }
            DumpItems(Model(scene), Path.Combine(dir, "items.victory.txt"));

            var c = new AccessController(null, _rtti, new SceneReader(null, _rtti), new GameWindow(0));
            int mark = Mark();
            Ticks(c, scene, 4);
            var said = Speech(mark);
            fail += Expect(said.Any(l => l.StartsWith("! Boarding victory.") && l.Contains("We may choose up to 2 boarding aftermath effects")
                                         && l.Contains("What are your orders, Captain?")), "outcome read on arrival: " + string.Join(" | ", said));
            fail += Expect(!said.Any(l => l.Contains("$10.0k")), "corner counters not read");

            // An aftermath: its row becomes the result and the next row shifts up into its place.
            Thread.Sleep(1300);
            c.FocusByLabel("Sabotage Enemy Ship");
            mark = Mark();
            Key(c, Vks.Enter);
            Set(rowLabels[1], "Panic Enemy Crew. Their crew is terrified.");
            Set(rowLabels[2], "Ship Sabotaged! The boarding team strikes!");
            Ticks(c, scene, 4);
            said = Speech(mark);
            fail += Expect(said.Any(l => l == "+ Ship Sabotaged! The boarding team strikes!"), "aftermath result read: " + string.Join(" | ", said));
            fail += Expect(!said.Any(l => l.StartsWith("+ Panic")), "the row that only moved is not read");
            return fail;
        }

        // ------------------------------------------------------------------ first letter, Backspace

        private static UiNode CrewScreen(UiNode scene, out UiNode keyPrompt)
        {
            var screen = Node(scene, "STStatusCrewList", NodeKind.Other, 875, 492, 1751, 984);
            Label(screen, "CREW MANIFEST", 875, 940);
            var top = Node(screen, "cocos2d::CCMenu", NodeKind.Other, 875, 900, 0, 0);
            Button(top, "Crew Statistics", "View the crew's stats", 700, 900);
            Button(top, "Equipment", "View the crew's gear", 800, 900);
            var search = Button(top, "Search", "Search for a crew member", 1100, 900, 300, 50);
            search.Frame = "btn_rename_normal.png";
            var nav = Node(screen, "cocos2d::CCMenu", NodeKind.Other, 1650, 42, 0, 0);
            Button(nav, "Return to Quadrant", "Immediately display the main map.", 1592, 42, 60, 60).Frame = "btn_main_map_normal.png";
            Button(nav, "Back", "Navigate back one screen.", 1716, 42, 60, 60).Frame = "btn_main_back_normal.png";
            var table = Node(screen, "cocos2d::extension::CCTableView", NodeKind.Table, 500, 450, 700, 600);
            string[] crew = { "Almara Renashai", "Octavio Aftabeze", "Apollo Essing", "Ölund Mira", "Ozric Vane" };
            table.CellCount = crew.Length + 2;   // two rows further down, not built (and the list cannot scroll here)
            for (int i = 0; i < crew.Length; i++)
            {
                var cell = Node(table, "cocos2d::extension::CCTableViewCell", NodeKind.Cell, 500, 700 - 110 * i, 0, 0);
                cell.CellIdx = i;
                Sprite(cell, "ui_row_bg.png", 500, 700 - 110 * i, 680, 100);
                Label(cell, crew[i], 400, 700 - 110 * i);
            }
            keyPrompt = Label(screen, "Strike your custom keybinding to save.", 875, 300);
            keyPrompt.VisibleChain = false;
            return screen;
        }

        private static int Letters(string dir)
        {
            int fail = 0;
            var scene = Node(null, "cocos2d::CCScene", NodeKind.Other, 875, 492, 1751, 984);
            CrewScreen(scene, out var prompt);
            DumpItems(Model(scene), Path.Combine(dir, "items.letters.txt"));
            var c = new AccessController(null, _rtti, new SceneReader(null, _rtti), new GameWindow(0));
            Ticks(c, scene, 4);

            // In a list, its rows: the next one starting with the letter, round to the top; accents ignored.
            int mark = Mark();
            Key(c, 'A'); Key(c, 'A'); Key(c, 'O'); Key(c, 'O'); Key(c, 'O'); Key(c, 'O');
            var said = Speech(mark);
            string[] want = { "! Apollo Essing", "! Almara Renashai", "! Octavio Aftabeze", "! Ölund Mira", "! Ozric Vane", "! Octavio Aftabeze" };
            fail += Expect(said.Count == want.Length && said.Zip(want, (s, w) => s.StartsWith(w)).All(x => x),
                           "letters move through the list's rows, round to the top: " + string.Join(" | ", said));
            fail += Expect(said.Count > 0 && said[0].Contains("3 of 7"), "a row found by letter says its place");

            // No row and nothing else starts with it: nothing said, focus stays.
            mark = Mark();
            Key(c, 'Z');
            Key(c, Vks.Down);
            said = Speech(mark);
            fail += Expect(said.Count == 1 && said[0].StartsWith("! Apollo Essing"), "no match: nothing said, focus stays: " + string.Join(" | ", said));

            // No row starts with it: the rest of the screen.
            mark = Mark();
            Key(c, 'B'); Key(c, 'E'); Key(c, 'C'); Key(c, 'C');
            said = Speech(mark);
            fail += Expect(said.Count == 4 && said[0].StartsWith("! Back") && said[1].StartsWith("! Equipment")
                           && said.Skip(2).Any(s => s.StartsWith("! Crew Statistics")) && said.Skip(2).Any(s => s.StartsWith("! CREW MANIFEST")),
                           "letters reach the screen's other items: " + string.Join(" | ", said));

            // Which keys are claimed: letters and Backspace, not with shift (the game's shortcut) or control.
            fail += Expect(c.ShouldCapture(new KeyPress('A')) && c.ShouldCapture(new KeyPress(Vks.Back)), "letters and Backspace are claimed");
            fail += Expect(!c.ShouldCapture(new KeyPress('A', shift: true)) && !c.ShouldCapture(new KeyPress('A', ctrl: true)) && !c.ShouldCapture(new KeyPress('A', alt: true)),
                           "shift, control or alt with a letter goes to the game");
            fail += Expect(!c.ShouldCapture(new KeyPress('1')), "number keys go to the game");

            // Enter on a text field: the next letters are the field's, though it opens a moment later.
            c.FocusByLabel("Search");
            Key(c, Vks.Enter);
            fail += Expect(!c.ShouldCapture(new KeyPress('A')) && !c.ShouldCapture(new KeyPress(Vks.Back)), "letters after Enter on a text field go to the field");
            Thread.Sleep(1600);
            fail += Expect(c.ShouldCapture(new KeyPress('A')), "letters are navigation again when no field opened");

            // The Key Binding screen waiting for a key: letters and Backspace are the game's.
            prompt.VisibleChain = true;
            Ticks(c, scene, 1);
            fail += Expect(!c.ShouldCapture(new KeyPress('A')) && !c.ShouldCapture(new KeyPress(Vks.Back)) && c.ShouldCapture(new KeyPress(Vks.Down)),
                           "while a key binding waits, letters and Backspace go to the game");
            prompt.VisibleChain = false;
            Ticks(c, scene, 1);
            fail += Expect(c.ShouldCapture(new KeyPress('A')), "letters claimed again after the binding");
            return fail;
        }

        private static int Back(string dir)
        {
            int fail = 0;
            // A screen with a Back button.
            var scene = Node(null, "cocos2d::CCScene", NodeKind.Other, 875, 492, 1751, 984);
            CrewScreen(scene, out _);
            var c = new AccessController(null, _rtti, new SceneReader(null, _rtti), new GameWindow(0));
            Ticks(c, scene, 4);
            int mark = Mark();
            Key(c, Vks.Back);
            fail += Expect(Lines(mark).Any(l => l.Contains("activate 'Back'")), "Backspace presses the screen's Back button");

            // A panel over the screen: its Close, not the screen's Back.
            var zone = Node(null, "cocos2d::CCScene", NodeKind.Other, 875, 492, 1751, 984);
            var lz = Node(zone, "STZone", NodeKind.Other, 875, 492, 1751, 984);
            var lzNav = Node(lz, "cocos2d::CCMenu", NodeKind.Other, 1650, 42, 0, 0);
            Button(lzNav, "Back", "Navigate back one screen.", 1716, 42, 60, 60).Frame = "btn_main_back_normal.png";
            Label(lz, "Irontower Complex - Mining", 875, 940);
            var atlas = Node(zone, "STWorldList", NodeKind.Other, 875, 492, 1751, 984);
            Label(atlas, "Star Atlas: Garrick Pillars", 345, 906);
            var am = Node(atlas, "cocos2d::CCMenu", NodeKind.Other, 1704, 903, 0, 0);
            Button(am, null, null, 1704, 903, 50, 50).Frame = "btn_closemodal_normal.png";
            Button(am, "Plot Course", "Prepare a course to this system", 1042, 637, 200, 50);
            DumpItems(Model(zone), Path.Combine(dir, "items.panel.txt"));
            c = new AccessController(null, _rtti, new SceneReader(null, _rtti), new GameWindow(0));
            Ticks(c, zone, 4);
            mark = Mark();
            Key(c, Vks.Back);
            fail += Expect(Lines(mark).Any(l => l.Contains("activate 'Close'")), "Backspace closes a panel with its Close button: " + string.Join(" | ", Lines(mark)));

            // A panel without one: the game's own Escape.
            am.Children.RemoveAt(0);
            Ticks(c, zone, 3);
            mark = Mark();
            Key(c, Vks.Back);
            fail += Expect(Lines(mark).Any(l => l.Contains("Escape to the game")), "a panel without Close gets the game's Escape");

            // A top screen without a way back.
            var orbit = Node(null, "cocos2d::CCScene", NodeKind.Other, 875, 492, 1751, 984);
            var os = Node(orbit, "STWorldOrbit", NodeKind.Other, 875, 492, 1751, 984);
            Label(os, "Kulani Hold", 875, 940);
            var om = Node(os, "cocos2d::CCMenu", NodeKind.Other, 875, 400, 0, 0);
            Button(om, "Patrol", "Defensive patrol", 700, 400);
            Button(om, "Land", "Land in a zone", 900, 400);
            c = new AccessController(null, _rtti, new SceneReader(null, _rtti), new GameWindow(0));
            Ticks(c, orbit, 4);
            mark = Mark();
            Key(c, Vks.Back);
            var said = Speech(mark);
            fail += Expect(said.Count == 1 && said[0] == "! Nothing to go back to." && !Lines(mark).Any(l => l.Contains("activate")),
                           "nothing to go back to on a top screen: " + string.Join(" | ", said));
            return fail;
        }

        private static void Ticks(AccessController c, UiNode scene, int n)
        {
            for (int i = 0; i < n; i++) { c.Tick(scene); Thread.Sleep(220); }
        }

        private static void Key(AccessController c, int vk, bool ctrl = false, bool shift = false)
        {
            var k = new KeyPress(vk, ctrl, shift);
            Log.Key(k + " (self-test)");
            c.HandleKey(k);
        }

        private static int Mark() => ReadShared(Log.Path).Length;

        private static List<string> Lines(int mark)
        {
            return ReadShared(Log.Path).Skip(mark).ToList();
        }

        /// <summary>What was spoken since the mark: "! text" (interrupting) or "+ text" (queued).</summary>
        private static List<string> Speech(int mark) =>
            Lines(mark).Where(l => l.Contains(" SPEAK ")).Select(l => l.Substring(l.IndexOf(" SPEAK ", StringComparison.Ordinal) + 7)).ToList();

        private static string[] ReadShared(string path)
        {
            using (var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
            using (var sr = new StreamReader(fs))
                return sr.ReadToEnd().Split(new[] { "\r\n", "\n" }, StringSplitOptions.None).Where(l => l.Length > 0).ToArray();
        }

        private static int Expect(bool ok, string what)
        {
            Log.Info((ok ? "PASS " : "FAIL ") + what);
            return ok ? 0 : 1;
        }

        private static void DumpItems(ScreenModel m, string file)
        {
            var sb = new StringBuilder();
            sb.AppendLine($"# {m.ScreenClass} status={m.CombatStatus} grid={m.GridKind}");
            foreach (var it in m.Items)
                sb.AppendLine($"{it.Region,3} {it.Kind,-6} {it.Speak()}" + (it.Side != null ? $"  [{it.Side} {it.Stat}]" : "") + (it.Description != null ? "  // " + it.Description : ""));
            sb.AppendLine("# tree");
            foreach (var it in m.TreeItems)
                sb.AppendLine(new string(' ', 2 * it.Depth + 2) + (it.Kind == ItemKind.Group ? $"[{it.Label}] ({it.Children.Count}){(it.StartOpen ? " open" : "")}" : it.Speak()));
            sb.AppendLine("# quiet");
            foreach (var it in m.Quiet) sb.AppendLine("  " + it.Label);
            File.WriteAllText(file, sb.ToString(), new UTF8Encoding(false));
        }
    }
}
