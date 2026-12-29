using System.Collections.Generic;
using System.Linq;
using Hearthstone.DataModels;
using Hearthstone.UI;
using HearthstoneAccess.Core;

namespace HearthstoneAccess
{
    // Pets in the collections, Hearthstone's and Battlegrounds': what a pet on the page says, and what its level and
    // skins are called. Each pet's page card is one of its skins (CollectiblePet.GetSuitablePetVariantCard).
    internal static class PetWords
    {
        // The Battlegrounds collection keeps its own favourite pets and skins
        internal static bool ForBattlegrounds => SceneMgr.Get()?.GetMode() == SceneMgr.Mode.BACON_COLLECTION;

        // The pet a card on the pets page stands for, as the game builds it for the pet's details
        internal static PetDataModel Of(CollectibleCard card)
        {
            var record = GameUtils.GetCardRecord(card.CardId);
            var pets = PetsManager.Get();
            return record != null && pets != null && pets.TryGetPetIdFromCardId(record.ID, out var petId) ? PetUtility.CreatePetDataModel(petId, ForBattlegrounds) : null;
        }

        internal static bool IsOwned(PetDataModel pet) => PetsManager.Get()?.IsPetOwned(pet.PetDbiId) ?? false;

        // What a card on the pets page says: name, favourite, owned, then its level or how to get it
        internal static List<string> Lines(PetDataModel pet, bool readOwned, bool readFavorites)
        {
            var lines = new List<string> { pet.DisplayName };
            if (readFavorites && pet.IsFavorite)
            {
                lines.Add(GameStrings.Get("GLUE_PETPREVIEW_FAVORITE_PET"));
            }
            var owned = IsOwned(pet);
            if (readOwned)
            {
                CardWords.AddOwnedLine(lines, owned ? 1 : 0);
            }
            if (owned)
            {
                lines.Add(Level(pet));
            }
            else
            {
                CardWords.AddLineIfExists(OneLine(pet.HowToGet), lines);
            }
            return lines;
        }

        internal static string Level(PetDataModel pet) => Level(pet.CurrentLevel, pet.PetLevels.Count);

        internal static string Level(int level, int levels) => Text.Get("ACCESSIBILITY_REWRITE_PET_LEVEL", "level {0} of {1}", level, levels);

        // Its level and how far it is to the next one: the experience it holds counts toward that
        internal static string LevelAndExperience(PetDataModel pet)
        {
            if (pet.IsMaxLevel)
            {
                return $"{Level(pet)}, {Text.Get("ACCESSIBILITY_REWRITE_PET_MAX_LEVEL", "max level")}";
            }
            var level = pet.PetLevels.FirstOrDefault(l => l.Level == pet.CurrentLevel);
            return level == null ? Level(pet) : $"{Level(pet)}, {Text.Get("ACCESSIBILITY_REWRITE_PET_EXPERIENCE", "{0} of {1} experience to the next level", pet.CurrentHeldXP, level.XpNeededToLevelUp)}";
        }

        // A skin, which one of the pet's levels unlocks
        internal static string Skin(PetLevelDataModel level)
        {
            var text = Text.Get("ACCESSIBILITY_REWRITE_PET_SKIN", "{0}, level {1}", level.PetSkin?.DisplayName, level.Level);
            if (!level.HasCompleted)
            {
                return $"{text}, {GameStrings.Get("GLUE_PETPREVIEW_UNLOCKMETHOD_LEVEL")}";
            }
            return level.PetSkin?.IsFavorite ?? false ? $"{text}, {GameStrings.Get("GLUE_PETPREVIEW_FAVORITE_SKIN")}" : text;
        }

        internal static string OneLine(string text) => text?.Replace("\n", " ");
    }

    // What the pet popups share: a menu of lines to read and buttons to press
    internal abstract class PetPopup : IUiPopup
    {
        protected UiMenu m_menu;

        // A line that Enter reads again
        protected void AddLine(string text)
        {
            if (!string.IsNullOrEmpty(text))
            {
                m_menu.AddOption(PetWords.OneLine(text), m_menu.ReadCurrentOption);
            }
        }

        protected void Open()
        {
            Ui.ShowUI(this);
            m_menu.StartReading();
        }

        protected void Close()
        {
            Ui.HideUI(this);
            m_menu = null;
        }

        public void HandlePopupInput() => m_menu?.HandlePopupInput();

        public string GetPopupHelp() => m_menu?.GetHelp();
    }

    // A pet you have (PetDetailDisplay): its level, the favourite pet button and the skins its levels unlock. Enter on
    // an unlocked skin previews it, as clicking its picture does. DetailHooks.cs drives these.
    internal sealed class PetDetailsPopup : PetPopup, IUiRefocusable
    {
        private static readonly PetDetailsPopup s_instance = new PetDetailsPopup();

        internal static PetDetailsPopup Get() => s_instance;

        private PetDetailDisplay m_display;
        private CheckBoxControl m_favorite;

        internal void OnShown(PetDetailDisplay display)
        {
            var pet = display.PetDataModel;
            if (!display.IsShown || pet == null)
            {
                return;
            }
            m_display = display;
            m_menu = new UiMenu(this, pet.DisplayName, () => CollectionManager.Get()?.GetCollectibleDisplay()?.HidePetDetails());
            AddLine(pet.Description);
            AddLine(PetWords.LevelAndExperience(pet));
            m_favorite = new CheckBoxControl(this, GameStrings.Get("GLUE_PETPREVIEW_FAVORITE_PET"), ToggleFavorite, () => m_display?.PetDataModel?.IsFavorite ?? false);
            m_menu.AddOption(m_favorite.GetText, ToggleFavorite);
            foreach (var level in pet.PetLevels)
            {
                var stage = level;
                m_menu.AddOption(() => PetWords.Skin(stage), () => Preview(stage));
            }
            Open();
        }

