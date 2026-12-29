using System;
using System.Collections.Generic;
using System.Linq;
using Blizzard.T5.Core;
using Hearthstone.Progression;
using UnityEngine;
using HearthstoneAccess.Core;

namespace HearthstoneAccess
{
    // Choosing a pack to open (PackOpening). CollectionHooks.cs drives it.
    internal class PackOpeningScreen : IUiScreen
    {
        private static readonly PackOpeningScreen s_instance = new PackOpeningScreen();

        internal static PackOpeningScreen Get() => s_instance;

        private enum State
        {
            LOADING,
            CHOOSING_PACK
        }

        private PackOpening m_target;
        private State m_state;
        private UiList<UnopenedPackItem> m_packs;

        internal PackOpeningScreen Attach(PackOpening target)
        {
            if (target != null && target != m_target)
            {
                GameUi.StartFresh(this);
            }
            m_target = target;
            return this;
        }

        internal void OnOpened()
        {
            Ui.SetScreen(this);
        }

        internal void ReadChoosePack()
        {
            m_state = State.CHOOSING_PACK;

            var packs = PacksToOpen();
            if (packs.Count == 0)
            {
                m_packs = null;
                Reflect.Call(m_target, "GoBack");
                return;
            }
            // Equal shelf sizes can still mean a different order or replacement pack objects.
            if (m_packs != null && m_packs.Items.Select(item => item.GetUnopenedPack()).SequenceEqual(packs))
            {
                m_packs.StartReading();
                return;
            }

            var previous = m_packs?.GetItemBeingRead()?.GetUnopenedPack();
            m_packs = new UiList<UnopenedPackItem>(this, packs.Select(pack => new UnopenedPackItem(this, pack)).ToList());
            Ui.Output(this, Words.Get(WordKey.GLOBAL_OPEN_PACKS));
            m_packs.StartReadingFromIndex(previous != null ? packs.IndexOf(previous) : 0);
            KeepInView();
        }

        // The packs you have, in the order they lie on the shelf
        private List<UnopenedPack> PacksToOpen()
        {
            var places = new Dictionary<GameObject, int>();
            var shelf = m_target.Field<UIBObjectSpacing>("m_UnopenedPackContainer").m_Objects;
            for (int i = 0; i < shelf.Count; i++)
            {
                if (shelf[i] != null && shelf[i].m_Object != null)
                {
                    places[shelf[i].m_Object] = i;
                }
            }
            var packs = m_target.Field<Map<int, UnopenedPack>>("m_unopenedPacks").Values;
            return packs.Where(pack => pack != null && pack.GetCount() > 0)
                .OrderBy(pack => places.TryGetValue(pack.gameObject, out int index) ? index : int.MaxValue).ToList();
        }

        private void KeepInView()
        {
            GameUi.CenterInView(m_target.Field<UIBScrollable>("m_UnopenedPackScroller"), m_packs.GetItemBeingRead().GetUnopenedPack().gameObject);
        }

        private bool IsLoading => m_target.Field<Map<int, bool>>("m_unopenedPacksLoading").Values.Any(loading => loading);

        // The game takes packs only once its screen is shown: Show runs when the camera has arrived
        // (OnBoxTransitionFinished), makes the pack opener (PackOpeningDirector) and switches the packs on. Opening one
        // before that would take it off the shelf, fail, and leave it picked up, so that nothing opens afterwards.
        private bool GameShown()
        {
            if (m_target == null)
            {
                return false;
            }
            // If a game update renames either, the packs are still read
            if (!Reflect.HasField(typeof(PackOpening), "m_shown") || !Reflect.HasField(typeof(PackOpening), "m_director"))
            {
                return true;
            }
            return m_target.Field<bool>("m_shown") && m_target.Field<PackOpeningDirector>("m_director") != null;
        }

        // Ready for another pack: shown, and no pack picked up or being opened
        private bool ReadyToOpen()
        {
            return GameShown() && m_target.Field<UnopenedPack>("m_draggedPack") == null && !GameUi.IsOn(m_target.m_InputBlocker);
        }

        // Opens a pack the game's way, and if the game fails part way, puts the pack back on the shelf
        private void OpenOrPutBack(Action open)
        {
            try
            {
                open();
            }
            catch (Exception e)
            {
                ModLog.Error("pack opening failed, putting the pack back: " + e);
                PutBackStuckPack();
                Ui.Output(this, Text.Get("ACCESSIBILITY_REWRITE_PACKS_OPEN_FAILED", "The pack didn't open. Press Enter to try again"));
            }
        }

