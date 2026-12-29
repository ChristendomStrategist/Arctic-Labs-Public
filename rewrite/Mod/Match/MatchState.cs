using HearthstoneAccess.Core;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using static HearthstoneAccess.EntityNames;

namespace HearthstoneAccess
{
    class MatchState
    {
        private class EntitySpeech : IEquatable<EntitySpeech>
        {
            public string SingularSpeech { get; private set; }
            public string PluralSpeech { get; private set; }

            public EntitySpeech(string speech)
            {
                SingularSpeech = PluralSpeech = speech;
            }

            public EntitySpeech(string singularSpeech, string pluralSpeech)
            {
                SingularSpeech = singularSpeech;
                PluralSpeech = pluralSpeech;
            }

            public bool Equals(EntitySpeech other)
            {
                return other != null && SingularSpeech.Equals(other.SingularSpeech) && PluralSpeech.Equals(other.PluralSpeech);
            }

            public override bool Equals(object obj)
            {
                return Equals(obj as EntitySpeech);
            }

            public override int GetHashCode()
            {
                return unchecked(SingularSpeech.GetHashCode() * 397 ^ PluralSpeech.GetHashCode());
            }

            public override string ToString()
            {
                return $"Singular={SingularSpeech} ; Plural={PluralSpeech}";
            }
        }

        private class EntityDiff
        {
            private Entity m_before, m_after;

            private bool m_died;
            private bool m_transformed;
            private bool m_revealed;
            private int m_healedAmt;
            private int m_healthDiff;
            private int m_armorDiff;
            private int m_atkDiff;
            private bool m_becameInvulnerable;
            private bool m_becameImmune;

            private string m_descSingular;
            private string m_descPlural;

            internal EntityDiff(Entity before, Entity after)
            {
                m_before = before;
                m_after = after;

                m_died = HasDied(before, after);
                // A name change in place is either a reveal or a transformation. Resolve the
                // two names just once, and skip them entirely for unrelated zone changes.
                bool couldReveal = before.GetZone() == TAG_ZONE.SECRET && !MovedZone();
                bool couldTransform = !m_died && before.GetZone() == after.GetZone() && !IsInvalid(after); // (not one that's face down now)
                if ((couldReveal || couldTransform) && !string.Equals(GetEntityName(after), GetEntityName(before), StringComparison.Ordinal))
                {
                    m_revealed = couldReveal;
                    m_transformed = !couldReveal;
                }
                m_healedAmt = Math.Abs(Math.Min(after.GetDamage() - before.GetDamage(), 0));
                // Damage or healing the Mercenaries sentence already said ("..., dealing 8 damage")
                m_amountAlreadySaid = s_amountsAlreadySaid != null && s_amountsAlreadySaid.Contains(after.GetEntityId());
                if (m_amountAlreadySaid)
                {
                    m_healedAmt = 0;
                }
                m_healthDiff = after.GetHealth() - before.GetHealth();
                m_armorDiff = after.GetArmor() - before.GetArmor();
                m_atkDiff = after.GetATK() - before.GetATK();
                m_becameInvulnerable = before.CanBeAttacked() && !after.CanBeAttacked();
                m_becameImmune = !before.IsImmune() && after.IsImmune();

                InitDiffDescriptions();
            }

            private bool m_amountAlreadySaid;

            private int GetDamageTaken()
            {
                if (m_amountAlreadySaid)
                {
                    return 0;
                }
                if (m_after.IsCharacter())
                {
                    var afterDmg = m_after.GetDamage();
                    var beforeDmg = m_before.GetDamage();

                    var dmgTaken = 0;

                    if (afterDmg > beforeDmg)
                    {
                        dmgTaken += afterDmg - beforeDmg;
                    }

                    return dmgTaken;
                }
                else if (m_after.IsWeapon())
                {
                    var afterDurability = m_after.GetCurrentHealth();
                    var beforeDurability = m_before.GetCurrentHealth();

                    if (afterDurability < beforeDurability)
                    {
                        return beforeDurability - afterDurability;
                    }
                }

                return 0;
            }

            internal int GetEntityId()
            {
                return m_before.GetEntityId();
            }

            internal bool HasDied()
            {
                return m_died;
            }

            private static bool IsInvalid(Entity entity)
            {
                return entity.GetCardType() == TAG_CARDTYPE.INVALID;
            }

            private static bool IsDead(Entity entity)
            {
                return IsAbleToLive(entity) && IsDeadZone(entity.GetZone());
            }

            private static bool IsAlive(Entity entity)
            {
                return IsAbleToLive(entity) && IsAliveZone(entity.GetZone());
            }

            private static bool IsDeadZone(TAG_ZONE zone)
            {
                return zone == TAG_ZONE.GRAVEYARD || zone == TAG_ZONE.REMOVEDFROMGAME || zone == TAG_ZONE.SETASIDE;
            }

            private static bool IsAliveZone(TAG_ZONE zone)
            {
                return zone == TAG_ZONE.PLAY || zone == TAG_ZONE.SECRET; //  E.g. in-hand cards are not "alive"
            }

            private static bool IsAbleToLive(Entity entity)
            {
                return entity.IsCharacter() || entity.IsWeapon() || entity.IsObjective() || entity.IsLocation();
            }

            internal EntitySpeech GetDeathSpeech()
            {
                if (m_before.IsWeapon())
                {
                    if (m_after.GetController().GetWeaponCard() == null)
                    {
                        return new EntitySpeech(Words.Get(WordKey.GAMEPLAY_DIFF_WEAPON_BROKE));
                    }
                    else
                    {
                        return new EntitySpeech("");
                    }
                }
                else if (m_after.IsObjective())
                {
                    return new EntitySpeech(Words.Get(WordKey.GAMEPLAY_DIFF_AURA_FADED), Words.Get(WordKey.GAMEPLAY_DIFF_MULTIPLE_AURAS_FADED));
                }
                else if (m_after.IsLocation())
                {
                    return new EntitySpeech(Words.Get(WordKey.GAMEPLAY_DIFF_LOCATION_WAS_DESTROYED), Words.Get(WordKey.GAMEPLAY_DIFF_MULTIPLE_LOCATIONS_WERE_DESTROYED));
                }
                else
                {
                    return new EntitySpeech(
                        Words.Get(WordKey.GAMEPLAY_DIFF_ENTITY_DIED),
                        Words.Get(WordKey.GAMEPLAY_DIFF_MULTIPLE_ENTITIES_DIED)
                    );
                }
            }

            private static bool HasDied(Entity before, Entity after)
            {
                var died = IsAlive(before) && IsDead(after);

                if (!died)
                {
                    return false;
                }

                if (after.IsWeapon() && after.GetController().GetWeaponCard() == null)
                {
                    s_heroWeaponBroke.Add(after.GetController().GetHero());
                }

                if (before.IsHero() && before.GetZone() == TAG_ZONE.PLAY && after.GetZone() == TAG_ZONE.SETASIDE)
                {
                    return false; // Hero card
                }

                return true;
            }

            internal bool HasChanges()
            {
                return !m_died && !m_transformed && m_descSingular.Length > 0;
            }

            internal Entity GetBeforeEntity()
            {
                return m_before;
            }

            internal Entity GetAfterEntity()
            {
                return m_after;
            }

            internal EntitySpeech GetTransformedSpeech()
            {
                return new EntitySpeech(
                    Words.Format(WordKey.GAMEPLAY_DIFF_ENTITY_TRANSFORMED, GetEntityName(m_after)),
                    Words.Format(WordKey.GAMEPLAY_DIFF_MULTIPLE_ENTITIES_TRANSFORMED, GetEntityName(m_after))
                );
            }

            internal bool HasTransformed()
            {
                return m_transformed;
            }

            internal bool MovedZone()
            {
                return !m_died && (m_before.GetZone() != m_after.GetZone()) || (m_before.GetController() != m_after.GetController());
            }

            internal EntitySpeech GetDiffDescription()
            {
                return new EntitySpeech(m_descSingular, m_descPlural);
            }

