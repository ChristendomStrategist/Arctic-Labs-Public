using System;
using System.Collections.Generic;
using System.Linq;
using Hearthstone.DataModels;
using Hearthstone.Progression;
using Hearthstone.UI;
using HearthstoneAccess.Core;

namespace HearthstoneAccess
{
    // What the game tells you at login and in the menus: changed quests and cards, ranked play, packs leaving Standard,
    // an Arena ticket, Apprentice decks and skipping Apprentice, privacy settings, featured cards, the Darkmoon Faire
    // Treasures

    // Your quests have changed: the new ones
    internal sealed class CompletedQuestsReader : DialogPopup
    {
        private readonly CompletedQuestsUpdatedPopup m_popup;
        private UiList<QuestItem> m_quests;

        internal CompletedQuestsReader(CompletedQuestsUpdatedPopup popup)
        {
            m_popup = popup;
        }

        internal override void Read()
        {
            var quests = m_popup.Field<CompletedQuestsUpdatedPopup.Info>("m_info").m_quests
                .Select(id => new QuestItem(this, QuestManager.Get().CreateQuestDataModelById(id)));
            m_quests = new UiList<QuestItem>(this, quests.ToList());
            Ui.ShowUI(this);
            Say(GameStrings.Get("GLUE_QUEST_CHANGE_STARTING_POPUP"));
            m_quests.StartReading();
        }

        public override void HandlePopupInput()
        {
            if (KeyBinding.CONFIRM.IsPressed())
            {
                m_popup.Field<UIBButton>("m_okayButton").TriggerRelease();
            }
            else
            {
                m_quests?.HandlePopupInput();
            }
        }

        protected override void ReadPosition() => m_quests?.StartReading();

        public override string GetPopupHelp() => m_quests?.GetHelp(false);
    }

    // Widget popups with one framed button
    internal abstract class FramedMessageReader : MessageDialogReader
    {
        private readonly DialogBase m_dialog;

        protected FramedMessageReader(DialogBase dialog)
        {
            m_dialog = dialog;
        }

        protected Widget Widget => m_dialog.Field<Widget>("m_widget");

        protected override void Continue() => Widget?.TriggerEvent("Button_Framed_Clicked");
    }

    // The introduction to ranked play
    internal sealed class RankedIntroReader : FramedMessageReader
    {
        internal RankedIntroReader(RankedIntroPopup popup) : base(popup)
        {
        }

        internal override void Read()
        {
            Open();
            Say(Words.Get(WordKey.UI_RANKED_INTRO_POPUP));
            Say(Sayings.PRESS_ENTER_TO_CONTINUE);
        }
    }

    // The bonus stars you start the season with
    internal sealed class BonusStarsReader : FramedMessageReader
    {
        internal BonusStarsReader(RankedBonusStarsPopup popup) : base(popup)
        {
        }

        internal override void Read()
        {
            // (Without its data the general dialog reader takes it)
            var ranked = Widget?.GetDataModel<RankedPlayDataModel>() ?? throw new InvalidOperationException("no rank data");
            Open();
            Say(Words.Format(WordKey.UI_RANKED_BONUS_STARS_POPUP, ranked.StarMultiplier));
            Say(Sayings.PRESS_ENTER_TO_CONTINUE);
        }
    }

    // Packs that have left Standard
    internal sealed class RotatedPacksReader : FramedMessageReader
    {
        internal RotatedPacksReader(SetRotationRotatedBoostersPopup popup) : base(popup)
        {
        }

        internal override void Read()
        {
            var packs = Widget?.GetDataModel<PackListDataModel>() ?? throw new InvalidOperationException("no list of packs");
            Open();
            Say(Words.Get(WordKey.UI_SET_ROTATION_ROTATED_BOOSTERS_POPUP_TITLE));
            Say(SpokenText.HumanizeList(packs.Packs.Select(pack => pack.BoosterName).ToList()));
            Say(Sayings.PRESS_ENTER_TO_CONTINUE);
        }
    }

    // An Arena ticket you haven't used: go to the Arena, or not now
    internal sealed class DraftTicketReader : DialogPopup
    {
        private readonly OutstandingDraftTicketDialog m_ticket;

        internal DraftTicketReader(OutstandingDraftTicketDialog ticket)
        {
            m_ticket = ticket;
        }

        internal override void Read()
        {
            var count = DataOf<OutstandingDraftTicketDialog.Info>(m_ticket).m_outstandingTicketCount;
            var message = GameStrings.FormatPlurals("GLUE_OUTSTANDING_DRAFT_TICKET_DIALOG_DESC", new[] { new GameStrings.PluralNumber { m_index = 0, m_number = count } });
            Ui.ShowUI(this);
            Say(message);
            Menu = new UiMenu(this, null, null);
            AddButton(Menu, m_ticket.m_enterButton);
            AddButton(Menu, m_ticket.m_cancelButton);
            Menu.StartReading(readMenuName: false);
        }
    }

