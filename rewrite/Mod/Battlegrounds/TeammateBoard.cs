using System;
using System.Collections.Generic;
using System.Linq;

namespace HearthstoneAccess
{
    // Your teammate's side of a Duos game: what the game was sent for the view through the portal. The viewers that
    // hold it are Unity objects made without Unity, so == says they're null when they're there: test them with "is
    // null".
    internal static class TeammateBoard
    {
        private static TeammateBoardViewer Board => TeammateBoardViewer.Get();

        // You're looking at it
        internal static bool IsShown => GameMgr.Get()?.IsBattlegroundDuoGame() == true && Board != null && Board.IsViewingTeammate();

        // ---- Their cards, as rows

        internal static TeammateHandViewer HandViewer => Board?.GetTeammateHandViewer();
        internal static TeammateMinionViewer MinionViewer => Board.Field<TeammateMinionViewer>("m_teammateMinionViewer");
        private static TeammateHeroViewer HeroViewer => Board.Field<TeammateHeroViewer>("m_teammateHeroViewer");

        internal static VirtualZone Hand => Row(HandViewer, "hand", e => true, GAME_TAG.ZONE_POSITION);
        internal static VirtualZone Minions => Row(MinionViewer, "minions", IsTheirs, GAME_TAG.ZONE_POSITION);

        // Their tavern (in a Timewarp, what's for sale there, which the game shows instead), or who they're fighting
        internal static VirtualZone OpposingMinions => IsTimewarpOpen ? VirtualZone.For(ChoiceViewer, "timewarp", Choices)
            : Row(MinionViewer, "opposing minions", e => !IsTheirs(e), GAME_TAG.ZONE_POSITION);

        // Both sides share the same viewer. Give each a separate row so reading
        // an opponent summary cannot empty the row the player is browsing.
        internal static IZone HeroPowers(bool opposing)
        {
            var viewer = HeroViewer;
            return viewer is null ? null : PlayerPowers.PowerRow(viewer, Cards(viewer, e =>
                IsTheirs(e) != opposing && (e.IsHeroPower() || PlayerPowers.IsPowerTrinket(e) || PlayerPowers.IsPowerReward(e))), opposing);
        }

        internal static IZone QuestRewards(bool opposing)
        {
            var viewer = HeroViewer;
            return viewer is null ? null : PlayerPowers.RewardRow(viewer, Cards(viewer, e =>
                IsTheirs(e) != opposing && e.IsBattlegroundQuestReward()), opposing);
        }

        internal static VirtualZone Trinkets => Row(HeroViewer, "trinkets", e => IsTheirs(e) && PlayerPowers.IsOwnedTrinket(e), GAME_TAG.TAG_SCRIPT_DATA_NUM_6);
        internal static IZone Secrets => GameZone.Of(Board.GetTeammateSecretViewer().Field<ZoneSecret>("friendlySecentZone")); // (the game's spelling)

        internal static Card Hero => HeroViewer?.GetTeammateHero()?.GetCard(); // none until the game has sent it
        internal static Card OpposingHero => CardOf(HeroViewer, e => e.GetCardType() == TAG_CARDTYPE.HERO && !e.IsControlledByFriendlySidePlayer());
        internal static Card HeroBuddy => CardOf(HeroViewer, e => e.GetCardType() == TAG_CARDTYPE.BATTLEGROUND_HERO_BUDDY);