            private void InitDiffDescriptions()
            {
                if (m_died || m_transformed || m_revealed || IsHeroCardBeingPlayed())
                {
                    m_descSingular = m_descPlural = "";
                    return;
                }

                if (IsInvalid(m_before) || IsInvalid(m_after))
                {
                    m_descSingular = m_descPlural = "";
                    return;
                }

                if (IsDead(m_before) && IsDead(m_after))
                {
                    // Has been dead for a while
                    m_descSingular = m_descPlural = "";
                    return;
                }

                if (MovedZone() && (m_after.GetZone() != TAG_ZONE.PLAY))
                {
                    // We don't want to call out stat changes in things like return to hand
                    m_descSingular = m_descPlural = "";
                    return;
                }

                List<string> sDescriptions = new List<string>();
                List<string> pDescriptions = new List<string>();
                List<string> sGainedDescriptions = new List<string>();
                List<string> pGainedDescriptions = new List<string>();
                List<string> sLostDescriptions = new List<string>();
                List<string> pLostDescriptions = new List<string>();

                bool gainedAtk = m_atkDiff > 0;
                bool lostAtk = m_atkDiff < 0;
                bool gainedHealth = m_healthDiff > 0;
                bool lostHealth = m_healthDiff < 0;
                bool gainedArmor = m_armorDiff > 0;
                bool lostArmor = m_armorDiff < 0;

                int dmgTaken = GetDamageTaken();

                if (lostArmor && ShouldDescribeStatChanges())
                {
                    // Armor first so make sure we say "lost 2 armor and took 3 damage" instead of the other way around
                    // with the rest of the stats
                    var lostArmorDescription = Words.Format(WordKey.GAMEPLAY_DIFF_ENTITY_N_ARMOR, Math.Abs(m_armorDiff));
                    sDescriptions.Add(Words.Format(WordKey.GAMEPLAY_DIFF_ENTITY_LOST_STATS, lostArmorDescription));
                    pDescriptions.Add(Words.Format(WordKey.GAMEPLAY_DIFF_MULTIPLE_ENTITIES_LOST_STATS, lostArmorDescription));
                }

                if (dmgTaken > 0 && !m_after.IsWeapon() && ShouldDescribeStatChanges())
                {
                    sDescriptions.Add(Words.Format(WordKey.GAMEPLAY_DIFF_ENTITY_TOOK_N_DAMAGE, dmgTaken));
                    pDescriptions.Add(Words.Format(WordKey.GAMEPLAY_DIFF_MULTIPLE_ENTITIES_TOOK_N_DAMAGE, dmgTaken));
                }

                if (m_healedAmt > 0 && ShouldDescribeStatChanges())
                {
                    if (m_after.IsWeapon())
                    {
                        // You can never have more than 1 weapon at once
                        sGainedDescriptions.Add(Words.Format(WordKey.GAMEPLAY_DIFF_ENTITY_N_DURABILITY, m_healedAmt));
                    }
                    else
                    {
                        sDescriptions.Add(Words.Format(WordKey.GAMEPLAY_DIFF_ENTITY_RECOVERED_N_HEALTH, m_healedAmt));
                        pDescriptions.Add(Words.Format(WordKey.GAMEPLAY_DIFF_MULTIPLE_ENTITIES_RECOVERED_N_HEALTH, m_healedAmt));
                    }
                }

                if (m_becameInvulnerable && !MatchGame.IsPlayingTutorial() && !m_becameImmune) // Heroes and minions become invulnerable randomly in tutorial games for some reason (even though they wouldn't even get hit)
                {
                    // Don't call out invulnerable + immune e.g. Divine Bell in Garrosh BoH 7
                    sDescriptions.Add(Words.Get(WordKey.GAMEPLAY_DIFF_ENTITY_BECAME_INVULNERABLE));
                    pDescriptions.Add(Words.Get(WordKey.GAMEPLAY_DIFF_MULTIPLE_ENTITIES_BECAME_INVULNERABLE));
                }

                if (!CardWords.IsCursed(m_before) && CardWords.IsCursed(m_after))
                {
                    sDescriptions.Add(Words.Get(WordKey.GAMEPLAY_DIFF_ENTITY_WAS_CURSED));
                    pDescriptions.Add(Words.Get(WordKey.GAMEPLAY_DIFF_MULTIPLE_ENTITIES_WERE_CURSED));
                }
                if (!m_before.HasTag(GAME_TAG.VALEERASHADOW) && m_after.HasTag(GAME_TAG.VALEERASHADOW))
                {
                    sDescriptions.Add(Words.Get(WordKey.GAMEPLAY_DIFF_ENTITY_WAS_HAUNTED));
                    pDescriptions.Add(Words.Get(WordKey.GAMEPLAY_DIFF_MULTIPLE_ENTITIES_WERE_HAUNTED));
                }
                if (m_after.IsLocation() && m_before.IsExhausted() && !m_after.IsExhausted())
                {
                    sDescriptions.Add(Words.Get(WordKey.GAMEPLAY_DIFF_LOCATION_REOPENED));
                    pDescriptions.Add(Words.Get(WordKey.GAMEPLAY_DIFF_MULTIPLE_LOCATIONS_REOPENED));
                }
                if (!m_before.IsSilenced() && m_after.IsSilenced())
                {
                    sDescriptions.Add(Words.Get(WordKey.GAMEPLAY_DIFF_ENTITY_BECAME_SILENCED));
                    pDescriptions.Add(Words.Get(WordKey.GAMEPLAY_DIFF_MULTIPLE_ENTITIES_BECAME_SILENCED));
                }
                else
                {
                    AddGainedOrLostDescriptionIfExists(sGainedDescriptions, pGainedDescriptions, sLostDescriptions, pLostDescriptions, m_before.HasTaunt(), m_after.HasTaunt(), CommonWords.GLOBAL_TAUNT);
                    AddGainedOrLostDescriptionIfExists(sGainedDescriptions, pGainedDescriptions, sLostDescriptions, pLostDescriptions, m_before.HasTag(GAME_TAG.ELUSIVE), m_after.HasTag(GAME_TAG.ELUSIVE), CommonWords.GLOBAL_ELUSIVE);
                    AddGainedOrLostDescriptionIfExists(sGainedDescriptions, pGainedDescriptions, sLostDescriptions, pLostDescriptions, m_before.HasDeathrattle(), m_after.HasDeathrattle(), CommonWords.GLOBAL_DEATHRATTLE);
                    AddGainedOrLostDescriptionIfExists(sGainedDescriptions, pGainedDescriptions, sLostDescriptions, pLostDescriptions, m_before.HasBattlecry(), m_after.HasBattlecry(), CommonWords.GLOBAL_BATTLECRY);
                    AddGainedOrLostDescriptionIfExists(sGainedDescriptions, pGainedDescriptions, sLostDescriptions, pLostDescriptions, m_before.HasCharge(), m_after.HasCharge(), CommonWords.GLOBAL_CHARGE);
                    AddGainedOrLostDescriptionIfExists(sGainedDescriptions, pGainedDescriptions, sLostDescriptions, pLostDescriptions, m_before.HasLifesteal(), m_after.HasLifesteal(), CommonWords.GLOBAL_LIFESTEAL);
                    AddGainedOrLostDescriptionIfExists(sGainedDescriptions, pGainedDescriptions, sLostDescriptions, pLostDescriptions, m_before.HasRush(), m_after.HasRush(), CommonWords.GLOBAL_RUSH);
                    AddGainedOrLostDescriptionIfExists(sGainedDescriptions, pGainedDescriptions, sLostDescriptions, pLostDescriptions, m_before.HasWindfury(), m_after.HasWindfury(), CommonWords.GLOBAL_WINDFURY);
                    AddGainedOrLostDescriptionIfExists(sGainedDescriptions, pGainedDescriptions, sLostDescriptions, pLostDescriptions, m_before.HasDivineShield(), m_after.HasDivineShield(), CommonWords.GLOBAL_DIVINE_SHIELD);
                    AddGainedOrLostDescriptionIfExists(sGainedDescriptions, pGainedDescriptions, sLostDescriptions, pLostDescriptions, m_before.IsFreeze(), m_after.IsFreeze(), CommonWords.GLOBAL_FREEZE);
                    AddGainedOrLostDescriptionIfExists(sGainedDescriptions, pGainedDescriptions, sLostDescriptions, pLostDescriptions, m_before.HasReborn(), m_after.HasReborn(), CommonWords.GLOBAL_REBORN);
                    AddGainedOrLostDescriptionIfExists(sGainedDescriptions, pGainedDescriptions, sLostDescriptions, pLostDescriptions, m_before.HasResilient(), m_after.HasResilient(), CommonWords.GLOBAL_RESILIENT);
                    AddGainedOrLostDescriptionIfExists(sDescriptions, pDescriptions, m_before.IsDormant(), m_after.IsDormant(),
                        Words.Get(WordKey.GAMEPLAY_DIFF_ENTITY_BECAME_DORMANT),
                        Words.Get(WordKey.GAMEPLAY_DIFF_MULTIPLE_ENTITIES_BECAME_DORMANT),
                        Words.Get(WordKey.GAMEPLAY_DIFF_ENTITY_NO_LONGER_DORMANT),
                        Words.Get(WordKey.GAMEPLAY_DIFF_MULTIPLE_ENTITIES_NO_LONGER_DORMANT));
                    AddGainedOrLostDescriptionIfExists(sDescriptions, pDescriptions, m_before.IsFrozen(), m_after.IsFrozen(),
                        Words.Get(WordKey.GAMEPLAY_DIFF_ENTITY_BECAME_FROZEN),
                        Words.Get(WordKey.GAMEPLAY_DIFF_MULTIPLE_ENTITIES_BECAME_FROZEN),
                        Words.Get(WordKey.GAMEPLAY_DIFF_ENTITY_NO_LONGER_FROZEN),
                        Words.Get(WordKey.GAMEPLAY_DIFF_MULTIPLE_ENTITIES_NO_LONGER_FROZEN));

                    if (ShouldReadImmunityChanges())
                    {
                        AddGainedOrLostDescriptionIfExists(sDescriptions, pDescriptions, m_before.IsImmune(), m_after.IsImmune(),
                            Words.Get(WordKey.GAMEPLAY_DIFF_ENTITY_BECAME_IMMUNE),
                            Words.Get(WordKey.GAMEPLAY_DIFF_MULTIPLE_ENTITIES_BECAME_IMMUNE),
                            Words.Get(WordKey.GAMEPLAY_DIFF_ENTITY_NO_LONGER_IMMUNE),
                            Words.Get(WordKey.GAMEPLAY_DIFF_MULTIPLE_ENTITIES_NO_LONGER_IMMUNE));
                    }

                    AddGainedOrLostDescriptionIfExists(sDescriptions, pDescriptions, m_before.IsMagnet(), m_after.IsMagnet(),
                        Words.Get(WordKey.GAMEPLAY_DIFF_ENTITY_BECAME_MAGNETIC),
                        Words.Get(WordKey.GAMEPLAY_DIFF_MULTIPLE_ENTITIES_BECAME_MAGNETIC),
                        Words.Get(WordKey.GAMEPLAY_DIFF_ENTITY_NO_LONGER_MAGNETIC),
                        Words.Get(WordKey.GAMEPLAY_DIFF_MULTIPLE_ENTITIES_NO_LONGER_MAGNETIC));
                    AddGainedOrLostDescriptionIfExists(sDescriptions, pDescriptions, m_before.IsPoisonous(), m_after.IsPoisonous(),
                        Words.Get(WordKey.GAMEPLAY_DIFF_ENTITY_BECAME_POISONOUS),
                        Words.Get(WordKey.GAMEPLAY_DIFF_MULTIPLE_ENTITIES_BECAME_POISONOUS),
                        Words.Get(WordKey.GAMEPLAY_DIFF_ENTITY_NO_LONGER_POISONOUS),
                        Words.Get(WordKey.GAMEPLAY_DIFF_MULTIPLE_ENTITIES_NO_LONGER_POISONOUS));
                    AddGainedDescriptionIfExists(sDescriptions, pDescriptions, m_before.IsStealthed(), m_after.IsStealthed(),
                        Words.Get(WordKey.GAMEPLAY_DIFF_ENTITY_BECAME_STEALTHED),
                        Words.Get(WordKey.GAMEPLAY_DIFF_MULTIPLE_ENTITIES_BECAME_STEALTHED));
                }

                if (ShouldDescribeStatChanges())
                {
                    // Handle weapons to prevent spam on sheathe/unsheathe/break
                    if (lostAtk && s_heroSheathedWeapon.Contains(m_after))
                    {
                        lostAtk = false;
                        s_heroSheathedWeapon.Remove(m_after);
                        ModLog.Detail("WEP Ignoring lostAtk due to sheathe");
                    }
                    else if (lostAtk && s_heroWeaponBroke.Contains(m_after))
                    {
                        lostAtk = false;
                        s_heroWeaponBroke.Remove(m_after);
                        ModLog.Detail("WEP Ignoring lostAtk due to broken weapon");
                    }
                    else if (gainedAtk && s_heroUnsheathedWeapon.Contains(m_after))
                    {
                        gainedAtk = false;
                        s_heroUnsheathedWeapon.Remove(m_after);
                        ModLog.Detail("WEP Ignoring gainAtk due to unsheathe");
                    }

                    // Normal stats
                    if (gainedAtk)
                    {
                        sGainedDescriptions.Add(Words.Format(WordKey.GAMEPLAY_DIFF_ENTITY_N_ATTACK, m_atkDiff));
                        pGainedDescriptions.Add(Words.Format(WordKey.GAMEPLAY_DIFF_ENTITY_N_ATTACK, m_atkDiff));
                    }
                    else if (lostAtk)
                    {
                        sLostDescriptions.Add(Words.Format(WordKey.GAMEPLAY_DIFF_ENTITY_N_ATTACK, Math.Abs(m_atkDiff)));
                        pLostDescriptions.Add(Words.Format(WordKey.GAMEPLAY_DIFF_ENTITY_N_ATTACK, Math.Abs(m_atkDiff)));
                    }

                    if (gainedHealth)
                    {
                        sGainedDescriptions.Add(Words.Format(WordKey.GAMEPLAY_DIFF_ENTITY_N_HEALTH, m_healthDiff));
                        pGainedDescriptions.Add(Words.Format(WordKey.GAMEPLAY_DIFF_ENTITY_N_HEALTH, m_healthDiff));
                    }
                    else if (lostHealth)
                    {
                        sLostDescriptions.Add(Words.Format(WordKey.GAMEPLAY_DIFF_ENTITY_N_HEALTH, Math.Abs(m_healthDiff)));
                        pLostDescriptions.Add(Words.Format(WordKey.GAMEPLAY_DIFF_ENTITY_N_HEALTH, Math.Abs(m_healthDiff)));
                    }

                    if (gainedArmor)
                    {
                        sGainedDescriptions.Add(Words.Format(WordKey.GAMEPLAY_DIFF_ENTITY_N_ARMOR, m_armorDiff));
                        pGainedDescriptions.Add(Words.Format(WordKey.GAMEPLAY_DIFF_ENTITY_N_ARMOR, m_armorDiff));
                    }
                }

                var sGroupedGainedDescriptions = SpokenText.HumanizeList(sGainedDescriptions);
                var pGroupedGainedDescriptions = SpokenText.HumanizeList(pGainedDescriptions);
                var sGroupedLostDescriptions = SpokenText.HumanizeList(sLostDescriptions);
                var pGroupedLostDescriptions = SpokenText.HumanizeList(pLostDescriptions);

                if (sGroupedGainedDescriptions.Length > 0)
                {
                    sDescriptions.Add(Words.Format(WordKey.GAMEPLAY_DIFF_ENTITY_GAINED_STATS, sGroupedGainedDescriptions));
                }
                if (pGroupedGainedDescriptions.Length > 0)
                {
                    pDescriptions.Add(Words.Format(WordKey.GAMEPLAY_DIFF_MULTIPLE_ENTITIES_GAINED_STATS, pGroupedGainedDescriptions));
                }

                if (sGroupedLostDescriptions.Length > 0)
                {
                    sDescriptions.Add(Words.Format(WordKey.GAMEPLAY_DIFF_ENTITY_LOST_STATS, sGroupedLostDescriptions));
                }
                if (pGroupedLostDescriptions.Length > 0)
                {
                    pDescriptions.Add(Words.Format(WordKey.GAMEPLAY_DIFF_MULTIPLE_ENTITIES_LOST_STATS, pGroupedLostDescriptions));
                }

                // (Hostile Haggler, Crooked Banker)
                var price = TavernPrices.Change(m_before, m_after);
                if (price != null)
                {
                    sDescriptions.Add(Text.Get("ACCESSIBILITY_REWRITE_BATTLEGROUNDS_NOW_COSTS", "now costs {0}", price));
                    pDescriptions.Add(Text.Get("ACCESSIBILITY_REWRITE_BATTLEGROUNDS_NOW_COST", "now cost {0}", price));
                }

                m_descSingular = SpokenText.HumanizeList(sDescriptions);
                m_descPlural = SpokenText.HumanizeList(pDescriptions);
            }

