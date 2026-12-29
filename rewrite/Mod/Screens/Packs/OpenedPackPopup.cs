using System.Collections.Generic;
using global::Game.PackOpening;
using HearthstoneAccess.Core;

namespace HearthstoneAccess
{
    // The cards of a pack that's been opened (PackOpeningDirector). One pack's are turned over one by one; opening many
    // packs, the best cards come in groups (the highlights); a catch-up pack's are all shown at once.
    // CollectionHooks.cs drives it, and DetailHooks.cs for catch-up packs.
    internal class OpenedPackPopup : IUiPopup
    {
        private static readonly OpenedPackPopup s_instance = new OpenedPackPopup();

        internal static OpenedPackPopup Get() => s_instance;

        private PackOpeningDirector m_target;
        private UiList<OpenedCardItem> m_cards;
        // The cards turned over since they were read: from then on the game shows their keywords when the mouse is over
        // them
        private readonly HashSet<PackOpeningCard> m_turnedOver = new HashSet<PackOpeningCard>();
        private bool m_hasReadIntro;
        private bool m_readingRewards;
        private bool m_doneReady;
        private List<NetCache.BoosterCard> m_catchupCards = new List<NetCache.BoosterCard>();

        internal OpenedPackPopup Attach(PackOpeningDirector target)
        {
            if (target != null && target != m_target)
            {
                GameUi.StartFresh(this);
            }
            m_target = target;
            return this;
        }

        private bool IsCatchupPack => m_target.Field<bool>("m_useCatchupPackOpeningFlow");
        private bool IsManyPacks => m_target.Field<bool>("m_useMassPackOpeningFlow");
        private bool IsDone => m_target.Field<bool>("m_doneButtonShown");

        // The game sorts the list itself, the rarest first
        internal void OnCatchupPackOpened(List<NetCache.BoosterCard> cards)
        {
            m_catchupCards = cards;
        }

        internal void ReadCards()
        {
            Ui.ShowUI(this);

            var items = new List<OpenedCardItem>();
            if (IsCatchupPack)
            {
                foreach (var card in m_catchupCards)
                {
                    items.Add(new OpenedCardItem(this, card));
                }
            }
            else
            {
                var hidden = IsManyPacks ? m_target.Field<MassPackOpeningHiddenCards>("m_massPackOpeningHiddenCards") : m_target.Field<HiddenCards>("m_hiddenCards");
                foreach (var card in hidden.Field<List<PackOpeningCard>>("m_cards"))
                {
                    items.Add(new OpenedCardItem(this, card));
                }
            }
            m_cards = new UiList<OpenedCardItem>(this, items);
            m_turnedOver.Clear();
            m_readingRewards = false;
            m_doneReady = false;

            if (IsManyPacks && !m_hasReadIntro)
            {
                Ui.Output(this, GameStrings.Format("GLUE_MASS_PACK_OPEN_PACKS_OPENED", m_target.NumPacksOpened));
                Ui.Output(this, GameStrings.Get("GLUE_MASS_PACK_OPEN_HIGHLIGHTS"));
                m_hasReadIntro = true;
            }

            m_cards.StartReading();
        }

        private PackOpeningCard CardBeingRead => m_cards?.GetItemBeingRead()?.GetPackOpeningCard();

        // A run of reveal keys queues the rewards in reveal order. Browsing or leaving
        // the pack can still interrupt them, as can any other key.
        internal bool KeepRevealSpeech => m_readingRewards && KeyContext.Down.Count == 1 &&
            (KeyBinding.SPACE.Matches(KeyContext.Down[0]) || (KeyBinding.CONFIRM.Matches(KeyContext.Down[0]) && !m_doneReady));

        internal void OnDoneShown()
        {
            // IsDone becomes true before the button accepts Enter.
            m_doneReady = true;
            Ui.Output(this, GetPopupHelp());
        }

        private void ReadMercenaryReveals()
        {
            // Space turns over a random slot. Trust the game's reveal flags, never the cursor.
            foreach (var item in m_cards.Items)
            {
                if (item.IsMercenaryReward && item.AnnounceReveal()) m_readingRewards = true;
            }
        }

        public void HandlePopupInput()
        {
            if (KeyContext.AnyKeyDown && !KeepRevealSpeech) m_readingRewards = false;
            var card = CardBeingRead;
            if (card != null)
            {
                GameHover.Over(card.GetCardRevealButton(), shows: m_turnedOver.Contains(card));
            }

            if (KeyBinding.CONFIRM.IsPressed())
            {
                if (IsCatchupPack)
                {
                    m_target.Field<CatchupPackPileWidget>("m_catchupPackPileWidgetComponent").TriggerDoneButtonPressed();
                }
                else if (IsDone)
                {
                    m_target.Field<NormalButton>("m_doneButton").TriggerRelease();
                }
                else if (IsWaitingToContinue)
                {
                    Reflect.Call(m_target, "MassPackOpeningContinuePressed");
                }
                else if (card != null && !card.IsRevealed())
                {
                    // ForceReveal can play the card's sound before the game checks readiness.
                    if (!card.IsReady() || !card.IsRevealEnabled())
                    {
                        Ui.Output(this, CommonWords.GLOBAL_PLEASE_WAIT);
                        return;
                    }
                    card.ForceReveal();
                    ReadMercenaryReveals();
                }
            }
            else if (KeyBinding.SPACE.IsPressed())
            {
                Reflect.Call(m_target, IsManyPacks ? "MassPackOpeningRevealAllPressed" : "ForceRevealRandomCard");
                if (!IsManyPacks && !IsCatchupPack) ReadMercenaryReveals();
            }
            else if (KeyBinding.READ_TOOLTIP.IsPressed())
            {
                Tooltips.Read(this);
            }
            else
            {
                m_cards?.HandlePopupInput();
            }
        }

        // Every card of this group of highlights is turned over
        private bool IsWaitingToContinue => m_target.IsMassPackOpeningHighlightsContinueButtonShowing();

        public string GetPopupHelp()
        {
            if (IsCatchupPack)
            {
                return Words.Format(WordKey.SCREEN_PACK_OPENING_CATCHUP_PACK_OPENING_HELP, KeyBinding.CONFIRM);
            }
            if (IsDone || IsWaitingToContinue)
            {
                return Sayings.PRESS_ENTER_TO_CONTINUE;
            }
            return IsManyPacks
                ? Words.Format(WordKey.SCREEN_PACK_OPENING_MASS_PACK_OPENING_HELP, KeyBinding.CONFIRM, KeyBinding.SPACE)
                : Words.Format(WordKey.SCREEN_PACK_OPENING_OPEN_CARDS_HELP, KeyBinding.CONFIRM);
        }

        internal void OnTurnedOver(PackOpeningCard card)
        {
            m_turnedOver.Add(card);
            if (m_cards == null) return;
            foreach (var item in m_cards.Items)
            {
                if (item.GetPackOpeningCard() == card)
                {
                    // Pointer reveals arrive here without a preceding keyboard action.
                    if (item.IsMercenaryReward)
                    {
                        if (item.AnnounceReveal()) m_readingRewards = true;
                    }
                    else item.ReadLine();
                    return;
                }
            }
        }
    }
}
