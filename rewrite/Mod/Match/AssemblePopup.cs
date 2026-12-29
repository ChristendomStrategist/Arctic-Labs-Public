using System;
using System.Collections.Generic;
using System.Text;
using HearthstoneAccess.Core;

namespace HearthstoneAccess
{
    // Assembling a card: two cards are offered, and the top or the bottom half of one of them replaces that half of the
    // card being made
    internal class AssemblePopup : IUiPopup
    {
        private enum State { Choices, Target }

        private static readonly AssemblePopup s_instance = new AssemblePopup();

        private AssembleUIManager m_target;
        private State m_state;
        private UiList<HalvesItem> m_choices;
        private TargetItem m_card;
        private ChoiceCardMgr.ChoiceState m_boardChoice;
        private List<Entity> m_halves; // the top and bottom half of the one card, then of the other

        internal static AssemblePopup For(AssembleUIManager target)
        {
            if (s_instance.m_target != target) s_instance.m_boardChoice = null;
            s_instance.m_target = target;
            return s_instance;
        }

        // Only restore an assembly that the player hid, and only while the same
        // choice is still pending. A new Discover uses its own Toggle button.
        internal static bool InspectingBoard
        {
            get
            {
                var view = s_instance;
                return view.m_target != null && view.m_boardChoice != null &&
                    view.m_boardChoice == ChoiceCardMgr.Get()?.GetFriendlyChoiceState() &&
                    view.m_boardChoice == view.m_target.Field<ChoiceCardMgr.ChoiceState>("m_cachedChoiceState") &&
                    !view.m_target.Field<bool>("m_isShowingAssembleUI") &&
                    !view.m_target.Field<bool>("m_isPerformingOutroSequence");
            }
        }

        internal static void ReturnFromBoard()
        {
            if (!InspectingBoard) return;
            var popup = s_instance;
            popup.m_target.Field<UIBButton>("m_hideAssembleChoiceButton")?.TriggerRelease();
            if (popup.m_boardChoice == null || !popup.m_target.Field<bool>("m_isShowingAssembleUI")) return;
            popup.m_boardChoice = null;
            Ui.ShowUI(popup);
            popup.m_state = State.Choices;
            popup.m_choices.StartReading();
        }

        private void InspectBoard()
        {
            var choices = ChoiceCardMgr.Get()?.GetFriendlyChoiceState();
            var hide = m_target.Field<UIBButton>("m_hideAssembleChoiceButton");
            if (choices == null || choices != m_target.Field<ChoiceCardMgr.ChoiceState>("m_cachedChoiceState") ||
                !m_target.Field<bool>("m_isShowingAssembleUI") || !GameUi.IsOn(hide)) return;
            hide.TriggerRelease();
            m_boardChoice = choices;
            if (!InspectingBoard) { m_boardChoice = null; return; }
            Ui.HideUI(this);
            MatchPlay.Get().OnChoicesHidden();
        }

        // Once the game has laid them out (AssembleUIManager.OnShowChoices, which gives up in the same cases)
        internal void OnChoicesShown()
        {
            m_boardChoice = null;
            var offered = m_target.Field<ChoiceCardMgr.ChoiceState>("m_cachedChoiceState");
            var places = m_target.Field<AssembleChoiceParams[]>("m_assembleCardProperties");
            if (offered == null || offered.m_cards.Count != 4 || places == null || places.Length != 2 || m_target.Field<bool>("m_choicesConcealed"))
            {
                return;
            }
            m_halves = offered.m_cards.ConvertAll(card => card.GetEntity());
            m_choices = new UiList<HalvesItem>(this, new List<HalvesItem>
            {
                new HalvesItem(this, m_halves[0], m_halves[1], places[0]),
                new HalvesItem(this, m_halves[2], m_halves[3], places[1]),
            });
            m_card = new TargetItem(this, m_target.Field<Entity>("m_assembleTarget").GetCard(), TargetText);
            m_state = State.Choices;

            Ui.ShowUI(this);
            Ui.Output(this, Words.Format(WordKey.GAMEPLAY_QUERY_ASSEMBLE, m_card.GetLine(0)));
            m_choices.StartReading();
        }

        // The half that's chosen now; choosing it again lets it go
        private Entity Chosen => m_target.Field<Entity>("m_currentAssembleChoice");

        // A half's words (AssembleUIManager.OnShowChoices)
        private static string Plain(string text) => TextUtils.CollapseUnderscoreAndWhitespace(TextUtils.StripFormatting(text));

        private static string HalfText(Entity half) => Plain(half.GetCardTextInHand(useAssembleTextVariant: true));