            private bool ShouldDescribeStatChanges()
            {
                if (BattlegroundsGame.IsShopPhase() && !m_after.IsControlledByFriendlySidePlayer())
                {
                    // Don't call out stat changes for Bob's Minions as that can get annoying very quickly due to hero
                    // powers and cards like Nomi etc
                    return false;
                }

                return true;
            }

            private bool IsHeroCardBeingPlayed()
            {
                return m_after.IsHero() && m_before.GetZone() == TAG_ZONE.HAND && m_after.GetZone() == TAG_ZONE.PLAY;
            }

            private bool ShouldReadImmunityChanges()
            {
                if (m_after.IsWeapon())
                {
                    // e.g. Gorehowl in BoH Garrosh
                    return false;
                }

                if (m_after.IsHero() && BattlegroundsGame.IsShopPhase() && !m_after.IsControlledByFriendlySidePlayer())
                {
                    // Tavern Bob sometimes becomes immune but we don't want to read that as it doesn't matter
                    return false;
                }

                return true;
            }

            private void AddGainedOrLostDescriptionIfExists(List<string> singularGainedDescriptions, List<string> pluralGainedDescriptions, List<string> singularLostDescriptions, List<string> pluralLostDescriptions, bool hadBefore, bool hasAfter, string gainedOrLostEffect)
            {
                if (!hadBefore && hasAfter)
                {
                    singularGainedDescriptions.Add(gainedOrLostEffect);
                    pluralGainedDescriptions.Add(gainedOrLostEffect);
                }
                else if (hadBefore && !hasAfter)
                {
                    singularLostDescriptions.Add(gainedOrLostEffect);
                    pluralLostDescriptions.Add(gainedOrLostEffect);
                }
            }

            private void AddGainedOrLostDescriptionIfExists(List<string> singularDescriptions, List<string> pluralDescriptions, bool hadBefore, bool hasAfter, string gainedTextSingular, string gainedTextPlural, string lostTextSingular, string lostTextPlural)
            {
                if (!hadBefore && hasAfter)
                {
                    singularDescriptions.Add(gainedTextSingular);
                    pluralDescriptions.Add(gainedTextPlural);
                }
                else if (hadBefore && !hasAfter)
                {
                    singularDescriptions.Add(lostTextSingular);
                    pluralDescriptions.Add(lostTextPlural);
                }
            }

            private void AddGainedDescriptionIfExists(List<string> singularDescriptions, List<string> pluralDescriptions, bool hadBefore, bool hasAfter, string gainedTextSingular, string gainedTextPlural)
            {
                if (!hadBefore && hasAfter)
                {
                    singularDescriptions.Add(gainedTextSingular);
                    pluralDescriptions.Add(gainedTextPlural);
                }
            }
        }

        internal List<Entity> GetPlayerMinions()
        {
            return m_playerMinions;
        }

        internal static bool HasPlayerReceivedCards(MatchState before, MatchState after)
        {
            if (before?.m_playerHand == null || after?.m_playerHand == null)
            {
                return false;
            }

            return before.m_playerHand.Count != after.m_playerHand.Count;
        }

        internal static bool HasAnyHeroGainedAtk(MatchState before, MatchState after)
        {
            if (before == null || after == null)
            {
                return false;
            }

            var beforePlayerAtk = (before.m_playerHero?.GetATK() ?? 0);
            var afterPlayerAtk = (after.m_playerHero?.GetATK() ?? 0);
            var beforeOpponentAtk = (before.m_opponentHero?.GetATK() ?? 0);
            var afterOpponentAtk = (after.m_opponentHero?.GetATK() ?? 0);

            return afterPlayerAtk > beforePlayerAtk || afterOpponentAtk > beforeOpponentAtk;
        }

        internal static bool HasAnyHeroLostAtk(MatchState before, MatchState after)
        {
            if (before == null || after == null)
            {
                return false;
            }

            var beforePlayerAtk = (before.m_playerHero?.GetATK() ?? 0);
            var afterPlayerAtk = (after.m_playerHero?.GetATK() ?? 0);
            var beforeOpponentAtk = (before.m_opponentHero?.GetATK() ?? 0);
            var afterOpponentAtk = (after.m_opponentHero?.GetATK() ?? 0);

            return afterPlayerAtk < beforePlayerAtk || afterOpponentAtk < beforeOpponentAtk;
        }

        internal static bool HasAnyHeroRecoveredHealth(MatchState before, MatchState after)
        {
            if (before == null || after == null)
            {
                return false;
            }

            var beforePlayerHealth = (before.m_playerHero?.GetCurrentHealth() ?? 0);
            var afterPlayerHealth = (after.m_playerHero?.GetCurrentHealth() ?? 0);
            var beforeOpponentHealth = (before.m_opponentHero?.GetCurrentHealth() ?? 0);
            var afterOpponentHealth = (after.m_opponentHero?.GetCurrentHealth() ?? 0);

            return afterPlayerHealth > beforePlayerHealth || afterOpponentHealth > beforeOpponentHealth;
        }

        internal static bool WasAnyPlayerMinionBuffedOrDebuffed(MatchState before, MatchState after, HashSet<string> filterCardIds = null)
        {
            if (before == null || after == null)
            {
                return false;
            }

            var friendlyPlayerDiffs = CreateFriendlyPlayerEntityDiffs(before, after, filterCardIds);

            foreach (var diff in friendlyPlayerDiffs)
            {
                if (diff.HasChanges() || diff.HasTransformed())
                {
                    return true;
                }
            }

            return false;
        }

        private static List<EntityDiff> CreateFriendlyPlayerEntityDiffs(MatchState before, MatchState after, HashSet<string> filterCardIds)
        {
            // For Battlegrounds' permanent effects. filterCardIds: the cards whose changes matter (Tarecgosa's, and not
            // the minions around her).
            var ret = new List<EntityDiff>();

            if (before?.m_playerMinions == null || after == null) return ret;
            foreach (var entityBefore in before.m_playerMinions)
            {
                var entityAfter = after.GetEntity(entityBefore.GetEntityId());

                if (entityAfter != null && (filterCardIds == null || filterCardIds.Contains(entityAfter.GetCardId())))
                {
                    ret.Add(new EntityDiff(entityBefore, entityAfter));
                }
            }

            return ret;
        }

        internal static bool HasOpponentHeroChanged(MatchState before, MatchState after)
        {
            if (before == null || before.m_opponentHero == null)
            {
                return false;
            }

            return after?.m_opponentHero != null && before.m_opponentHero.GetEntityId() != after.m_opponentHero.GetEntityId();
        }

        private class EntityGroup
        {
            private string m_name;
            private List<Entity> m_entities;

            internal EntityGroup(string name, List<Entity> entities)
            {
                m_name = name;
                m_entities = entities;
            }

            internal string GetName()
            {
                return m_name;
            }

            internal List<Entity> GetEntities()
            {
                return m_entities;
            }
        }

        private bool m_gameCreated;

        private TAG_STEP m_step;

        private Player m_currentPlayer;
        private int m_playerAvailableResources;
        private int m_playerResources;
        private int m_opponentAvailableResources;
        private int m_opponentResources;
        private int m_playerSpellpower;
        private int m_opponentSpellpower;

        private Entity m_playerHero, m_opponentHero;
        private bool m_duosFight, m_teammateHand;
        private Entity m_playerHeroPower, m_opponentHeroPower;
        private Entity m_playerWeapon, m_opponentWeapon;

        private List<Entity> m_playerHand, m_opponentHand;
        private List<Entity> m_playerDeck, m_opponentDeck;
        private List<Entity> m_playerGraveyard, m_opponentGraveyard;
        private List<Entity> m_playerMinions, m_opponentMinions;
        private List<Entity> m_playerSecrets, m_opponentSecrets;

        private List<Entity> m_entities;
        private Dictionary<int, Entity> m_entitiesById;

        private bool IsGoodCardType(TAG_CARDTYPE cardType)
        {
            return cardType == TAG_CARDTYPE.HERO || cardType == TAG_CARDTYPE.SPELL || cardType == TAG_CARDTYPE.MINION || cardType == TAG_CARDTYPE.WEAPON || cardType == TAG_CARDTYPE.LOCATION;
        }

        private List<Entity> GetSetAsideEntities()
        {
            // (Cards that Patchwerk destroys in the hand go to set-aside)
            var ret = new List<Entity>();
            var entityMap = GameState.Get().GetEntityMap();
            foreach (var entity in entityMap.Values)
            {
                if (entity.GetZone() == TAG_ZONE.SETASIDE && IsGoodCardType(entity.GetCardType()))
                {
                    ret.Add(entity);
                }
            }
            return ret;
        }

        private MatchState()
        {
            if (!GameState.Get().IsGameCreated())
            {
                return;
            }

            m_gameCreated = true;

            m_step = GameState.Get().GetGameEntity().GetTag<TAG_STEP>(GAME_TAG.STEP);

            m_currentPlayer = GameState.Get().GetCurrentPlayer();

            Player player = GameState.Get().GetFriendlySidePlayer();
            Player opponent = GameState.Get().GetOpposingSidePlayer();

            m_playerAvailableResources = player.GetNumAvailableResources();
            m_opponentAvailableResources = opponent.GetNumAvailableResources();
            m_playerResources = player.GetTag(GAME_TAG.RESOURCES);
            m_opponentResources = opponent.GetTag(GAME_TAG.RESOURCES);
            m_playerSpellpower = SpellDamage(player);
            m_opponentSpellpower = SpellDamage(opponent);

            m_playerHero = Clone(player.GetHero());
            m_opponentHero = Clone(opponent.GetHero());
            m_duosFight = BattlegroundsGame.IsCombatPhase() && GameMgr.Get().IsBattlegroundDuoGame();
            m_teammateHand = m_duosFight && player.HasTag(GAME_TAG.BACON_DUO_TEAMMATE_PLAYER_ID)
                && player.GetTag(GAME_TAG.BACON_CURRENT_COMBAT_PLAYER_ID) == player.GetTag(GAME_TAG.BACON_DUO_TEAMMATE_PLAYER_ID);
            m_playerHeroPower = Clone(player.GetHeroPower());
            m_opponentHeroPower = Clone(opponent.GetHeroPower());
            m_playerWeapon = Clone(player.GetWeaponCard()?.GetEntity());
            m_opponentWeapon = Clone(opponent.GetWeaponCard()?.GetEntity());

            m_playerHand = Clone(GetEntitiesFromZone(player.GetHandZone()));
            m_opponentHand = Clone(GetEntitiesFromZone(opponent.GetHandZone()));
            m_playerDeck = Clone(GetEntitiesFromZone(player.GetDeckZone()));
            m_opponentDeck = Clone(GetEntitiesFromZone(opponent.GetDeckZone()));
            m_playerGraveyard = Clone(GetEntitiesFromZone(player.GetGraveyardZone()));
            m_opponentGraveyard = Clone(GetEntitiesFromZone(opponent.GetGraveyardZone()));
            m_playerMinions = Clone(GetBattlefieldEntities(player));
            m_opponentMinions = Clone(GetBattlefieldEntities(opponent));
            m_playerSecrets = Clone(GetEntitiesFromZone(player.GetSecretZone()));
            m_opponentSecrets = Clone(GetEntitiesFromZone(opponent.GetSecretZone()));

            m_entities = new List<Entity>();
            // (Mercenaries has no heroes)
            if (m_playerHero != null) m_entities.Add(m_playerHero);
            if (m_opponentHero != null) m_entities.Add(m_opponentHero);
            if (m_playerHeroPower != null) m_entities.Add(m_playerHeroPower);
            if (m_opponentHeroPower != null) m_entities.Add(m_opponentHeroPower);
            if (m_playerWeapon != null) m_entities.Add(m_playerWeapon);
            if (m_opponentWeapon != null) m_entities.Add(m_opponentWeapon);
            m_entities.AddRange(m_playerHand);
            m_entities.AddRange(m_opponentHand);
            m_entities.AddRange(m_playerDeck);
            m_entities.AddRange(m_opponentDeck);
            m_entities.AddRange(m_playerGraveyard);
            m_entities.AddRange(m_opponentGraveyard);
            m_entities.AddRange(m_playerMinions);
            m_entities.AddRange(m_opponentMinions);
            m_entities.AddRange(m_playerSecrets);
            m_entities.AddRange(m_opponentSecrets);
            if (!MatchGame.IsPlayingBattlegrounds())
            {
                m_entities.AddRange(Clone(ExtraHeroPowers(player)));
                m_entities.AddRange(Clone(ExtraHeroPowers(opponent)));
                m_entities.AddRange(Clone(GetSetAsideEntities()));
            }
        }

