using System;
using System.Collections.Generic;
using System.Linq;
using com.jutsugames.operator112.gamelogic;
using com.jutsugames.operator112.gamelogic.calls;
using com.jutsugames.operator112.gamelogic.incidents;
using com.jutsugames.operator112.gamelogic.onsite;
using com.jutsugames.operator112.gamelogic.tasks;
using com.jutsugames.operator112.managers;
using com.jutsugames.operator112.units;
using com.jutsugames.operator112.units.unitStates;
using com.jutsugames.operator112.UI.ingame;
using LocalizationEditor;
using UnityEngine;

namespace AccessibleOperatorII
{
    /// <summary>Read-only views of duty state, worded for speech.</summary>
    internal static class GameInfo
    {
        public static GameManager Gm { get { return MonoBehaviourSingleton<GameManager>.instance; } }

        public static bool InDuty
        {
            get { var g = Gm; return g != null && g.GameMode == GameMode.DUTY; }
        }

        public static CallWindow CallWin
        {
            get { var g = Gm; return g != null && g.incidentInfo != null ? g.incidentInfo.CallWindow : null; }
        }

        public static NewIncidentsButtonsPanel Alerts
        {
            get { var g = Gm; return g != null && g.InGameUI != null ? g.InGameUI.newIncidentsButtonsPanel : null; }
        }

        public static string L(string key)
        {
            try
            {
                string s = LEManager.Get(key) ?? "";
                return s.StartsWith("!!UNSET", StringComparison.Ordinal) ? "" : s;
            }
            catch { return ""; }
        }

        // ---------------- time ----------------

        /// <summary>"2 minutes 30 seconds".</summary>
        public static string Clock(float seconds)
        {
            int s = Mathf.Max(0, Mathf.RoundToInt(seconds));
            int m = s / 60;
            s %= 60;
            if (m == 0) return s + (s == 1 ? " second" : " seconds");
            string r = m + (m == 1 ? " minute" : " minutes");
            if (s > 0 && m < 10) r += " " + s + (s == 1 ? " second" : " seconds");
            return r;
        }

        public static string SpeedName()
        {
            if (TimeController.Paused || TimeController.TimeSpeed <= 0f) return "paused";
            var sp = CurrentSpeed();
            switch (sp)
            {
                case TimeController.TimeSpeeds.ONE: return "speed 1, slowest";
                case TimeController.TimeSpeeds.TWO: return "speed 2";
                case TimeController.TimeSpeeds.THREE: return "speed 3";
                case TimeController.TimeSpeeds.FOUR: return "speed 4, fastest";
                case TimeController.TimeSpeeds.FIVE: return "speed 5";
            }
            return "speed " + TimeController.TimeSpeed.ToString("0.#");
        }

        public static TimeController.TimeSpeeds CurrentSpeed()
        {
            var proxy = Priv.Static<object>(typeof(TimeController), "timeSpeedProxy");
            return Priv.Value(proxy, "CurrentTimeSpeed", TimeController.TimeSpeeds.ONE);
        }

        // ---------------- incidents ----------------

        /// <summary>The incidents the game lists, in its order.</summary>
        public static List<Incident> Incidents()
        {
            var g = Gm;
            if (g == null) return new List<Incident>();
            return g.incidentList.Where(i => i != null && i.incidentInstance != null).ToList();
        }

        /// <summary>Every scene of the listed incidents that is still going.</summary>
        public static List<Scene> Scenes()
        {
            var l = new List<Scene>();
            foreach (var i in Incidents())
            {
                var ss = i.GetScenes();
                if (ss == null) continue;
                foreach (var s in ss)
                    if (s != null && !s.Ended && s.IncidentScene != null) l.Add(s);
            }
            return l;
        }

        public static bool IsNew(Scene s)
        {
            var a = Alerts;
            var unclicked = a != null ? Priv.Field<List<Scene>>(a, "unclickedScenes") : null;
            return unclicked != null && unclicked.Contains(s);
        }

        public static List<Scene> Unseen()
        {
            var a = Alerts;
            var unclicked = a != null ? Priv.Field<List<Scene>>(a, "unclickedScenes") : null;
            return unclicked != null ? unclicked.Where(s => s != null && !s.Ended).ToList() : new List<Scene>();
        }

        public static string Title(Scene s)
        {
            string t = Speech.Clean(s.ShowedTitle);
            if (t.Length == 0 && (s.IncidentScene.isCallerScene || s.IncidentScene.spawnedByCall)) t = "Unnamed call";
            if (t.Length == 0) t = Speech.Clean(s.IncidentScene.Name);
            if (t.Length == 0) t = "Incident";
            return t;
        }

