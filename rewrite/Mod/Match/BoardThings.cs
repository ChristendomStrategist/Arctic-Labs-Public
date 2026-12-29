using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using HearthstoneAccess.Core;
using HearthstoneAccess.Game;
using HutongGames.PlayMaker;
using HutongGames.PlayMaker.Actions;
using UnityEngine;

namespace HearthstoneAccess
{
    // Something on the game board that a click does something to: a door, a gong, a clam
    internal abstract class BoardThing
    {
        internal abstract string Name { get; }

        // Which one it is, whatever has happened to it since
        internal abstract object Key { get; }

        internal abstract Vector3 Position { get; }

        // Whether a click would do something now: it's moving, say, while the last one is still going on
        internal abstract bool IsReady { get; }

        // What the mouse has to be on, for what only answers to the mouse itself, or does more while its button is down
        internal virtual GameObject ForMouse => null;

        internal virtual Vector3? Aim => null;

        internal virtual bool HasMoreWhenHeld => false;

        // The state machines that play what a click does
        internal abstract IEnumerable<PlayMakerFSM> Machines { get; }

        // Without the mouse. False when it can't be done
        internal abstract bool Click();

        // It's still on its way to where it's taken
        internal virtual bool IsCarried => false;

        // What came of it, when the game has it as a number instead of an animation
        internal virtual string Outcome => null;
    }

    // Finds them. Nearly everything in the corners of a board is an object with a PlayMaker state machine that waits for a
    // click on it (the game's action MousePickRandomAction); nothing else in the game has one. The rest is in the code of a
    // few boards, which asks whether the mouse is over an object and pressed.
    internal static class BoardThings
    {
        internal static List<BoardThing> Find()
        {
            var things = new List<BoardThing>();
            var boards = ShownBattlegroundsBoards();
            // The corners are turned over for a fight, and what's to click on their tavern side goes on underneath
            var underneath = boards.SelectMany(CornersOf).Select(corner => corner.m_BackContainer).Where(back => back != null).Select(back => back.transform).ToList();
            foreach (var machine in PlayMakerFSM.FsmList)
            {
                if (machine == null || !machine.isActiveAndEnabled || machine.Fsm?.ActiveState == null
                    || (boards.Count > 0 && (!boards.Any(machine.transform.IsChildOf) || underneath.Any(machine.transform.IsChildOf))))
                {
                    continue;
                }
                try
                {
                    AddThingsOf(machine, things);
                }
                catch (Exception e)
                {
                    ModLog.Error($"board: {machine.name} can't be used: {e}");
                }
            }
            if (boards.Count == 0)
            {
                things.AddRange(ThingsInCode());
            }
            // The second gem of a pair has an area over it for the click that goes on with what the first one began: that's
            // a click on the gem
            foreach (var second in Clickables(things).Where(thing => thing.IsNextStep).ToList())
            {
                var first = Clickables(things).FirstOrDefault(thing => !thing.IsNextStep && Vector3.Distance(thing.Position, second.Position) < 0.5f);
                if (first != null)
                {
                    second.StandsFor = first.Name;
                    things.Remove(first);
                }
            }
            return things;
        }

        // Battlegrounds has two or three boards at once: yours, your partner's, and the one you fight on, where your pet
        // stays in its corner of the tavern. None in other games.
        private static List<Transform> ShownBattlegroundsBoards()
        {
            var shown = new List<Transform>();
            var boards = BaconBoard.Get()?.Field<object>("m_FullBoardSkin");
            if (boards == null)
            {
                return shown;
            }
            var tavern = boards.Field<BaconBoardSkinBehaviour>("m_TavernInstance");
            bool fight = !TeammateBoard.IsShown && BaconBoard.Get().Field<TAG_BOARD_VISUAL_STATE>("m_currentBoardState") == TAG_BOARD_VISUAL_STATE.COMBAT;
            var board = TeammateBoard.IsShown ? boards.Field<BaconBoardSkinBehaviour>("m_TeammateTavernInstance") : fight ? boards.Field<BaconBoardSkinBehaviour>("m_CombatInstance") : tavern;
            shown.Add(board != null ? board.transform : BaconBoard.Get().transform);
            var petsCorner = fight && tavern != null ? tavern.m_Corners?.BL : null;
            if (petsCorner != null && petsCorner.PetCorner != null)
            {
                shown.Add(petsCorner.transform);
            }
            return shown;
        }

