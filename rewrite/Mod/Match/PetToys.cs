using System.Collections;
using System.Collections.Generic;
using HearthstoneAccess.Core;
using UnityEngine;

namespace HearthstoneAccess
{
    // How each pet's toy is played with. The game has a class of its own for every one of them, and what's here is what a
    // hand does with it: hold it over the pet, pull it, throw it. A quick press of Enter plays it out, and a held one goes
    // on for as long as it's held. The game has its own sounds for nearly all of it, so only what happens is said, once.
    // (Each Play method yields once a frame.)
    internal static class PetToys
    {
        // Null when it's one that came after this was written
        internal static string NameOf(PetItem toy)
        {
            switch (toy)
            {
                case PetToyKrush _: return Text.Get("ACCESSIBILITY_REWRITE_PET_TOY_PLUSH", "plush toy");
                case Pet4Toy _: return Text.Get("ACCESSIBILITY_REWRITE_PET_TOY_DAGGER", "dagger");
                case Pet6toy _: return Text.Get("ACCESSIBILITY_REWRITE_PET_TOY_SWORD", "sword");
                case Pet7Toy _: // one of her skins has another one
                    return toy.name.StartsWith("Pet_7_4") ? Text.Get("ACCESSIBILITY_REWRITE_PET_TOY_ARALON", "Aralon plush toy") : Text.Get("ACCESSIBILITY_REWRITE_PET_TOY_XAVIUS", "Xavius plush toy");
                case Pet8Toy _: return Text.Get("ACCESSIBILITY_REWRITE_PET_TOY_DUMMY", "training dummy");
                case Pet9Toy _: return Text.Get("ACCESSIBILITY_REWRITE_PET_TOY_BAG", "bag of toys");
                case Pet10Toy _: return Text.Get("ACCESSIBILITY_REWRITE_PET_TOY_GATE", "raid gate");
                case Pet12Toy _: return Text.Get("ACCESSIBILITY_REWRITE_PET_TOY_WINGED", "stuffed animal with wings");
                case Pet15Toy _: return Text.Get("ACCESSIBILITY_REWRITE_PET_TOY_YARN", "ball of yarn");
                case Pet16Toy _: return Text.Get("ACCESSIBILITY_REWRITE_PET_TOY_FISHING", "fishing pole");
                default: return null;
            }
        }

        // For the second line: C'Thun has a health bar while his raid is on
        internal static string HowItStands(PetItem toy, string pet) => toy is Pet10Toy && toy.Field<bool>("m_active")
            ? Text.Get("ACCESSIBILITY_REWRITE_PET_HEALTH", "{0} has {1} health.", pet, toy.Field<Pet10RaidController>("m_raidController").Health) : null;

        internal static bool IsReady(PetItem toy)
        {
            switch (toy)
            {
                case Pet12Toy _: return toy.Field<object>("m_tossRoutine") == null; // it's in the air
                case Pet16Toy rod: return rod.fishingState == Pet16Toy.FishingState.READY;
                default: return toy.Property<bool>("IsItemEnabled");
            }
        }

        internal static IEnumerable Play(PetHand hand)
        {
            switch (hand.Thing)
            {
                case PetToyKrush _:
                case Pet7Toy _: return Tug(hand);
                case Pet4Toy _: return Tears(hand);
                case Pet6toy _: return Fetch(hand);
                case Pet8Toy _: return Dummy(hand);
                case Pet9Toy _: return Bag(hand);
                case Pet10Toy _: return Raid(hand);
                case Pet12Toy _: return Throw(hand);
                case Pet15Toy _: return Yarn(hand);
                case Pet16Toy rod: return Fishing(hand, rod);
                default: return hand.Thing.IsDraggable ? Unknown(hand) : UnknownClick(hand);
            }
        }

        private static void SayHangsOn(PetHand hand) => hand.Say(Text.Get("ACCESSIBILITY_REWRITE_PET_HANGS_ON", "{0} hangs on to it.", hand.Pet));

        private static void SayFliesAfter(PetHand hand) => hand.Say(Text.Get("ACCESSIBILITY_REWRITE_PET_FLIES_AFTER", "{0} flies after it.", hand.Pet));

