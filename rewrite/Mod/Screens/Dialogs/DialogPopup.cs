using System;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;
using HearthstoneAccess.Core;
using HearthstoneAccess.Game;

namespace HearthstoneAccess
{
    // The game's dialogs (DialogBase), each read from its own data: what the game gave it when it was queued
    // (PopupData), or what the game fills its texts from. One reader per dialog, kept with it, so closing the dialog
    // finds the popup that has the keys. A type with no reader here, or whose reader failed, is read by the general
    // dialog reader (Screens/DialogScreen).
    internal abstract class DialogPopup : SpokenPopup
    {
        // By type name, each made in its own method: a type a game update removes only loses its own reader
        private static readonly Dictionary<string, Func<DialogBase, DialogPopup>> s_readers = new Dictionary<string, Func<DialogBase, DialogPopup>>
        {
            { "AlertPopup", d => new AlertDialogReader((AlertPopup)d) },
            { "BasicPopup", d => new BasicPopupReader((BasicPopup)d) },
            { "SeasonEndDialog", d => new SeasonEndReader((SeasonEndDialog)d) },
            { "FriendlyChallengeDialog", d => new FriendlyChallengeReader((FriendlyChallengeDialog)d) },
            { "BattlegroundsInviteDialog", d => new BattlegroundsInviteReader((BattlegroundsInviteDialog)d) },
            { "BattlegroundsSuggestDialog", d => new BattlegroundsSuggestReader((BattlegroundsSuggestDialog)d) },
            { "CompletedQuestsUpdatedPopup", d => new CompletedQuestsReader((CompletedQuestsUpdatedPopup)d) },
            { "RankedIntroPopup", d => new RankedIntroReader((RankedIntroPopup)d) },
            { "RankedBonusStarsPopup", d => new BonusStarsReader((RankedBonusStarsPopup)d) },
            { "SetRotationRotatedBoostersPopup", d => new RotatedPacksReader((SetRotationRotatedBoostersPopup)d) },
            { "OutstandingDraftTicketDialog", d => new DraftTicketReader((OutstandingDraftTicketDialog)d) },
            { "DeckArchetypesIntroPopup", d => new DeckArchetypesReader((DeckArchetypesIntroPopup)d) },
            { "PrivacyFeaturesPopup", d => new PrivacyFeaturesReader((PrivacyFeaturesPopup)d) },
            { "CardListPopup", d => new CardListReader((CardListPopup)d) },
            { "MultiPagePopup", d => new MultiPageReader((MultiPagePopup)d) },
            { "LeaguePromoteSelfManuallyDialog", d => new SkipApprenticeReader((LeaguePromoteSelfManuallyDialog)d) },
            { "ReconnectHelperDialog", d => new ReconnectReader((ReconnectHelperDialog)d) },
            { "LuckyDrawEventDialog", d => new LuckyDrawEventReader((LuckyDrawEventDialog)d) },
            { "MercenariesSeasonRewardsDialog", d => new MercenariesSeasonRewardsReader((MercenariesSeasonRewardsDialog)d) },
            { "MercenariesZoneUnlockDialog", d => new MercenariesZoneUnlockReader((MercenariesZoneUnlockDialog)d) },
        };

        private static readonly ConditionalWeakTable<DialogBase, DialogPopup> s_popups = new ConditionalWeakTable<DialogBase, DialogPopup>();
        private static readonly ConditionalWeakTable<DialogBase, object> s_failed = new ConditionalWeakTable<DialogBase, object>();
        private static readonly List<DialogPopup> s_live = new List<DialogPopup>();

        private DialogBase m_dialog;
        private int m_keyFailures;

        // The dialog's words, as it appears (or moves to another page)
        internal abstract void Read();

        // ---- Which reader

        internal static bool HasReader(DialogBase dialog) => dialog != null && s_readers.ContainsKey(dialog.GetType().Name) && !HasFailed(dialog);

        internal static DialogPopup For(DialogBase dialog)
        {
            if (!HasReader(dialog))
            {
                return null;
            }
            if (!s_popups.TryGetValue(dialog, out var popup))
            {
                try
                {
                    popup = s_readers[dialog.GetType().Name](dialog);
                }
                catch (Exception e)
                {
                    Fail(dialog, e);
                    return null;
                }
                popup.m_dialog = dialog;
                s_popups.Add(dialog, popup);
            }
            if (!s_live.Contains(popup))
            {
                s_live.Add(popup);
            }
            return popup;
        }