        private static IEnumerable<BaconBoardSkinCorner> CornersOf(Transform board)
        {
            var corners = board.GetComponent<BaconBoardSkinBehaviour>()?.m_Corners;
            return corners == null ? new BaconBoardSkinCorner[0] : new[] { corners.TL, corners.TR, corners.BL, corners.BR }.Where(corner => corner != null);
        }

        // The middle of what's shown, to tell the corners apart
        internal static Vector3 Middle()
        {
            var corners = ShownBattlegroundsBoards().SelectMany(CornersOf).Select(corner => corner.transform.position).ToList();
            if (corners.Count == 4)
            {
                return (corners[0] + corners[1] + corners[2] + corners[3]) / 4;
            }
            return (Pointer.MiddleOf(GameState.Get().GetFriendlySidePlayer().GetBattlefieldZone()) + Pointer.MiddleOf(GameState.Get().GetOpposingSidePlayer().GetBattlefieldZone())) / 2;
        }

        // ---- State machines

        private static bool Is(FsmEvent fsmEvent) => !FsmEvent.IsNullOrEmpty(fsmEvent);

        private static IEnumerable<T> ActionsOf<T>(FsmState state) where T : FsmStateAction => state.Actions.Where(action => action is T && action.Enabled).Cast<T>();

        private static IEnumerable<MousePickRandomAction> Picks(FsmState state) => ActionsOf<MousePickRandomAction>(state)
            .Where(pick => Is(pick.mouseDownGateOpen) || Is(pick.mouseDownGateClosed) || Is(pick.mouseOver) || Is(pick.mouseUp));

        private static IEnumerable<MouseHoldAction> Holds(FsmState state) => ActionsOf<MouseHoldAction>(state);

        // Something follows the mouse about in this state: what's asked for then is where it's taken
        private static bool IsCarrying(FsmState state) => state.Actions.Any(action => action is GetMouseX);

        private static bool WaitsForClick(FsmState state) => Picks(state).Any() && !IsCarrying(state);

        // The nearest state that's wanted, on the ways that lead on from this one
        private static FsmState Nearest(FsmState from, Func<FsmState, bool> wanted, Func<FsmState, bool> stopAt = null)
        {
            var seen = new HashSet<FsmState> { from };
            var next = new Queue<FsmState>(seen);
            while (next.Count > 0)
            {
                var state = next.Dequeue();
                if (wanted(state))
                {
                    return state;
                }
                if (stopAt != null && stopAt(state))
                {
                    continue;
                }
                foreach (var transition in state.Transitions)
                {
                    if (transition.ToFsmState != null && seen.Add(transition.ToFsmState))
                    {
                        next.Enqueue(transition.ToFsmState);
                    }
                }
            }
            return null;
        }

        private static FsmState After(FsmState state, FsmEvent fsmEvent) => state.Transitions.FirstOrDefault(transition => transition.FsmEvent == fsmEvent)?.ToFsmState;

        private static void AddThingsOf(PlayMakerFSM machine, List<BoardThing> things)
        {
            var now = machine.Fsm.ActiveState;
            var state = Nearest(now, WaitsForClick);
            if (state == null)
            {
                return; // it isn't one, or there's nothing more to do with it
            }
            bool isCarried = false;
            foreach (var hold in Holds(state))
            {
                isCarried |= AddPlacesToCarryTo(machine, state, machine.Fsm.GetOwnerDefaultTarget(hold.m_GameObject), hold.m_HoldEvent, things);
            }
            int index = 0;
            foreach (var pick in Picks(state))
            {
                var target = machine.Fsm.GetOwnerDefaultTarget(pick.GameObject);
                index++;
                // One that isn't there now, while it's its turn, is one that nobody sees either
                if (target == null || (state == now && !CanBeHit(target)))
                {
                    continue;
                }
                // Clicking is picking it up here: without going anywhere it'd be dropped again at once
                if (AddPlacesToCarryTo(machine, state, target, pick.mouseDownGateOpen, things))
                {
                    continue;
                }
                var answer = new Clickable.Answer
                {
                    Machine = machine,
                    State = state,
                    Pick = pick,
                    Target = target,
                    Index = index,
                    // The game follows the button itself for some: a tent's flap stays up while it's held
                    IsHeld = !isCarried && machine.Fsm.States.Any(other => Holds(other).Any(hold => machine.Fsm.GetOwnerDefaultTarget(hold.m_GameObject) == target)),
                };
                // Two machines can answer to the same object, and one to several objects in the same way
                var thing = Clickables(things).FirstOrDefault(other => other.IsSameAs(answer));
                if (thing == null)
                {
                    thing = new Clickable();
                    things.Add(thing);
                }
                thing.Add(answer);
            }
        }