        // The portal can have the live cards before the hero, or the leaderboard
        // can already know the pending reward before the portal has any cards.
        internal static Entity HeroInfo(bool opposing, bool power)
        {
            var shown = opposing ? OpposingHero?.GetEntity() : HeroViewer?.GetTeammateHero();
            var state = GameState.Get();
            var id = opposing ? shown?.GetTag(GAME_TAG.PLAYER_ID)
                : state.GetFriendlySidePlayer()?.GetTag(GAME_TAG.BACON_DUO_TEAMMATE_PLAYER_ID);
            if (!(id > 0) || id == state.GetFriendlyPlayerId() ||
                !state.GetPlayerInfoMap().TryGetValue(id.Value, out var info)) return shown;

            // Look up each role separately. The two views can receive their updates
            // in different orders. Keep the reward ID and status from the same hero.
            var shared = info?.GetPlayerHero();
            if (shared == null) return shown;
            bool HasReward(Entity hero) => power
                ? hero.HasTag(GAME_TAG.BACON_HERO_HEROPOWER_QUEST_REWARD_DATABASE_ID) || hero.HasTag(GAME_TAG.BACON_HEROPOWER_TRINKET_DATABASE_ID)
                : hero.HasTag(GAME_TAG.BACON_HERO_QUEST_REWARD_DATABASE_ID);
            return shown != null && !HasReward(shared) && HasReward(shown) ? shown : shared;
        }

        internal static bool IsTheirs(Entity entity) => entity.GetTag(GAME_TAG.CONTROLLER) == GameState.Get().GetFriendlyPlayerId();

        // The same row each time for the same cards' place, so you keep your place in it
        private static VirtualZone Row(TeammateViewer viewer, string kind, Func<Entity, bool> which, GAME_TAG order) =>
            viewer is null ? null : VirtualZone.For(viewer, kind, Cards(viewer, which).OrderBy(card => card.GetEntity().GetTag(order)));

        private static Card CardOf(TeammateViewer viewer, Func<Entity, bool> which) => viewer is null ? null : Cards(viewer, which).FirstOrDefault();

        private static IEnumerable<Card> Cards(TeammateViewer viewer, Func<Entity, bool> which) =>
            viewer.GetEntityActors().Values.Where(actor => actor != null && actor.GetEntity() != null && actor.GetCard() != null && which(actor.GetEntity())).Select(actor => actor.GetCard());

        // ---- Their tavern

        private static TeammateGameModeButtonViewer Tavern => Board.Field<TeammateGameModeButtonViewer>("m_teammateGameModeButtonViewer");

        internal static int Gold => Tavern.Field<int>("m_teammateGold");
        internal static int MaxGold => Tavern.Field<int>("m_teammateMaxGold");
        internal static Card FreezeButton => Tavern.Field<Actor>("m_freezeButtonDummyActor")?.GetCard();
        internal static Card RefreshButton => Tavern.Field<Actor>("m_refreshButtonDummyActor")?.GetCard();
        internal static Card UpgradeButton => Tavern.Field<Actor>("m_tavernButtonDummyActor")?.GetCard();
        internal static Card DarkGiftButton => Tavern.Field<Actor>("m_darkDiscoveryButtonDummyActor")?.GetCard();

        // As the game's updates of their board say, else as the leaderboard has their hero
        internal static int TavernTier
        {
            get
            {
                int tier = Tags?.GetTag(GAME_TAG.PLAYER_TECH_LEVEL) ?? 0;
                var me = GameState.Get()?.GetFriendlySidePlayer();
                if (tier > 0 || me == null)
                {
                    return Math.Max(1, tier);
                }
                return GameState.Get().GetPlayerInfoMap().TryGetValue(me.GetTag(GAME_TAG.BACON_DUO_TEAMMATE_PLAYER_ID), out var teammate) && teammate.GetPlayerHero() != null
                    ? teammate.GetPlayerHero().GetRealTimePlayerTechLevel() : 1;
            }
        }

        internal static TagMap Tags => Board?.GetTeammatePlayerTags();

        // ---- Their Deity, asleep until enough of their Aberrations have died

        internal static bool IsDeity(Card card) =>
            (card.GetEntity().HasTag(GAME_TAG.BACON_DEITY_SIGIL) || card.GetEntity().GetCardId() == "BG_OldGod") && IsOnIt(card.GetActor());