        // ---- From the hooks (MenuHooks, BrawlHooks, CollectionHooks)

        internal static void OnShown(DialogBase dialog) => Do<DialogPopup>(dialog, popup =>
        {
            popup.Forget();
            popup.Read();
        });

        // One of a reader's steps
        internal static void Do<T>(DialogBase dialog, Action<T> step) where T : DialogPopup
        {
            if (For(dialog) is T popup)
            {
                Safely(dialog, () => step(popup));
            }
        }

        // DialogBase.Hide
        internal static void OnHide(DialogBase dialog)
        {
            if (dialog != null && s_popups.TryGetValue(dialog, out var popup))
            {
                Ui.HideUI(popup);
            }
        }

        // Every frame: a dialog that has gone (or hid itself without DialogBase.Hide, as some types' own Hide does)
        // gives the keys back, so they don't stay with a popup nobody can see. (Four types are never "shown" by the
        // game's own flag while they're up, so not being shown isn't enough: GameBinding.IsClosing.)
        internal static void PruneHidden()
        {
            for (int i = s_live.Count - 1; i >= 0; i--)
            {
                var popup = s_live[i];
                if (popup.m_dialog == null || GameBinding.IsClosing(popup.m_dialog))
                {
                    s_live.RemoveAt(i);
                    Ui.HideUI(popup);
                }
            }
        }

        // ---- When a reader fails

        // A reader can fail after a game update, and the game would wait behind the unread dialog. A dialog whose
        // reader throws is handed to the general dialog reader (its text, its buttons, Backspace closes it) for as long
        // as it's open, so a dialog can always be heard and closed.
        internal static bool HasFailed(DialogBase dialog) => dialog != null && s_failed.TryGetValue(dialog, out _);

        internal static void Fail(DialogBase dialog, Exception e)
        {
            if (dialog == null || HasFailed(dialog))
            {
                return;
            }
            s_failed.Add(dialog, null);
            ModLog.Error($"the reader for {dialog.GetType().Name} failed; the general dialog reader takes it: {e}");
            if (s_popups.TryGetValue(dialog, out var popup))
            {
                s_live.Remove(popup);
                Ui.HideUI(popup);
            }
        }

        private static void Safely(DialogBase dialog, Action action)
        {
            if (HasFailed(dialog))
            {
                return;
            }
            try
            {
                action();
            }
            catch (Exception e)
            {
                Fail(dialog, Cause(e));
            }
        }

        private static Exception Cause(Exception e) => e is TargetInvocationException && e.InnerException != null ? e.InnerException : e;

        // A key for this dialog: a game mismatch (a missing game method, field or type) or three failures in a row hand
        // it to the general dialog reader; one stray error doesn't
        internal void HandleInputSafely()
        {
            try
            {
                HandlePopupInput();
                if (KeyContext.AnyKeyDown)
                {
                    m_keyFailures = 0;
                }
            }
            catch (Exception e)
            {
                var cause = Cause(e);
                if (cause is MissingMemberException || cause is TypeLoadException || ++m_keyFailures >= 3)
                {
                    Fail(m_dialog, cause);
                    return;
                }
                throw;
            }
        }

        // ---- What most dialogs do

        // A button of the dialog's, by its own label
        protected static void AddButton(UiMenu menu, UIBButton button) => menu.AddOption(button.GetText(), button.TriggerRelease);

        // The data the game queued the dialog with. Without it there's nothing to say: the general dialog reader takes
        // the dialog.
        protected static T DataOf<T>(DialogBase dialog) where T : class =>
            PopupData.For(dialog)?.Info as T ?? throw new InvalidOperationException("the game gave no " + typeof(T).FullName);
    }

    // A dialog that only says something: Enter is its one button
    internal abstract class MessageDialogReader : DialogPopup
    {
        protected abstract void Continue();

        public override void HandlePopupInput()
        {
            if (KeyBinding.CONFIRM.IsPressed())
            {
                Continue();
            }
        }

        public override string GetPopupHelp() => Sayings.PRESS_ENTER_TO_CONTINUE;
    }
}
