using System;
using System.Text;
using System.Text.RegularExpressions;

namespace HearthstoneAccess.Core
{
    // After "X attacked Y", what happened to both is said shorter: "Both minions died", "Your minion died", "Both
    // characters took 3 damage". Works on the English texts only; in other languages nothing matches and the line stays
    // as it was.
    public static class SpeechOptimizer
    {
        // Whether a word is an order number ("second"), in the player's language
        public static Func<string, bool> IsOrdinal = word => false;

        private static readonly Regex s_attacked = new Regex("(.*) attacked (.*).");
        private static readonly Regex s_died = new Regex("(.*) died.");
        private static readonly Regex s_tookDamage = new Regex("(.*) took .* damage.");

        // The shorter text, or null when the line stays as it is
        public static string Shorten(string text, string previous)
        {
            if (string.IsNullOrEmpty(text) || string.IsNullOrEmpty(previous))
            {
                return null;
            }
            var attack = s_attacked.Match(previous);
            if (!attack.Success)
            {
                return null;
            }
            var attacker = attack.Groups[1].Value;
            var defender = attack.Groups[2].Value;
            return (s_died.IsMatch(text) ? Died(text, WithoutOrder(attacker), WithoutOrder(defender)) : null)
                ?? (s_tookDamage.IsMatch(text) ? TookDamage(text, attacker, defender) : null);
        }

        private static string Died(string text, string attacker, string defender)
        {
            if (Same(text, $"{attacker} and {defender} died.") || Same(text, $"{defender} and {attacker} died.") || Same(text, "All minions died."))
            {
                return $"Both {Both(attacker, defender)} died.";
            }
            if (Same(text, $"{attacker} died."))
            {
                return SomeoneDied(attacker);
            }
            if (Same(text, $"{defender} died."))
            {
                return SomeoneDied(defender);
            }
            return null;
        }

        private static string TookDamage(string text, string attacker, string defender)
        {
            var damage = DamageOf(text, attacker, defender) ?? DamageOf(text, defender, attacker);
            return damage == null ? null : $"Both {Both(attacker, defender)} took {damage} damage.";
        }

        private static string DamageOf(string text, string one, string other)
        {
            var match = Regex.Match(text, Regex.Escape(one) + " and " + Regex.Escape(other) + " took (.*) damage.");
            return match.Success ? match.Groups[1].Value : null;
        }

        private static string Both(string attacker, string defender) => IsHero(attacker) || IsHero(defender) ? "characters" : "minions";

        private static string SomeoneDied(string entity)
        {
            if (IsHero(entity))
            {
                return $"{entity} died.";
            }
            if (Starts(entity, "Your opponent's "))
            {
                return "Your opponent's minion died.";
            }
            return Starts(entity, "Your ") ? "Your minion died." : null;
        }

        private static bool IsHero(string entity) => Same(entity, "Your hero") || Same(entity, "Your opponent's hero");

        // "Your second Wisp" to "Your Wisp"
        private static string WithoutOrder(string name)
        {
            var parts = name.Split(' ');
            if (!Same(parts[0], "your"))
            {
                return name;
            }
            int order = parts.Length >= 2 && Same(parts[1], "opponent's") ? 2 : 1;
            if (parts.Length <= order || !IsOrdinal(parts[order]))
            {
                return name;
            }
            var sb = new StringBuilder();
            for (int i = 0; i < parts.Length; i++)
            {
                if (i != order)
                {
                    sb.Append(i > 0 ? " " : "").Append(parts[i]);
                }
            }
            return sb.ToString();
        }

        private static bool Same(string a, string b) => string.Equals(a, b, StringComparison.InvariantCultureIgnoreCase);

        private static bool Starts(string text, string start) => text.ToLowerInvariant().StartsWith(start.ToLowerInvariant(), StringComparison.Ordinal);
    }
}