        // The ones a card gives besides the hero's own (Mug'Zee), which the game's GetHeroPower leaves out
        private static List<Entity> ExtraHeroPowers(Player player) =>
            player.HeroPowerCards().Select(card => card.GetEntity()).Where(IsExtraHeroPower).ToList();

        private static bool IsExtraHeroPower(Entity entity) => entity != null && entity.IsHeroPower() && entity.HasTag(GAME_TAG.ADDITIONAL_HERO_POWER_INDEX);

        internal static MatchState GetCurrentState()
        {
            return new MatchState();
        }

        internal Entity GetEntity(int entityId)
        {
            if (m_entities == null) return null;
            // Snapshots are immutable. Match all entities against the other snapshot in
            // linear time, keeping the original zone order and first match for duplicate ids.
            if (m_entitiesById == null)
            {
                m_entitiesById = new Dictionary<int, Entity>(m_entities.Count);
                foreach (var entity in m_entities)
                {
                    int id = entity.GetEntityId();
                    if (!m_entitiesById.ContainsKey(id)) m_entitiesById.Add(id, entity);
                }
            }
            return m_entitiesById.TryGetValue(entityId, out var found) ? found : null;
        }

        private static List<string> GetDiffSpeech(Entity sourceEntity, MatchState before, MatchState after)
        {
            // Groups
            var allFriendlyCharacters = ConcatEntities(before.m_playerMinions, before.m_playerHero);
            var allEnemies = ConcatEntities(before.m_opponentMinions, before.m_opponentHero);
            var allMinions = ConcatEntities(before.m_playerMinions, before.m_opponentMinions);
            var everyone = ConcatEntities(allFriendlyCharacters, allEnemies);
            var bothHeroes = ConcatEntities(before.m_playerHero, before.m_opponentHero);

            var groups = new List<EntityGroup>();
            if (everyone.Count > 2) groups.Add(new EntityGroup(Words.Get(WordKey.GAMEPLAY_DIFF_GROUP_EVERYONE), everyone));
            // Only with two heroes (Mercenaries has none: an empty group would match anything)
            if (bothHeroes.Count == 2) groups.Add(new EntityGroup(Words.Get(WordKey.GAMEPLAY_DIFF_GROUP_BOTH_HEROES), bothHeroes));
            if (allMinions.Count > 0 && before.m_playerMinions.Count > 0 && before.m_opponentMinions.Count > 0) groups.Add(new EntityGroup(Words.Get(WordKey.GAMEPLAY_DIFF_GROUP_ALL_MINIONS), allMinions));
            if (allEnemies.Count > 1) groups.Add(new EntityGroup(Words.Get(WordKey.GAMEPLAY_DIFF_GROUP_ENEMIES), allEnemies));
            if (allFriendlyCharacters.Count > 1) groups.Add(new EntityGroup(Words.Get(WordKey.GAMEPLAY_DIFF_GROUP_FRIENDLY_CHARACTERS), allFriendlyCharacters));
            if (before.m_opponentMinions.Count > 1) groups.Add(new EntityGroup(GetOpponentMinionsGroupName(), before.m_opponentMinions));
            if (BattlegroundsGame.IsShopPhase())
            {
                // (The tavern's spells are in with its minions: a change to every minion is said once with them there too)
                var forSale = before.m_opponentMinions.FindAll(e => e.IsMinion());
                if (forSale.Count > 1 && forSale.Count < before.m_opponentMinions.Count) groups.Add(new EntityGroup(GetOpponentMinionsGroupName(), forSale));
            }
            if (before.m_playerMinions.Count > 1) groups.Add(new EntityGroup(Words.Get(WordKey.GAMEPLAY_DIFF_GROUP_FRIENDLY_MINIONS), before.m_playerMinions));

            if (sourceEntity != null)
            {
                AddOtherThanSourceEntityGroups(sourceEntity, everyone, groups, Words.Get(WordKey.GAMEPLAY_DIFF_GROUP_EVERYONE_ELSE));
                AddOtherThanSourceEntityGroups(sourceEntity, allMinions, groups, Words.Get(WordKey.GAMEPLAY_DIFF_GROUP_ALL_OTHER_MINIONS));
                AddOtherThanSourceEntityGroups(sourceEntity, allEnemies, groups, Words.Get(WordKey.GAMEPLAY_DIFF_GROUP_OTHER_ENEMIES));
                AddOtherThanSourceEntityGroups(sourceEntity, allFriendlyCharacters, groups, Words.Get(WordKey.GAMEPLAY_DIFF_GROUP_OTHER_FRIENDLY_CHARACTERS));
                AddOtherThanSourceEntityGroups(sourceEntity, before.m_opponentMinions, groups, GetOtherOpponentMinionsGroupName());
                AddOtherThanSourceEntityGroups(sourceEntity, before.m_playerMinions, groups, Words.Get(WordKey.GAMEPLAY_DIFF_GROUP_OTHER_FRIENDLY_MINIONS));
            }
            AddSameNameEntityGroups(before.m_playerMinions, groups, true);
            AddSameNameEntityGroups(before.m_opponentMinions, groups, false);

            return GetDiffSpeech(sourceEntity, before, after, groups);
        }

        private static string GetOpponentMinionsGroupName()
        {
            var key = BattlegroundsGame.IsShopPhase() ? WordKey.BATTLEGROUNDS_GAMEPLAY_DIFF_GROUP_BARTENDER_MINIONS : WordKey.GAMEPLAY_DIFF_GROUP_OPPONENT_MINIONS;
            return Words.Get(key);
        }

        private static string GetOtherOpponentMinionsGroupName()
        {
            var key = BattlegroundsGame.IsShopPhase() ? WordKey.BATTLEGROUNDS_GAMEPLAY_DIFF_GROUP_OTHER_BARTENDER_MINIONS : WordKey.GAMEPLAY_DIFF_GROUP_OTHER_OPPONENT_MINIONS;
            return Words.Get(key);
        }

        private static List<string> GetDiffSpeech(Entity sourceEntity, MatchState before, MatchState after, List<EntityGroup> groups)
        {
            List<Entity> newEntities = GetNewEntities(before, after);
            if (after.m_teammateHand) newEntities.RemoveAll(InFriendlyHand);
            List<EntityDiff> entityDiffs = CreateEntityDiffs(before, after);
            List<EntityDiff> affectedEntities = GetAffectedEntities(entityDiffs);
            List<EntityDiff> movedEntities = GetMovedEntities(sourceEntity, entityDiffs, after.m_entities);
            if (after.m_teammateHand) movedEntities.RemoveAll(move => InFriendlyHand(move.GetAfterEntity()) || InFriendlyHand(move.GetBeforeEntity()));
            List<EntityDiff> transformedEntities = GetTransformedEntities(entityDiffs); // Technically a change but we want to state these first due to enchantments (e.g. polymorph on a stormwind champion)
            List<EntityDiff> justDiedEntities = GetJustDiedEntities(entityDiffs);

            var ret = new List<string>();
            DescribeHandReplacement(movedEntities, newEntities, ret);
            var newEntitySpeeches = GetNewEntitySpeeches(newEntities);

            var affectedEntitySpeeches = GetEntitySpeeches(affectedEntities);
            var transformedEntitySpeeches = GetTransformedEntitySpeeches(transformedEntities);
            var deadEntitySpeeches = GetDeadEntitySpeeches(justDiedEntities);

            var groupedMovementSpeeches = GetZoneMovementSpeeches(movedEntities, groups);

            var groupedSpeeches = GroupSpeeches(affectedEntities, groups, affectedEntitySpeeches, true);

            var groupedTransformedSpeeches = GroupSpeeches(transformedEntities, groups, transformedEntitySpeeches, true);

            var groupedDeathSpeeches = GroupSpeeches(justDiedEntities, groups, deadEntitySpeeches, false);

            ret.AddRange(newEntitySpeeches);
            ret.AddRange(groupedMovementSpeeches);
            if (!MatchGame.IsPlayingBattlegrounds()) // (each opponent there comes with their own)
            {
                AddNewHeroPower(ret, before.m_playerHeroPower, after.m_playerHeroPower, WordKey.GAMEPLAY_DIFF_MOVEMENT_PLAYER_HERO_POWER_CHANGED);
                AddNewHeroPower(ret, before.m_opponentHeroPower, after.m_opponentHeroPower, WordKey.GAMEPLAY_DIFF_MOVEMENT_OPPONENT_HERO_POWER_CHANGED);
            }
            ret.AddRange(groupedTransformedSpeeches);
            ret.AddRange(groupedDeathSpeeches);
            ret.AddRange(groupedSpeeches);

            return ret;
        }

        // A transform such as Demonic Project can retire an entity and issue a new one.
        // The batch supplies no pairing, so speak the two sets together. An ordinary
        // draw, discard to the graveyard or a lone removal still goes through movement.
        private static void DescribeHandReplacement(List<EntityDiff> movements, List<Entity> arrivals, List<string> speech)
        {
            if (arrivals.Count == 0 || movements.Count == 0 || MatchGame.IsPlayingBattlegrounds() ||
                MercenariesWords.IsPlayingMercenaries()) return;
            var retired = movements.Where(change => change.GetAfterEntity().GetZone() == TAG_ZONE.SETASIDE)
                .Select(change => change.GetBeforeEntity())
                .Where(card => card.GetZone() == TAG_ZONE.HAND && card.IsControlledByFriendlySidePlayer()).ToList();
            if (retired.Count == 0) return;
            var received = arrivals.Where(card => card.GetZone() == TAG_ZONE.HAND && card.IsControlledByFriendlySidePlayer()).ToList();
            if (received.Count != retired.Count) return;

            string Names(List<Entity> cards) => SpokenText.HumanizeList(cards.ConvertAll(GetCardNameForZoneMovement));
            speech.Add(Text.Get("ACCESSIBILITY_REWRITE_PLAY_HAND_REPLACEMENT", "In your hand, {0} became {1}", Names(retired), Names(received)));
            movements.RemoveAll(change => retired.Contains(change.GetBeforeEntity()));
            arrivals.RemoveAll(received.Contains);
        }

        // Another hero power in the place of the hero's own
        private static void AddNewHeroPower(List<string> speeches, Entity before, Entity after, WordKey became)
        {
            if (before != null && after != null && before.GetEntityId() != after.GetEntityId())
            {
                speeches.Add(Words.Format(became, after.GetName()));
            }
        }

        private static void AddOtherThanSourceEntityGroups(Entity source, List<Entity> entities, List<EntityGroup> groups, string groupName)
        {
            var otherEntities = new List<Entity>(entities.Count);

            foreach (var entity in entities)
            {
                if (entity.GetEntityId() != source.GetEntityId())
                {
                    otherEntities.Add(entity);
                }
            }

            if (otherEntities.Count > 1)
            {
                groups.Add(new EntityGroup(groupName, otherEntities));
            }
        }

        private static void AddSameNameEntityGroups(List<Entity> entities, List<EntityGroup> groups, bool friendlySide)
        {
            Dictionary<string, List<Entity>> entitiesByName = new Dictionary<string, List<Entity>>();

            foreach (var entity in entities)
            {
                var entityName = GetEntityName(entity);
                if (!entitiesByName.ContainsKey(entityName))
                {
                    var newList = new List<Entity>();
                    newList.Add(entity);
                    entitiesByName.Add(entityName, newList);
                }
                else
                {
                    entitiesByName[entityName].Add(entity);
                }
            }

            foreach (var entry in entitiesByName)
            {
                if (entry.Value.Count > 1)
                {
                    if (friendlySide)
                    {
                        groups.Add(new EntityGroup(Words.Format(WordKey.GAMEPLAY_DIFF_GROUP_FRIENDLY_SAME_NAME_ENTITIES, entry.Value.Count, entry.Key), entry.Value));
                    }
                    else
                    {
                        var key = BattlegroundsGame.IsShopPhase() ? WordKey.BATTLEGROUNDS_GAMEPLAY_DIFF_GROUP_BARTENDER_SAME_NAME_ENTITIES : WordKey.GAMEPLAY_DIFF_GROUP_OPPONENT_SAME_NAME_ENTITIES;
                        groups.Add(new EntityGroup(Words.Format(key, entry.Value.Count, entry.Key), entry.Value));
                    }
                }
            }
        }