        private static IEnumerable<Clickable> Clickables(List<BoardThing> things) => things.Where(thing => thing is Clickable).Cast<Clickable>();

        internal static bool CanBeHit(GameObject target)
        {
            var collider = target.activeInHierarchy ? target.GetComponent<Collider>() : null;
            return collider != null && collider.enabled;
        }

        // A coin that can be dropped in the well: a thing of its own for each place it can be taken to. False when this
        // isn't how it's picked up, or there's nowhere to take it.
        private static bool AddPlacesToCarryTo(PlayMakerFSM machine, FsmState state, GameObject carried, FsmEvent pickedUp, List<BoardThing> things)
        {
            var picked = carried != null && Is(pickedUp) ? After(state, pickedUp) : null;
            var carrying = picked == null ? null : Nearest(picked, IsCarrying, stopAt: WaitsForClick);
            if (carrying == null)
            {
                return false;
            }
            var places = Picks(carrying).Where(pick => Is(pick.mouseOver)).Select(pick => new KeyValuePair<MousePickRandomAction, FsmEvent>(pick, pick.mouseOver)).ToList();
            if (places.Count == 0)
            {
                places = Picks(carrying).Where(pick => Is(pick.mouseUp)).Select(pick => new KeyValuePair<MousePickRandomAction, FsmEvent>(pick, pick.mouseUp)).ToList();
            }
            bool any = false;
            foreach (var place in places)
            {
                var target = machine.Fsm.GetOwnerDefaultTarget(place.Key.GameObject);
                if (target != null && target != carried)
                {
                    things.Add(new Carried(machine, state, carried, pickedUp, carrying, target, place.Value));
                    any = true;
                }
            }
            return any;
        }

        private static string NameOf(GameObject target, PlayMakerFSM machine)
        {
            var parent = machine.transform.parent;
            return ObjectNames.Of(target.name, machine.name, parent != null ? parent.name : null);
        }

        // The dust or the splash that a click makes goes where the game finds the mouse (MousePick), and it looks for the real
        // one. So it's told where this click is, until the machine waits for the next.
        internal static void TellWhere(PlayMakerFSM machine, GameObject target)
        {
            var picks = machine.Fsm.States.SelectMany(state => ActionsOf<MousePick>(state)).ToList();
            if (picks.Count == 0)
            {
                return;
            }
            var place = HitTest.PlaceOn(target);
            foreach (var pick in picks)
            {
                pick.Enabled = false;
                pick.storeDidPickObject.Value = true;
                pick.storeGameObject.Value = target;
                pick.storePoint.Value = place;
                pick.storeNormal.Value = Vector3.up;
            }
            Gameplay.Get().StartCoroutine(LetItLook(machine, picks));
        }

        private static IEnumerator LetItLook(PlayMakerFSM machine, List<MousePick> picks)
        {
            float clicked = Time.time;
            do
            {
                yield return null;
            }
            while (machine != null && (Time.time - clicked < 0.3f || (machine.Fsm.ActiveState is FsmState now && !WaitsForClick(now)))); // (none once it's off)
            picks.ForEach(pick => pick.Enabled = true);
        }

        private static Vector3 PlaceOf(GameObject target) => CanBeHit(target) ? target.GetComponent<Collider>().bounds.center : target.transform.position;

        // What a click on an object reaches
        private sealed class Clickable : BoardThing
        {
            internal sealed class Answer
            {
                internal PlayMakerFSM Machine;
                internal FsmState State;
                internal MousePickRandomAction Pick;
                internal GameObject Target;
                internal int Index;
                internal bool IsHeld;

