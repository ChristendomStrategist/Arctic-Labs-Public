using System.Collections;
using System.Collections.Generic;
using System.Linq;
using HearthstoneAccess.Core;
using HearthstoneAccess.Game;
using UnityEngine;

namespace HearthstoneAccess
{
    // The pets on the game board you're looking at: your own with its treat and its toy, your teammate's, and your
    // opponent's (in Battlegrounds it's only there during a fight). What the mouse does to them goes through the game's
    // PetInputManager, which calls the pet and its things. The mod calls them the same way, so there's no mouse in it.
    internal sealed class PetPlay
    {
        private readonly IUiComponent m_parent;
        private readonly Dictionary<PetControllerGame, BoardListItem[]> m_known = new Dictionary<PetControllerGame, BoardListItem[]>();

        internal PetPlay(IUiComponent parent)
        {
            m_parent = parent;
        }

        // Always the same ones for the same pet: it gets a new body, treat and toy when it levels up
        internal IEnumerable<BoardListItem> Items()
        {
            var items = new List<BoardListItem>();
            foreach (var pet in All().Where(IsShown).OrderBy(WhoseIsIt))
            {
                if (!m_known.TryGetValue(pet, out var its))
                {
                    m_known[pet] = its = new BoardListItem[] { new PetListItem(m_parent, pet), new PetTreatItem(m_parent, pet), new PetToyItem(m_parent, pet) };
                }
                items.Add(its[0]);
                if (pet.Treat != null)
                {
                    items.Add(its[1]);
                }
                if (pet.Toy != null)
                {
                    items.Add(its[2]);
                }
            }
            return items;
        }

        // Every pet in the match that can be played with (none for spectators)
        private static List<PetControllerGame> All() => Values().Select(values => values.PetController).Where(pet => pet != null && pet.PetObject != null).Distinct().ToList();

        private static readonly List<PetInputManager.PetInteractionValues> s_none = new List<PetInputManager.PetInteractionValues>();

        private static List<PetInputManager.PetInteractionValues> Values() => InputManager.Get()?.PetInputManager?.InteractionValues ?? s_none;

        // How it's being petted. (There can be more than one after a level up, and the first is the one that counts.)
        internal static PetInputManager.PetInteractionValues ValuesOf(PetControllerGame pet) => Values().FirstOrDefault(values => values.PetController == pet);

        // (Asked in every frame)
        internal static PetControllerGame Yours()
        {
            foreach (var values in Values())
            {
                var pet = values.PetController;
                if (pet != null && pet.PetObject != null && IsYours(pet))
                {
                    return pet;
                }
            }
            return null;
        }

        internal static bool IsYours(PetControllerGame pet) => pet.IsFriendly(includeTeammate: false);

        // Your teammate's is on their board, where the camera goes when you look at it, or in a fight on yours if you have
        // no pet yourself
        private static bool IsShown(PetControllerGame pet) => Camera.main != null && HitTest.IsOnScreen(Camera.main, pet.transform.position);

        private static int WhoseIsIt(PetControllerGame pet) => IsYours(pet) ? 0 : pet.IsFriendlyTeammate() ? 1 : 2;

        internal static string NameOf(PetControllerGame pet)
        {
            var record = GameDbf.Pet.GetRecord(pet.PetId);
            return record != null ? (string)record.Name : GameStrings.Get("GLUE_PET_PREVIEW");
        }

        internal static string SkinOf(PetControllerGame pet)
        {
            var record = GameDbf.PetVariant.GetRecord(pet.PetVariantId);
            return record != null ? (string)record.Name : null;
        }

        // It goes up in the middle of a match, before the collection knows
        internal static int LevelOf(PetControllerGame pet)
        {
            int now = pet.Field<int>("m_lastKnownLevel");
            return now > 0 ? now : PetsManager.Get() != null && PetsManager.Get().TryGetPetInfo(pet.PetId, out var info) ? info.CurrentLevel : 0;
        }

        // What has to be clicked: its body, or what's drawn of it
        internal static Vector3 PlaceOf(PetControllerGame pet)
        {
            var body = pet.GetComponentsInChildren<Collider>().FirstOrDefault(collider => collider.enabled);
            return body != null ? body.bounds.center : pet.PetObject.transform.position;
        }
    }

    // A pet itself. Enter pets your own or your teammate's: once is a stroke, and a few in a row keep it up. Your
    // opponent's doesn't like it.
    internal sealed class PetListItem : BoardListItem
    {
        private readonly PetControllerGame m_pet;