        private static List<string> GroupSpeeches(List<EntityDiff> entityDiffs, List<EntityGroup> groups, Dictionary<Entity, EntitySpeech> entitySpeeches, bool useZoneOrder)
        {
            if (entityDiffs.Count == 0 || entitySpeeches.Count == 0) return new List<string>();
            var handled = new Dictionary<Entity, bool>(entityDiffs.Count, new EntityComparer());

            // (The entities are the ones from before the change: what died or changed is named as it was. A card that
            // moved from the deck to the battlefield is only known after, so its name is taken from there further
            // down.)
            var beforeEntityToAfterEntity = new Dictionary<Entity, Entity>(new EntityComparer());

            entityDiffs.ForEach(e =>
            {
                handled[e.GetBeforeEntity()] = false;
                beforeEntityToAfterEntity[e.GetBeforeEntity()] = e.GetAfterEntity();
            });

            var groupedSpeeches = new Dictionary<string, EntitySpeech>();

            foreach (var group in groups)
            {
                if (group.GetEntities().Count > 1 && AllUnhandled(group, handled) && AllEntitiesShareSpeech(group.GetEntities(), entitySpeeches))
                {
                    var speech = entitySpeeches[group.GetEntities()[0]];
                    groupedSpeeches[group.GetName()] = speech;
                    MarkHandled(group, handled);
                }
            }

            var remainingSpeeches = new Dictionary<string, EntitySpeech>();

            var remainingEntities = GetUnhandledEntities(handled);
            remainingEntities.ForEach(e =>
            {
                if (entitySpeeches.ContainsKey(e))
                {
                    // Only add if we have proper changes (e.g. being destroyed does not warrant a speech as it would be
                    // covered by death anyways)
                    if (useZoneOrder)
                    {
                        AddSpeechUnique(remainingSpeeches, GetFullNameInZone(e), entitySpeeches[e], e);
                    }
                    else
                    {
                        // e.g. Death speeches (since we may have more than one in graveyard)
                        // e.g. move from deck to battlefield speeches

                        var afterEntity = beforeEntityToAfterEntity[e];

                        if (e.GetCardType() == TAG_CARDTYPE.INVALID && afterEntity.GetCardType() != TAG_CARDTYPE.INVALID)
                        {
                            // e.g. deck->battlefield (after is ok / before is still invalid)
                            // This is a mess but can't fix it properly until all of this is refactored to use
                            // EntityDiffs instead of entities
                            AddSpeechUnique(remainingSpeeches, GetFullName(afterEntity), entitySpeeches[e], afterEntity);
                        }
                        else
                        {
                            AddSpeechUnique(remainingSpeeches, GetFullNameInList(e, remainingEntities), entitySpeeches[e], e);
                        }
                    }
                }
            });

            return CombineSpeeches(groupedSpeeches, remainingSpeeches);
        }

        // Two entities can end up with the same full name (e.g. two copies of a card that aren't on the board, so they
        // have no position to tell them apart): they're told apart the usual way, "your first X", "your second X"
        private static void AddSpeechUnique(Dictionary<string, EntitySpeech> speeches, string name, EntitySpeech speech, Entity entity)
        {
            var firstName = EntityNames.GetOrdinalFullName(entity, 1);
            if (!speeches.ContainsKey(name) && !speeches.ContainsKey(firstName))
            {
                speeches.Add(name, speech);
                return;
            }
            if (speeches.TryGetValue(name, out var earlier) && !speeches.ContainsKey(firstName))
            {
                speeches.Remove(name);
                speeches.Add(firstName, earlier);
            }
            int number = 2;
            while (speeches.ContainsKey(EntityNames.GetOrdinalFullName(entity, number)))
            {
                number++;
            }
            speeches.Add(EntityNames.GetOrdinalFullName(entity, number), speech);
        }

        private static List<string> CombineSpeeches(Dictionary<string, EntitySpeech> groupedSpeeches, Dictionary<string, EntitySpeech> remainingSpeeches)
        {
            var ret = new List<string>();
            var speechToEntityNames = new Dictionary<EntitySpeech, List<string>>();

            foreach (var entry in groupedSpeeches)
            {
                if (speechToEntityNames.ContainsKey(entry.Value))
                {
                    speechToEntityNames[entry.Value].Add(entry.Key);
                }
                else
                {
                    speechToEntityNames.Add(entry.Value, new List<string> { entry.Key });
                }
            }

            foreach (var entry in remainingSpeeches)
            {
                if (speechToEntityNames.ContainsKey(entry.Value))
                {
                    speechToEntityNames[entry.Value].Add(entry.Key);
                }
                else
                {
                    speechToEntityNames.Add(entry.Value, new List<string> { entry.Key });
                }
            }

            foreach (var entry in speechToEntityNames)
            {
                var speech = entry.Key;
                var entities = entry.Value;

                string resultingSpeech = speech.SingularSpeech;

                if (entities.Count > 1)
                {
                    // Single remaining entities joined with a group or other remaining entities, forming a group
                    resultingSpeech = speech.PluralSpeech;
                }

                if (entities.Count == 1 && groupedSpeeches.ContainsKey(entities[0]))
                {
                    // Was already grouped in the first place
                    resultingSpeech = speech.PluralSpeech;
                }

                var entitiesAsList = SpokenText.HumanizeList(entities);
                ret.Add(Words.Format(WordKey.GAMEPLAY_DIFF_ENTITY_SPEECHES_FORMAT, entitiesAsList, resultingSpeech));
            }

            return ret;
        }

        private static bool AllEntitiesShareSpeech(List<Entity> entities, Dictionary<Entity, EntitySpeech> speeches)
        {
            EntitySpeech speech = null;

            foreach (var entity in entities)
            {
                if (!speeches.ContainsKey(entity))
                {
                    return false;
                }

                if (speech == null)
                {
                    speech = speeches[entity];
                }
                else if (!speeches[entity].Equals(speech))
                {
                    return false;
                }
            }

            return speech.SingularSpeech.Length > 0; // We're not interested if they're not saying anything
        }

        private static bool AllUnhandled(EntityGroup group, Dictionary<Entity, bool> handled)
        {
            foreach (var entity in group.GetEntities())
            {
                if (!handled.TryGetValue(entity, out bool spoken) || spoken)
                {
                    return false;
                }
            }

            return true;
        }

        private static void MarkHandled(EntityGroup group, Dictionary<Entity, bool> handled)
        {
            foreach (var entity in group.GetEntities())
            {
                handled[entity] = true;
            }
        }

        private static List<Entity> GetUnhandledEntities(Dictionary<Entity, bool> handled)
        {
            var ret = new List<Entity>();

            foreach (var entry in handled)
            {
                if (!entry.Value)
                {
                    ret.Add(entry.Key);
                }
            }

            return ret;
        }

        private static Dictionary<Entity, EntitySpeech> GetEntitySpeeches(List<EntityDiff> entities)
        {
            var ret = new Dictionary<Entity, EntitySpeech>(new EntityComparer());

            foreach (var entity in entities)
            {
                var desc = entity.GetDiffDescription();

                if (desc.SingularSpeech.Length > 0)
                {
                    ret[entity.GetAfterEntity()] = desc;
                }
            }

            return ret;
        }

        private static List<string> GetNewEntitySpeeches(List<Entity> entities)
        {
            var ret = new List<string>();
            if (entities.Count == 0) return ret;
            var addedToPlayerHand = new List<string>();
            var addedToOpponentHand = new List<string>();
            var addedToPlayerDeck = new List<string>();
            var addedToOpponentDeck = new List<string>();
            var addedToPlayerBattlefield = new List<string>();
            var addedToOpponentBattlefield = new List<string>();
            var addedToPlayerSecrets = new List<string>();
            var addedToOpponentSecrets = new List<string>();

            foreach (var entity in entities)
            {
                Zone curZone = entity.GetCard()?.GetZone();
                if (curZone == null) continue;

                string cardName = GetCardNameForZoneMovement(entity);

                Zone playerHand = GameState.Get().GetFriendlySidePlayer().GetHandZone();
                Zone opponentHand = GameState.Get().GetOpposingSidePlayer().GetHandZone();
                Zone playerDeck = GameState.Get().GetFriendlySidePlayer().GetDeckZone();
                Zone opponentDeck = GameState.Get().GetOpposingSidePlayer().GetDeckZone();
                Zone playerBattlefield = GameState.Get().GetFriendlySidePlayer().GetBattlefieldZone();
                Zone opponentBattlefield = GameState.Get().GetOpposingSidePlayer().GetBattlefieldZone();
                Zone playerSecrets = GameState.Get().GetFriendlySidePlayer().GetSecretZone();
                Zone opponentSecrets = GameState.Get().GetOpposingSidePlayer().GetSecretZone();

                // Spawned card
                if (curZone == playerHand)
                {
                    addedToPlayerHand.Add(cardName);
                }
                else if (curZone == opponentHand)
                {
                    addedToOpponentHand.Add(cardName);
                }
                else if (curZone == playerDeck)
                {
                    addedToPlayerDeck.Add(cardName);
                }
                else if (curZone == opponentDeck)
                {
                    addedToOpponentDeck.Add(cardName);
                }
                else if (curZone == playerBattlefield)
                {
                    addedToPlayerBattlefield.Add(cardName);
                }
                else if (curZone == opponentBattlefield)
                {
                    if (!MatchPlay.IsHiddenByTavernFilter(entity.GetCard()))
                    {
                        addedToOpponentBattlefield.Add(cardName);
                    }
                }
                else if (entity.GetCard() == GameState.Get().GetFriendlySidePlayer().GetWeaponCard())
                {
                    ret.Add(Words.Format(WordKey.GAMEPLAY_PLAYER_EQUIPPED_WEAPON, cardName));
                }
                else if (entity.GetCard() == GameState.Get().GetOpposingSidePlayer().GetWeaponCard())
                {
                    ret.Add(Words.Format(WordKey.GAMEPLAY_DIFF_MOVEMENT_OPPONENT_EQUIPPED_WEAPON, cardName));
                }
                else if (curZone == playerSecrets)
                {
                    if (entity.IsSecret())
                    {
                        addedToPlayerSecrets.Add(cardName);
                    }

                    // (Quests have their own lines: GetQuestProgressChanges)
                }
                else if (curZone == opponentSecrets)
                {
                    if (entity.IsSecret())
                    {
                        var className = GameStrings.GetClassName(entity.GetClass());
                        addedToOpponentSecrets.Add(className);
                    }
                }
                else if (IsExtraHeroPower(entity)) // (a new one in the hero's own place: AddNewHeroPower)
                {
                    ret.Add(entity.IsControlledByFriendlySidePlayer()
                        ? Text.Get("ACCESSIBILITY_REWRITE_GAMEPLAY_PLAYER_EXTRA_HERO_POWER", "you got another Hero Power, {0}", cardName)
                        : Text.Get("ACCESSIBILITY_REWRITE_GAMEPLAY_OPPONENT_EXTRA_HERO_POWER", "your opponent got another Hero Power, {0}", cardName));
                }
            }

            if (MercenariesWords.IsPlayingMercenaries())
            {
                // The party at the start of a battle. Who's on the opponent's bench isn't known (Shift+C counts them).
                addedToPlayerHand.AddRange(addedToPlayerDeck);
                InsertOnYourBench(ret, addedToPlayerHand);
                addedToPlayerHand.Clear();
                addedToPlayerDeck.Clear();
                addedToOpponentHand.Clear();
                addedToOpponentDeck.Clear();
            }
            InsertZoneMovements(ret, addedToPlayerHand, GetSingularCardAddedToPlayerHandKey(), GetPluralCardAddedToPlayerHandKey());
            InsertZoneMovements(ret, addedToOpponentHand, WordKey.GAMEPLAY_DIFF_MOVEMENT_CARD_ADDED_TO_OPPONENT_HAND, WordKey.GAMEPLAY_DIFF_MOVEMENT_CARDS_ADDED_TO_OPPONENT_HAND);
            InsertZoneMovements(ret, addedToPlayerDeck, WordKey.GAMEPLAY_DIFF_MOVEMENT_CARD_ADDED_TO_PLAYER_DECK, WordKey.GAMEPLAY_DIFF_MOVEMENT_CARDS_ADDED_TO_PLAYER_DECK);
            InsertZoneMovements(ret, addedToOpponentDeck, WordKey.GAMEPLAY_DIFF_MOVEMENT_CARD_ADDED_TO_OPPONENT_DECK, WordKey.GAMEPLAY_DIFF_MOVEMENT_CARDS_ADDED_TO_OPPONENT_DECK);
            InsertZoneMovements(ret, addedToPlayerBattlefield, WordKey.GAMEPLAY_DIFF_MOVEMENT_CARD_ADDED_TO_PLAYER_BATTLEFIELD, WordKey.GAMEPLAY_DIFF_MOVEMENT_CARDS_ADDED_TO_PLAYER_BATTLEFIELD);
            InsertZoneMovements(ret, addedToOpponentBattlefield, GetSingularCardAddedToOpponentBattlefieldKey(), GetPluralCardAddedToOpponentBattlefieldKey());
            ret.AddRange(TavernPrices.OfNewCards(entities));
            InsertOpponentSecretMovements(ret, addedToOpponentSecrets);

            return ret;
        }