        public static string Services(Scene.SceneType t)
        {
            var l = new List<string>();
            if ((t & Scene.SceneType.POLICE) != 0) l.Add("police");
            if ((t & Scene.SceneType.MEDICAL) != 0) l.Add("medical");
            if ((t & Scene.SceneType.FIRE) != 0 || (t & Scene.SceneType.BIGFIRE) != 0) l.Add("fire");
            if ((t & Scene.SceneType.SEARCH) != 0) l.Add("search");
            if (l.Count < 3) return string.Join(" and ", l.ToArray());
            return string.Join(", ", l.Take(l.Count - 1).ToArray()) + " and " + l[l.Count - 1];
        }

        public static string Address(Scene s)
        {
            var loc = s.IncidentScene != null ? s.IncidentScene.Location : null;
            string a = loc != null ? Speech.Clean(loc.address) : "";
            string d = s.MyDistrict != null ? Speech.Clean(s.MyDistrict.DistrictName) : (loc != null && loc.district != null ? Speech.Clean(loc.district.DistrictName) : "");
            if (a.Length > 0 && d.Length > 0 && a.IndexOf(d, StringComparison.OrdinalIgnoreCase) < 0) return a + ", " + d;
            return a.Length > 0 ? a : d;
        }

        /// <summary>Time left before the scene times out, if nobody has responded yet.</summary>
        public static string TimeLeft(Scene s)
        {
            if (s.playerReacted || s.timeToReact <= 0f) return "";
            // Some scenes (a major fire) hold their clock: there is no deadline to tell.
            if (Priv.Value(s, "stopDecreasingTimeToReact", false) || s.IncidentScene != null && s.IncidentScene.scripted) return "";
            // Scripted scenes get a placeholder deadline longer than the whole duty ("2000 minutes").
            float duty = com.jutsugames.operator112.gamelogic.TimeController.DutyTime;
            if (duty > 0f && s.timeToReact >= duty) return "";
            return Clock(s.timeToReact) + " to respond";
        }

        public static string UnitCounts(Scene s)
        {
            int way = s.unitsOnWay.Count(u => u != null);
            int at = s.Onsite != null ? s.Onsite.units.Count(u => u != null && !(BigFire(s) && FireFought(u) == s)) : 0;
            var parts = new List<string>();
            if (at > 0) parts.Add(at + (at == 1 ? " unit at the scene" : " units at the scene"));
            if (way > 0) parts.Add(way + (way == 1 ? " unit on the way" : " units on the way"));
            if (BigFire(s))
            {
                int fight = Units().Count(u => FireFought(u) == s);
                if (fight > 0) parts.Add(fight + (fight == 1 ? " unit fighting it" : " units fighting it"));
            }
            return string.Join(", ", parts.ToArray());
        }

        /// <summary>One line for the incidents list.</summary>
        public static string SceneLine(Scene s)
        {
            if (Unreachable(s)) return Speech.Join(IsNew(s) ? "new" : "", Title(s), "units cannot be sent", Moving(s), Address(s));
            string asks = Support.Tag(s);
            if (BigFire(s)) return Speech.Join(IsNew(s) ? "new" : "", Title(s), "major fire, needs units with water", FireSize(s), Address(s), TimeLeft(s), UnitCounts(s));
            return Speech.Join(IsNew(s) ? "new" : "", Title(s), asks, Services(s.SceneTypeView), Moving(s), Address(s), VipDistance(s), TimeLeft(s), UnitCounts(s));
        }

        /// <summary>
        /// For an incident on a VIP's route (International Summit): how far the VIP still has to drive to it.
        /// The VIP is a moving scene units cannot attend; its route is its MapMoveTask's path, and the
        /// incidents to secure are spawned on that path.
        /// </summary>
        public static string VipDistance(Scene s)
        {
            try
            {
                if (s == null || s.sceneMovement != null) return "";
                foreach (var v in Scenes())
                {
                    if (v == s || v.Ended || v.sceneMovement == null || !Unreachable(v)) continue;
                    var task = v.sceneMovement.GetTaskExecuter().CurrentTask as com.jutsugames.operator112.gamelogic.tasks.MapMoveTask;
                    var move = task != null ? task.Move : null;
                    if (move == null || move.pathEnumerator == null) continue;
                    var path = move.pathEnumerator;
                    int cur = Mathf.Clamp(Priv.Value(move, "current", 0), 0, path.Count);
                    float along = 0f;
                    Vector3 prev = v.transform.position, at = s.transform.position;
                    for (int i = cur; i < path.Count; i++)
                    {
                        Vector3 p = path[i].Position;
                        along += Meters(prev, p);
                        prev = p;
                        if (Meters(p, at) < 60f) return "VIP " + MetersText(along) + " away";
                    }
                }
            }
            catch { }
            return "";
        }