                internal bool IsWaiting => Machine != null && Machine.isActiveAndEnabled && Machine.Fsm.ActiveState == State && !Pick.Finished
                    && Target != null && CanBeHit(Target) && InputUtil.IsPlayMakerMouseInputAllowed(Target);
            }

            private readonly List<Answer> m_answers = new List<Answer>();

            internal void Add(Answer answer) => m_answers.Add(answer);

            internal bool IsSameAs(Answer answer) => m_answers.Any(mine => mine.Target == answer.Target
                || (mine.State == answer.State && mine.Pick.mouseDownGateOpen == answer.Pick.mouseDownGateOpen && mine.Pick.mouseDownGateClosed == answer.Pick.mouseDownGateClosed));

            private Answer First => m_answers[0];

            // What the makers call a progression comes after something else's click
            internal bool IsNextStep => First.Target.name.Contains("Progression");
            internal string StandsFor;

            internal override string Name => StandsFor ?? m_answers.Select(answer => NameOf(answer.Target, answer.Machine)).FirstOrDefault(name => name != null);

            // (The second step of a pair is another object than the first)
            internal override object Key => new KeyValuePair<PlayMakerFSM, int>(First.Machine, IsNextStep ? -First.Index : First.Index);

            internal override Vector3 Position => PlaceOf(First.Target);

            internal override bool IsReady => m_answers.Any(answer => answer.IsWaiting);

            internal override GameObject ForMouse => m_answers.FirstOrDefault(answer => answer.IsHeld)?.Target;

            internal override bool HasMoreWhenHeld => ForMouse != null;

            internal override IEnumerable<PlayMakerFSM> Machines => m_answers.Select(answer => answer.Machine).Distinct();

            internal override bool Click()
            {
                var waiting = m_answers.Where(answer => answer.IsWaiting).ToList();
                foreach (var answer in waiting)
                {
                    TellWhere(answer.Machine, answer.Target);
                    Press(answer.Pick);
                }
                return waiting.Count > 0;
            }

            // What MousePickRandomAction does for a click on its object (DoMousePickEvent): some things only answer every
            // few clicks, or answer differently then
            private static void Press(MousePickRandomAction pick)
            {
                var fsm = pick.Fsm;
                pick.ClickCount.Value++;
                bool open = pick.ClickCount.Value >= pick.Field<int>("m_RandomValue");
                if (open)
                {
                    pick.SetField("m_opened", true);
                    if (pick.ResetOnOpen.Value)
                    {
                        pick.ClickCount.Value = 0;
                    }
                }
                foreach (var fsmEvent in new[] { open ? pick.mouseDownGateOpen : pick.mouseDownGateClosed, pick.mouseOver, pick.mouseUp })
                {
                    if (Is(fsmEvent) && fsm.ActiveState == pick.State)
                    {
                        fsm.Event(fsmEvent);
                    }
                }
                if (pick.oneShot && fsm.ActiveState == pick.State)
                {
                    pick.Finish();
                }
            }
        }

        // Something that's picked up with the mouse, taken to a place and dropped there
        private sealed class Carried : BoardThing
        {
            private readonly PlayMakerFSM m_machine;
            private readonly FsmState m_waiting;
            private readonly GameObject m_thing;
            private readonly FsmEvent m_pickedUp;
            private readonly FsmState m_carrying;
            private readonly GameObject m_place;
            private readonly FsmEvent m_dropped;
            private bool m_isCarried;

            internal Carried(PlayMakerFSM machine, FsmState waiting, GameObject thing, FsmEvent pickedUp, FsmState carrying, GameObject place, FsmEvent dropped)
            {
                m_machine = machine;
                m_waiting = waiting;
                m_thing = thing;
                m_pickedUp = pickedUp;
                m_carrying = carrying;
                m_place = place;
                m_dropped = dropped;
            }

            internal override string Name
            {
                get
                {
                    string thing = NameOf(m_thing, m_machine), place = ObjectNames.Of(m_place.name, m_place.name, null);
                    return thing == null || place == null ? null
                        : Text.Get("ACCESSIBILITY_REWRITE_BOARD_CARRY", "{0} to {1}", thing, char.ToLowerInvariant(place[0]) + place.Substring(1));
                }
            }

