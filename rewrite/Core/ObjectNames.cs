using System;
using System.Collections.Generic;
using System.Linq;

namespace HearthstoneAccess.Core
{
    // What to call a thing on the game board. The game has no words for these, only the names their makers gave the
    // objects ("STW_InnDoor", "TR_Clam_Small_Closed"), and those say well enough what a thing is once the words that
    // are only for its makers are out: "Inn door", "Small clam, closed".
    public static class ObjectNames
    {
        // Words that never say what a thing is
        private static readonly HashSet<string> s_technical = WordSet(
            "clickable clickables clickalbe clickble click clicks sound clicksound collider colliders coliider collision collisions col mesh meshes geo " +
            "container group grp ctrl control controller joint jnt pivot model skinned fsm anim animation prefab obj object game quad send event effect fx vfx " +
            "board corner corners clickbox trigger static state sequence progression phase shop interactable interactables randomized pickup recenter test variant " +
            "pet offset bounds root clone lettuce"); // (Lettuce is what its makers call Mercenaries)

        // Words that say something only when nothing else does ("Cube" alone is a cube, "Lamp_Cube" a lamp)
        private static readonly HashSet<string> s_weak = WordSet(
            "cube base material color swap wiggle swing splash poke pokes pull hit damage impact fall break shadow to shake core shaft mid weapon weapons foods secret before target regular");

        // Size, side and looks come first: "Clam_Small" is a small clam, "Coral_Green" green coral
        private static readonly Dictionary<string, string> s_sizes = Table(
            "small small|medium medium|large large|big big|s small|m medium|mini small|lil little|tiny tiny|huge huge|giant giant");

        private static readonly Dictionary<string, string> s_sides = Table("left left|right right|sl left|sr right|l left|r right");

        // Where on the thing it is: these stay where they're written ("Tent top", "Front wheel") and say nothing alone
        private static readonly Dictionary<string, string> s_places = Table(
            "top top|bottom bottom|bot bottom|upper upper|lower lower|middle middle|center middle|front front|rear rear|back back|side side|first first|second second");

        private static readonly Dictionary<string, string> s_looks = Table(
            "red red|blue blue|green green|yellow yellow|purple purple|orange orange|black black|white white|pink pink|gold gold|golden golden|grey grey|gray grey|broken broken|" +
            "loose loose|torn torn|flooded flooded|mossy mossy|splintered splintered|enchanted enchanted");

        // And how it is now comes last: "Small clam, closed"
        private static readonly Dictionary<string, string> s_states = Table("closed closed|open open|opened open|shut closed|up up|down down|on on|off off");

        // The makers' own spellings, and words that need another one here
        private static readonly Dictionary<string, string> s_spellings = Table(
            "libaray library|barrell barrel|frostmourn frostmourne|lampost lamp post|tenta tentacle|crysta crystal|pedal petal|zepp zeppelin|braizer brazier|lilly lily|vain vane|rag Ragnaros|" +
            "snowclick snow|snowground snow|doorknocker door knocker|clocktower clock tower|boxof box of|buttom button|n and|w with|volcan volcano|shroom mushroom|tassle tassel|foodtent food tent|" +
            "greyskull grey skull|firepit fire pit|rockpile rock pile|knock knocker|dude figure|deco decoration|register cash register|azeroth Azeroth|hearthstone Hearthstone|kabal Kabal");