        // King Krush's and Ysera's plush toys: held over the pet, it bites, and if it isn't let go of, the pet comes along
        // with it. Now and then Ysera flies after hers as soon as it's picked up.
        private static IEnumerable Tug(PetHand hand)
        {
            hand.PickUp();
            if (hand.State == "PetChasing")
            {
                SayFliesAfter(hand);
                var from = hand.Place;
                for (float time = 0f; hand.IsHolding && (time < 3f || hand.GoesOn()); time += Time.deltaTime)
                {
                    hand.HoldAt(PetHand.Round(from, time, size: 2.5f));
                    yield return null;
                }
                hand.LetGo();
                yield break;
            }
            foreach (var _ in hand.MoveTo(hand.OverPet, 0.5f)) yield return null;
            bool bites = false, hangsOn = false;
            for (float time = 0f, hanging = 0f; hand.IsHolding && (time < 1.5f || hand.GoesOn()); time += Time.deltaTime)
            {
                if (!hangsOn && hand.State == "PetDragging")
                {
                    hangsOn = true;
                    SayHangsOn(hand);
                }
                if (hangsOn)
                {
                    hand.HoldAt(PetHand.Round(hand.OverPet, hanging += Time.deltaTime));
                }
                else
                {
                    hand.HoldAt(hand.OverPet, isOverPet: true);
                }
                if (!bites && hand.State == "Engaged")
                {
                    bites = true;
                    hand.Say(Text.Get("ACCESSIBILITY_REWRITE_PET_BITES", "{0} bites into it.", hand.Pet));
                }
                yield return null;
            }
            hand.LetGo();
        }

        // Rabbit'ath's dagger: carried over the board, it drops a tear every few seconds, and a flower grows there, which he
        // digs his way to. Held right above his burrow for a while, it takes him along.
        private static IEnumerable Tears(PetHand hand)
        {
            hand.PickUp();
            var toy = (Pet4Toy)hand.Thing;
            var field = hand.OverBoard(1f) - toy.Field<Vector3>("m_tearOffset"); // it falls from the tip, beside your hand
            foreach (var _ in hand.MoveTo(field, 0.6f)) yield return null;
            var flowers = toy.Field<List<PetFlowerController>>("m_activeFlowers");
            int before = flowers.Count;
            bool isFed = false;
            for (float time = 0f; hand.IsHolding && !isFed && time < 12f; time += Time.deltaTime)
            {
                hand.HoldAt(PetHand.Round(field, time, size: 1f));
                if (flowers.Count > before)
                {
                    hand.Say(Text.Get("ACCESSIBILITY_REWRITE_PET_TEAR", "A tear falls, and a flower grows."));
                }
                isFed = flowers.Count < before;
                before = flowers.Count;
                yield return null;
            }
            if (isFed)
            {
                hand.Say(Text.Get("ACCESSIBILITY_REWRITE_PET_DIGS", "{0} digs over and eats it.", hand.Pet));
            }
            var burrow = toy.Field<PetBurrowController>("m_burrow").transform;
            if (hand.IsHolding && hand.GoesOn())
            {
                foreach (var _ in hand.MoveTo(hand.Above(burrow.position), 0.5f)) yield return null;
            }
            float hanging = 0f;
            while (hand.IsHolding && hand.GoesOn())
            {
                if (!toy.dragging)
                {
                    hand.HoldAt(hand.Above(burrow.position));
                }
                else
                {
                    if (hanging == 0f)
                    {
                        SayHangsOn(hand);
                    }
                    hand.HoldAt(PetHand.Round(hand.OverPet, hanging += Time.deltaTime));
                }
                yield return null;
            }
            hand.LetGo();
        }

        // Arfus' sword: pulled back like a bowstring, the farther the longer it's held, and he fetches it. (It flies the
        // other way than it's pulled, and only within the angle that PetSwordDisplay.CheckThrowCriteria allows.)
        private static IEnumerable Fetch(PetHand hand)
        {
            hand.PickUp();
            var sword = hand.Thing.Field<PetSwordDisplay>("m_swordDisplay");
            var ahead = Vector3.Lerp(Vector3.forward, Quaternion.AngleAxis(-25f, Vector3.up) * Vector3.right, 0.5f).normalized;
            for (float time = 0f; hand.IsHolding && (time < 0.5f || hand.GoesOn()); time += Time.deltaTime)
            {
                hand.HoldAt(sword.transform.TransformPoint(sword.DefaultPositon - ahead * Mathf.Min(3f, 4f * time)));
                yield return null;
            }
            hand.LetGo();
            if (!hand.Thing.Field<bool>("m_retrieving"))
            {
                yield break;
            }
            hand.Say(Text.Get("ACCESSIBILITY_REWRITE_PET_THROW", "You throw it."));
            while (hand.Thing.Field<bool>("m_retrieving"))
            {
                yield return null;
            }
            hand.Say(Text.Get("ACCESSIBILITY_REWRITE_PET_FETCHES", "{0} brings it back.", hand.Pet));
        }