            internal override object Key => new KeyValuePair<GameObject, GameObject>(m_thing, m_place);

            internal override Vector3 Position => PlaceOf(m_thing);

            internal override bool IsReady => m_machine != null && m_machine.isActiveAndEnabled && m_machine.Fsm.ActiveState == m_waiting && CanBeHit(m_thing)
                && InputUtil.IsPlayMakerMouseInputAllowed(m_thing);

            internal override IEnumerable<PlayMakerFSM> Machines => new[] { m_machine };

            internal override bool IsCarried => m_isCarried;

            internal override bool Click()
            {
                if (!IsReady)
                {
                    return false;
                }
                m_isCarried = true;
                Gameplay.Get().StartCoroutine(Carry());
                return true;
            }

            // The machine is told what the mouse would tell it: it's picked up, and a moment later it's at the place. Some
            // drop it again as soon as the mouse isn't over it any more, which would be at once.
            private IEnumerator Carry()
            {
                var letsGo = ActionsOf<GameObjectCompare>(m_carrying).ToList();
                letsGo.ForEach(compare => compare.Enabled = false);
                m_machine.Fsm.Event(m_pickedUp);
                float pickedUp = Time.time, there = 0f;
                while (m_machine != null && Time.time - pickedUp < 3f && (there == 0f || Time.time - there < 0.4f))
                {
                    if (there == 0f && m_machine.Fsm.ActiveState == m_carrying)
                    {
                        there = Time.time;
                    }
                    yield return null;
                }
                if (m_machine != null && m_machine.Fsm.ActiveState == m_carrying)
                {
                    m_machine.Fsm.Event(m_dropped);
                }
                letsGo.ForEach(compare => compare.Enabled = true);
                m_isCarried = false;
            }
        }

        // ---- What's in a board's own code

        // The mouse is the only way to these: their code asks for it itself (IsOver)
        private sealed class CodedThing : BoardThing
        {
            private readonly Func<string> m_name;
            private readonly GameObject m_target;
            private readonly Component m_aim;
            private readonly Func<string> m_outcome;

            internal CodedThing(Func<string> name, GameObject target, Component aim = null, Func<string> outcome = null)
            {
                m_name = name;
                m_target = target;
                m_aim = aim;
                m_outcome = outcome;
            }

            internal override string Name => m_name();

            internal override object Key => m_target;

            internal override Vector3 Position => PlaceOf(m_target);

            internal override bool IsReady => m_target != null && CanBeHit(m_target) && InputUtil.IsPlayMakerMouseInputAllowed(m_target);

            internal override GameObject ForMouse => m_target;

            internal override Vector3? Aim => m_aim != null ? PlaceOf(m_aim.gameObject) : (Vector3?)null;

            internal override IEnumerable<PlayMakerFSM> Machines => m_target.GetComponents<PlayMakerFSM>();

            internal override bool Click() => false;

            internal override string Outcome => m_outcome?.Invoke();
        }

        private static IEnumerable<T> InUse<T>() where T : MonoBehaviour => UnityEngine.Object.FindObjectsByType<T>(FindObjectsSortMode.InstanceID).Where(piece => piece.isActiveAndEnabled);

