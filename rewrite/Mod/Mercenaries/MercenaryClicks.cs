namespace HearthstoneAccess
{
    // Enter on a card of a Mercenaries battle acts on the card itself: the ability tray isn't reliably under the
    // pointer a simulated click would use
    internal static class MercenaryClicks
    {
        // False when a normal click should be used instead
        internal static bool Click(InputManager input, Card card)
        {
            var state = GameState.Get();
            var entity = card?.GetEntity();
            if (entity == null || !(state?.GetGameEntity() is LettuceMissionEntity))
            {
                return false;
            }
            ModLog.Detail($"Mercenaries click {entity.GetName()} ability={entity.IsLettuceAbility()} targetMode={state.IsInTargetMode()} response={state.GetResponseMode()}");
            // Someone who watches the fight can only look: a mercenary's abilities, below
            bool watching = GameMgr.Get().IsSpectator();
            if (state.IsInTargetMode() && !watching)
            {
                Reflect.Call(input, "HandleClickOnCardInBattlefield", entity, true);
                return true;
            }
            if (entity.GetZone() == TAG_ZONE.HAND && entity.IsControlledByFriendlySidePlayer() && input.Field<Card>("m_heldCard") == null)
            {
                // Bench: pick the mercenary up; the normal summoning keys place it
                if (!watching)
                {
                    Reflect.Call(input, "HandleClickOnCard", card.gameObject, true);
                }
                return true;
            }
            if (entity.IsMercenary() && entity.GetZone() == TAG_ZONE.DECK)
            {
                return true; // on the bench while abilities are chosen: only there to read
            }
            if (entity.IsLettuceAbility())
            {
                if (watching)
                {
                    return true;
                }
                if (IsChosen(entity))
                {
                    // The game's own click on the ability that's chosen takes the choice back, but only for the mouse's
                    // button (HandleClickOnCardInBattlefield): from here the click would choose it once more
                    input.CancelSelectedLettuceAbilityForEntity(entity.GetLettuceAbilityOwner());
                }
                else
                {
                    Reflect.Call(input, "HandleClickOnCardInBattlefield", entity, true);
                }
                return true;
            }
            if (!entity.IsMinion() || !entity.IsMercenary() || entity.GetZone() != TAG_ZONE.PLAY || !state.IsActionStep())
            {
                return false;
            }
            int controller = entity.GetTag(GAME_TAG.LETTUCE_CONTROLLER);
            if (controller == 0 || controller != state.GetLocalSidePlayer().GetPlayerId())
            {
                return false;
            }
            // Your mercenary: shows its abilities
            if (state.GetGameEntity().NotifyOfBattlefieldCardClicked(entity, wasInTargetMode: false)
                && !state.IsResponsePacketBlocked() && ZoneMgr.Get().GetLettuceAbilitiesSourceEntity() != entity)
            {
                Reflect.Call(input, "HandleMouseOffCard");
                ZoneMgr.Get().DisplayLettuceAbilitiesForEntity(entity);
                RemoteActionHandler.Get().NotifyOpponentOfSelection(entity.GetEntityId());
            }
            return true;
        }

        // The ability its mercenary will use
        internal static bool IsChosen(Entity ability)
        {
            var owner = ability != null && ability.IsLettuceAbility() ? ability.GetLettuceAbilityOwner() : null;
            return owner != null && owner.GetSelectedLettuceAbilityID() == ability.GetEntityId();
        }
    }
}