        /// <summary>"on the move" for a scene that travels across the map (a march, a convoy, someone fleeing).</summary>
        public static string Moving(Scene s)
        {
            try { return s.onMove && s.sceneMovement != null ? "on the move" : ""; }
            catch { return ""; }
        }

        /// <summary>A major (area) fire: only units with a water tank can fight it, and they pick a burning sector themselves.</summary>
        public static bool BigFire(Scene s)
        {
            return s != null && s.SceneInteraction is BigfireSceneInteration;
        }

        /// <summary>The major fire a unit is fighting, or null.</summary>
        public static Scene FireFought(Unit u)
        {
            try
            {
                var t = u.CurrentTask as ExtinguishAnyGridFireTask;
                if (t == null && !(u.CurrentTask is ExtinguishGridFireTask)) return null;
                // The area it was sent to may have gone out or merged: it keeps fighting the nearest one.
                var sent = t != null ? Priv.Field<Scene>(t, "bigFireScene") : null;
                var fires = Scenes().Where(x => BigFire(x) && !x.Ended).ToList();
                if (sent != null && fires.Contains(sent)) return sent;
                return fires.OrderBy(x => Vector3.Distance(x.transform.position, u.transform.position)).FirstOrDefault();
            }
            catch { }
            return null;
        }

        /// <summary>"water 40%" for a unit with a tank, else empty.</summary>
        public static string Water(Unit u)
        {
            try
            {
                var v = u.Squad.VehicleType;
                if (v == null || v.WaterCapacity <= 0f) return "";
                return "water " + Mathf.RoundToInt(100f * Mathf.Max(0f, u.Squad.WaterAmount) / v.WaterCapacity) + "%";
            }
            catch { return ""; }
        }

        public static bool Stuck(Unit u)
        {
            try { return u.IsImmobilized; } catch { return false; }
        }

        public static bool HasWater(Unit u)
        {
            try { return u.CanExtinguish(); } catch { return false; }
        }

        /// <summary>How much of the city is burning in a major fire.</summary>
        public static string FireSize(Scene s)
        {
            try
            {
                var g = Gm.GridsParent.FireGrid;
                int n = g.BurningTiles.Count;
                return n == 1 ? "1 sector burning" : n + " sectors burning";
            }
            catch { return ""; }
        }

        /// <summary>
        /// A scene units cannot attend (a scenario's plane still in the air, a backup marker):
        /// any unit sent there only radios that it is not possible.
        /// </summary>
        public static bool Unreachable(Scene s)
        {
            return s != null && s.SceneInteraction is com.jutsugames.operator112.gamelogic.incidents.NoSolvableSceneInteraction;
        }

        /// <summary>A call whose scene has not appeared yet.</summary>
        public static string CallLine(Incident i)
        {
            var c = i.incidentInstance.conversation;
            if (c == null) return "Incident, no location yet";
            if (c.rolling) return "Call in progress" + (c.isLocationSet ? "" : ", locating");
            return c.isLocationSet ? "Call, located" : "Call, locating";
        }

        // ---------------- scene details ----------------

        /// <summary>Has the game revealed what is at the scene (a unit arrived or a camera watches it)?</summary>
        public static bool OnsiteKnown(Scene s)
        {
            return s.playerReacted || s.IsWatched;
        }

        public static List<OnsiteItemObject> OnsiteItems(Scene s)
        {
            if (s.Onsite == null) return new List<OnsiteItemObject>();
            return s.Onsite.GetOnsiteItems().Where(o => o != null && o.Active && !o.IsBeingTransported()).ToList();
        }

        public static string ItemKind(OnsiteItemType t)
        {
            switch (t)
            {
                case OnsiteItemType.SUSPECT_FIGHTING: return "suspect, fighting";
                case OnsiteItemType.SUSPECT_IN_CHAINS: return "suspect arrested, needs a police car to take them away";
                case OnsiteItemType.SUSPECT_IN_TRANSPORT: return "suspect being taken away";
                case OnsiteItemType.SUSPECT: return "suspect";
                case OnsiteItemType.INJURED: return "injured";
                case OnsiteItemType.INJURED_HEAVY: return "badly injured";
                case OnsiteItemType.INJURED_UNSTABLE: return "injured, unstable";
                case OnsiteItemType.DYING: return "dying";
                case OnsiteItemType.INJURED_TO_HOSPITAL: return "injured, needs an ambulance to hospital";
                case OnsiteItemType.INJURED_IN_TRANSPORT: return "injured, on the way to hospital";
                case OnsiteItemType.FIRE: return "fire";
                case OnsiteItemType.TECH: return "technical work";
                case OnsiteItemType.DEAD: return "dead";
                case OnsiteItemType.SEARCH: return "search";
                case OnsiteItemType.WORK_POLICE: return "police work";
                case OnsiteItemType.WORK_MEDICAL: return "medical work";
                case OnsiteItemType.BOMB: return "bomb";
                case OnsiteItemType.ONSITE_SEARCH: return "search the area";
            }
            return "";
        }