        internal PetListItem(IUiComponent parent, PetControllerGame pet) : base(parent)
        {
            m_pet = pet;
        }

        internal override BoardPart Part => BoardPart.Pets;

        internal override string EnterHelp => m_pet.IsFriendly(includeTeammate: true)
            ? Text.Get("ACCESSIBILITY_REWRITE_PET_HELP_PET", "Press {0} to pet it, and again and again to keep petting it.", KeyBinding.CONFIRM)
            : Text.Get("ACCESSIBILITY_REWRITE_PET_HELP_POKE", "Press {0} to poke it.", KeyBinding.CONFIRM);

        internal override List<string> GetLines()
        {
            string name = PetPlay.NameOf(m_pet), skin = PetPlay.SkinOf(m_pet);
            bool isYours = PetPlay.IsYours(m_pet);
            string whose = isYours ? Text.Get("ACCESSIBILITY_REWRITE_PET_YOURS", "Your pet, {0}", name)
                : m_pet.IsFriendlyTeammate() ? Text.Get("ACCESSIBILITY_REWRITE_PET_TEAMMATES", "Your teammate's pet, {0}", name)
                : Text.Get("ACCESSIBILITY_REWRITE_PET_OPPONENTS", "Your opponent's pet, {0}", name);
            var lines = new List<string> { PetLevelUps.IsReady(m_pet) ? Text.Get("ACCESSIBILITY_REWRITE_PET_WAITING", "{0}, ready to level up", whose) : whose };
            if (skin != name)
            {
                CardWords.AddLineIfExists(skin, lines);
            }
            if (isYours && PetPlay.LevelOf(m_pet) > 0)
            {
                lines.Add(PetWords.Level(PetPlay.LevelOf(m_pet), GameDbf.GetIndex().GetPetLevels(m_pet.PetId).Count));
            }
            return lines;
        }

        // What letting the mouse's button go over it does (PetInputManager.HandleMouseUpOnPet)
        internal override void Press(int? number)
        {
            var values = PetPlay.ValuesOf(m_pet);
            if (PetLevelUps.IsReady(m_pet))
            {
                m_pet.HandleEvent(PetEventType.CLIENT_POKE); // that's what it's been waiting for
                return;
            }
            bool wasPetted = values?.HasBeenPet ?? false;
            if (values != null && values.TryPoke())
            {
                if (values.HasBeenPet && !wasPetted)
                {
                    Ui.Output(m_parent, Text.Get("ACCESSIBILITY_REWRITE_PET_PETTING", "Petting {0}.", PetPlay.NameOf(m_pet)));
                }
                else if (values.PokesAccumulated == 0f) // it starts over once it's had enough
                {
                    Ui.Output(m_parent, Text.Get("ACCESSIBILITY_REWRITE_PET_ANGRY", "{0} is angry.", PetPlay.NameOf(m_pet)));
                }
            }
            else if (values == null || m_pet.AreInteractionsBlocked || values.PokeCooldown > 0.5f)
            {
                Ui.Output(m_parent, BoardClicker.NotReady);
            }
        }
    }

    // What your own pet has beside it, which Enter does something with that takes a while: it goes on, a step in every
    // frame, for as long as you're on it
    internal abstract class PetBelongingItem : BoardListItem
    {
        private const float LONGEST = 60f; // without Enter: nothing takes that long, unless the game got stuck in it

        protected readonly PetControllerGame m_pet;
        private PetHand m_hand;
        private IEnumerator m_play;
        private float m_lastPress;

        protected PetBelongingItem(IUiComponent parent, PetControllerGame pet) : base(parent)
        {
            m_pet = pet;
        }

        internal override BoardPart Part => BoardPart.Pets;

        protected abstract PetItem Thing { get; }

        // Null when it can be used now, else why not
        protected abstract string WhyNot();

        // Yields once a frame
        protected abstract IEnumerable Play(PetHand hand);

        internal override void Press(int? number)
        {
            m_lastPress = Time.time;
            if (m_play != null)
            {
                m_hand.Press();
                return;
            }
            string whyNot = m_pet.AreInteractionsBlocked ? BoardClicker.NotReady : WhyNot();
            if (whyNot != null)
            {
                Ui.Output(m_parent, whyNot);
                return;
            }
            m_hand = new PetHand(m_parent, m_pet, Thing);
            m_play = Play(m_hand).GetEnumerator();
            Step();
        }