    // What an aggressive and a controlling deck are (new players, with their Apprentice decks)
    internal sealed class DeckArchetypesReader : MessageDialogReader
    {
        private readonly DeckArchetypesIntroPopup m_popup;
        private UiList<UiTextLines> m_archetypes;

        internal DeckArchetypesReader(DeckArchetypesIntroPopup popup)
        {
            m_popup = popup;
        }

        internal override void Read()
        {
            Ui.ShowUI(this);
            Say(GameStrings.Get("GLUE_PROGRESSION_APPRENTICE_DECK_POPUP_SUBTITLE"));
            m_archetypes = new UiList<UiTextLines>(this, new List<UiTextLines>
            {
                Archetype("AGGRO", TAG_CLASS.HUNTER),
                Archetype("CONTROL", TAG_CLASS.MAGE),
            });
            m_archetypes.StartReading();
        }

        private UiTextLines Archetype(string name, TAG_CLASS heroClass)
        {
            var key = "GLUE_PROGRESSION_APPRENTICE_DECK_POPUP_" + name;
            return new UiTextLines(this, GameStrings.Get(key), GameStrings.GetClassName(heroClass), GameStrings.Get(key + "_DESC"));
        }

        protected override void Continue() => m_popup.Field<Widget>("m_widget")?.TriggerEvent("OKAY_CLICKED");

        public override void HandlePopupInput()
        {
            if (KeyBinding.CONFIRM.IsPressed())
            {
                Continue();
            }
            else
            {
                m_archetypes?.HandlePopupInput();
            }
        }

        protected override void ReadPosition() => m_archetypes?.StartReading();
    }

    // A privacy setting about to be turned on or off (who can find you, and the like)
    internal sealed class PrivacyFeaturesReader : DialogPopup
    {
        private readonly PrivacyFeaturesPopup m_popup;

        internal PrivacyFeaturesReader(PrivacyFeaturesPopup popup)
        {
            m_popup = popup;
        }

        internal override void Read()
        {
            // The setting's three texts (PrivacyFeaturesPopup.SetCurrentSettings)
            var setting = m_popup.Field<object>("m_currentFeatureUISettings");
            string Text(string name) => GameStrings.Get(setting.Field<string>(name));
            Menu = new UiMenu(this, CommonWords.GLOBAL_OPTIONS, null, true);
            if (m_popup.Field<object>("m_activeState")?.ToString() == "START")
            {
                AddButton(Menu, m_popup.Field<UIBButton>("m_choiceOneButton"));
                AddButton(Menu, m_popup.Field<UIBButton>("m_choiceTwoButton"));
            }
            else
            {
                AddButton(Menu, m_popup.Field<UIBButton>("m_continueButton"));
            }
            var title = Text("titleText");
            Open();
            Say(title);
            Say(Text("searchText"));
            Say(Text("successText"));
            Menu.StartReading();
        }
    }

    // Cards a patch has changed, and other lists of cards
    internal sealed class CardListReader : DialogPopup
    {
        private const int CardsPerPage = 3; // CardListPanel.MAX_CARDS_PER_PAGE

        private readonly CardListPopup m_popup;
        private UiList<CollectionCardItem> m_cards;

        internal CardListReader(CardListPopup popup)
        {
            m_popup = popup;
        }

        private CardListPopup.Info Info => m_popup.Field<CardListPopup.Info>("m_info");

        internal override void Read()
        {
            var info = Info;
            var cards = info.m_cards.Select(id => new CollectionCardItem(this, CardVariants.GetCard(GameUtils.TranslateDbIdToCardId(id), TAG_PREMIUM.NORMAL), false, true));
            m_cards = new UiList<CollectionCardItem>(this, cards.ToList());
            Open();
            Say(info.m_description);
            m_cards.StartReading();
        }

        public override void HandlePopupInput()
        {
            if (KeyBinding.CONFIRM.IsPressed())
            {
                m_popup.m_okayButton.TriggerRelease();
            }
            else if (m_cards != null && m_cards.HandlePopupInput())
            {
                TurnToCard();
            }
        }

        protected override void ReadPosition() => m_cards?.StartReading();

        // The page on the screen follows the card being read
        private void TurnToCard()
        {
            var panel = Info != null && Info.m_useMultiLineDescription ? m_popup.m_CardsContainer_MultiLineDescription : m_popup.m_CardsContainer_SingleLineDescription;
            int shown = panel.Field<int>("m_pageNum");
            int wanted = m_cards.GetItemBeingReadIndex() / CardsPerPage;
            if (shown != wanted)
            {
                Reflect.Call(panel, "TurnPage", shown < wanted);
            }
        }

        public override string GetPopupHelp() => SpokenText.CombineSentences(Words.Get(WordKey.UI_CARD_LIST_POPUP_HELP), Sayings.PRESS_CONFIRM_ONCE_DONE);
    }

    // A popup of pages (at login, an event's featured cards): each page's title and texts, its cards, its dust. Enter
    // presses the page's button (Next, or Done on the last page), as on CardListPopup.
    internal sealed class MultiPageReader : DialogPopup
    {
        private readonly MultiPagePopup m_popup;
        private UiList<CollectionCardItem> m_cards;
        private bool m_opened;