        public static string OnlyForName(OnlyFor f)
        {
            switch (f)
            {
                case OnlyFor.POLICE: return "police";
                case OnlyFor.MEDIC: return "medics";
                case OnlyFor.FIREFIGHTERS: return "firefighters";
            }
            return "";
        }

        public static string ItemLine(OnsiteItemObject o)
        {
            string name = "";
            try { name = Speech.Clean(o.GetObjectName()); } catch { }
            if (name.StartsWith("!!UNSET", StringComparison.Ordinal)) name = "";
            string kind = ItemKind(o.OnsiteType);
            string who = OnlyForName(o.OnlyFor);
            int working = 0;
            try { working = o.CountToWorkingMembers(); } catch { }
            return Speech.Join(name.Length > 0 ? name : kind, name.Length > 0 ? kind : "",
                o.Done ? "done" : "", o.IsBlocked ? Speech.Clean(o.GetBlockerName()) : "",
                who.Length > 0 && !o.Done ? "for " + who : "",
                working > 0 ? working + " working on it" : "");
        }

        /// <summary>Which services the scene still needs, from what the game has shown.</summary>
        public static List<ManagementObject.ObjectType> Needs(Scene s)
        {
            var need = new List<ManagementObject.ObjectType>();
            Action<ManagementObject.ObjectType> add = t => { if (!need.Contains(t)) need.Add(t); };
            if (OnsiteKnown(s))
            {
                foreach (var o in OnsiteItems(s))
                {
                    if (o.Done) continue;
                    switch (o.OnsiteType)
                    {
                        case OnsiteItemType.SUSPECT_FIGHTING:
                        case OnsiteItemType.SUSPECT:
                        case OnsiteItemType.SUSPECT_IN_CHAINS:
                        case OnsiteItemType.WORK_POLICE:
                        case OnsiteItemType.BOMB:
                            add(ManagementObject.ObjectType.POLICE); break;
                        case OnsiteItemType.INJURED:
                        case OnsiteItemType.INJURED_HEAVY:
                        case OnsiteItemType.INJURED_UNSTABLE:
                        case OnsiteItemType.DYING:
                        case OnsiteItemType.INJURED_TO_HOSPITAL:
                        case OnsiteItemType.WORK_MEDICAL:
                            add(ManagementObject.ObjectType.MEDICAL); break;
                        case OnsiteItemType.FIRE:
                        case OnsiteItemType.TECH:
                            add(ManagementObject.ObjectType.FIRE); break;
                    }
                    switch (o.OnlyFor)
                    {
                        case OnlyFor.POLICE: add(ManagementObject.ObjectType.POLICE); break;
                        case OnlyFor.MEDIC: add(ManagementObject.ObjectType.MEDICAL); break;
                        case OnlyFor.FIREFIGHTERS: add(ManagementObject.ObjectType.FIRE); break;
                    }
                }
                // Nothing but a body left: either service takes care of it (see BodyOnly), so no one service is "the" need.
                if (need.Count > 0 || Bodies(s) > 0) return need;
            }
            var t = s.SceneTypeView;
            if ((t & Scene.SceneType.POLICE) != 0) add(ManagementObject.ObjectType.POLICE);
            if ((t & Scene.SceneType.MEDICAL) != 0) add(ManagementObject.ObjectType.MEDICAL);
            if ((t & (Scene.SceneType.FIRE | Scene.SceneType.BIGFIRE)) != 0) add(ManagementObject.ObjectType.FIRE);
            return need;
        }

        /// <summary>Items of these kinds at the scene that still need work, as far as the game has shown them.</summary>
        public static int Count(Scene s, params OnsiteItemType[] kinds)
        {
            if (s == null || !OnsiteKnown(s)) return 0;
            return OnsiteItems(s).Count(o => !o.Done && kinds.Contains(o.OnsiteType));
        }

        public static int Bodies(Scene s) { return Count(s, OnsiteItemType.DEAD); }

        /// <summary>Suspects still to arrest.</summary>
        public static int Suspects(Scene s) { return Count(s, OnsiteItemType.SUSPECT, OnsiteItemType.SUSPECT_FIGHTING); }
        public static int Arrested(Scene s) { return Count(s, OnsiteItemType.SUSPECT_IN_CHAINS); }
        public static int Injured(Scene s) { return Count(s, OnsiteItemType.INJURED, OnsiteItemType.INJURED_HEAVY, OnsiteItemType.INJURED_UNSTABLE, OnsiteItemType.DYING); }
        public static int ToHospital(Scene s) { return Count(s, OnsiteItemType.INJURED_TO_HOSPITAL); }
        public static bool Fighting(Scene s) { return Count(s, OnsiteItemType.SUSPECT_FIGHTING) > 0; }

