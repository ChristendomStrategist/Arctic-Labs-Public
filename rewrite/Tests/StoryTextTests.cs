using System;
using HearthstoneAccess.Core;

namespace HearthstoneAccess.Tests
{
    // The Journal's story quests, with the texts of the season "Reign of the Black Empire"
    internal static class StoryTextTests
    {
        private static void Eq(object expected, object actual, string what)
        {
            if (!Equals(expected, actual))
            {
                throw new Exception($"{what}: expected <{expected}> got <{actual}>");
            }
        }

        internal static void Goals()
        {
            const string mana = "Spend 30 Mana on cards the turn you get them.\n<i>(Black Empire +1, Tavern Brawl +1, Ranked +1)</i>";
            Eq("Spend 30 Mana on cards the turn you get them. 12 of 30. Black Empire +1, Tavern Brawl +1, Ranked +1", StoryText.Goal(mana, 12, new[] { 30 }), "a goal with its count");
            Eq("Spend 30 Mana on cards the turn you get them. Black Empire +1, Tavern Brawl +1, Ranked +1", StoryText.Goal(mana), "one that hasn't started");
            Eq("Discover a card and play it on the same turn 4 times in Ranked. 0 of 4", StoryText.Goal("Discover a card and play it on the same turn 4 times in Ranked.", 0, new[] { 4 }), "nothing counts for more");
            Eq("Collect 3 Scrolls of Y'Shaarj. 1 of 3. Chance to drop from Ranked games.",
                StoryText.Goal("Collect 3 Scrolls of Y'Shaarj.\n<i>(Chance to drop from Ranked games.)</i>", 1, new[] { 3 }, "Scroll of Y'Shaarj"), "what's collected is named already");
            Eq("Catch lightning in a jar 3 times. Jarred Lightning: 2 of 3. Chance to occur in Ranked and 2v2 Tavern Brawl games.",
                StoryText.Goal("Catch lightning in a jar 3 times.\n<i>(Chance to occur in Ranked and 2v2 Tavern Brawl games.)</i>", 2, new[] { 3 }, "Jarred Lightning"), "what's collected has a name of its own");
            Eq("Destroy minions. 25 so far, with a reward at 10, 20 and 40", StoryText.Goal("Destroy minions.", 25, new[] { 10, 20, 40 }), "more to win after the first");
            Eq("", StoryText.Goal(null), "no text at all");
        }

        internal static void Pages()
        {
            Eq("Format: Wild. Deck Builder. PvE Encounter", string.Join("|", StoryText.Paragraphs("<size=40><b>Format:</b>\n• Wild\n• Deck Builder\n• PvE Encounter</size>")), "a list is one line");
            Eq("Reroll for loot!|Important: This event awards new cards.", string.Join("|", StoryText.Paragraphs("Reroll for loot!\n\n<i>Important: This event awards new cards.</i>")), "a line each");
            Eq("", string.Join("|", StoryText.Paragraphs(null)), "nothing");
            Eq("says the figure, \"you must help. The food looks, well, vile... But", string.Join("|", StoryText.Paragraphs("says the figure, <i>\"...you must help.</i> The food looks, well, vile... But")), "dots before a word go, dots after one stay");
            Eq("2v2 Brawl (Pre-Built)", StoryText.Name("2v2 Brawl\n(Pre-Built)"), "a name in two lines");
            Eq("", StoryText.Name(null), "no name");
            var goals = new[] { "Spend 200 Mana on minions. Black Empire +1, Ranked +1" };
            Eq(true, StoryText.IsSaid(goals, "Spend 200 Mana on minions. (Black Empire +1, Ranked +1)"), "the goal once more");
            Eq(false, StoryText.IsSaid(goals, "An old friend has another suggestion."), "something else");
            Eq("b|a", string.Join("|", StoryText.New(new[] { "a", "c" }, new[] { "a", "b", "c", "a" })), "what's been added");
        }

        internal static void Times()
        {
            Eq("8 days and 5 hours left", Durations.Left(new TimeSpan(8, 5, 59, 0)), "days");
            Eq("1 day left", Durations.Left(new TimeSpan(1, 0, 30, 0)), "one day, no hours");
            Eq("3 hours and 1 minute left", Durations.Left(new TimeSpan(3, 1, 0)), "hours");
            Eq("12 minutes left", Durations.Left(new TimeSpan(0, 12, 40)), "minutes");
            Eq("less than a minute left", Durations.Left(TimeSpan.FromSeconds(20)), "seconds");
            Eq(null, Durations.Left(TimeSpan.Zero), "over");
            Eq(null, Durations.Left(TimeSpan.MaxValue), "no end");
        }
    }
}