        private static IEnumerable<BoardThing> ThingsInCode()
        {
            var things = new List<BoardThing>();
            void Add(GameObject target, Func<string> name, Component aim = null, Func<string> outcome = null)
            {
                if (target != null && CanBeHit(target))
                {
                    things.Add(new CodedThing(name, target, aim, outcome));
                }
            }

            // The Grand Tournament's stand, its training dummy and its archery target
            foreach (var stand in InUse<TGTGrandStand>())
            {
                Add(stand.m_HumanRoot, () => Text.Get("ACCESSIBILITY_REWRITE_BOARD_HUMAN_JUDGE", "Human judge"));
                Add(stand.m_OrcRoot, () => Text.Get("ACCESSIBILITY_REWRITE_BOARD_ORC_JUDGE", "Orc judge"));
                Add(stand.m_KnightRoot, () => Text.Get("ACCESSIBILITY_REWRITE_BOARD_KNIGHT_JUDGE", "Knight judge"));
            }
            foreach (var dummy in InUse<TGTTargetDummy>())
            {
                Add(dummy.m_Body, () => Text.Get("ACCESSIBILITY_REWRITE_BOARD_DUMMY", "Target dummy"));
                Add(dummy.m_Shield, () => Text.Get("ACCESSIBILITY_REWRITE_BOARD_DUMMY_SHIELD", "Target dummy's shield"));
                Add(dummy.m_Sword, () => Text.Get("ACCESSIBILITY_REWRITE_BOARD_DUMMY_SWORD", "Target dummy's sword"));
            }
            foreach (var target in InUse<TGTArcheryTarget>())
            {
                var archery = target;
                Add(target.m_Collider01, () => Text.Get("ACCESSIBILITY_REWRITE_BOARD_ARCHERY", "Archery target"), target.m_BoxColliderBullseye,
                    () => archery.Field<bool>("m_lastArrowWasBullseye") ? Text.Get("ACCESSIBILITY_REWRITE_BOARD_BULLSEYE", "Bullseye!") : null);
            }
            // The laser gun of Goblins vs Gnomes: its buttons are among the others
            foreach (var gun in InUse<GVGLaserGun>())
            {
                Add(gun.m_GunLever, () => Text.Get("ACCESSIBILITY_REWRITE_BOARD_GUN_LEVER", "Laser gun lever"));
            }
            // Un'Goro's drum, shell and lily pads: a tune on them sets the volcano off
            foreach (var note in InUse<UNGMusic>().SelectMany(music => music.m_MusicNotes).Where(note => note?.m_CollisionObject != null))
            {
                string name = ObjectNames.Of(note.m_CollisionObject.name, note.m_CollisionObject.name, null);
                Add(note.m_CollisionObject, () => name);
            }
            // Karazhan's chemistry set, and the book with a rune on each page: when the one on the floor is the same as one
            // of them, a click on it casts a spell
            foreach (var set in InUse<KARChemistry>())
            {
                var chemistry = set;
                Add(set.m_Lever != null ? set.m_Lever.gameObject : null, () => OnOrOff(Text.Get("ACCESSIBILITY_REWRITE_BOARD_LEVER", "Lever"), chemistry.Field<bool>("m_isLeverOn")));
                Add(set.m_Knob != null ? set.m_Knob.gameObject : null, () => OnOrOff(Text.Get("ACCESSIBILITY_REWRITE_BOARD_KNOB", "Knob"), chemistry.Field<bool>("m_isKnobOn")));
            }
            foreach (var runes in InUse<KARRunes>())
            {
                var book = runes;
                bool IsFloors(string page) => book.Field<int>(page) == book.Field<int>("m_floorRuneIdx");
                string Page(string name, string page) => IsFloors(page) ? Text.Get("ACCESSIBILITY_REWRITE_BOARD_RUNE_MATCHES", "{0}, its rune matches the one on the floor", name) : name;
                Add(runes.m_BookPageL, () => Page(Text.Get("ACCESSIBILITY_REWRITE_BOARD_LEFT_PAGE", "Book's left page"), "m_leftIdx"));
                Add(runes.m_BookPageR, () => Page(Text.Get("ACCESSIBILITY_REWRITE_BOARD_RIGHT_PAGE", "Book's right page"), "m_rightIdx"));
                Add(runes.m_FloorRune, () => IsFloors("m_leftIdx") || IsFloors("m_rightIdx")
                    ? Text.Get("ACCESSIBILITY_REWRITE_BOARD_FLOOR_RUNE_MATCHES", "Rune on the floor, it matches a page")
                    : Text.Get("ACCESSIBILITY_REWRITE_BOARD_FLOOR_RUNE", "Rune on the floor"));
            }
            return things;
        }

        private static string OnOrOff(string name, bool on) => on
            ? Text.Get("ACCESSIBILITY_REWRITE_BOARD_IS_ON", "{0}, on", name)
            : Text.Get("ACCESSIBILITY_REWRITE_BOARD_IS_OFF", "{0}, off", name);
    }

    // Watches the moment after a click: which animations it started, and whether the game made a sound
    internal sealed class ClickWatch
    {
        private const float SECONDS = 0.35f;

