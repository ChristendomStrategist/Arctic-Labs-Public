using System;
using System.Collections.Generic;
using HearthstoneAccess.Core;
using HearthstoneAccess.Platform;

namespace HearthstoneAccess
{
    // A message of Hearthstone Access's catalog (ACCESSIBILITY.txt) or one of the game's own texts, by its key
    // (WordKeys.cs lists them). Players' changed messages and the translations go by the same keys.
    internal sealed partial class WordKey
    {
        internal readonly string Key;

        private WordKey(string key)
        {
            Key = key;
        }

        public override string ToString() => Key;
    }

    // What the mod says, by key: the player's own wording first (Accessibility/macos-phrases.txt), then the game's
    // strings, then Hearthstone Access's catalog. Every text goes through the game's own formatter, for plurals and the
    // other language rules.
    internal static class Words
    {
        // Messages the screens use that Hearthstone Access's catalog doesn't have, so the key itself would be spoken.
        // English text in the catalog's style; a catalog that has them, or the player's phrases, still win.
        private static readonly Dictionary<string, string> s_missingFromCatalog = new Dictionary<string, string>
        {
            { "ACCESSIBILITY_SCREEN_CHOOSE_CHAPTER_TITLE", "Choose a chapter" },
            { "ACCESSIBILITY_MODES_TAVERN", "Tavern" },
            { "ACCESSIBILITY_ACHIEVEMENT_VIEW_COMPLETED", "Completed" },
        };

        // The catalog's text for a key, as it's written there, or null
        private static string Catalog(string key)
        {
            if (key == null)
            {
                return null;
            }
            var text = Text.Raw(key);
            if (text == null)
            {
                s_missingFromCatalog.TryGetValue(key, out text);
            }
            return text;
        }

        // The player's own wording, formatted; null when they haven't changed it, or it can't be formatted (a part
        // number the message doesn't have)
        private static string Changed(string key, Func<string, string> format)
        {
            var text = Phrases.Lookup(key);
            if (text == null)
            {
                return null;
            }
            try
            {
                return format(text);
            }
            catch (Exception)
            {
                return null;
            }
        }

        internal static bool Has(string key) => GameStrings.HasKey(key) || Catalog(key) != null;

        internal static bool HasKey(WordKey key) => Has(key.Key);

        internal static string Get(WordKey key)
        {
            var changed = Changed(key.Key, GameStrings.ParseLanguageRules);
            return changed ?? Get(key.Key);
        }

        private static string Get(string key)
        {
            if (GameStrings.HasKey(key))
            {
                return GameStrings.Get(key);
            }
            var text = Catalog(key);
            if (text == null)
            {
                return key;
            }
            try
            {
                return GameStrings.ParseLanguageRules(text);
            }
            catch (Exception)
            {
                return text;
            }
        }

        internal static string Format(WordKey key, params object[] args)
        {
            var changed = Changed(key.Key, text => GameStrings.FormatLocalizedString(text, args));
            if (changed != null)
            {
                return changed;
            }
            if (GameStrings.HasKey(key.Key))
            {
                return GameStrings.Format(key.Key, args);
            }
            var catalog = Catalog(key.Key);
            return catalog == null ? key.Key : GameStrings.FormatLocalizedString(catalog, args);
        }

        internal static string FormatPlurals(WordKey key, GameStrings.PluralNumber[] plurals, params object[] args)
        {
            var changed = Changed(key.Key, text => GameStrings.FormatLocalizedStringWithPlurals(text, plurals, args));
            if (changed != null)
            {
                return changed;
            }
            if (GameStrings.HasKey(key.Key))
            {
                return GameStrings.FormatPlurals(key.Key, plurals, args);
            }
            var catalog = Catalog(key.Key);
            return catalog == null ? key.Key : GameStrings.FormatLocalizedStringWithPlurals(catalog, plurals, args);
        }

        // A key's spoken name, by its Unity name ("Return" is "Enter"); the name itself when there's no other
        internal static string KeyName(string unityName)
        {
            var key = string.Format(WordKey.INPUT_KEY_OVERRIDE_FORMAT, unityName);
            return Has(key) ? Get(key) : unityName;
        }

        internal static string GetPeriod() => Get(WordKey.FORMATTING_PERIOD);

        internal static string GetSentenceEndingCharacters() => Get(WordKey.FORMATTING_SENTENCE_ENDING_CHARACTERS);

        private static readonly WordKey[] s_ordinals =
        {
            WordKey.FORMATTING_ORDINAL_NUMBER_1, WordKey.FORMATTING_ORDINAL_NUMBER_2, WordKey.FORMATTING_ORDINAL_NUMBER_3,
            WordKey.FORMATTING_ORDINAL_NUMBER_4, WordKey.FORMATTING_ORDINAL_NUMBER_5, WordKey.FORMATTING_ORDINAL_NUMBER_6,
            WordKey.FORMATTING_ORDINAL_NUMBER_7, WordKey.FORMATTING_ORDINAL_NUMBER_8, WordKey.FORMATTING_ORDINAL_NUMBER_9,
            WordKey.FORMATTING_ORDINAL_NUMBER_10,
        };

        // "first" to "tenth"; the number itself past that, or where the language has no such words
        internal static string GetOrdinalNumber(int number)
        {
            if (number >= 1 && number <= s_ordinals.Length && HasKey(s_ordinals[number - 1]))
            {
                return Get(s_ordinals[number - 1]);
            }
            return number.ToString();
        }

        internal static bool IsOrdinalNumber(string text)
        {
            for (int i = 1; i <= s_ordinals.Length; i++)
            {
                if (GetOrdinalNumber(i) == text)
                {
                    return true;
                }
            }
            return false;
        }
    }
}