        private static WordKey GetSingularCardAddedToOpponentBattlefieldKey()
        {
            if (BattlegroundsGame.IsShopPhase())
            {
                return WordKey.BATTLEGROUNDS_GAMEPLAY_DIFF_MOVEMENT_CARD_ADDED_TO_TAVERN;
            }
            else
            {
                return WordKey.GAMEPLAY_DIFF_MOVEMENT_CARD_ADDED_TO_OPPONENT_BATTLEFIELD;
            }
        }

        private static WordKey GetPluralCardAddedToOpponentBattlefieldKey()
        {
            if (BattlegroundsGame.IsShopPhase())
            {
                return WordKey.BATTLEGROUNDS_GAMEPLAY_DIFF_MOVEMENT_CARDS_ADDED_TO_TAVERN;
            }
            else
            {
                return WordKey.GAMEPLAY_DIFF_MOVEMENT_CARDS_ADDED_TO_OPPONENT_BATTLEFIELD;
            }
        }

        private static WordKey GetSingularCardAddedToPlayerHandKey()
        {
            if (BattlegroundsGame.IsShopPhase())
            {
                return WordKey.BATTLEGROUNDS_GAMEPLAY_DIFF_MOVEMENT_CARD_ADDED_TO_HAND;
            }
            else
            {
                return WordKey.GAMEPLAY_DIFF_MOVEMENT_CARD_ADDED_TO_PLAYER_HAND;
            }
        }

        private static WordKey GetPluralCardAddedToPlayerHandKey()
        {
            if (BattlegroundsGame.IsShopPhase())
            {
                return WordKey.BATTLEGROUNDS_GAMEPLAY_DIFF_MOVEMENT_CARDS_ADDED_TO_HAND;
            }
            else
            {
                return WordKey.GAMEPLAY_DIFF_MOVEMENT_CARDS_ADDED_TO_PLAYER_HAND;
            }
        }

        private static bool InFriendlyHand(Entity entity) => entity.GetZone() == TAG_ZONE.HAND && entity.IsControlledByFriendlySidePlayer();

        private static List<string> GetZoneMovementSpeeches(List<EntityDiff> entities, List<EntityGroup> groups)
        {
            var ret = new List<string>();
            if (entities.Count == 0) return ret;

            var drawnPlayerCards = new List<string>();
            var drawnOpponentCards = new List<string>();
            var discardedPlayerCards = new List<string>();
            var discardedOpponentCards = new List<string>();
            var takenControlByPlayerCards = new List<string>();
            var takenControlByOpponentCards = new List<string>();
            var castPlayerSecrets = new List<string>();
            var castOpponentSecrets = new List<string>();

            var onYourBench = new List<string>();

            var speeches = new Dictionary<Entity, EntitySpeech>(new EntityComparer());

            var player = GameState.Get().GetFriendlySidePlayer();
            var opponent = GameState.Get().GetOpposingSidePlayer();

            var playerHand = player.GetHandZone();
            var opponentHand = opponent.GetHandZone();
            var playerMinions = player.GetBattlefieldZone();
            var opponentMinions = opponent.GetBattlefieldZone();
            var playerSecrets = player.GetSecretZone();
            var opponentSecrets = opponent.GetSecretZone();
            var playerDeck = player.GetDeckZone();
            var opponentDeck = opponent.GetDeckZone();
            var playerGraveyard = player.GetGraveyardZone();
            var opponentGraveyard = opponent.GetGraveyardZone();

            var zoneNames = new Dictionary<Zone, string>();
            zoneNames.Add(playerHand, Words.Get(WordKey.GAMEPLAY_DIFF_ZONE_PLAYER_HAND));
            zoneNames.Add(opponentHand, Words.Get(WordKey.GAMEPLAY_DIFF_ZONE_OPPONENT_HAND));
            zoneNames.Add(playerMinions, Words.Get(WordKey.GAMEPLAY_DIFF_ZONE_PLAYER_BATTLEFIELD));
            zoneNames.Add(opponentMinions, Words.Get(WordKey.GAMEPLAY_DIFF_ZONE_OPPONENT_BATTLEFIELD));
            zoneNames.Add(playerSecrets, Words.Get(WordKey.GAMEPLAY_DIFF_ZONE_PLAYER_SECRETS));
            zoneNames.Add(opponentSecrets, Words.Get(WordKey.GAMEPLAY_DIFF_ZONE_OPPONENT_SECRETS));
            zoneNames.Add(playerDeck, Words.Get(WordKey.GAMEPLAY_DIFF_ZONE_PLAYER_DECK));
            zoneNames.Add(opponentDeck, Words.Get(WordKey.GAMEPLAY_DIFF_ZONE_OPPONENT_DECK));
            zoneNames.Add(playerGraveyard, Words.Get(WordKey.GAMEPLAY_DIFF_ZONE_PLAYER_GRAVEYARD));
            zoneNames.Add(opponentGraveyard, Words.Get(WordKey.GAMEPLAY_DIFF_ZONE_OPPONENT_GRAVEYARD));

            // In Mercenaries the hand and the deck are both the bench: the hand while you choose from it, the deck
            // during the rest of the round
            bool mercenaries = MercenariesWords.IsPlayingMercenaries();
            if (mercenaries)
            {
                zoneNames[playerHand] = zoneNames[playerDeck] = Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_YOUR_BENCH", "your bench");
                zoneNames[opponentHand] = zoneNames[opponentDeck] = Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_OPPONENTS_BENCH", "your opponent's bench");
            }

            foreach (var entity in entities)
            {
                var before = entity.GetBeforeEntity();
                var after = entity.GetAfterEntity();
                if (before.IsHeroPower() && MatchGame.IsPlayingBattlegrounds()) continue;

                var beforeZoneType = before.GetZone();
                var afterZoneType = after.GetZone();

                var beforeZone = GetZone(before);
                var afterZone = GetZone(after);

                // Entities moving from setaside are handled as new.
                if (beforeZoneType == TAG_ZONE.SETASIDE)
                {
                    continue;
                }

                // (From play to the graveyard is in the changes themselves: HasMoved. From elsewhere, such as a secret
                // that triggered, it isn't.)
                if (afterZoneType == TAG_ZONE.GRAVEYARD)
                {
                    if (beforeZoneType != TAG_ZONE.PLAY && beforeZoneType != TAG_ZONE.SECRET)
                    {
                        var cardName = GetCardNameForZoneMovement(after);

                        if (before.IsControlledByFriendlySidePlayer())
                        {
                            discardedPlayerCards.Add(cardName);
                        }
                        else
                        {
                            discardedOpponentCards.Add(cardName);
                        }
                    }

                    continue;
                }

                // (Cards that Patchwerk destroys in the hand go to set-aside)
                if (beforeZoneType == TAG_ZONE.HAND && afterZoneType == TAG_ZONE.SETASIDE)
                {
                    var name = GetCardNameForZoneMovement(after);
                    if (before.IsControlledByFriendlySidePlayer())
                    {
                        discardedPlayerCards.Add(name);
                    }
                    else
                    {
                        discardedOpponentCards.Add(name);
                    }
                    continue;
                }

                // Your weapons are edge cases since we don't really know if they were equipped before or not: only
                // where they went is said
                if (beforeZoneType == TAG_ZONE.PLAY && before.GetCardType() == TAG_CARDTYPE.WEAPON && before.GetControllerSide() == Player.Side.FRIENDLY)
                {
                    if (afterZone == playerHand)
                    {
                        var speech = new EntitySpeech(
                            Words.Get(WordKey.GAMEPLAY_DIFF_MOVEMENT_ENTITY_RETURNED_TO_PLAYER_HAND),
                            Words.Get(WordKey.GAMEPLAY_DIFF_MOVEMENT_MULTIPLE_ENTITIES_RETURNED_TO_PLAYER_HAND)
                        );
                        speeches.Add(after, speech);
                    }
                    else if (afterZone == opponentMinions)
                    {
                        takenControlByOpponentCards.Add(GetName(before));
                    }
                    else if (afterZone != null && zoneNames.TryGetValue(afterZone, out var weaponsZone))
                    {
                        var speech = new EntitySpeech(
                            Words.Format(WordKey.GAMEPLAY_DIFF_MOVEMENT_ENTITY_MOVED_TO_ZONE, weaponsZone),
                            Words.Format(WordKey.GAMEPLAY_DIFF_MOVEMENT_MULTIPLE_ENTITIES_MOVED_TO_ZONE, weaponsZone)
                        );
                        speeches.Add(after, speech);
                    }
                    else
                    {
                        var speech = new EntitySpeech(
                            Words.Get(WordKey.GAMEPLAY_DIFF_MOVEMENT_ENTITY_MOVED_ZONES_GENERIC),
                            Words.Get(WordKey.GAMEPLAY_DIFF_MOVEMENT_MULTIPLE_ENTITIES_MOVED_ZONES_GENERIC)
                        );
                        speeches.Add(after, speech);
                    }

                    continue;
                }

                // Fallback zones
                if (beforeZone == null || afterZone == null)
                {
                    if (after.GetZone() == TAG_ZONE.SETASIDE && before.IsHeroPower())
                    {
                        continue; // where the old one goes when a hero card brings a new one (AddNewHeroPower)
                    }
                    else if (after.GetZone() == TAG_ZONE.SETASIDE)
                    {
                        if (after.IsHero() && before.GetZone() == TAG_ZONE.PLAY) // Guard against "Your hero died" messages when playing hero card
                        {
                            continue;
                        }
                        var cardName = GetCardNameForZoneMovement(after);

                        if (before.IsControlledByFriendlySidePlayer())
                        {
                            discardedPlayerCards.Add(cardName);
                        }
                        else
                        {
                            discardedOpponentCards.Add(cardName);
                        }
                    }
                    else
                    {
                        var speech = new EntitySpeech(
                            Words.Get(WordKey.GAMEPLAY_DIFF_MOVEMENT_ENTITY_MOVED_ZONES_GENERIC),
                            Words.Get(WordKey.GAMEPLAY_DIFF_MOVEMENT_MULTIPLE_ENTITIES_MOVED_ZONES_GENERIC)
                        );
                        speeches.Add(after, speech);
                    }

                    continue;
                }

                // Normal scenarios
                if (zoneNames.ContainsKey(beforeZone) && zoneNames.ContainsKey(afterZone))
                {
                    if (mercenaries && zoneNames[beforeZone] == zoneNames[afterZone])
                    {
                        // Yours to choose from again: who's there. The rest of it is only how the game keeps the bench.
                        if (afterZone == playerHand)
                        {
                            onYourBench.Add(GetCardNameForZoneMovement(after));
                        }
                    }
                    else if (beforeZone == playerDeck && afterZone == playerHand)
                    {
                        var cardName = GetCardNameForZoneMovement(after);
                        drawnPlayerCards.Add(cardName);
                    }
                    else if (beforeZone == opponentDeck && afterZone == opponentHand)
                    {
                        // Only "card", unless it's revealed (AsShown)
                        drawnOpponentCards.Add(GetCardNameForZoneMovement(after));
                    }
                    else if ((beforeZone == playerMinions || beforeZone == playerSecrets) && afterZone == playerHand && !mercenaries)
                    {
                        var speech = new EntitySpeech(
                            Words.Get(WordKey.GAMEPLAY_DIFF_MOVEMENT_ENTITY_RETURNED_TO_PLAYER_HAND),
                            Words.Get(WordKey.GAMEPLAY_DIFF_MOVEMENT_MULTIPLE_ENTITIES_RETURNED_TO_PLAYER_HAND)
                        );
                        speeches.Add(after, speech);
                    }
                    else if ((beforeZone == opponentMinions || beforeZone == opponentSecrets) && afterZone == opponentHand && !mercenaries)
                    {
                        var speech = new EntitySpeech(
                            Words.Get(WordKey.GAMEPLAY_DIFF_MOVEMENT_ENTITY_RETURNED_TO_OPPONENT_HAND),
                            Words.Get(WordKey.GAMEPLAY_DIFF_MOVEMENT_MULTIPLE_ENTITIES_RETURNED_TO_OPPONENT_HAND)
                        );
                        speeches.Add(after, speech);
                    }
                    else if (beforeZone == playerMinions && afterZone == opponentMinions)
                    {
                        var cardName = GetName(before);
                        takenControlByOpponentCards.Add(cardName);
                    }
                    else if (beforeZone == opponentMinions && afterZone == playerMinions)
                    {
                        var cardName = GetName(before);
                        takenControlByPlayerCards.Add(cardName);
                    }
                    else if (afterZone == opponentSecrets)
                    {
                        if (after.IsSecret())
                        {
                            var className = GameStrings.GetClassName(after.GetClass());
                            castOpponentSecrets.Add(className);
                        }
                    }
                    else if (afterZone == playerSecrets)
                    {
                        if (after.IsSecret())
                        {
                            var cardName = GetName(after);
                            castPlayerSecrets.Add(cardName);
                        }
                    }
                    else
                    {
                        var beforeZoneName = zoneNames[beforeZone];
                        var afterZoneName = zoneNames[afterZone];
                        var speech = new EntitySpeech(
                            Words.Format(WordKey.GAMEPLAY_DIFF_MOVEMENT_ENTITY_MOVED_FROM_ZONE_TO_ZONE, beforeZoneName, afterZoneName),
                            Words.Format(WordKey.GAMEPLAY_DIFF_MOVEMENT_MULTIPLE_ENTITIES_MOVED_FROM_ZONE_TO_ZONE, beforeZoneName, afterZoneName)
                        );
                        speeches.Add(after, speech);
                    }
                }
                else if (zoneNames.ContainsKey(afterZone))
                {
                    var toZoneName = zoneNames[afterZone];
                    var speech = new EntitySpeech(
                        Words.Format(WordKey.GAMEPLAY_DIFF_MOVEMENT_ENTITY_MOVED_TO_ZONE, toZoneName),
                        Words.Format(WordKey.GAMEPLAY_DIFF_MOVEMENT_MULTIPLE_ENTITIES_MOVED_TO_ZONE, toZoneName)
                    );
                    speeches.Add(after, speech);
                }
                else
                {
                    var speech = new EntitySpeech(
                        Words.Get(WordKey.GAMEPLAY_DIFF_MOVEMENT_ENTITY_MOVED_ZONES_GENERIC),
                        Words.Get(WordKey.GAMEPLAY_DIFF_MOVEMENT_MULTIPLE_ENTITIES_MOVED_ZONES_GENERIC)
                    );
                    speeches.Add(after, speech);
                }
            }

            var groupedMovementSpeeches = GroupSpeeches(entities, groups, speeches, false);

            InsertOnYourBench(ret, onYourBench);
            InsertPlayerInducedZoneMovements(ret, drawnPlayerCards, WordKey.GAMEPLAY_PLAYER_DREW_CARDS);
            InsertPlayerInducedZoneMovements(ret, drawnOpponentCards, WordKey.GAMEPLAY_OPPONENT_DREW_CARDS);
            InsertPlayerInducedZoneMovements(ret, discardedPlayerCards, WordKey.GAMEPLAY_PLAYER_DISCARDED_CARDS);
            InsertPlayerInducedZoneMovements(ret, discardedOpponentCards, WordKey.GAMEPLAY_OPPONENT_DISCARDED_CARDS);
            InsertPlayerInducedZoneMovements(ret, takenControlByPlayerCards, WordKey.GAMEPLAY_DIFF_MOVEMENT_CARDS_TAKEN_CONTROL_BY_PLAYER);
            InsertPlayerInducedZoneMovements(ret, takenControlByOpponentCards, WordKey.GAMEPLAY_DIFF_MOVEMENT_CARDS_TAKEN_CONTROL_BY_OPPONENT);
            InsertPlayerInducedZoneMovements(ret, castPlayerSecrets, WordKey.GAMEPLAY_PLAYER_CAST_SECRET);
            InsertOpponentSecretMovements(ret, castOpponentSecrets);

            ret.AddRange(groupedMovementSpeeches);

            return ret;
        }