        internal readonly BoardThing Thing;
        internal readonly string Name; // as it was before the click

        private readonly List<Fsm> m_machines;
        private readonly List<string> m_clips = new List<string>();
        private readonly Dictionary<AudioSource, float> m_playing;
        private float m_since = Time.time;
        private bool m_heard;

        internal ClickWatch(BoardThing thing)
        {
            Thing = thing;
            Name = thing.Name;
            m_machines = thing.Machines.Select(machine => machine.Fsm).ToList();
            m_machines.ForEach(machine => machine.StateChanged += OnState);
            m_playing = Playing().ToDictionary(source => source, source => source.time);
        }

        private static IEnumerable<AudioSource> Playing() => (SoundManager.Get()?.Field<Blizzard.T5.Core.Map<Assets.Global.SoundCategory, List<AudioSource>>>("m_sourcesByCategory")?.Values.SelectMany(sources => sources) ?? new AudioSource[0])
            .Where(source => source != null && source.isPlaying).Distinct();

        private void OnState(FsmState state)
        {
            foreach (var action in state.Actions.Where(action => action.Enabled))
            {
                var clip = action is AnimatorPlayAction play ? play.m_StateName : action is AnimatorPlaythroughAction through ? through.m_StateName
                    : action is AnimationPlaythroughAction animation ? animation.m_AnimName : action is PlayAnimation played ? played.animName
                    : action is SetAnimatorTrigger trigger ? trigger.trigger : null;
                if (!string.IsNullOrEmpty(clip?.Value))
                {
                    m_clips.Add(clip.Value);
                }
            }
        }

        // What to say about it, once it's clear: an empty text when the game's own sound says enough, null until then
        internal string Update()
        {
            m_heard = m_heard || Playing().Any(source => !m_playing.TryGetValue(source, out float before) || source.time < before);
            if (Thing.IsCarried)
            {
                m_since = Time.time; // what counts is what happens where it's dropped
            }
            if (Time.time - m_since < SECONDS)
            {
                return null;
            }
            Stop();
            string outcome = Thing.Outcome;
            if (outcome != null)
            {
                return outcome;
            }
            var result = ClickResults.Of(m_clips, Name + " " + string.Join(" ", m_machines.Select(machine => machine.OwnerName)), silent: !m_heard);
            ModLog.Detail($"board: a click on {Name} played {(m_clips.Count == 0 ? "nothing" : string.Join(", ", m_clips))}{(m_heard ? ", with a sound" : "")}: {result}");
            return result != ClickResult.None ? Word(result) : m_heard ? "" : Text.Get("ACCESSIBILITY_REWRITE_BOARD_CLICKED", "Clicked");
        }

        internal void Stop() => m_machines.ForEach(machine => machine.StateChanged -= OnState);

        private static string Word(ClickResult result)
        {
            switch (result)
            {
                case ClickResult.Opens: return Text.Get("ACCESSIBILITY_REWRITE_BOARD_OPENS", "Opens");
                case ClickResult.Closes: return Text.Get("ACCESSIBILITY_REWRITE_BOARD_CLOSES", "Closes");
                case ClickResult.Breaks: return Text.Get("ACCESSIBILITY_REWRITE_BOARD_BREAKS", "Breaks");
                case ClickResult.Falls: return Text.Get("ACCESSIBILITY_REWRITE_BOARD_FALLS", "Falls");
                case ClickResult.TurnsOn: return Text.Get("ACCESSIBILITY_REWRITE_BOARD_ON", "On");
                case ClickResult.TurnsOff: return Text.Get("ACCESSIBILITY_REWRITE_BOARD_OFF", "Off");
                case ClickResult.Launches: return Text.Get("ACCESSIBILITY_REWRITE_BOARD_LAUNCHES", "Launches");
                case ClickResult.Bursts: return Text.Get("ACCESSIBILITY_REWRITE_BOARD_BURSTS", "Bursts");
                case ClickResult.Shakes: return Text.Get("ACCESSIBILITY_REWRITE_BOARD_SHAKES", "Shakes");
                default: return Text.Get("ACCESSIBILITY_REWRITE_BOARD_GLOWS", "Glows");
            }
        }
    }
}