        // Hogger's training dummy: pulled out of the ground, and then he hits it whenever it's held out to him. The fourth
        // time it breaks.
        private static IEnumerable Dummy(PetHand hand)
        {
            hand.PickUp();
            var post = hand.Thing.Field<Pet8ToyDisplay>("m_display").Field<Transform>("m_dummyRoot");
            hand.HoldAt(hand.Place); // it's pulled from where it was first
            foreach (var _ in hand.MoveTo(hand.Place + post.up * 2.5f, 0.6f)) yield return null;
            bool isFirst = true;
            while (hand.IsHolding && hand.Thing.Field<bool>("m_dragging") && (isFirst || hand.GoesOn()))
            {
                foreach (var _ in hand.MoveTo(hand.OverPet, 0.3f)) yield return null;
                hand.HoldAt(hand.OverPet, isOverPet: true);
                if (!hand.IsHolding)
                {
                    hand.LetGo();
                    hand.Say(Text.Get("ACCESSIBILITY_REWRITE_PET_BREAKS", "{0} breaks it.", hand.Pet));
                    yield break;
                }
                if (isFirst)
                {
                    hand.Say(Text.Get("ACCESSIBILITY_REWRITE_PET_HITS", "{0} hits it.", hand.Pet));
                }
                isFirst = false;
                // Out of his reach again (Pet8Toy.m_strikeCooldown), or he doesn't hit it
                foreach (var _ in hand.MoveTo(hand.OverPet + (hand.OverBoard(1f) - hand.OverPet).normalized * 6f, 0.4f)) yield return null;
                yield return null;
            }
            hand.LetGo();
        }

        // Deathling's bag: pull a toy out of it, and he flies after it. He gets it once it's kept still.
        private static IEnumerable Bag(PetHand hand)
        {
            hand.PickUp();
            var bag = hand.Thing.Field<Pet9ToyDisplay>("m_display").Field<Transform>("m_displayBagEmpty");
            hand.HoldAt(hand.Place); // it's pulled from where it was first
            foreach (var _ in hand.MoveTo(hand.Place + bag.forward * 3.5f, 0.6f)) yield return null;
            if (!hand.Thing.Field<bool>("m_dragging"))
            {
                hand.LetGo();
                yield break;
            }
            hand.Say(FromBag(hand.Thing.Field<object>("m_activeToy")?.ToString()));
            SayFliesAfter(hand);
            // Away from him first, and then round and round, which is too fast for him
            var around = hand.OverBoard(1f);
            foreach (var _ in hand.MoveTo(around, 0.4f)) yield return null;
            for (float time = 0f, still = 0f; hand.IsHolding && still < 10f;)
            {
                if (time < 1.5f || hand.GoesOn())
                {
                    time += Time.deltaTime;
                }
                else
                {
                    still += Time.deltaTime;
                }
                hand.HoldAt(PetHand.Round(around, time, size: 3f, speed: 3f));
                yield return null;
            }
            bool hasIt = !hand.IsHolding;
            hand.LetGo();
            if (hasIt)
            {
                hand.Say(Text.Get("ACCESSIBILITY_REWRITE_PET_CATCHES", "{0} catches it.", hand.Pet));
            }
        }

        private static string FromBag(string toy)
        {
            switch (toy)
            {
                case "Plushy": return Text.Get("ACCESSIBILITY_REWRITE_PET_BAG_PLUSH", "You pull out an Alexstrasza plush toy.");
                case "Tnt": return Text.Get("ACCESSIBILITY_REWRITE_PET_BAG_DYNAMITE", "You pull out some dynamite.");
                case "Nzoth": return Text.Get("ACCESSIBILITY_REWRITE_PET_BAG_NZOTH", "You pull out N'Zoth.");
                default: return Text.Get("ACCESSIBILITY_REWRITE_PET_BAG_TOY", "You pull out a toy.");
            }
        }