        private static void InsertOpponentSecretMovements(List<string> ret, List<string> castOpponentSecrets)
        {
            if (castOpponentSecrets.Count == 1)
            {
                InsertZoneMovements(ret, castOpponentSecrets, WordKey.GAMEPLAY_OPPONENT_CAST_SECRET, WordKey.GAMEPLAY_OPPONENT_CAST_N_SECRETS);
            }
            else if (castOpponentSecrets.Count > 1)
            {
                ret.Add(Words.Format(WordKey.GAMEPLAY_OPPONENT_CAST_N_SECRETS, castOpponentSecrets.Count));
            }
        }

        private static Zone GetZone(Entity entity)
        {
            var controller = entity.GetController();

            switch (entity.GetZone())
            {
                case TAG_ZONE.PLAY:
                    return controller.GetBattlefieldZone();
                case TAG_ZONE.DECK:
                    return controller.GetDeckZone();
                case TAG_ZONE.HAND:
                    return controller.GetHandZone();
                case TAG_ZONE.GRAVEYARD:
                    return controller.GetGraveyardZone();
                case TAG_ZONE.SECRET:
                    return controller.GetSecretZone();
                default:
                    return null;
            }
        }

        private static void InsertZoneMovements(List<string> ret, List<string> cards, WordKey singularKey, WordKey pluralKey)
        {
            if (cards.Count == 0)
            {
                return;
            }

            ret.Add(FormatZoneMovementText(cards, singularKey, pluralKey));
        }

