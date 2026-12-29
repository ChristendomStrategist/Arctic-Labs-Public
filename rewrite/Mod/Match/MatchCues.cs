using HearthstoneAccess.Core;

namespace HearthstoneAccess
{
    // Information the client draws over a card, or beside its row, during a match.
    internal static class MatchCues
    {
        private enum Style { Brief, Full, NoPreview }
        private const string Setting = "ACCESSIBILITY_MATCH_CUES";
        private static Style Current => (Style)StoredOptions.GetInt(Setting, 0);

        internal static string Label() => Current switch
        {
            Style.Full => Text.Get("ACCESSIBILITY_REWRITE_OPTIONS_MATCH_CUES_FULL", "Match announcements, full sentences"),
            Style.NoPreview => Text.Get("ACCESSIBILITY_REWRITE_OPTIONS_MATCH_CUES_NO_PREVIEW", "Match announcements, brief without attack predictions"),
            _ => Text.Get("ACCESSIBILITY_REWRITE_OPTIONS_MATCH_CUES_BRIEF", "Match announcements, brief"),
        };

        internal static string Cycle()
        {
            StoredOptions.Set(Setting, Current == Style.Brief ? 1 : Current == Style.Full ? 2 : 0);
            return Label();
        }

        internal static string PowerUsed(string name) => Current == Style.Full
            ? Text.Get("ACCESSIBILITY_REWRITE_GAMEPLAY_POWER_ALREADY_USED", "{0} has already been used", name)
            : Text.Get("ACCESSIBILITY_REWRITE_GAMEPLAY_POWER_USED", "{0}, used", name);

        internal static string Asleep() => Current == Style.Full
            ? Text.Get("ACCESSIBILITY_REWRITE_GAMEPLAY_MINION_CANNOT_ATTACK_YET", "This minion can't attack yet")
            : Text.Get("ACCESSIBILITY_REWRITE_GAMEPLAY_MINION_ASLEEP", "asleep");

        internal static string Choosing(int count) => Current == Style.Full
            ? Text.Get("ACCESSIBILITY_REWRITE_GAMEPLAY_CHOOSING_FULL", "Your opponent is choosing from {0} |4(card,cards)", count)
            : Text.Get("ACCESSIBILITY_REWRITE_GAMEPLAY_CHOOSING", "Opponent choosing, {0} |4(card,cards)", count);

        internal static string Progress(Entity quest, string progress)
        {
            var name = EntityNames.GetFullNameInZone(quest);
            return Current == Style.Full
                ? Text.Get("ACCESSIBILITY_REWRITE_GAMEPLAY_QUEST_PROGRESS", "Progress on {0}, {1}", name, progress)
                : SpokenText.CombineSentences(name, progress);
        }

        // Follow InputManager's skull preview. Use the real-time values while animations
        // are in progress. Minions with an activated ability and battlecries aren't attacks.
        internal static void Preview(IUiComponent reader, Entity target)
        {
            var state = GameState.Get();
            if (state == null || !state.IsInTargetMode() || MatchGame.IsPlayingBattlegrounds() ||
                MercenariesWords.IsPlayingMercenaries() || Current == Style.NoPreview) return;
            var input = InputManager.Get();
            if (input == null || input.GetBattlecrySourceCard() != null || !Character(target)) return;
            var option = MatchGame.TargetOption(state);
            if (option == null || option.PowerKeyword == GAME_TAG.INTERACTABLE_OBJECT) return;
            var source = state.GetEntity(option.ID);
            if (!Character(source) || !option.IsValidTarget(target.GetEntityId())) return;

            if (Lethal(source, target))
            {
                Ui.Output(reader, Current == Style.Full
                    ? Text.Get("ACCESSIBILITY_REWRITE_GAMEPLAY_DEFENDER_DIES_FULL", "{0} would die in this attack", EntityNames.GetEntityName(target))
                    : Text.Get("ACCESSIBILITY_REWRITE_GAMEPLAY_DEFENDER_DIES", "would die"));
            }
            if (Lethal(target, source))
            {
                Ui.Output(reader, Current == Style.Full
                    ? Text.Get("ACCESSIBILITY_REWRITE_GAMEPLAY_ATTACKER_DIES_FULL", "Your attacker, {0}, would die", EntityNames.GetEntityName(source))
                    : Text.Get("ACCESSIBILITY_REWRITE_GAMEPLAY_ATTACKER_DIES", "Your attacker would die"));
            }
        }

        private static bool Character(Entity entity) => entity != null && (entity.IsHero() || entity.IsMinion());

        private static bool Poison(Entity entity) => entity != null && (entity.GetRealTimeIsPoisonous() || entity.GetRealTimeIsVenomous());

        private static bool Lethal(Entity source, Entity target)
        {
            int damage = source.GetRealTimeAttack();
            if (damage <= 0 || !target.CanBeDamagedRealTime()) return false;
            if (target.WouldAnAttackZeroHealth(target.HasTag(GAME_TAG.HEAVILY_ARMORED) ? 1 : damage)) return true;
            return target.IsMinion() && (Poison(source) || (source.IsHero() && Poison(source.GetWeaponCard()?.GetEntity())));
        }
    }
}