        // C'Thun's gate: a raid party of 40 comes out of it. Every press burns one of them, and it's over when they're all
        // gone. If they get his health down first, he loses his temper: a few more presses or a few seconds, and he throws a
        // tantrum. Without you there's no fight.
        private static IEnumerable Raid(PetHand hand)
        {
            hand.Click();
            if (!hand.Thing.Field<bool>("m_active"))
            {
                yield break;
            }
            hand.Say(Text.Get("ACCESSIBILITY_REWRITE_PET_RAID", "A raid party storms out. Press {0} again and again to fight it off.", KeyBinding.CONFIRM));
            var beam = hand.Thing.Field<PetItemButton>("m_button");
            bool isAngry = false;
            try
            {
                while (hand.Thing.Field<bool>("m_active"))
                {
                    yield return null;
                    if (hand.TakePress())
                    {
                        beam.HandleMouseDown();
                        beam.HandleMouseUp();
                    }
                    if (!isAngry && hand.State == "Engaged")
                    {
                        isAngry = true;
                        hand.Say(Text.Get("ACCESSIBILITY_REWRITE_PET_FURIOUS", "{0} is furious. Keep pressing {1}!", hand.Pet, KeyBinding.CONFIRM), interrupt: true);
                    }
                }
            }
            finally
            {
                if (hand.IsThere && hand.Thing.Field<bool>("m_active"))
                {
                    hand.Thing.InterruptItem();
                }
            }
            hand.Say(isAngry ? Text.Get("ACCESSIBILITY_REWRITE_PET_TANTRUM", "{0} throws a tantrum.", hand.Pet) : Text.Get("ACCESSIBILITY_REWRITE_PET_RAID_LOST", "The raid is beaten."));
        }

        // Q'onzu's: swung round and let go of, it flies the way it was going, and comes back
        private static IEnumerable Throw(PetHand hand)
        {
            hand.PickUp();
            var from = hand.Place;
            for (float time = 0f; hand.IsHolding && (time < 0.6f || hand.GoesOn()); time += Time.deltaTime)
            {
                hand.HoldAt(PetHand.Round(from, time, size: 1.5f, speed: 6f));
                yield return null;
            }
            var ahead = (hand.OverBoard(1f) - hand.Place).normalized;
            for (float time = 0f; hand.IsHolding && time < 0.2f; time += Time.deltaTime)
            {
                hand.HoldAt(hand.Place + ahead * 20f * Time.deltaTime);
                yield return null;
            }
            hand.LetGo();
            if (IsReady(hand.Thing))
            {
                yield break;
            }
            hand.Say(Text.Get("ACCESSIBILITY_REWRITE_PET_THROW", "You throw it."));
            while (!IsReady(hand.Thing))
            {
                yield return null;
            }
            hand.Say(Text.Get("ACCESSIBILITY_REWRITE_PET_COMES_BACK", "It comes back."));
        }

        // Mr. Bigglesworth's yarn: dangled over him and given to him. Now and then he burns it as soon as it's picked up.
        private static IEnumerable Yarn(PetHand hand)
        {
            hand.PickUp();
            if (!hand.IsHolding)
            {
                hand.LetGo();
                hand.Say(Text.Get("ACCESSIBILITY_REWRITE_PET_LASER", "{0} shoots it with a laser.", hand.Pet));
                yield break;
            }
            foreach (var _ in hand.MoveTo(hand.OverPet, 0.5f)) yield return null;
            foreach (var _ in hand.HoldOverPet(0.5f)) yield return null;
            if (hand.IsHolding)
            {
                hand.LetGo(isOverPet: true);
                hand.Say(Text.Get("ACCESSIBILITY_REWRITE_PET_PLAYS", "{0} plays with it.", hand.Pet));
            }
        }

        // N'Zoth's: cast it, wait for a bite, and be quick then. Pressing before that scares it off.
        private static IEnumerable Fishing(PetHand hand, Pet16Toy rod)
        {
            hand.Click();
            if (rod.fishingState == Pet16Toy.FishingState.READY)
            {
                yield break;
            }
            hand.Say(Text.Get("ACCESSIBILITY_REWRITE_PET_CAST", "The line is out. Press {0} when something bites.", KeyBinding.CONFIRM));
            bool isTooEarly = false;
            var said = Pet16Toy.FishingState.NULL;
            while (hand.IsThere && rod.fishingState != Pet16Toy.FishingState.READY)
            {
                yield return null;
                var now = rod.fishingState;
                if (hand.TakePress() && (now == Pet16Toy.FishingState.WAITING_FOR_BOBBING || now == Pet16Toy.FishingState.BOBBING))
                {
                    isTooEarly = now == Pet16Toy.FishingState.WAITING_FOR_BOBBING;
                    hand.Click();
                }
                if (now == said)
                {
                    continue;
                }
                said = now;
                switch (now)
                {
                    case Pet16Toy.FishingState.BOBBING:
                        hand.Say(Text.Get("ACCESSIBILITY_REWRITE_PET_BITE", "A bite!"), interrupt: true);
                        break;
                    case Pet16Toy.FishingState.CAUGHT:
                        string prize = Prize(rod.currentPrize);
                        hand.Say(prize != null ? Text.Get("ACCESSIBILITY_REWRITE_PET_CAUGHT", "You caught {0}.", prize) : Text.Get("ACCESSIBILITY_REWRITE_PET_CAUGHT_SOMETHING", "You caught something."), interrupt: true);
                        break;
                    case Pet16Toy.FishingState.CANCEL_OR_FAIL:
                        hand.Say(isTooEarly ? Text.Get("ACCESSIBILITY_REWRITE_PET_TOO_EARLY", "Too early.") : Text.Get("ACCESSIBILITY_REWRITE_PET_GOT_AWAY", "It got away."), interrupt: true);
                        break;
                }
            }
        }