        internal override void Update()
        {
            if (m_play == null)
            {
                return;
            }
            if (BoardClicker.IsEnterHeld)
            {
                m_lastPress = Time.time;
            }
            // A choice came up, say: the game takes it out of your hand then (PetInputManager.Update)
            if (!m_hand.IsThere || (m_hand.IsHolding && m_pet.AreInteractionsBlocked) || Time.time - m_lastPress > LONGEST)
            {
                LetGo();
                return;
            }
            Step();
        }

        private void Step()
        {
            if (!m_play.MoveNext())
            {
                LetGo();
            }
        }

        internal override void LetGo()
        {
            var play = m_play;
            var hand = m_hand;
            m_play = null;
            m_hand = null;
            if (play != null)
            {
                (play as System.IDisposable)?.Dispose();
                hand.LetGo();
            }
        }
    }

    // The treat beside your own pet. Giving it is progress for the pet, as with the mouse, and a new one comes after a
    // while.
    internal sealed class PetTreatItem : PetBelongingItem
    {
        internal PetTreatItem(IUiComponent parent, PetControllerGame pet) : base(parent, pet)
        {
        }

        protected override PetItem Thing => m_pet.Treat;

        internal override string EnterHelp => Text.Get("ACCESSIBILITY_REWRITE_PET_HELP_TREAT", "Press {0} to give it to {1}.", KeyBinding.CONFIRM, PetPlay.NameOf(m_pet));

        internal override List<string> GetLines()
        {
            string treat = GameStrings.Get("GLUE_PETPREVIEW_REACTIONS_TREAT"), what = WhatItIs();
            return new List<string>
            {
                !IsThere ? Text.Get("ACCESSIBILITY_REWRITE_PET_TREAT_GONE", "{0}, none right now", treat) : what != null ? treat + ", " + what : treat,
            };
        }

        private bool IsThere => m_pet.Treat != null && (m_pet.Treat as PetTreat)?.m_treatGenerationCoroutine == null && m_pet.Treat.Property<bool>("IsItemEnabled");

        protected override string WhyNot()
        {
            if (!IsThere)
            {
                return Text.Get("ACCESSIBILITY_REWRITE_PET_NO_TREAT", "There's no treat right now.");
            }
            // Two of them take a moment to come back after they've been dropped
            bool isOnItsWayBack = m_pet.Treat is Pet9Treat maggot ? maggot.Field<bool>("m_timerActive") : m_pet.Treat is Pet16Treat murloc && murloc.Field<object>("bounceCoroutine") != null;
            return isOnItsWayBack ? BoardClicker.NotReady : null;
        }

        // (Null for those that can't be told from the game's own names for them)
        private string WhatItIs()
        {
            switch (m_pet.PetId)
            {
                case 4: return Text.Get("ACCESSIBILITY_REWRITE_PET_TREAT_BERRY", "space berry"); // Rabbit'ath
                case 6: return Text.Get("ACCESSIBILITY_REWRITE_PET_TREAT_BONE", "bone"); // Arfus
                case 7: // Ysera
                case 12: return Text.Get("ACCESSIBILITY_REWRITE_PET_TREAT_FRUIT", "fruit"); // Q'onzu
                case 8: return Text.Get("ACCESSIBILITY_REWRITE_PET_TREAT_RIBS", "ribs"); // Hogger
                case 9: return Text.Get("ACCESSIBILITY_REWRITE_PET_TREAT_MAGGOT", "maggot"); // Deathling
                case 15: // Mr. Bigglesworth
                    return m_pet.Treat is Pet15Treat fish && fish.activateRare ? Text.Get("ACCESSIBILITY_REWRITE_PET_TREAT_RARE_FISH", "N'Zoth fish") : Text.Get("ACCESSIBILITY_REWRITE_PET_TREAT_FISH", "fish");
                case 16: return Text.Get("ACCESSIBILITY_REWRITE_PET_TREAT_MURLOC", "murloc"); // N'Zoth
                default: return null;
            }
        }