        // Names the rule can't make sense of, by all the words of the object's name (so copies share one). Those of the
        // places something is carried to are here too.
        private static readonly Dictionary<string, string> s_known = Table2(
            "snap collider=Gryphon's beak|fire drop=Fire|clocktower clock face mesh=Clock face|globe telescope top root=Telescope|globe telescope gear clickable=Telescope gear|" +
            "collision lower arm=Dino arm|lantern light off on=Lantern|tent closed open=Tent|crate w red cloth=Crate with red cloth|mailbox clickable before coin=Mailbox|" +
            "hidden clickable=Snow|arrow snow clickable=Arrow in the snow|arrow ballista clickable=Arrow by the ballista|tenta clock tower ctrl joint=Clock tower tentacle|" +
            "clam small open key=Small clam, open, with a key|clam small open coins=Small clam, open, with coins|cannon rotate left=Turn the cannon left|cannon rotate right=Turn the cannon right|" +
            "cannon rotate left recenter=Turn the cannon back|cannon rotate right recenter=Turn the cannon back|" +
            "coral orange post secret=Orange coral|broom model=Broom|azerite ore l collider=Large azerite ore|cactus l collider=Large cactus|cactus flower l collider=Large cactus flower|azerite cart l collider=Large azerite cart|" +
            "azerite l collider=Large azerite|rubix cube collider=Rubik's cube|tree no chancefor hat=Tree|flooded water ham clickable=Ham in the water|eye glows=Glowing eyes|skull eye glows=Skull's glowing eyes|" +
            "skull eye sparkle gem=Skull's eye gem|ice sculpt=Ice sculpture|eye pick axe=Pickaxe|chest mouse bite=Biting chest|right left=Right eye|lil mossy=Moss|glow core=Glowing core|" +
            "foot left click sound hollow=Left foot|foot right click sound rock=Right foot|poke door tent=Door tentacle|poke tent left=Left tentacle|poke front tent=Front tentacle|poke tent=Tentacle|" +
            "poke front=Front|poke left=Left side|poke right=Right side|broken collider=Broken piece|character=Written character|" +
            "fountain top coin collider=Fountain|auction house coin collider=Auction house|well coin collider=Well|mailbox coin collider cube=Mailbox|basket collider=Basket|regular loader=Gun|" +
            "enchanted loader=Gun, enchanted|bounds collision cauldron=Cauldron");

        // The boards' own letters, in names that aren't all capitals
        private static readonly HashSet<string> s_codes = WordSet("mop botb");

        // A thing's name from the object that's clicked, the object that answers and the one that's in; null when none
        // of them says what it is
        public static string Of(string clicked, string own, string parent)
        {
            string known;
            if (s_known.TryGetValue(WordsOf(clicked), out known))
            {
                return known;
            }
            var name = new Parts(clicked);
            if (clicked != own)
            {
                // The one that answers often says more: "DoorCollision" of "STW_InnDoor"
                var whole = new Parts(own);
                if (!name.SaysWhat || whole.SaysMoreThan(name))
                {
                    if (s_known.TryGetValue(WordsOf(own), out known))
                    {
                        return known;
                    }
                    name = whole;
                }
            }
            if (!name.SaysWhat && parent != null)
            {
                var above = new Parts(parent);
                if (above.SaysWhat)
                {
                    name = above;
                }
            }
            return name.ToName();
        }

        private static readonly HashSet<string> s_uncounted = WordSet("water dust sand lava wood amber cloth moss grass ice snow fire smoke coral kelp seaweed steam mud slime ooze hay straw ivy magma oil tar treasure blood gold foliage canvas glass meat popcorn ammo ground back");
        private static readonly HashSet<string> s_ownNames = WordSet("Ragnaros Azeroth Hearthstone Kabal Frostmourne");
        private static readonly Dictionary<string, string> s_plurals = Table2("leaf=leaves|shelf=shelves|bookshelf=bookshelves|knife=knives|wolf=wolves|foot=feet|tooth=teeth|mouse=mice|man=men|fish=fish");