        // Mercenaries: who can be chosen from the bench
        private static void InsertOnYourBench(List<string> ret, List<string> mercenaries)
        {
            if (mercenaries.Count > 0)
            {
                ret.Add(Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_ON_YOUR_BENCH", "On your bench: {0}", CountNames(mercenaries)));
            }
        }

        private static void InsertPlayerInducedZoneMovements(List<string> ret, List<string> cards, WordKey key)
        {
            if (cards.Count == 0)
            {
                return;
            }

            ret.Add(Words.Format(key, CountNames(cards)));
        }

        private static string GetCardNameForZoneMovement(Entity entity)
        {
            if (entity.GetCardType() != TAG_CARDTYPE.INVALID)
            {
                return GetEntityName(entity);
            }
            else
            {
                return Words.Get(WordKey.GLOBAL_CARD);
            }
        }

        private static Dictionary<Entity, EntitySpeech> GetTransformedEntitySpeeches(List<EntityDiff> transformedEntities)
        {
            var ret = new Dictionary<Entity, EntitySpeech>(new EntityComparer());

            foreach (var entity in transformedEntities)
            {
                ret[entity.GetAfterEntity()] = entity.GetTransformedSpeech();
            }

            return ret;
        }

        private static Dictionary<Entity, EntitySpeech> GetDeadEntitySpeeches(List<EntityDiff> deadEntities)
        {
            var ret = new Dictionary<Entity, EntitySpeech>(new EntityComparer());

            foreach (var entity in deadEntities)
            {
                ret[entity.GetAfterEntity()] = entity.GetDeathSpeech();
            }

            return ret;
        }

        // A missing entity (no hero in Mercenaries) is left out
        private static List<Entity> ConcatEntities(List<Entity> list, Entity entity)
        {
            var ret = new List<Entity>(list.Count + 1);
            ret.AddRange(list);
            if (entity != null) ret.Add(entity);
            return ret;
        }

        private static List<Entity> ConcatEntities(List<Entity> l1, List<Entity> l2)
        {
            var ret = new List<Entity>(l1.Count + l2.Count);
            ret.AddRange(l1);
            ret.AddRange(l2);
            return ret;
        }

        private static List<Entity> ConcatEntities(Entity e1, Entity e2)
        {
            var ret = new List<Entity>(2);
            if (e1 != null) ret.Add(e1);
            if (e2 != null) ret.Add(e2);
            return ret;
        }

        // Entities whose damage or healing was already said (MercenariesActionNarration), during one DescribeDiff
        private static ICollection<int> s_amountsAlreadySaid;

        internal static string DescribeDiff(PowerTaskList taskList, MatchState before, MatchState after, ICollection<int> amountsAlreadySaid)
        {
            s_amountsAlreadySaid = amountsAlreadySaid;
            try
            {
                return DescribeDiff(taskList, before, after);
            }
            finally
            {
                s_amountsAlreadySaid = null;
            }
        }

        internal static string DescribeDiff(PowerTaskList taskList, MatchState before, MatchState after)
        {
            var lines = new List<string>();

            // Handle starting turn when the game has just been created
            if (before == null && after != null && after.m_gameCreated)
            {
                // (The start of the game has its own lines: TaskListNarration)
                return null;
            }

            if (before == null || after == null || !before.m_gameCreated || !after.m_gameCreated)
            {
                return null;
            }

            // In Duos the active player's board replaces the entire friendly
            // side, including the hand. Only compare snapshots of the same board.
            if ((before.m_duosFight || after.m_duosFight)
                && (before.m_teammateHand != after.m_teammateHand || before.m_playerHero?.GetEntityId() != after.m_playerHero?.GetEntityId()))
                return null;

            lines.AddRange(GetQuestProgressChanges(before, after));

            lines.AddRange(GetHeroChanges(before, after));

            lines.AddRange(GetSpeechLines(taskList, before, after));

            // Turn stuff. At the end so we describe any pending triggers before this (done when NEXT_STEP = MAIN_START)
            if (before.m_step != after.m_step && after.m_step == TAG_STEP.MAIN_START && after.m_currentPlayer == GameState.Get().GetFriendlySidePlayer())
            {
                // (Your mana at the start of a turn is said with the turn: TaskListNarration.OnTurnStart)
            }
            else if (after.m_step > TAG_STEP.MAIN_START && after.m_step < TAG_STEP.MAIN_END)
            {
                lines.AddRange(GetResourceChanges(before, after));
            }

            lines.AddRange(GetSpellpowerChanges(before, after));

            return CombineLines(lines);
        }

        // A player's Spell Damage. The game's TotalSpellpower works out a card's bonus: the player's Spell Damage plus
        // the card's own, so given the player itself in place of a card it counts the player's twice.
        private static int SpellDamage(Player player)
        {
            return player.TotalSpellpower(player) - player.GetTag(GAME_TAG.CURRENT_SPELLPOWER_BASE);
        }

        private static List<string> GetSpellpowerChanges(MatchState before, MatchState after)
        {
            var ret = new List<string>();

            if (before.m_playerSpellpower < after.m_playerSpellpower)
            {
                var amt = after.m_playerSpellpower - before.m_playerSpellpower;
                ret.Add(Words.Format(WordKey.GAMEPLAY_DIFF_PLAYER_GAINED_SPELL_DAMAGE, amt));
            }
            else if (after.m_playerSpellpower < before.m_playerSpellpower)
            {
                var amt = before.m_playerSpellpower - after.m_playerSpellpower;
                ret.Add(Words.Format(WordKey.GAMEPLAY_DIFF_PLAYER_LOST_SPELL_DAMAGE, amt));
            }

            if (before.m_opponentSpellpower < after.m_opponentSpellpower)
            {
                var amt = after.m_opponentSpellpower - before.m_opponentSpellpower;
                ret.Add(Words.Format(WordKey.GAMEPLAY_DIFF_OPPONENT_GAINED_SPELL_DAMAGE, amt));
            }
            else if (after.m_opponentSpellpower < before.m_opponentSpellpower)
            {
                var amt = before.m_opponentSpellpower - after.m_opponentSpellpower;
                ret.Add(Words.Format(WordKey.GAMEPLAY_DIFF_OPPONENT_LOST_SPELL_DAMAGE, amt));
            }

            return ret;
        }

        private static string CombineLines(List<string> lines)
        {
            var sb = new StringBuilder();

            foreach (var line in lines)
            {
                if (sb.Length > 0)
                {
                    sb.Append(". ");
                }

                sb.Append(line);
            }

            return sb.ToString();
        }

        private static List<string> GetQuestProgressChanges(MatchState before, MatchState after)
        {
            var ret = new List<string>();

            // (Only one at once: it's part of a quest's trigger)

            foreach (var entity in after.m_entities)
            {
                if (entity.IsQuest() || entity.IsSideQuest() || entity.IsQuestline())
                {
                    var beforeEntity = before.GetEntity(entity.GetEntityId());

                    if (beforeEntity != null)
                    {
                        var beforeProgress = CardWords.GetQuestProgressLine(beforeEntity);
                        var afterProgress = CardWords.GetQuestProgressLine(entity);

                        if (!beforeProgress.Equals(afterProgress) && (entity.GetZone() == TAG_ZONE.SECRET ||
                            entity.GetZone() == TAG_ZONE.PLAY || entity.IsControlledByFriendlySidePlayer()))
                        {
                            ret.Add(MatchCues.Progress(entity, afterProgress));
                        }
                    }
                }
                // A Puzzle Lab puzzle's progress (Survival's turns, Board Clear's steps), in a quest's words
                else if (entity.IsPuzzle())
                {
                    var beforeEntity = before.GetEntity(entity.GetEntityId());
                    int total = entity.GetTag(GAME_TAG.PUZZLE_PROGRESS_TOTAL);
                    if (beforeEntity != null && total > 0 && beforeEntity.GetTag(GAME_TAG.PUZZLE_PROGRESS) != entity.GetTag(GAME_TAG.PUZZLE_PROGRESS))
                    {
                        ret.Add(Words.Format(WordKey.TOAST_QUEST_PROGRESS_TOAST_PROGRESS, entity.GetTag(GAME_TAG.PUZZLE_PROGRESS), total));
                    }
                }
            }

            return ret;
        }

        private static List<string> GetHeroChanges(MatchState before, MatchState after)
        {
            var ret = new List<string>();

            AddHeroChangeIfNeeded(ret, before.m_playerHero, after.m_playerHero, true);
            AddHeroChangeIfNeeded(ret, before.m_opponentHero, after.m_opponentHero, false);

            return ret;
        }

        private static void AddHeroChangeIfNeeded(List<string> ret, Entity heroBefore, Entity heroAfter, bool isFriendlyHero)
        {
            if (heroBefore == null || heroAfter == null)
            {
                return; // no heroes (Mercenaries)
            }
            if (heroBefore.GetEntityId() != heroAfter.GetEntityId())
            {
                var newHeroName = heroAfter.GetName();
                var translationKey = isFriendlyHero ? WordKey.GAMEPLAY_DIFF_MOVEMENT_PLAYER_HERO_CHANGED : WordKey.GAMEPLAY_DIFF_MOVEMENT_OPPONENT_HERO_CHANGED;

                ret.Add(Words.Format(translationKey, newHeroName));
            }
        }

        private static List<string> GetResourceChanges(MatchState before, MatchState after)
        {
            var ret = new List<string>();

            var playerAvailableResourcesDiff = after.m_playerAvailableResources - before.m_playerAvailableResources;
            var playerResourcesDiff = after.m_playerResources - before.m_playerResources;
            var opponentAvailableResourcesDiff = after.m_opponentAvailableResources - before.m_opponentAvailableResources;
            var opponentResourcesDiff = after.m_opponentResources - before.m_opponentResources;

            if (!MatchGame.IsPlayingBattlegrounds())
            {
                ret.AddRange(GetResourceChanges(true, playerAvailableResourcesDiff, playerResourcesDiff));
                ret.AddRange(GetResourceChanges(false, opponentAvailableResourcesDiff, opponentResourcesDiff));
            }

            if (playerAvailableResourcesDiff != 0)
            {
                MatchPlay.Get().OnPlayerAvailableResourcesChanged(before.m_playerAvailableResources, after.m_playerAvailableResources);
            }

            return ret;
        }

        private static List<string> GetResourceChanges(bool friendlySidePlayer, int availableResourcesDiff, int resourcesDiff)
        {
            var ret = new List<string>();

            // Spending mana only changes the available amount. A drop in the
            // maximum means crystals were lost, even if some mana was refilled.
            if (resourcesDiff < 0)
            {
                int lost = -resourcesDiff;
                ret.Add(friendlySidePlayer
                    ? Text.Get("ACCESSIBILITY_REWRITE_MATCH_CRYSTALS_LOST", "You lost {0} |4(mana crystal,mana crystals)", lost)
                    : Text.Get("ACCESSIBILITY_REWRITE_MATCH_THEIR_CRYSTALS_LOST", "Your opponent lost {0} |4(mana crystal,mana crystals)", lost));
            }
            if (resourcesDiff > 0)
            {
                if (availableResourcesDiff > 0)
                {
                    if (availableResourcesDiff >= resourcesDiff)
                    {
                        if (friendlySidePlayer)
                        {
                            ret.Add(Words.Format(WordKey.GAMEPLAY_DIFF_PLAYER_GAINED_MANA, availableResourcesDiff));
                        }
                        else
                        {
                            ret.Add(Words.Format(WordKey.GAMEPLAY_DIFF_OPPONENT_GAINED_MANA, availableResourcesDiff));
                        }
                    }
                    else
                    {
                        var numEmptyManaCrystals = resourcesDiff - availableResourcesDiff;

                        if (friendlySidePlayer)
                        {
                            ret.Add(Words.Format(WordKey.GAMEPLAY_DIFF_PLAYER_GAINED_MANA_AND_EMPTY_MANA_CRYSTALS, availableResourcesDiff, numEmptyManaCrystals));
                        }
                        else
                        {
                            ret.Add(Words.Format(WordKey.GAMEPLAY_DIFF_OPPONENT_GAINED_MANA_AND_EMPTY_MANA_CRYSTALS, availableResourcesDiff, numEmptyManaCrystals));
                        }
                    }
                }
                else
                {
                    if (friendlySidePlayer)
                    {
                        ret.Add(Words.Format(WordKey.GAMEPLAY_DIFF_PLAYER_GAINED_EMPTY_MANA_CRYSTALS, resourcesDiff));
                    }
                    else
                    {
                        ret.Add(Words.Format(WordKey.GAMEPLAY_DIFF_OPPONENT_GAINED_EMPTY_MANA_CRYSTALS, resourcesDiff));
                    }
                }
            }
            else if (availableResourcesDiff > 0)
            {
                if (friendlySidePlayer)
                {
                    ret.Add(Words.Format(WordKey.GAMEPLAY_DIFF_PLAYER_GAINED_MANA, availableResourcesDiff));
                }
                else
                {
                    ret.Add(Words.Format(WordKey.GAMEPLAY_DIFF_OPPONENT_GAINED_MANA, availableResourcesDiff));
                }
            }

            return ret;
        }

        private static List<string> GetSpeechLines(PowerTaskList taskList, MatchState before, MatchState after)
        {
            return GetDiffSpeech(taskList.GetSourceEntity(), before, after);
        }

        private static List<EntityDiff> GetAffectedEntities(List<EntityDiff> entityDiffs)
        {
            var ret = new List<EntityDiff>();

            foreach (var diff in entityDiffs)
            {
                if (diff.HasChanges())
                {
                    ret.Add(diff);
                }
            }

            return ret;
        }

        private static List<EntityDiff> CreateEntityDiffs(MatchState before, MatchState after)
        {
            var ret = new List<EntityDiff>();

            foreach (var entityBefore in before.m_entities)
            {
                var entityAfter = after.GetEntity(entityBefore.GetEntityId());

                if (entityAfter != null)
                {
                    ret.Add(new EntityDiff(AsShown(entityBefore), AsShown(entityAfter)));
                }
            }

            return ret;
        }

        // A card in your opponent's hand or deck is only a card back to you, unless it's revealed. The game itself often
        // knows more: tradeable and shuffled cards keep their ID, and so do cards that go back to the hand. That's not for
        // you to hear, neither its name nor what changes on it.
        private static Entity AsShown(Entity copy)
        {
            var zone = copy.GetZone();
            if (copy.GetCardType() == TAG_CARDTYPE.INVALID || (zone != TAG_ZONE.HAND && zone != TAG_ZONE.DECK) || copy.IsRevealed())
            {
                return copy;
            }
            var player = copy.GetController();
            return player == null || player.IsRevealed() ? copy : copy.CopyFaceDown();
        }

        private static List<EntityDiff> GetMovedEntities(Entity sourceEntity, List<EntityDiff> entityDiffs, List<Entity> entitiesAfterMovement)
        {
            var ret = new List<EntityDiff>();

            // Must iterate through entitiesAfterMovement or they will be out of order. e.g. drawing 2 cards means
            // drawing the last 2 from your deck into your hand in rev order
            var moved = new Dictionary<Entity, EntityDiff>(new EntityComparer());
            foreach (var diff in entityDiffs)
            {
                // The task list describer already handles movement of the source.
                if (!diff.MovedZone() || (sourceEntity != null && diff.GetEntityId() == sourceEntity.GetEntityId())) continue;
                if (!moved.ContainsKey(diff.GetAfterEntity())) moved.Add(diff.GetAfterEntity(), diff);
            }

            if (moved.Count == 0) return ret;
            foreach (var entity in entitiesAfterMovement)
            {
                if (moved.TryGetValue(entity, out var diff))
                {
                    ret.Add(diff);
                    moved.Remove(entity);
                }
            }

            return ret;
        }

        private static List<Entity> GetNewEntities(MatchState before, MatchState after)
        {
            List<Entity> ret = new List<Entity>();

            foreach (var entityAfter in after.m_entities)
            {
                var entityBefore = before.GetEntity(entityAfter.GetEntityId());
                if (entityBefore == null || entityBefore.GetZone() == TAG_ZONE.SETASIDE && entityBefore.GetZone() != entityAfter.GetZone())
                {
                    ret.Add(AsShown(entityAfter));
                }
            }

            return ret;
        }

        private static List<EntityDiff> GetTransformedEntities(List<EntityDiff> affectedEntities)
        {
            var ret = new List<EntityDiff>();

            foreach (var entityDiff in affectedEntities)
            {
                if (entityDiff.HasTransformed() && IsInRelevantNarrationZone(entityDiff.GetAfterEntity()))
                {
                    ret.Add(entityDiff);
                }
            }

            return ret;
        }

        private static bool IsInRelevantNarrationZone(Entity entity)
        {
            // Some zones would be narrated otherwise
            // e.g. Dredge "transforms" entities in the DECK zone (since the related ID goes from INVALID to a named
            // entity)
            var zone = entity.GetZone();

            return zone != TAG_ZONE.DECK && zone != TAG_ZONE.SETASIDE && zone != TAG_ZONE.GRAVEYARD && zone != TAG_ZONE.REMOVEDFROMGAME;
        }

        private static List<EntityDiff> GetJustDiedEntities(List<EntityDiff> affectedEntities)
        {
            var ret = new List<EntityDiff>();

            foreach (var entityDiff in affectedEntities)
            {
                if (entityDiff.HasDied() && entityDiff.GetDeathSpeech().SingularSpeech.Length > 0) // Length > 0 is because of replacing weapons e.g. equipping 1 wicked knife when 1 already exists
                {
                    ret.Add(entityDiff);
                }
            }

            return ret;
        }

        private static List<Entity> Clone(List<Entity> entities)
        {
            List<Entity> ret = new List<Entity>(entities.Count);

            foreach (var entity in entities)
            {
                ret.Add(entity.CopyForSpeech());
            }

            return ret;
        }

        private static Entity Clone(Entity entity)
        {
            if (entity == null)
            {
                return null;
            }

            return entity.CopyForSpeech();
        }

        private static List<Entity> GetBattlefieldEntities(Player player)
        {
            var zone = player.GetBattlefieldZone();
            var entities = GetEntitiesFromZone(zone);
            // GrabCard temporarily removes a dragged minion from the visible row.
            // Keep it in speech snapshots so putting it back isn't a new summon.
            if (zone == null || !MatchGame.IsPlayingBattlegrounds()) return entities;
            var held = InputManager.Get()?.GetHeldCard();
            if (held == null || held.GetZone() != zone) return entities;
            var entity = held.GetEntity();
            if (entity != null && entity.IsMinion() && entity.GetZone() == TAG_ZONE.PLAY &&
                entity.GetController() == player && !entities.Contains(entity))
                entities.Insert(Math.Max(0, Math.Min(entity.GetZonePosition() - 1, entities.Count)), entity);
            return entities;
        }

        private static List<Entity> GetEntitiesFromZone(Zone zone)
        {
            var ret = new List<Entity>();
            var cards = zone?.GetCards();
            if (cards == null) return ret;

            foreach (var card in cards)
            {
                var entity = card != null ? card.GetEntity() : null;
                if (entity != null) ret.Add(entity);
            }

            return ret;
        }

        #region Weapon stuff

        private static HashSet<Entity> s_heroWeaponBroke = new HashSet<Entity>(new EntityComparer());
        private static HashSet<Entity> s_heroSheathedWeapon = new HashSet<Entity>(new EntityComparer());
        private static HashSet<Entity> s_heroUnsheathedWeapon = new HashSet<Entity>(new EntityComparer());

        internal static void MarkWeaponUnsheathed(Entity hero)
        {
            ModLog.Detail($"WEP MarkWeaponUnsheathed: {hero}");
            s_heroUnsheathedWeapon.Add(hero);
        }

        internal static void MarkWeaponSheathed(Entity hero)
        {
            ModLog.Detail($"WEP MarkWeaponSheathed: {hero}");
            s_heroSheathedWeapon.Add(hero);
        }

        internal static void Reset()
        {
            s_heroWeaponBroke.Clear();
            s_heroSheathedWeapon.Clear();
            s_heroUnsheathedWeapon.Clear();
        }

        #endregion
    }
}