        /// <summary>
        /// A body that no other work brings a crew for: police or an ambulance takes it, and the
        /// incident stays open until one of them does.
        /// </summary>
        public static bool BodyOnly(Scene s, List<ManagementObject.ObjectType> need)
        {
            return Bodies(s) > 0 && !need.Contains(ManagementObject.ObjectType.POLICE) && !need.Contains(ManagementObject.ObjectType.MEDICAL);
        }

        /// <summary>Hints the report shows ("Armed suspects", "Many injured"...).</summary>
        public static List<string> Hints()
        {
            var l = new List<string>();
            var g = Gm;
            if (g == null || g.incidentInfo == null) return l;
            var list = Priv.Field<SceneHintsList>(g.incidentInfo, "sceneHintsList");
            if (list == null || !list.gameObject.activeInHierarchy) return l;
            foreach (var tag in list.GetComponentsInChildren<SceneHintTag>(false))
            {
                var tmp = Priv.Field<TMPro.TMP_Text>(tag, "text");
                string s = Ui.Text(tmp);
                if (s.Length > 0 && Ui.Visible(tmp) && !l.Contains(s)) l.Add(s);
            }
            return l;
        }

        // ---------------- units ----------------

        public static List<Unit> Units()
        {
            var g = Gm;
            if (g == null) return new List<Unit>();
            // In the order of the management list (Unit #1, #2, ...), not the spawn order.
            // That list shows the squads newest last: the save keeps them the other way round.
            var order = g.levelData != null && g.levelData.squads != null ? g.levelData.squads : new List<com.jutsugames.operator112.gamelogic.squads.Squad>();
            return g.unitList.Where(u => u != null && u.Squad != null)
                .OrderBy(u => { int i = order.IndexOf(u.Squad); return i < 0 ? int.MaxValue : order.Count - i; }).ToList();
        }

        public static UnitStatusType Status(Unit u)
        {
            try { return u.CurrentState != null ? u.CurrentState.UnitStatus : UnitStatusType.IDLE; }
            catch { return UnitStatusType.IDLE; }
        }

        public static string StatusName(UnitStatusType t)
        {
            switch (t)
            {
                case UnitStatusType.IDLE: return "idle";
                case UnitStatusType.CHASING: return "chasing";
                case UnitStatusType.GOING: return "driving";
                case UnitStatusType.GOING_TO_INCIDENT: return "going to an incident";
                case UnitStatusType.GOING_TO_BASE: return "returning to base";
                case UnitStatusType.SOLVING_INCIDENT: return "at an incident";
                case UnitStatusType.INACTIVE: return "out of action";
                case UnitStatusType.IMMOBILIZED: return "stuck";
                case UnitStatusType.FIGHTING: return "fighting";
                case UnitStatusType.PATROLLING: return "patrolling";
                case UnitStatusType.DEAD: return "lost";
                case UnitStatusType.DEPLOYED: return "deployed";
            }
            return t.ToString().ToLowerInvariant();
        }

        public static bool Usable(Unit u)
        {
            var st = Status(u);
            return st != UnitStatusType.DEAD && st != UnitStatusType.INACTIVE && !u.IsDead && !u.IsInactive;
        }

        /// <summary>Free for a new job right away (not busy at or on the way to a scene).</summary>
        public static bool Free(Unit u)
        {
            // Carrying suspects or patients to jail or hospital: busy, whatever the status says.
            try { if (u.Squad != null && u.Squad.TransportCount > 0) return false; } catch { }
            // Fighting a major fire: it drives from sector to sector, but it is busy.
            if (FireFought(u) != null) return false;
            // Stuck (buried in snow, say) until another unit frees it.
            if (Stuck(u)) return false;
            switch (Status(u))
            {
                case UnitStatusType.IDLE:
                case UnitStatusType.PATROLLING:
                case UnitStatusType.GOING_TO_BASE:
                case UnitStatusType.GOING:
                    return true;
            }
            return false;
        }

        /// <summary>"any unit can search, 9 sectors left, Unit #1 and Unit #8 searching" for an open search area.</summary>
        public static string SearchWords(Scene s)
        {
            try
            {
                if (s.search == null || !s.search.active || s.search.SearchResolved) return "";
                var cells = s.search.GetSearchGrids().Where(c => c != null).ToList();
                var names = cells.SelectMany(c => c.UnitsInGrid).Where(u => u != null && u.Squad != null).Distinct().Select(UnitName).ToArray();
                return Speech.Join("any unit can search", cells.Count + (cells.Count == 1 ? " sector left" : " sectors left"),
                    names.Length > 0 ? "searching now: " + string.Join(" and ", names) : "");
            }
            catch (Exception e) { Log.Error("SearchWords", e); return ""; }
        }

