using System.Collections.Generic;
using System.Linq;
using HearthstoneAccess.Core;

namespace HearthstoneAccess
{
    // The leaderboard beside the board: every team from the first place, starting at the top, at yourself or at your
    // next opponent
    internal static class BattlegroundsLeaderboard
    {
        private static UiList<LeaderboardItem> s_teams; // while it's read
        private static UiList<OpponentCard> s_cards;

        internal static bool IsOpen => s_teams != null || IsReadingCards;
        internal static bool IsReadingCards => s_cards != null;

        // There's no time in a fight to close it before anything else: only these keys are its own there, and the others
        // go on doing what they do in a fight
        private static readonly KeyBinding[] s_keysInFight =
        {
            KeyBinding.READ_NEXT_ITEM, KeyBinding.READ_PREV_ITEM, KeyBinding.READ_FIRST_ITEM, KeyBinding.READ_LAST_ITEM,
            KeyBinding.READ_NEXT_LINE, KeyBinding.READ_PREV_LINE, KeyBinding.READ_CUR_LINE, KeyBinding.READ_TO_END,
            KeyBinding.READ_NEXT_PAGE, KeyBinding.READ_PREV_PAGE, KeyBinding.READ_NEXT_VALID_ITEM, KeyBinding.READ_PREV_VALID_ITEM,
            KeyBinding.CONFIRM, KeyBinding.BACK,
        };

        internal static bool HasKeyInFight => IsOpen && (IsReadingCards || KeyContext.Down.Any(key => s_keysInFight.Any(own => own.Matches(key))));

        internal static string GetHelp() => IsReadingCards ? s_cards.GetHelp(true)
            : Text.Get("ACCESSIBILITY_REWRITE_BATTLEGROUNDS_HELP_LEADERBOARD", "Use the left and right arrow keys to go through the leaderboard. Use the up and down arrow keys to read more. Press {0} to close it", KeyBinding.BACK);

        internal static void ReadMe(bool all) => Read(BattlegroundsGame.Me, all);
        internal static void ReadNextOpponent(bool all) => Read(BattlegroundsGame.NextOpponent, all);

        // all: just says everything about them
        private static void Read(PlayerLeaderboardCard player, bool all)
        {
            var team = player == null ? null : player.m_parent;
            if (team == null)
            {
                Ui.Output(MatchPlay.Get(), CommonWords.MENU_NO_ITEMS);
            }
            else if (all)
            {
                new LeaderboardItem(MatchPlay.Get(), team).ReadAllLines();
            }
            else
            {
                Open(team);
            }
        }

        internal static void Open(PlayerLeaderboardTeam startAt = null)
        {
            Close();
            var teams = BattlegroundsGame.Teams().Where(team => team != null).Select(team => new LeaderboardItem(MatchPlay.Get(), team)).Where(team => !team.IsEmpty).ToList();
            if (teams.Count == 0)
            {
                Close();
                Ui.Output(MatchPlay.Get(), CommonWords.MENU_NO_ITEMS);
                return;
            }
            s_teams = new UiList<LeaderboardItem>(MatchPlay.Get(), teams);
            s_teams.StartReadingFromIndex(System.Math.Max(0, teams.FindIndex(team => team.Team == startAt)));
        }

        internal static void Close()
        {
            s_teams = null;
            s_cards = null;
        }

        // Shift+P/W/Q/D retain their summary on opening. The arrows then
        // browse these cards without creating a target or moving board focus.
        internal sealed class OpponentCard : UiItem
        {
            private readonly string m_owner;
            private readonly PlayerPowers.Entry m_entry;

            internal OpponentCard(string owner, PlayerPowers.Entry entry) : base(MatchPlay.Get())
            {
                m_owner = owner;
                m_entry = entry;
            }

            internal override List<string> GetLines()
            {
                var lines = new List<string> { m_owner == null ? m_entry.Title : SpokenText.CombineWordsWithColon(m_owner, m_entry.Title) };
                CardWords.AddLineIfExists(m_entry.Numbers, lines);
                CardWords.AddLineIfExists(m_entry.Description, lines);
                return lines;
            }

            internal override IEnumerable<List<string>> GetPages() => m_entry.Card is Entity entity && entity.GetCard() != null
                ? RelatedCards.Of(MatchPlay.Get(), entity.GetCard()) : RelatedCards.Of(m_entry.Card as EntityDef);
        }

        internal static void Browse(List<OpponentCard> cards)
        {
            Close();
            s_cards = new UiList<OpponentCard>(MatchPlay.Get(), cards);
            s_cards.ContinueSilentlyFrom(0);
        }

        internal static int TeamsAlive() => BattlegroundsGame.Teams().Count(team => team != null && team.Members.Any(member => member != null && member.Entity?.GetRealTimeRemainingHP() > 0));

        internal static void HandleInput()
        {
            if (KeyBinding.BACK.IsPressed())
            {
                Close();
            }
            else if (IsReadingCards)
            {
                s_cards.HandlePopupInput();
            }
            else
            {
                s_teams.HandlePopupInput();
            }
        }
    }
}