        // Its attack and health by now, as the game's box about the Deity has them (TooltipPanelManager)
        internal static int DeityAttack(Entity entity) => Known(Tags?.GetTag(GAME_TAG.BACON_OLD_GOD_ATTACK),
            entity.GetTag(GAME_TAG.BACON_EVOLUTION_CARD_OVERWRITE_ATK), entity.GetTag(GAME_TAG.TAG_SCRIPT_DATA_NUM_2));
        internal static int DeityHealth(Entity entity) => Known(Tags?.GetTag(GAME_TAG.BACON_OLD_GOD_HEALTH),
            entity.GetTag(GAME_TAG.BACON_EVOLUTION_CARD_OVERWRITE_HEALTH), entity.GetTag(GAME_TAG.TAG_SCRIPT_DATA_NUM_3));

        // "After 4 friendly Aberrations die each combat, awaken a 2100/1427 Y'Shaarj. (4 left!)": the game sends only some
        // of these for a teammate's, and the card's own numbers stand in for the others (1 health, no Aberrations,
        // C'Thun). The match has them. (On a copy of the card: the game's stays as it is.)
        internal static string DeityText(Entity entity)
        {
            var card = entity.GetEntityDef().Clone();
            var match = GameState.Get().GetGameEntity();
            card.SetTag(GAME_TAG.TAG_SCRIPT_DATA_NUM_1, entity.GetTag(GAME_TAG.TAG_SCRIPT_DATA_NUM_1));
            card.SetTag(GAME_TAG.TAG_SCRIPT_DATA_NUM_2, DeityAttack(entity));
            card.SetTag(GAME_TAG.TAG_SCRIPT_DATA_NUM_3, DeityHealth(entity));
            card.SetTag(GAME_TAG.TAG_SCRIPT_DATA_NUM_4, Known(match.GetTag(GAME_TAG.BACON_GLOBAL_OLD_GOD_SUMMON_REQ), entity.GetTag(GAME_TAG.TAG_SCRIPT_DATA_NUM_4)));
            card.SetTag(GAME_TAG.TAG_SCRIPT_DATA_NUM_6, Known(entity.GetTag(GAME_TAG.BACON_EVOLUTION_CARD_ID),
                match.GetTag(GAME_TAG.BACON_GLOBAL_OLD_GOD_DBID), entity.GetTag(GAME_TAG.TAG_SCRIPT_DATA_NUM_6)));
            card.SetTag(GAME_TAG.USE_ALTERNATE_CARD_TEXT, entity.GetTag(GAME_TAG.USE_ALTERNATE_CARD_TEXT)); // "(Done!)"
            return card.GetCardTextInHand();
        }

        // The first that says something
        private static int Known(params int?[] numbers) => numbers.FirstOrDefault(number => number > 0) ?? 0;

        // ---- What they're choosing from (a trinket, a discover)

        private static TeammateDiscoverViewer ChoiceViewer => Board.Field<TeammateDiscoverViewer>("m_teammateDiscoverViewer");

        internal static IReadOnlyList<Card> Choices => ChoiceViewer.Field<ChoiceCardMgr.ChoiceState>("m_discoverCardsState")?.m_cards
            ?? (IReadOnlyList<Card>)Array.Empty<Card>();
        internal static bool AreChoicesShown => ChoiceViewer.Field<bool>("m_discoverChoicesShown");
        internal static void ShowOrHideChoices() => ChoiceViewer.Field<NormalButton>("m_discoverToggleButton")?.TriggerRelease();

        // A Timewarp comes as a choice too, but it's laid out in their tavern, and the game never says it's shown: only
        // choices with a Show and Hide button are (TeammateDiscoverViewer.AddDiscoverEntitiesToViewer)
        internal static bool IsTimewarpOpen => Choices.Count > 0 && ChoiceViewer.Field<BattlegroundsShopChoice>("m_shopChoice")?.IsShopChoiceActive() == true;

        // ---- Pings

        // The card that was pinged last and still shows it
        internal static Card LastPinged => TeammatePingWheelManager.Get()?.Field<List<Actor>>("m_actorsWithPing")?.LastOrDefault(actor => actor != null)?.GetCard();

        internal static bool IsOnIt(Actor actor) => Board != null && actor != null && Board.IsActorTeammates(actor);
    }
}