        private static string Prize(GameObject prize)
        {
            switch (prize != null ? prize.name : null)
            {
                case "Pet_16_Toy_Puzzlebox": return Text.Get("ACCESSIBILITY_REWRITE_PET_PRIZE_PUZZLE_BOX", "a puzzle box");
                case "Pet_16_Toy_Brain": return Text.Get("ACCESSIBILITY_REWRITE_PET_PRIZE_BRAIN", "a brain");
                case "Pet_16_Toy_Eye": return Text.Get("ACCESSIBILITY_REWRITE_PET_PRIZE_EYE", "an eye");
                case "Pet_16_Toy_Tablet": return Text.Get("ACCESSIBILITY_REWRITE_PET_PRIZE_TABLET", "a tablet");
                case "Pet_16_Toy_Fishy_Orange": return Text.Get("ACCESSIBILITY_REWRITE_PET_PRIZE_ORANGE_BIG", "a big orange fish");
                case "Pet_16_Toy_Fishy_Orange_med": return Text.Get("ACCESSIBILITY_REWRITE_PET_PRIZE_ORANGE", "an orange fish");
                case "Pet_16_Toy_Fishy_Orange_small": return Text.Get("ACCESSIBILITY_REWRITE_PET_PRIZE_ORANGE_SMALL", "a small orange fish");
                case "Pet_16_Toy_Fishy_Corrupted": return Text.Get("ACCESSIBILITY_REWRITE_PET_PRIZE_CORRUPTED_BIG", "a big corrupted fish");
                case "Pet_16_Toy_Fishy_Corrupted_med": return Text.Get("ACCESSIBILITY_REWRITE_PET_PRIZE_CORRUPTED", "a corrupted fish");
                case "Pet_16_Toy_Fishy_Corrupted_small": return Text.Get("ACCESSIBILITY_REWRITE_PET_PRIZE_CORRUPTED_SMALL", "a small corrupted fish");
                case "Pet_16_Toy_Fishy_Blue": return Text.Get("ACCESSIBILITY_REWRITE_PET_PRIZE_BLUE_BIG", "a big blue fish");
                case "Pet_16_Toy_Fishy_Blue_med": return Text.Get("ACCESSIBILITY_REWRITE_PET_PRIZE_BLUE", "a blue fish");
                case "Pet_16_Toy_Fishy_Blue_small": return Text.Get("ACCESSIBILITY_REWRITE_PET_PRIZE_BLUE_SMALL", "a small blue fish");
                case "Pet_16_Toy_Egg": return Text.Get("ACCESSIBILITY_REWRITE_PET_PRIZE_EGG", "an egg");
                case "Pet_16_Toy_Crate": return Text.Get("ACCESSIBILITY_REWRITE_PET_PRIZE_CRATE", "a crate");
                case "Pet_16_Toy_CorruptedBoot": return Text.Get("ACCESSIBILITY_REWRITE_PET_PRIZE_BOOT", "a corrupted boot");
                case "Pet_16_Toy_Bottle": return Text.Get("ACCESSIBILITY_REWRITE_PET_PRIZE_BOTTLE", "a bottle");
                default: return null;
            }
        }

        // A new pet's: taken to it, held over it for a moment and let go of there is what most of them are made for
        private static IEnumerable Unknown(PetHand hand)
        {
            hand.PickUp();
            foreach (var _ in hand.MoveTo(hand.OverPet, 0.5f)) yield return null;
            foreach (var _ in hand.HoldOverPet(1.5f)) yield return null;
            hand.LetGo(isOverPet: true);
        }

        private static IEnumerable UnknownClick(PetHand hand)
        {
            hand.Click();
            yield break;
        }
    }
}
