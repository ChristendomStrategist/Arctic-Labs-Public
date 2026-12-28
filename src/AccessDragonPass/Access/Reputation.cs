using AccessDragonPass.Game;
using AccessDragonPass.Ui;

namespace AccessDragonPass.Access
{
    /// <summary>
    /// The clan's kingship reputation. The game shows it only at Sacred Time,
    /// as a dot on an arc whose angle is 90 - 4.4 x reputation degrees, clamped
    /// to 24..156 (TulaController, RVA 0x1CF8A2), so the scale runs from -15 to
    /// +15. The value is a short at +0xA8 of our clan record; once the clan has
    /// made a tribe (short at +0x4FA) the scale is shifted by 23 and its ends
    /// are renamed from Stickpicker / King to Bad King Urgrain / Heort.
    /// </summary>
    internal static class Reputation
    {
        private const uint Clan_Reputation = 0xA8;
        private const uint Clan_InTribe = 0x4FA;

        /// <summary>The value on the -15..15 scale and whether the tribe scale applies; null if unreadable.</summary>
        public static (int Value, bool Tribe)? Read()
        {
            (int, bool)? result = null;
            Mem.Guard("reputation", () =>
            {
                uint clan = Mem.U32(GameImage.Rva(IwUi.G_People));
                if (clan == 0) return;
                int rep = Mem.I16(clan + Clan_Reputation);
                bool tribe = Mem.I16(clan + Clan_InTribe) != 0;
                if (tribe) rep -= 23;
                result = (System.Math.Max(-15, System.Math.Min(15, rep)), tribe);
            });
            return result;
        }

        /// <summary>"Reputation: leaning toward King (3 on a scale of minus 15 to 15)". Ends default to the game's names.</summary>
        public static string Describe(string title = null, string min = null, string max = null)
        {
            var r = Read();
            if (r == null) return null;
            min = string.IsNullOrEmpty(min) ? Loc.Get(r.Value.Tribe ? "rep_tribe_min" : "rep_clan_min") : min;
            max = string.IsNullOrEmpty(max) ? Loc.Get(r.Value.Tribe ? "rep_tribe_max" : "rep_clan_max") : max;
            return Loc.Get("sacred_reputation", string.IsNullOrEmpty(title) ? Loc.Get("rep_title") : title,
                           Loc.Get(Word(r.Value.Value), min, max), r.Value.Value);
        }

        private static string Word(int v) =>
            v <= -15 ? "rep_at_min" : v <= -8 ? "rep_near_min" : v <= -3 ? "rep_toward_min" :
            v < 3 ? "rep_middle" : v < 8 ? "rep_toward_max" : v < 15 ? "rep_near_max" : "rep_at_max";
    }
}