        // "candles" for "Candle", "gates, closed" for "Gate, closed"; null for what can't be counted, or is more than one
        // as it is ("Water", "Crystals")
        public static string Plural(string name)
        {
            int comma = name.IndexOf(',');
            string thing = comma < 0 ? name : name.Substring(0, comma), rest = comma < 0 ? "" : name.Substring(comma);
            foreach (string joint in new[] { " of ", " with ", " in ", " on ", " by ", " to " })
            {
                int at = thing.IndexOf(joint, StringComparison.Ordinal);
                if (at > 0)
                {
                    rest = thing.Substring(at) + rest;
                    thing = thing.Substring(0, at);
                }
            }
            int last = thing.LastIndexOf(' ') + 1;
            string before = thing.Substring(0, last), noun = thing.Substring(last).ToLowerInvariant();
            if (before.Length > 0 && !s_ownNames.Contains(before.Substring(0, before.IndexOf(' '))))
            {
                before = char.ToLowerInvariant(before[0]) + before.Substring(1);
            }
            bool Ends(string with) => noun.EndsWith(with, StringComparison.Ordinal);
            string several;
            if (s_plurals.TryGetValue(noun, out several))
            {
                return before + several + rest;
            }
            if (noun.Length == 0 || s_uncounted.Contains(noun) || s_plurals.ContainsValue(noun) || (Ends("s") && !Ends("ss") && !Ends("us")))
            {
                return null;
            }
            several = Ends("s") || Ends("x") || Ends("ch") || Ends("sh") ? noun + "es"
                : Ends("y") && noun.Length > 1 && "aeiou".IndexOf(noun[noun.Length - 2]) < 0 ? noun.Substring(0, noun.Length - 1) + "ies"
                : noun + "s";
            return before + several + rest;
        }

        // All the words of a name, as the table of known names has them
        internal static string WordsOf(string name) => string.Join(" ", Split(name).ToArray());

        // Those that say something of it, in the usual spelling
        internal static List<string> PlainWords(string name)
        {
            string value;
            return Split(name ?? "").SelectMany(word => (s_spellings.TryGetValue(word, out value) ? value : word).ToLowerInvariant().Split(' ')).ToList();
        }

        // A word that only the makers need, or that's about how a thing looks or where it is
        internal static bool IsForMakers(string word) => s_technical.Contains(word) || s_weak.Contains(word) || s_sizes.ContainsKey(word) || s_sides.ContainsKey(word) || s_places.ContainsKey(word);

        private sealed class Parts
        {
            private readonly List<string> m_sizes = new List<string>();
            private readonly List<string> m_sides = new List<string>();
            private readonly List<string> m_looks = new List<string>();
            private readonly List<string> m_thing = new List<string>();
            private readonly List<string> m_weak = new List<string>();
            private string m_state;

            internal Parts(string name)
            {
                // A name that starts with the root is about a real one ("Root_Medium_Ice"), "Lamp_Root" is a lamp
                var words = Split(name).Where((word, index) => !s_technical.Contains(word) || (index == 0 && word == "root")).ToList();
                // "Cap top" and "cap bottom" are the middle of a Mercenaries board's edges
                int cap = words.IndexOf("cap");
                if (cap >= 0 && cap + 1 < words.Count && (words[cap + 1] == "top" || words[cap + 1] == "bottom" || words[cap + 1] == "bot"))
                {
                    words.RemoveRange(cap, 2);
                }
                words.ForEach(Add);
                // "and" and "with" only say something between two words
                while (m_thing.Count > 0 && IsJoiner(m_thing[m_thing.Count - 1]))
                {
                    m_thing.RemoveAt(m_thing.Count - 1);
                }
            }

            private void Add(string word)
            {
                string value;
                if (s_sizes.TryGetValue(word, out value))
                {
                    AppendUnique(m_sizes, value);
                }
                else if (s_sides.TryGetValue(word, out value))
                {
                    // "Upper left" stays together
                    int last = m_thing.Count - 1;
                    if (last >= 0 && s_places.ContainsValue(m_thing[last]))
                    {
                        value = m_thing[last] + " " + value;
                        m_thing.RemoveAt(last);
                    }
                    AppendUnique(m_sides, value);
                }
                else if (s_looks.TryGetValue(word, out value))
                {
                    AppendUnique(m_looks, value);
                }
                else if (s_states.TryGetValue(word, out value))
                {
                    m_state = value;
                }
                else if (s_places.TryGetValue(word, out value))
                {
                    AppendUnique(m_thing, value);
                }
                else if (s_weak.Contains(word))
                {
                    AppendUnique(m_weak, word);
                }
                else
                {
                    AppendUnique(m_thing, s_spellings.TryGetValue(word, out value) ? value : word);
                }
            }

