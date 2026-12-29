using System;
using System.Reflection;
using System.Runtime.CompilerServices;

namespace HearthstoneAccess
{
    // Copies of entities as they are now. What a task list changed is worked out from the board before and after it,
    // and cards that go back into a deck or a hand are hidden by the time they're spoken about.
    internal static class SpokenCopy
    {
        // A private member of an entity: a field in some versions of the game, a property in others. Looked up once;
        // the board is copied for every task list.
        private sealed class Member
        {
            private const BindingFlags All = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;

            private readonly FieldInfo m_field;
            private readonly PropertyInfo m_property;
            private readonly string m_name;

            internal Member(Type type, string name)
            {
                m_name = type.Name + "." + name;
                m_field = type.GetField(name, All);
                m_property = m_field == null ? type.GetProperty(name, All) : null;
            }

            private bool Missing => m_field == null && (m_property == null || !m_property.CanWrite);

            internal void Set(Entity entity, object value)
            {
                if (Missing)
                {
                    throw new MissingFieldException(m_name);
                }
                if (m_field != null)
                {
                    m_field.SetValue(entity, value);
                }
                else
                {
                    m_property.SetValue(entity, value, null);
                }
            }

            internal void Copy(Entity from, Entity to)
            {
                if (Missing)
                {
                    throw new MissingFieldException(m_name);
                }
                Set(to, m_field != null ? m_field.GetValue(from) : m_property.GetValue(from, null));
            }
        }

        private static readonly Member s_isCopy = new Member(typeof(Entity), "m_duplicateForHistory");
        private static readonly Member s_definition = new Member(typeof(Entity), "m_staticEntityDef");
        private static readonly Member s_dynamicDefinition = new Member(typeof(Entity), "m_dynamicEntityDef");
        private static readonly Member s_card = new Member(typeof(Entity), "m_card");
        private static readonly Member[] s_copied =
        {
            s_card, new Member(typeof(EntityBase), "m_cardId"), new Member(typeof(Entity), "m_subCardIDs"),
            new Member(typeof(Entity), "m_loadState"), new Member(typeof(Entity), "m_displayedCreatorName"),
            new Member(typeof(Entity), "m_enchantmentCreatorCardIDForPortrait"),
        };

        private static readonly ConditionalWeakTable<Entity, EntityDef> s_beforeHide = new ConditionalWeakTable<Entity, EntityDef>();

        // The hide-entity hook: what the card was, before the game hides it
        internal static void RememberBeforeHide(Entity entity)
        {
            try
            {
                s_beforeHide.Remove(entity);
                var def = entity.GetEntityDef();
                if (def != null)
                {
                    s_beforeHide.Add(entity, def);
                }
            }
            catch (Exception e)
            {
                ModLog.Debug("a card about to be hidden couldn't be remembered: " + e.Message);
            }
        }

        internal static Entity CopyForSpeech(this Entity source)
        {
            var copy = new Entity();
            var def = source.GetEntityDef();
            if (def != null && !def.HasValidDisplayName() && s_beforeHide.TryGetValue(source, out var before))
            {
                def = before;
            }
            s_isCopy.Set(copy, true);
            s_definition.Set(copy, def);
            s_dynamicDefinition.Set(copy, null);
            foreach (var member in s_copied)
            {
                member.Copy(source, copy);
            }
            copy.ReplaceTags(source.GetTags());
            return copy;
        }

        private static readonly GAME_TAG[] s_place =
        {
            GAME_TAG.ENTITY_ID, GAME_TAG.CONTROLLER, GAME_TAG.FAKE_CONTROLLER, GAME_TAG.ZONE, GAME_TAG.FAKE_ZONE, GAME_TAG.ZONE_POSITION,
            GAME_TAG.FAKE_ZONE_POSITION,
        };

        // The same card seen from its back: where it is and whose, and nothing of what it is
        internal static Entity CopyFaceDown(this Entity source)
        {
            var copy = new Entity();
            s_isCopy.Set(copy, true);
            s_card.Copy(source, copy);
            foreach (var tag in s_place)
            {
                copy.SetTag(tag, source.GetTag(tag));
            }
            return copy;
        }
    }
}
