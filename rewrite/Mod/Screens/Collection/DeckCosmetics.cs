using System;
using HearthstoneAccess.Core;

namespace HearthstoneAccess
{
    // A deck's own hero skin, card back, coin and pet. While a deck is being edited, the game gives it one when it's
    // clicked on its page (CollectionCardVisual.OnRelease: SetHeroSkin, AnimateInCardBack, AnimateInCosmeticCoin, SetPet),
    // and the deck tray shows that slot: the deck's own, or Random with a Favorites Only box. Clicking the slot makes it
    // random again (CODE_TRAY_CLICKED) and the box is CODE_CHECKBOX_TOGGLED, both to the slot's widget listener
    // (DeckTrayHeroSkinContent, DeckTrayCardBackContent, DeckTrayCosmeticCoinContent, DeckTrayPetContent).
    internal sealed class DeckCosmetic
    {
        internal static readonly DeckCosmetic HeroSkin = new DeckCosmetic(CollectionUtils.ViewMode.HERO_SKINS, "GLUE_COLLECTION_MANAGER_HERO_SKINS_TITLE");
        internal static readonly DeckCosmetic CardBack = new DeckCosmetic(CollectionUtils.ViewMode.CARD_BACKS, "GLUE_COLLECTION_MANAGER_CARD_BACKS_TITLE");
        internal static readonly DeckCosmetic Coin = new DeckCosmetic(CollectionUtils.ViewMode.COINS, "GLUE_COLLECTION_MANAGER_COINS_TITLE");
        internal static readonly DeckCosmetic Pet = new DeckCosmetic(CollectionUtils.ViewMode.PETS, "GLUE_COLLECTION_MANAGER_PET_TITLE");

        // In the order of the game's tabs
        internal static readonly DeckCosmetic[] All = { HeroSkin, CardBack, Coin, Pet };

        internal readonly CollectionUtils.ViewMode ViewMode;
        private readonly string m_titleKey;

        private DeckCosmetic(CollectionUtils.ViewMode viewMode, string titleKey)
        {
            ViewMode = viewMode;
            m_titleKey = titleKey;
        }

        internal string Title => GameStrings.Get(m_titleKey);

        internal CollectionClassTab Tab(CollectionPageManager pages) => pages == null ? null : ViewMode switch
        {
            CollectionUtils.ViewMode.HERO_SKINS => pages.m_heroSkinsTab,
            CollectionUtils.ViewMode.CARD_BACKS => pages.m_cardBacksTab,
            CollectionUtils.ViewMode.COINS => pages.m_coinsTab,
            _ => pages.m_petsTab,
        };

        // "Card Backs: Classic", or "Card Backs: Random, Favorites Only"
        internal string Line(CollectionDeck deck)
        {
            string chosen = deck == null ? null : Chosen(deck);
            string state = chosen ?? GameStrings.Get("GLUE_COLLECTION_MANAGER_DECK_CARD_BACK_RANDOM_TITLE");
            if (chosen == null && deck != null && FavoritesOnly(deck))
            {
                state = $"{state}, {GameStrings.Get("GLUE_COLLECTION_MANAGER_DECK_CARD_BACK_RANDOM_TOGGLE")}";
            }
            return Text.Get("ACCESSIBILITY_REWRITE_COLLECTION_DECK_COSMETIC", "{0}: {1}", Title, state);
        }