        protected override IEnumerable Play(PetHand hand)
        {
            hand.PickUp();
            foreach (var _ in hand.MoveTo(hand.OverPet, 0.5f)) yield return null;
            foreach (var _ in hand.HoldOverPet(0.4f)) yield return null;
            if (!hand.IsHolding)
            {
                yield break;
            }
            hand.LetGo(isOverPet: true);
            hand.Say(m_pet.Treat is Pet16Treat
                ? Text.Get("ACCESSIBILITY_REWRITE_PET_DRAINS", "{0} drains it.", hand.Pet)
                : Text.Get("ACCESSIBILITY_REWRITE_PET_EATS", "{0} eats it.", hand.Pet));
        }
    }

    // The toy beside your own pet (PetToys: each pet's is played with in its own way)
    internal sealed class PetToyItem : PetBelongingItem
    {
        internal PetToyItem(IUiComponent parent, PetControllerGame pet) : base(parent, pet)
        {
        }

        protected override PetItem Thing => m_pet.Toy;

        private bool CanBeHeld => m_pet.Toy != null && m_pet.Toy.IsDraggable;

        internal override string EnterHelp => CanBeHeld
            ? Text.Get("ACCESSIBILITY_REWRITE_PET_HELP_TOY", "Press {0} to play with it, or hold {0} to keep hold of it.", KeyBinding.CONFIRM)
            : Text.Get("ACCESSIBILITY_REWRITE_PET_HELP_TOY_CLICK", "Press {0} to play with it.", KeyBinding.CONFIRM);

        internal override List<string> GetLines()
        {
            string toy = GameStrings.Get("GLUE_PETPREVIEW_REACTIONS_TOY"), what = PetToys.NameOf(m_pet.Toy);
            var lines = new List<string> { what != null ? toy + ", " + what : toy };
            CardWords.AddLineIfExists(PetToys.HowItStands(m_pet.Toy, PetPlay.NameOf(m_pet)), lines);
            if (CanBeHeld)
            {
                lines.Add(BoardThingsItem.HoldHint);
            }
            return lines;
        }

        protected override string WhyNot() => PetToys.IsReady(m_pet.Toy) ? null : BoardClicker.NotReady;

        protected override IEnumerable Play(PetHand hand) => PetToys.Play(hand);
    }

    // Your hand with a treat or a toy in it: what the mouse does when it drags one. What's held is somewhere on a plane
    // above the board that faces the camera (PetInputManager.Update), and the game hears about the pet under it first.
    internal sealed class PetHand
    {
        private readonly IUiComponent m_parent;
        private readonly PetControllerGame m_pet;
        private readonly Camera m_camera = Camera.main;
        private readonly Plane m_plane;
        private bool m_isDown;
        private bool m_isOverPet;
        private bool m_wasPressed;

        internal PetHand(IUiComponent parent, PetControllerGame pet, PetItem thing)
        {
            m_parent = parent;
            m_pet = pet;
            Thing = thing;
            Pet = PetPlay.NameOf(pet);
            m_plane = new Plane(-m_camera.transform.forward, new Vector3(0f, 5f, 0f));
            OverPet = Over(PetPlay.PlaceOf(pet));
            Place = Over(thing.transform.position);
        }

        internal PetItem Thing { get; }

        internal string Pet { get; }

        internal bool IsThere => Thing != null && m_pet != null;

        internal bool IsHolding => IsThere && Thing.Field<bool>("m_isHoldingItem");

        // PetItem's own word for what's going on with it
        internal string State => Thing.Field<object>("m_itemState")?.ToString();

        internal void Say(string text, bool interrupt = false) => Ui.Output(m_parent, text, interrupt);

        // ---- Enter

        internal void Press() => m_wasPressed = true;

        // Once for each time it's pressed while something is going on
        internal bool TakePress()
        {
            bool was = m_wasPressed;
            m_wasPressed = false;
            return was;
        }

        // Whether to go on with it: Enter is held, or was pressed again
        internal bool GoesOn() => TakePress() | BoardClicker.IsEnterHeld;

        // ---- Places

        internal Vector3 Place { get; private set; }

        internal Vector3 OverPet { get; }

        // Where it looks as if it's held over a place on the board
        internal Vector3 Over(Vector3 place)
        {
            var ray = m_camera.ScreenPointToRay(m_camera.WorldToScreenPoint(place));
            return m_plane.Raycast(ray, out float distance) ? ray.GetPoint(distance) : place;
        }

        // Where it really is right above it
        internal Vector3 Above(Vector3 place) => m_plane.Raycast(new Ray(place, Vector3.up), out float distance) ? place + Vector3.up * distance : place;