        /// <summary>The incident a unit is standing at, or null.</summary>
        public static Scene AtScene(Unit u)
        {
            return u != null && u.atOnsite != null ? u.atOnsite.sceneMarker : null;
        }

        /// <summary>Is the unit at this incident or on its way to it?</summary>
        public static bool OnScene(Unit u, Scene s) { return s != null && Target(u) == s; }

        /// <summary>
        /// Why the game would ignore an order to drive somewhere now, or "" when the unit
        /// would go. The game's own rules (OnsiteScene.CanInterruptScene, the immobilized and
        /// deployed states): a refused order is only a recorded "We can't do that!".
        /// </summary>
        public static string CantGo(Unit u)
        {
            if (u == null) return "is gone";
            if (!Usable(u)) return "is out of action";
            if (Stuck(u)) return "is stuck and waits for help";
            if (Status(u) == UnitStatusType.DEPLOYED) return "is deployed at its post";
            try { if (u.DontDisturb) return "can't take orders now"; } catch { }
            var at = AtScene(u);
            if (at == null) return "";
            try
            {
                if (u.Squad.isEnteringOnSite) return "is just arriving at " + Title(at) + ", try again in a moment";
                if (u.Squad.isLeavingOnSite) return "is just leaving " + Title(at) + ", try again in a moment";
                if (!u.atOnsite.CanInterruptScene(u.Squad))
                    return "can't leave " + Title(at) + ": it is the only unit there and the injured still need it";
            }
            catch (Exception e) { Log.Error("CantGo", e); }
            return "";
        }

        /// <summary>Boats reach only incidents on water, and land units only those on land; the game drops the order otherwise.</summary>
        public static bool CanReach(Unit u, Scene s)
        {
            try
            {
                var loc = s.IncidentScene != null ? s.IncidentScene.Location : null;
                return loc == null || u.CanGoToLocation(loc);
            }
            catch { return true; }
        }

        /// <summary>The game holds normal speed while a call rings or is going.</summary>
        public static bool CallHoldsTime()
        {
            try { return CallWin != null && CallWin.currentConv != null; } catch { return false; }
        }

        /// <summary>A difficulty that takes the pause button away.</summary>
        public static bool NoPause()
        {
            try { return Singleton<com.jutsugames.operator112.util.Config>.instance.devConfig.game.dificultyConfig.GetDificulty(Gm.levelData.dificulty).noActivePause; }
            catch { return false; }
        }

        public static bool Boat(Unit u) { return u is WaterFollower && !((WaterFollower)u).waterRoadUnit; }

        /// <summary>Free seats for arrested suspects (police) or patients (ambulance).</summary>
        public static int Room(Unit u)
        {
            try { return Math.Max(0, u.Squad.FreeSeats); } catch { return 0; }
        }

        public static string RoomWords(Unit u)
        {
            int n = Room(u);
            return n > 0 ? "room for " + n : "no room";
        }

        public static string PoiName(com.jutsugames.worldmaker.data.PoiType t)
        {
            switch (t)
            {
                case com.jutsugames.worldmaker.data.PoiType.POLICE_STATION: return "police station";
                case com.jutsugames.worldmaker.data.PoiType.HOSPITAL: return "hospital";
                case com.jutsugames.worldmaker.data.PoiType.FIRE_STATION: return "fire station";
                case com.jutsugames.worldmaker.data.PoiType.PORT: return "port";
            }
            return "";
        }

        public static string DistrictAt(Vector3 at)
        {
            try
            {
                var area = Gm.CityArea;
                var p = new Vector2(at.x, at.z);
                var d = area.GetDistrictForPoint(p);
                if (d == null) d = area.GetWaterDistrictForPoint(p);
                return d != null ? Speech.Clean(d.DistrictName) : "";
            }
            catch { return ""; }
        }

        /// <summary>Where a unit without an incident is driving: "to the hospital", "to fill up with water", "to Mitte".</summary>
        public static string Heading(Unit u)
        {
            try
            {
                var t = u.CurrentTask;
                if (t == null) return "";
                if (t is RefillWaterTask) return "to fill up with water";
                if (t is GoToPOITask || t is TransportToPOITask)
                {
                    string n = PoiName(Priv.Value(t, "poiType", com.jutsugames.worldmaker.data.PoiType.NONE));
                    if (n.Length == 0) return "";
                    // The game picks the nearest one a moment after the order; until then there is no place to name.
                    var to = t is GoToPOITask ? Priv.Value(t, "position", default(Vector3)) : default(Vector3);
                    string where = to != default(Vector3) ? DistrictAt(to) : "";
                    return "to the " + n + (where.Length > 0 ? " in " + where : "");
                }
                if (Status(u) != UnitStatusType.GOING) return "";
                var m = t as ITaskWithDestination;
                string d = m != null ? DistrictAt(m.GetDestination()) : "";
                return d.Length > 0 ? "to " + d : "";
            }
            catch { return ""; }
        }

