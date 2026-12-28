using Godot;

namespace DarkestUnderworlds.Access
{
    /// <summary>
    /// The game's Help illustrates two rules with pictures ("$TileExample", "$InsightExample" in
    /// Data/Help.def); these say what each picture shows.
    /// </summary>
    internal static class HelpPictures
    {
        public static string Describe(TextureRect pic)
        {
            if (pic?.Texture == null) return null;
            // Only pictures in the Help screen's topic text.
            if (pic.GetParent()?.Name != "Lines") return null;
            string path = pic.Texture.ResourcePath ?? "";
            if (path.Contains("TileExample"))
                return "Picture: the three bags side by side, marked with one person for the Hero Bag, two people for the Team Bag " +
                       "and a book for the Story Bag, under the note \"Draw a tile\".";
            if (path.Contains("InsightExample"))
                return "Picture: the tile \"Pradi is a Warrior, Fighting is her trade\" with its odds below it as nine pips, " +
                       "six green for a win and three white.";
            return "Picture.";
        }
    }
}
