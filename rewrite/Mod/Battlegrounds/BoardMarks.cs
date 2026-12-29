using System.Collections.Generic;
using System.Linq;
using HearthstoneAccess.Core;

namespace HearthstoneAccess
{
    // Minions of yours that you've marked (Shift+M), so that Enter can't sell them by mistake. The game knows nothing of
    // it. A mark lasts until you take it off: through fights, and the golden minion that a marked one becomes has it too.
    internal static class BoardMarks
    {
        private static readonly MarkedMinions s_marks = new MarkedMinions(MadeFrom);
        private static bool s_shopping;

        private static int MadeFrom(int minion) => GameState.Get()?.GetEntity(minion)?.GetTag(GAME_TAG.COPIED_FROM_ENTITY_ID) ?? 0;

        internal static void OnGameStart()
        {
            if (GameMgr.Get()?.IsReconnect() != true)
            {
                s_marks.Clear();
                s_shopping = false;
            }
        }

        internal static bool CanMark(Entity minion) => minion != null && minion.IsMinion() && minion.GetZone() == TAG_ZONE.PLAY
            && minion.IsControlledByFriendlySidePlayer() && BattlegroundsGame.IsShopPhase();

        internal static bool IsMarked(Entity minion)
        {
            if (!CanMark(minion))
            {
                return false;
            }
            Look();
            return s_marks.IsMarked(minion.GetEntityId());
        }

        // Whether it's marked now
        internal static bool Toggle(Entity minion)
        {
            Look();
            bool marked = s_marks.Toggle(minion.GetEntityId());
            Look(); // (remembered as marked and here, for a golden one that's made of it)
            return marked;
        }

        // After each thing that happens
        internal static void Look()
        {
            if (!MatchGame.IsPlayingBattlegrounds())
            {
                return;
            }
            bool shopping = BattlegroundsGame.IsShopPhase();
            if (shopping != s_shopping)
            {
                s_shopping = shopping;
                if (!shopping)
                {
                    s_marks.TavernClosed();
                }
            }
            var me = GameState.Get()?.GetFriendlySidePlayer();
            if (!shopping || me == null)
            {
                return; // (in a fight, copies stand on your side, in Duos your teammate's too)
            }
            s_marks.Look(new HashSet<int>(MinionsIn(me.GetBattlefieldZone()).Concat(MinionsIn(me.GetHandZone()))), CouldBeOf);
        }

        private static IEnumerable<int> MinionsIn(Zone zone) => zone == null ? Enumerable.Empty<int>()
            : zone.GetCards().Select(card => card?.GetEntity()).Where(entity => entity != null && entity.IsMinion()).Select(entity => entity.GetEntityId());

        // The game sets the three aside and tells the golden one which cards they were (not which ones)
        private static bool CouldBeOf(int golden, int used)
        {
            var state = GameState.Get();
            Entity made = state.GetEntity(golden), was = state.GetEntity(used);
            if (made == null || was == null || was.GetZone() == TAG_ZONE.PLAY || was.GetZone() == TAG_ZONE.HAND)
            {
                return false;
            }
            int card = GameUtils.TranslateCardIdToDbId(was.GetCardId());
            return card != 0 && (made.GetTag(GAME_TAG.BACON_TRIPLED_BASE_MINION_ID) == card
                || made.GetTag(GAME_TAG.BACON_TRIPLED_BASE_MINION_ID2) == card || made.GetTag(GAME_TAG.BACON_TRIPLED_BASE_MINION_ID3) == card);
        }
    }
}