        public static string TypeName(ManagementObject.ObjectType t)
        {
            switch (t)
            {
                case ManagementObject.ObjectType.POLICE: return "police";
                case ManagementObject.ObjectType.MEDICAL: return "ambulance";
                case ManagementObject.ObjectType.FIRE: return "fire";
                case ManagementObject.ObjectType.ARMY: return "army";
            }
            return t.ToString().ToLowerInvariant();
        }

        /// <summary>
        /// People at the scene waiting to be driven away (injured for hospital, arrested suspects)
        /// that the units of this service already helping have no free seats for.
        /// </summary>
        public static int Unseated(Scene s, ManagementObject.ObjectType t, IEnumerable<Unit> helping)
        {
            if (s == null || s.Onsite == null || !OnsiteKnown(s)) return 0;
            var wait = t == ManagementObject.ObjectType.MEDICAL ? OnsiteItemType.INJURED_TO_HOSPITAL
                : t == ManagementObject.ObjectType.POLICE ? OnsiteItemType.SUSPECT_IN_CHAINS : (OnsiteItemType?)null;
            if (wait == null) return 0;
            int waiting = OnsiteItems(s).Count(o => !o.Done && o.OnsiteType == wait.Value);
            if (waiting == 0) return 0;
            int seats = 0;
            foreach (var u in helping)
                if (u != null && u.Squad != null && u.Squad.Type == t) { try { seats += Math.Max(0, u.Squad.FreeSeats); } catch { } }
            return Math.Max(0, waiting - seats);
        }

        /// <summary>Services the scene needs that nobody helping can cover yet, counting free seats for transport.</summary>
        public static List<ManagementObject.ObjectType> OpenNeeds(Scene s, List<Unit> helping)
        {
            // A spreading major fire can always use another unit with water.
            if (BigFire(s)) return Needs(s);
            var need = Needs(s);
            var open = need.Where(t => !helping.Any(h => h.Squad.Type == t) || Unseated(s, t, helping) > 0).ToList();
            // What a unit there has asked for and nobody is bringing yet.
            foreach (var t in Support.Gaps(s)) if (!open.Contains(t)) open.Add(t);
            if (BodyOnly(s, need) && !helping.Any(h => h.Squad.Type == ManagementObject.ObjectType.POLICE || h.Squad.Type == ManagementObject.ObjectType.MEDICAL))
            {
                open.Add(ManagementObject.ObjectType.POLICE);
                open.Add(ManagementObject.ObjectType.MEDICAL);
            }
            return open.Distinct().ToList();
        }

        public static string NeedName(ManagementObject.ObjectType t)
        {
            switch (t)
            {
                case ManagementObject.ObjectType.POLICE: return "police";
                case ManagementObject.ObjectType.MEDICAL: return "medics";
                case ManagementObject.ObjectType.FIRE: return "firefighters";
                case ManagementObject.ObjectType.ARMY: return "army";
            }
            return t.ToString().ToLowerInvariant();
        }

        public static string VehicleName(Unit u)
        {
            try
            {
                var v = u.Squad.vehicle;
                if (v == null) return "";
                string n = L("text.names." + v.ofTypeId);
                return n.Length > 0 && n != v.ofTypeId ? Speech.Clean(n) : "";
            }
            catch { return ""; }
        }

        public static string UnitName(Unit u)
        {
            string n = Speech.Clean(u.Squad.Name);
            return n.Length > 0 ? n : "Unit";
        }

        /// <summary>The scene a unit is at or heading to.</summary>
        public static Scene Target(Unit u)
        {
            if (u.atOnsite != null && u.atOnsite.sceneMarker != null) return u.atOnsite.sceneMarker;
            var fire = FireFought(u);
            if (fire != null) return fire;
            foreach (var s in Scenes())
                if (s.unitsOnWay.Contains(u)) return s;
            try
            {
                var task = u.CurrentTask as SolveSceneTask;
                if (task != null) return task.scene;
            }
            catch { }
            return null;
        }