            internal bool SaysWhat => m_thing.Any(word => !s_places.ContainsValue(word));

            internal bool SaysMoreThan(Parts other) => m_thing.Count + m_looks.Count > other.m_thing.Count + other.m_looks.Count
                && other.m_thing.All(m_thing.Contains) && other.m_looks.All(m_looks.Contains) && other.m_state == null && other.m_sizes.Count + other.m_sides.Count == 0;

            internal string ToName()
            {
                var thing = SaysWhat ? m_thing : m_weak.Count > 0 ? m_thing.Concat(m_weak).ToList() : null;
                if (thing == null)
                {
                    return null;
                }
                string name = string.Join(" ", m_sizes.Concat(m_sides).Concat(m_looks).Concat(thing).ToArray());
                name = char.ToUpperInvariant(name[0]) + name.Substring(1);
                return m_state == null ? name : name + ", " + m_state;
            }

            private static bool IsJoiner(string word) => word == "and" || word == "with";

            // A word that comes twice counts where it comes last: "FoodTent_TentTop" is the food tent's
            private static void AppendUnique(List<string> words, string word)
            {
                words.Remove(word);
                words.Add(word);
            }
        }

        // The words of an object's name in small letters, without numbers and without the letters of a board or a corner:
        // those are written in capitals ("LOE2_GlobeRing", "TR_")
        private static IEnumerable<string> Split(string name)
        {
            foreach (string part in name.Split(new[] { '_', ' ', '-', '(', ')', '\\', '/', '.', '$' }, StringSplitOptions.RemoveEmptyEntries))
            {
                if (s_codes.Contains(part.ToLowerInvariant()))
                {
                    continue;
                }
                int at = 0;
                while (at < part.Length)
                {
                    int start = at;
                    if (char.IsUpper(part[at]))
                    {
                        while (at < part.Length && char.IsUpper(part[at]))
                        {
                            at++;
                        }
                        // The last capital of several starts the next word: "TRGround"
                        if (at - start > 1 && at < part.Length && char.IsLower(part[at]))
                        {
                            at--;
                        }
                        else if (at - start == 1)
                        {
                            at = EndOfSmallLetters(part, at);
                        }
                    }
                    else if (char.IsLetter(part[at]))
                    {
                        at = EndOfSmallLetters(part, at + 1);
                    }
                    else
                    {
                        at++;
                        continue;
                    }
                    string word = part.Substring(start, at - start);
                    bool capitals = word.Length > 1 && word.All(char.IsUpper);
                    if (capitals && word != "SL" && word != "SR")
                    {
                        continue;
                    }
                    word = word.ToLowerInvariant();
                    // Single letters tell copies apart ("Bongo A"), but for sides, sizes and what joins two words
                    if (word.Length == 1 && !s_sides.ContainsKey(word) && !s_sizes.ContainsKey(word) && !s_spellings.ContainsKey(word))
                    {
                        continue;
                    }
                    yield return word;
                }
            }
        }

        private static int EndOfSmallLetters(string part, int at)
        {
            while (at < part.Length && (char.IsLower(part[at]) || part[at] == '\''))
            {
                at++;
            }
            return at;
        }

        private static HashSet<string> WordSet(string words) => new HashSet<string>(words.Split(' '));

        private static Dictionary<string, string> Table(string pairs) => pairs.Split('|').Select(pair => pair.Split(new[] { ' ' }, 2)).ToDictionary(pair => pair[0], pair => pair[1]);

        private static Dictionary<string, string> Table2(string pairs) => pairs.Split('|').Select(pair => pair.Split('=')).ToDictionary(pair => pair[0], pair => pair[1]);
    }
}
