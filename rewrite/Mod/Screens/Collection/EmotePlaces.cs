using System;
using System.Linq;
using HearthstoneAccess.Core;

namespace HearthstoneAccess
{
    // D on the emotes page. All six places are available, including empty ones.
    internal sealed class EmotePlaces
    {
        private readonly IUiComponent m_owner;
        private readonly Action m_close;
        private UiMenu m_menu;
        private int m_from = -1;

        internal EmotePlaces(IUiComponent owner, Action close)
        {
            m_owner = owner;
            m_close = close;
        }

        private static string Title => GameStrings.Get("GLUE_BACON_COLLECTION_MANAGER_EMOTE_DECK_TITLE");
        private static string Name(int id) => id == 0 ? Text.Get("ACCESSIBILITY_REWRITE_EMOTE_EMPTY", "Empty") : BattlegroundsPlay.EmoteName(id);
        private static string Place(int index, int id) => Text.Get("ACCESSIBILITY_REWRITE_EMOTE_SLOT", "{0}: {1}", index + 1, Name(id));

        internal void Read(int index)
        {
            var slots = EmoteDeck.Slots()?.Select(s => s?.EmoteDbiId ?? 0).ToArray();
            if (slots == null || slots.Length == 0)
            {
                m_close();
                Ui.Output(m_owner, CommonWords.GLOBAL_PLEASE_WAIT);
                return;
            }
            m_from = -1;
            m_menu = new UiMenu(m_owner, Title, m_close);
            for (int i = 0; i < slots.Length; i++)
            {
                int slot = i;
                m_menu.AddOption(Place(slot, slots[slot]), () =>
                {
                    if (slots[slot] == 0) m_menu.ReadCurrentOption();
                    else PickDestination(slot, slots);
                });
            }
            m_menu.SetIndex(index);
            m_menu.StartReading();
        }

        private void PickDestination(int from, int[] slots)
        {
            m_from = from;
            m_menu = new UiMenu(m_owner, Place(from, slots[from]), () => Read(from));
            for (int i = 0; i < slots.Length; i++)
            {
                if (i == from) continue;
                int to = i;
                string label = slots[to] == 0
                    ? Text.Get("ACCESSIBILITY_REWRITE_EMOTE_MOVE", "Move to {0}", Place(to, 0))
                    : Text.Get("ACCESSIBILITY_REWRITE_EMOTE_SWAP", "Swap with {0}", Place(to, slots[to]));
                m_menu.AddOption(label, () => Edit(from, to, slots[from], slots[to]));
            }
            m_menu.AddOption(Text.Get("ACCESSIBILITY_REWRITE_EMOTE_REMOVE", "Remove from {0}", Title),
                () => Edit(from, -1, slots[from], 0));
            m_menu.StartReading();
        }

        private void Edit(int from, int to, int source, int destination)
        {
            bool changed = EmoteDeck.Edit(from, to, source, destination);
            if (!changed) Ui.Output(m_owner, CommonWords.GLOBAL_PLEASE_WAIT);
            Read(changed && to >= 0 ? to : from);
        }

        internal void Resume() => Read(m_from >= 0 ? m_from : m_menu.GetIndex());
        internal void HandleInput() => m_menu.HandlePopupInput();
        internal string Help => m_from >= 0 ? m_menu.GetHelp() :
            SpokenText.CombineSentences(m_menu.GetHelp(), Text.Get("ACCESSIBILITY_REWRITE_EMOTE_PLACES_HELP",
                "Press {0} on an occupied place to move, swap or remove its emote. To fill an empty place, press {1} and choose an emote you own.",
                KeyBinding.CONFIRM, KeyBinding.BACK));
    }
}