        // The game's favourite button; the server's answer changes it (OnFavoriteChanged)
        private void ToggleFavorite()
        {
            if (m_display.Field<bool>("m_isWaitingForFavoritePetResponse"))
            {
                Ui.Output(this, CommonWords.GLOBAL_PLEASE_WAIT);
                return;
            }
            GameUi.Send(m_display.Field<Widget>("m_widget"), "TogglePetFavorite");
        }

        internal void OnFavoriteChanged(PetDetailDisplay display)
        {
            if (display == m_display && m_menu != null)
            {
                Ui.Output(this, m_favorite.GetText());
            }
        }

        // A skin's preview, which only an unlocked one has (PetLevelStage.OnRelease)
        private void Preview(PetLevelDataModel level)
        {
            if (level.HasCompleted && level.PetSkin != null)
            {
                m_display.ShowPetPreview(level.PetSkin.PetVariantDbiId);
            }
            else
            {
                m_menu.ReadCurrentOption();
            }
        }

        internal void OnHidden(PetDetailDisplay display)
        {
            if (display != m_display || display.IsShown)
            {
                return;
            }
            PetSkinPopup.Get().OnHidden(null); // the preview goes with the details
            m_display = null;
            Close();
        }

        public void OnGainedFocus() => m_menu?.ReadCurrentOption();
    }

    // One of your pet's skins, previewed from its details (PetPreviewDetail): the favourite skin button
    internal sealed class PetSkinPopup : PetPopup
    {
        private static readonly PetSkinPopup s_instance = new PetSkinPopup();

        internal static PetSkinPopup Get() => s_instance;

        private PetPreviewDetail m_preview;

        private Widget PreviewWidget => m_preview.Field<Widget>("m_widget");

        internal void OnShown(PetPreviewDetail preview, PetDataModel pet, bool forBattlegrounds)
        {
            // Show sets the skin through the level it's at (OnPetLevelChanged)
            var variantId = preview.Field<int>("m_currentPetVariantId");
            var level = pet?.PetLevels.FirstOrDefault(l => l.PetSkin?.PetVariantDbiId == variantId);
            if (level == null)
            {
                return;
            }
            m_preview = preview;
            var skin = level.PetSkin;
            m_menu = new UiMenu(this, skin.DisplayName, () => GameUi.Send(PreviewWidget, "CODE_HIDE_REQUEST"));
            AddLine(string.IsNullOrEmpty(skin.CollectionDescription) ? skin.PreviewDescription : skin.CollectionDescription);
            if (level.HasCompleted)
            {
                // The game's button changes the skin at once and waits for the server only before the next change
                var favorite = new CheckBoxControl(this, GameStrings.Get("GLUE_PETPREVIEW_FAVORITE_SKIN"), () => GameUi.Send(PreviewWidget, "CODE_FAVORITE_VARIANT"), () => skin.IsFavorite);
                m_menu.AddOption(favorite.GetText, () =>
                {
                    // The button is off for the only favourite skin (UpdateFavoriteEnabledState)
                    if (skin.IsFavorite && !(PetsManager.Get()?.CanUnfavoritePetVariant(skin.PetVariantDbiId, forBattlegrounds) ?? false))
                    {
                        Ui.Output(this, Text.Get("ACCESSIBILITY_REWRITE_PET_LAST_FAVORITE_SKIN", "One skin stays your favorite"));
                        return;
                    }
                    favorite.Toggle();
                });
            }
            Open();
        }

        // Closing (CODE_HIDE_REQUEST), or the details closing with it (null)
        internal void OnHidden(PetPreviewDetail preview)
        {
            if (m_menu != null && (preview == null || preview == m_preview))
            {
                m_preview = null;
                Close();
            }
        }
    }

    // A pet you don't have yet (PetPreviewCM): what it is, how to get it, and the game's way to the draw that has it
    internal sealed class PetOfferPopup : PetPopup
    {
        private static readonly PetOfferPopup s_instance = new PetOfferPopup();

        internal static PetOfferPopup Get() => s_instance;

        private PetPreviewCM m_preview;

        private Widget PreviewWidget => m_preview.Field<Widget>("m_widget");

        internal void OnShown(PetPreviewCM preview, PetDataModel pet)
        {
            if (pet == null)
            {
                return;
            }
            m_preview = preview;
            m_menu = new UiMenu(this, pet.DisplayName, () => GameUi.Send(PreviewWidget, "CODE_HIDE_REQUEST"));
            AddLine(pet.Description);
            AddLine(pet.HowToGet);
            if (preview.Field<int>("m_associatedLuckyDrawId") > 0)
            {
                m_menu.AddOption(GameStrings.Get("GLUE_PETPREVIEW_GOTO_LD"), () => GameUi.Send(PreviewWidget, "CODE_SHOW_LUCKY_DRAW"));
            }
            Open();
        }

        internal void OnHidden(PetPreviewCM preview)
        {
            if (m_menu != null && preview == m_preview)
            {
                m_preview = null;
                Close();
            }
        }
    }
}