        // The words of the card being made, with the half that's chosen. Its own halves stand apart with "&" in its
        // text.
        private string TargetText()
        {
            var halves = CardTextBuilder.GetAssembleRawCardTextInHand(m_target.Field<Entity>("m_assembleTarget").GetCardId()).Split('&');
            string top = Plain(TextUtils.TransformCardText(halves[0]));
            string bottom = halves.Length > 1 ? Plain(TextUtils.TransformCardText(halves[1])) : "";
            int chosen = m_halves.IndexOf(Chosen);
            if (chosen >= 0 && chosen % 2 == 0)
            {
                top = HalfText(m_halves[chosen]);
            }
            else if (chosen >= 0)
            {
                bottom = HalfText(m_halves[chosen]);
            }
            return top + " " + bottom;
        }

        private void Choose(UIBButton half)
        {
            half.TriggerRelease();
            Ui.Output(this, TargetText());
        }

        private void Confirm()
        {
            if (Chosen == null)
            {
                Ui.Output(this, Words.Get(WordKey.GAMEPLAY_ASSEMBLE_NO_SELECTION));
            }
            else if (InputManager.Get().PermitDecisionMakingInput()) // not when spectating
            {
                m_target.Field<UIBButton>("m_confirmAssembleChoiceButton").TriggerRelease();
            }
        }

        public void HandlePopupInput()
        {
            if (m_target == null || m_target.Field<bool>("m_isPerformingOutroSequence"))
            {
                // It's closing or gone: the match has the keys again
                Ui.HideUI(this);
                return;
            }
            if (KeyContext.Down.Count != 0) Ui.ReadScreenStatus(this, MatchPlay.Get(), MatchPlay.Get().PopupStatusKeys);
            if (KeyBinding.READ_NEXT_VALID_ITEM.IsPressed() && !MatchGame.IsPlayingBattlegrounds())
            {
                InspectBoard();
            }
            else if (KeyBinding.CONFIRM.IsPressed())
            {
                Confirm();
            }
            else if (m_state == State.Target)
            {
                if (KeyBinding.BACK.IsPressed())
                {
                    m_state = State.Choices;
                    m_choices.StartReading();
                }
                else
                {
                    m_card.HandlePopupInput();
                }
            }
            else if (KeyBinding.ASSEMBLE_VIEW_TARGET.IsPressed())
            {
                m_state = State.Target;
                m_card.Reset();
                m_card.ReadLine();
            }
            else if (KeyBinding.ASSEMBLE_SELECT_TOP.IsPressed())
            {
                Choose(m_choices.GetItemBeingRead().Top);
            }
            else if (KeyBinding.ASSEMBLE_SELECT_BOTTOM.IsPressed())
            {
                Choose(m_choices.GetItemBeingRead().Bottom);
            }
            else
            {
                m_choices.HandlePopupInput();
            }
        }

        public string GetPopupHelp()
        {
            var help = new StringBuilder();
            help.AppendLine(m_state == State.Choices ? Words.Get(WordKey.GAMEPLAY_ASSEMBLE_PARTS_HELP) : Words.Format(WordKey.GAMEPLAY_ASSEMBLE_TARGET_HELP, KeyBinding.BACK));
            help.AppendLine(Words.Format(WordKey.GAMEPLAY_ASSEMBLE_CONFIRM_HELP, KeyBinding.CONFIRM));
            if (!MatchGame.IsPlayingBattlegrounds())
                help.AppendLine(Text.Get("ACCESSIBILITY_REWRITE_ASSEMBLE_BOARD", "Press {0} to inspect the board or return to the choices", KeyBinding.READ_NEXT_VALID_ITEM));
            return help.ToString();
        }

        // A card to take a half from: its name, its top half and its bottom half
        private class HalvesItem : UiItem
        {
            private readonly Entity m_top, m_bottom;
            private readonly AssembleChoiceParams m_place;

            internal HalvesItem(IUiComponent parent, Entity top, Entity bottom, AssembleChoiceParams place) : base(parent)
            {
                m_top = top;
                m_bottom = bottom;
                m_place = place;
            }

            internal UIBButton Top => m_place.m_choiceFirstHalfButton;
            internal UIBButton Bottom => m_place.m_choiceSecondHalfButton;

            internal override List<string> GetLines() => new List<string> { m_top.GetName(), HalfText(m_top), HalfText(m_bottom) };
        }

        // The card being made. Only its text is different from any card's: the game writes it on the card half by half.
        private class TargetItem : MatchCard
        {
            private readonly Func<string> m_text;

            internal TargetItem(IUiComponent parent, Card card, Func<string> text) : base(parent, card)
            {
                m_text = text;
            }

            protected override string GetDescription() => m_text();
        }
    }
}