        internal MultiPageReader(MultiPagePopup popup)
        {
            m_popup = popup;
        }

        internal override void Read()
        {
            var info = m_popup.Field<MultiPagePopup.Info>("m_info");
            int index = m_popup.Field<int>("m_currentPageIdx");
            var page = info.m_pages[index];
            var cards = (page.m_cards ?? new List<int>()).Select(Card).Where(card => card != null).ToList();
            m_cards = cards.Count > 0 ? new UiList<CollectionCardItem>(this, cards) : null;
            if (!m_opened)
            {
                m_opened = true;
                Open();
            }
            Say(page.m_headerText);
            Say(page.m_bodyText);
            Say(page.m_footerText);
            if (page.m_dustAmount > 0)
            {
                Say(Words.Format(WordKey.UI_REWARD_N_ARCANE_DUST, page.m_dustAmount));
            }
            // The cards, as CardListPopup's; a page without them says Enter goes on
            if (m_cards != null)
            {
                m_cards.StartReading();
            }
            else
            {
                Say(Sayings.PRESS_ENTER_TO_CONTINUE);
            }
        }

        // A featured card can be one nobody collects: read then as the shop reads a card you don't own
        private CollectionCardItem Card(int dbId)
        {
            var cardId = GameUtils.TranslateDbIdToCardId(dbId);
            var card = CardVariants.GetCard(cardId, TAG_PREMIUM.NORMAL)
                ?? CardVariants.NewCard(GameUtils.GetCardRecord(cardId), DefLoader.Get().GetEntityDef(cardId), TAG_PREMIUM.NORMAL);
            return card == null ? null : new CollectionCardItem(this, card, false, true);
        }

        public override void HandlePopupInput()
        {
            if (KeyBinding.CONFIRM.IsPressed())
            {
                Reflect.Call(m_popup, "PressNext");
            }
            else
            {
                m_cards?.HandlePopupInput();
            }
        }

        protected override void ReadPosition() => m_cards?.StartReading();

        public override string GetPopupHelp() => m_cards != null
            ? SpokenText.CombineSentences(Words.Get(WordKey.UI_CARD_LIST_POPUP_HELP), Sayings.PRESS_CONFIRM_ONCE_DONE)
            : Sayings.PRESS_ENTER_TO_CONTINUE;
    }

    // "Are you sure?" before skipping the Apprentice league (the game menu's Skip Apprentice, or the journal's): Skip,
    // or Cancel (also Backspace). Its texts are the game's own (the dialog shows them from its layout).
    internal sealed class SkipApprenticeReader : DialogPopup
    {
        private readonly LeaguePromoteSelfManuallyDialog m_dialog;

        internal SkipApprenticeReader(LeaguePromoteSelfManuallyDialog dialog)
        {
            m_dialog = dialog;
        }

        internal override void Read()
        {
            Menu = new UiMenu(this, CommonWords.GLOBAL_OPTIONS, () => m_dialog.m_cancelButton.TriggerRelease());
            AddButton(Menu, m_dialog.m_confirmButton);
            AddButton(Menu, m_dialog.m_cancelButton);
            Open();
            Say(GameStrings.Get("GLUE_LEAGUE_PROMOTE_SELF_CONFIRMATION_TITLE"));
            Say(GameStrings.Get("GLUE_LEAGUE_PROMOTE_SELF_CONFIRMATION_DESCRIPTION_NEW"));
            Menu.StartReading();
        }
    }

    // The Darkmoon Faire Treasures ("Lucky Draw"): what can be won, then go there or close. (Its screen,
    // LuckyDrawScreen, only spends Runestones you already have.)
    internal sealed class LuckyDrawEventReader : DialogPopup
    {
        private readonly LuckyDrawEventDialog m_dialog;

        internal LuckyDrawEventReader(LuckyDrawEventDialog dialog)
        {
            m_dialog = dialog;
        }

        internal override void Read()
        {
            var title = GameStrings.Get("GLUE_LUCKY_DRAW_TITLE");
            var data = m_dialog.Field<LuckyDrawEventDialog.DialogData>("m_data");
            Open();
            Say(title);
            Say(data?.DescriptionText);
            Menu = new UiMenu(this, null, m_dialog.Hide);
            foreach (var reward in data?.RewardList?.Items ?? Enumerable.Empty<RewardItemDataModel>())
            {
                var text = string.Join(", ", new RewardModelItem(this, reward).GetLines());
                if (text.Length > 0)
                {
                    Menu.AddOption(text, () => Ui.Output(this, text));
                }
            }
            Menu.AddOption(title, () => Reflect.Call(m_dialog, "NavigateToLuckyDrawAndHidePopup"));
            Menu.AddOption(GameStrings.Get("GLOBAL_BUTTON_CLOSE"), m_dialog.Hide);
            Menu.StartReading();
        }
    }
}