        // A pack the game took off the shelf but never asked the server to open (OpenBooster switches the input blocker
        // on right after asking) goes back, and what OpenBooster paused before failing is resumed
        private void PutBackStuckPack()
        {
            if (m_target == null || m_target.Field<UnopenedPack>("m_draggedPack") == null || GameUi.IsOn(m_target.m_InputBlocker))
            {
                return;
            }
            try
            {
                Reflect.Call(m_target, "PutBackBooster");
                Reflect.Call(m_target, "DestroyDraggedPack");
                Reflect.Call(m_target, "UpdateUIEvents");
                m_target.m_DragPlane.SetActive(value: false);
                var achievements = AchievementManager.Get();
                if (achievements != null && achievements.ToastNotificationsPaused)
                {
                    achievements.UnpauseToastNotifications();
                }
                PopupDisplayManager.SuppressPopupsTemporarily = false;
                var reroll = PopupDisplayManager.Get()?.RedundantNDERerollPopups;
                if (reroll != null)
                {
                    reroll.SuppressNDEPopups = false;
                }
            }
            catch (Exception e)
            {
                ModLog.Error("putting the pack back failed: " + e);
            }
        }

        public void HandleInput()
        {
            if (m_state == State.LOADING)
            {
                if (!IsLoading && GameShown())
                {
                    ReadChoosePack();
                }
            }
            else if (KeyBinding.BACK.IsPressed())
            {
                m_target.Field<UIBButton>("m_BackButton").TriggerRelease();
            }
            else if (m_packs == null)
            {
                // There were none, and the game is on its way back to the main menu
            }
            else if (KeyBinding.CONFIRM.IsPressed())
            {
                OpenOne();
            }
            else if (KeyBinding.PACK_OPENING_MASS_OPEN_PACK.IsPressed())
            {
                AskHowMany();
            }
            else if (m_packs.HandlePopupInput())
            {
                KeepInView();
            }
        }

        private void OpenOne()
        {
            var item = m_packs.GetItemBeingRead();
            if (item.IsLocked())
            {
                Ui.Output(this, item.GetLockedRibbonText());
                return;
            }
            // A pack left picked up by a failed opening goes back first
            PutBackStuckPack();
            if (!ReadyToOpen())
            {
                Ui.Output(this, CommonWords.GLOBAL_PLEASE_WAIT);
                return;
            }
            // The game's own "open a pack" opens another of the kind opened last: this one
            m_target.SetField("m_lastOpenedBoosterId", item.GetUnopenedPack().GetBoosterId());
            OpenOrPutBack(() => Reflect.Call(m_target, "AutomaticallyOpenPack"));
        }

        private void AskHowMany()
        {
            // A quick Space after Enter belongs to the incoming pack, not the shelf.
            if (!ReadyToOpen()) return;
            var item = m_packs.GetItemBeingRead();
            var pack = item.GetUnopenedPack();
            if (item.IsLocked())
            {
                Ui.Output(this, item.GetLockedRibbonText());
            }
            else if (pack.GetCount() <= 1 || !(bool)(Reflect.Call(m_target, "IsMassPackOpenable", pack) ?? false))
            {
                // Mercenaries packs, and some catch-up packs: asking for more than one would open one and leave the
                // opening waiting for the rest
                Ui.Output(this, Text.Get("ACCESSIBILITY_REWRITE_PACKS_ONE_AT_A_TIME", "These packs open one at a time. Press Enter to open one"));
            }
            else
            {
                int most = Math.Min(m_target.MassPackOpeningPackLimit(pack.GetBoosterId()), pack.GetCount());
                if (most < 2)
                {
                    Ui.Output(this, Text.Get("ACCESSIBILITY_REWRITE_PACKS_ONE_AT_A_TIME", "These packs open one at a time. Press Enter to open one"));
                    return;
                }
                MassOpenPrompt.show(most, count => OpenMany(pack, count), m_packs.StartReading);
            }
        }

        // The pack stays on the shelf and the game is told how many of it to open
        private void OpenMany(UnopenedPack pack, int count)
        {
            PutBackStuckPack();
            if (pack == null || !ReadyToOpen() || !pack.CanOpenPack() || count > pack.GetCount()
                || count > m_target.MassPackOpeningPackLimit(pack.GetBoosterId()))
            {
                Ui.Output(this, CommonWords.GLOBAL_PLEASE_WAIT);
                return;
            }
            OpenOrPutBack(() => Reflect.Call(m_target, "OpenBooster", pack, count));
        }

        public string GetHelp()
        {
            return m_state == State.LOADING ? CommonWords.GLOBAL_LOADING : m_packs?.GetHelp(true);
        }

        public void OnGainedFocus()
        {
        }
    }
}