        // From the pet towards your minions
        internal Vector3 OverBoard(float part) => Vector3.Lerp(OverPet, Over(Pointer.MiddleOf(GameState.Get().GetFriendlySidePlayer().GetBattlefieldZone())), part);

        // Round and round, from a place on: it starts and comes back there
        internal static Vector3 Round(Vector3 from, float time, float size = 1.5f, float speed = 2.5f) => from + new Vector3(size * (1f - Mathf.Cos(time * speed)), 0f, size * Mathf.Sin(time * speed));

        // ---- What it does

        internal void PickUp()
        {
            m_isDown = true;
            Thing.HandleMouseDown();
        }

        internal void LetGo(bool isOverPet = false)
        {
            if (!m_isDown || !IsThere)
            {
                return;
            }
            m_isDown = false;
            Thing.HandleMouseUp(isOverPet);
            if (IsHolding)
            {
                Thing.InterruptItem(); // nothing may be done with the pet at the moment, not even that
            }
        }

        internal void Click()
        {
            PickUp();
            LetGo();
        }

        // For one frame
        internal void HoldAt(Vector3 place, bool isOverPet = false)
        {
            if (!isOverPet && m_isOverPet)
            {
                Thing.HandleHoverOffPet();
            }
            else if (isOverPet && !m_isOverPet)
            {
                Thing.HandleHoverOnPet();
            }
            else if (isOverPet)
            {
                Thing.HandleHoverHoldPet();
            }
            m_isOverPet = isOverPet;
            Thing.UpdateItemPosition(place, Time.deltaTime);
            Place = place;
        }

        internal IEnumerable MoveTo(Vector3 place, float seconds)
        {
            var from = Place;
            for (float time = 0f; time < seconds && IsHolding; time += Time.deltaTime)
            {
                HoldAt(Vector3.Lerp(from, place, Mathf.SmoothStep(0f, 1f, time / seconds)));
                yield return null;
            }
            if (IsHolding)
            {
                HoldAt(place);
            }
        }

        // At least that long, and for as long as Enter is held
        internal IEnumerable HoldOverPet(float seconds)
        {
            for (float time = 0f; IsHolding && (time < seconds || GoesOn()); time += Time.deltaTime)
            {
                HoldAt(OverPet, isOverPet: true);
                yield return null;
            }
        }
    }

    // Your pet when it gets to a new level in the middle of a match. It waits to be clicked, and nothing else can be done
    // with it until then, so it's said without being asked: a sighted player sees it.
    internal sealed class PetLevelUps
    {
        private PetLevelUpPhase m_phase;
        private int m_variant;

        private static PetLevelUpPhase PhaseOf(PetControllerGame pet) => pet != null && pet.IsInLevelUpFlow() ? pet.Field<PetLevelUpPhase>("m_levelUpPhase") : PetLevelUpPhase.Invalid;

        internal static bool IsReady(PetControllerGame pet) => PhaseOf(pet) == PetLevelUpPhase.Anticipation;

        // In every frame
        internal void Update(IUiComponent parent, bool isBoardOpen)
        {
            var pet = PetPlay.Yours();
            var phase = PhaseOf(pet);
            if (phase == m_phase)
            {
                return;
            }
            m_phase = phase;
            if (phase == PetLevelUpPhase.Anticipation)
            {
                m_variant = pet.PetVariantId;
                string ready = Text.Get("ACCESSIBILITY_REWRITE_PET_LEVEL_UP_READY", "{0} is ready to level up.", PetPlay.NameOf(pet));
                Ui.Output(parent, isBoardOpen ? ready
                    : SpokenText.CombineSentences(ready, Text.Get("ACCESSIBILITY_REWRITE_PET_LEVEL_UP_HOW", "Press {0}, then {1}.", KeyBinding.GAME_BOARD, KeyBinding.CONFIRM)));
            }
            else if (phase == PetLevelUpPhase.Completed)
            {
                string done = GameStrings.Format("GLUE_PET_REWARD_LEVELUP", PetPlay.NameOf(pet), PetPlay.LevelOf(pet)), skin = PetPlay.SkinOf(pet);
                Ui.Output(parent, pet.PetVariantId == m_variant || string.IsNullOrEmpty(skin) ? done
                    : SpokenText.CombineSentences(done, Text.Get("ACCESSIBILITY_REWRITE_PET_NEW_SKIN", "New skin: {0}.", skin)));
            }
        }
    }
}