        // What the deck has of its own, or null when it's random
        internal string Chosen(CollectionDeck deck)
        {
            switch (ViewMode)
            {
                case CollectionUtils.ViewMode.HERO_SKINS:
                    return deck.HeroOverridden && !string.IsNullOrEmpty(deck.HeroCardID) ? NonEmpty(DefLoader.Get()?.GetEntityDef(deck.HeroCardID)?.GetName()) : null;
                case CollectionUtils.ViewMode.CARD_BACKS:
                    return HasOwnCardBack(deck) ? NonEmpty(MenuData.CardBackName(deck.CardBackID.Value)) : null;
                case CollectionUtils.ViewMode.COINS:
                    {
                        var record = deck.CosmeticCoinID.HasValue ? GameDbf.CosmeticCoin.GetRecord(deck.CosmeticCoinID.Value) : null;
                        return record == null ? null : NonEmpty(record.Name);
                    }
                default:
                    if (deck.PetVariantID.HasValue)
                    {
                        var variant = GameDbf.PetVariant.GetRecord(deck.PetVariantID.Value);
                        return variant == null ? null : NonEmpty(variant.Name);
                    }
                    if (deck.PetID.HasValue)
                    {
                        var pet = GameDbf.Pet.GetRecord(deck.PetID.Value);
                        return pet == null ? null : NonEmpty(pet.Name);
                    }
                    return null;
            }
        }

        // While it's random: only from your favourites (the box ticked)
        internal bool FavoritesOnly(CollectionDeck deck)
        {
            switch (ViewMode)
            {
                case CollectionUtils.ViewMode.HERO_SKINS:
                    return deck.RandomHeroUseFavorite;
                case CollectionUtils.ViewMode.CARD_BACKS:
                    return !deck.CardBackID.HasValue; // the random card back's ID means from all of them (ToggleFavoritesOnly)
                case CollectionUtils.ViewMode.COINS:
                    return deck.RandomCoinUseFavorite;
                default:
                    return deck.RandomPetUseFavorite;
            }
        }

        // What changes when the deck's choice does, to say it once the game has given it (after its animation)
        internal string Key(CollectionDeck deck)
        {
            if (deck == null)
            {
                return "";
            }
            switch (ViewMode)
            {
                case CollectionUtils.ViewMode.HERO_SKINS:
                    return $"{deck.HeroOverridden} {deck.HeroCardID} {deck.RandomHeroUseFavorite}";
                case CollectionUtils.ViewMode.CARD_BACKS:
                    return $"{deck.CardBackID}";
                case CollectionUtils.ViewMode.COINS:
                    return $"{deck.CosmeticCoinID} {deck.RandomCoinUseFavorite}";
                default:
                    return $"{deck.PetID} {deck.PetVariantID} {deck.RandomPetUseFavorite}";
            }
        }

        // Back to random: the slot's click
        internal void MakeRandom() => SendToSlot("CODE_TRAY_CLICKED");

        // The Favorites Only box
        internal void ToggleFavoritesOnly() => SendToSlot("CODE_CHECKBOX_TOGGLED");

        private void SendToSlot(string eventName)
        {
            var tray = CollectionDeckTray.Get();
            object slot = ViewMode switch
            {
                CollectionUtils.ViewMode.HERO_SKINS => tray?.GetHeroSkinContent(),
                CollectionUtils.ViewMode.CARD_BACKS => tray?.GetCardBackContent(),
                CollectionUtils.ViewMode.COINS => tray?.GetCosmeticCoinContent(),
                _ => tray?.GetPetContent(),
            };
            if (slot == null)
            {
                ModLog.Info($"deck cosmetics: no {ViewMode} slot in the deck tray");
                return;
            }
            try
            {
                Reflect.Call(slot, ViewMode == CollectionUtils.ViewMode.PETS ? "OnWidgetEventListener" : "WidgetEventListener", eventName);
            }
            catch (Exception e)
            {
                ModLog.Info($"deck cosmetics: {eventName} to the {ViewMode} slot failed: {e.Message}");
            }
        }

        private static bool HasOwnCardBack(CollectionDeck deck)
        {
            // As DeckTrayCardBackContent.DeckHasCardBackOverride: the random card back's ID isn't one of its own
            return deck.CardBackID.HasValue && deck.CardBackID.Value != (CardBackManager.Get()?.TheRandomCardBackID ?? -1);
        }

        private static string NonEmpty(string text) => string.IsNullOrEmpty(text) ? null : text;
    }
}