        /// <summary>
        /// Ground distance in meters. Map positions are scaled Web Mercator: the
        /// city's mapper turns them into Mercator meters, which stretch by
        /// 1/cos(latitude), so they are scaled back to real ground meters.
        /// </summary>
        public static float Meters(Vector3 a, Vector3 b)
        {
            var g = Gm;
            var pm = g != null && g.cityGameObject != null ? g.cityGameObject.posMapper : null;
            if (pm == null) { a.y = 0; b.y = 0; return Vector3.Distance(a, b); }
            Vector2 wa = pm.ToWorldSpace(a), wb = pm.ToWorldSpace(b);
            float d = Vector2.Distance(wa, wb);
            double y = (wa.y + wb.y) / 2.0;
            double lat = 2.0 * Math.Atan(Math.Exp(y / 6378137.0)) - Math.PI / 2.0;
            return d * (float)Math.Abs(Math.Cos(lat));
        }

        /// <summary>"1.2 kilometers north east", from a to b.</summary>
        public static string Distance(Vector3 a, Vector3 b)
        {
            float m = Meters(a, b);
            string dir = m >= 10f ? Direction(a, b) : "";
            return MetersText(m) + (dir.Length > 0 ? " " + dir : "");
        }

        private static readonly string[] Compass = { "north", "north east", "east", "south east", "south", "south west", "west", "north west" };

        public static string Direction(Vector3 from, Vector3 to)
        {
            var g = Gm;
            var pm = g != null && g.cityGameObject != null ? g.cityGameObject.posMapper : null;
            if (pm == null) return "";
            Vector2 d = pm.ToWorldSpace(to) - pm.ToWorldSpace(from);
            if (d.sqrMagnitude < 1f) return "";
            float ang = Mathf.Atan2(d.x, d.y) * Mathf.Rad2Deg;
            if (ang < 0f) ang += 360f;
            return Compass[Mathf.RoundToInt(ang / 45f) % 8];
        }

        public static string MetersText(float m)
        {
            if (m < 1000f) return Mathf.RoundToInt(m / 10f) * 10 + " meters";
            return (m / 1000f).ToString("0.0") + " kilometers";
        }

        public static string UnitLine(Unit u, Scene relativeTo = null)
        {
            var st = Status(u);
            var target = Target(u);
            string where = "";
            if (target != null && target != relativeTo)
            {
                bool at = u.atOnsite != null && u.atOnsite.sceneMarker == target;
                where = (at ? "at " : "to ") + Title(target);
            }
            else if (target != null && target == relativeTo)
                where = u.atOnsite != null && u.atOnsite.sceneMarker == target ? "already at this incident" : "already on the way here";
            else where = Heading(u);
            string status = Stuck(u) ? "stuck, waiting for help" : StatusName(st);
            if (target == null && where.Length > 0 && st == UnitStatusType.GOING_TO_BASE) status = "driving";
            if (where.Length > 0 && (st == UnitStatusType.GOING_TO_INCIDENT || st == UnitStatusType.SOLVING_INCIDENT)) status = "";
            if (target != null && FireFought(u) == target)
            {
                status = "";
                where = target == relativeTo ? "already fighting this fire" : "fighting " + Title(target);
            }
            string dist = relativeTo != null && target != relativeTo ? Distance(u.transform.position, relativeTo.transform.position) : "";
            string carrying = "";
            try
            {
                int n = u.Squad.TransportCount;
                if (n > 0 && (st == UnitStatusType.GOING || st == UnitStatusType.GOING_TO_BASE)) status = "transporting";
                if (n > 0) carrying = "carrying " + n + (u.Squad.Type == ManagementObject.ObjectType.POLICE ? (n == 1 ? " suspect" : " suspects") : (n == 1 ? " patient" : " patients"));
            }
            catch { }
            // At a scene its incident says where it is.
            string district = relativeTo == null && u.atOnsite == null && u.District != null ? "in " + Speech.Clean(u.District.DistrictName) : "";
            return Speech.Join(UnitName(u), TypeName(u.Squad.Type), status, carrying, where, dist, district,
                u.ControlledByDispatcher ? "with a district dispatcher" : "");
        }

        public static string UnitDetail(Unit u)
        {
            var parts = new List<string> { UnitLine(u), VehicleName(u) };
            try
            {
                foreach (var m in u.Squad.members)
                {
                    if (m == null) continue;
                    string n = "";
                    try { n = Speech.Clean(m.appearance.FullName); } catch { }
                    parts.Add(Speech.Join(n, "health " + Mathf.RoundToInt(m.hp), m.injured ? "injured" : ""));
                }
            }
            catch { }
            try
            {
                if (u.Squad.TransportCount > 0) parts.Add("carrying " + u.Squad.TransportCount);
                if (u.Squad.VehicleType != null && u.Squad.VehicleType.TransportSeats > 0) parts.Add(u.Squad.FreeSeats + " free seats");
                parts.Add(Water(u));
            }
            catch { }
            return Speech.Join(parts.ToArray());
        }
    }
}
