using System.Collections.Generic;
using System.IO;

namespace AccessDragonPass.Ui
{
    /// <summary>
    /// Some of the game's segmented controls show the selected segment with a
    /// second texture named like the first plus an underscore ("Segmiddle" and
    /// "Segmiddle_"). Texture names are only stored as hashes, so the pairs are
    /// found by hashing the image files the game ships.
    /// </summary>
    internal static class TextureVariants
    {
        private static readonly HashSet<uint> Selected = new HashSet<uint>();
        private static readonly HashSet<uint> Normal = new HashSet<uint>();
        private static readonly Dictionary<uint, string> Names = new Dictionary<uint, string>();

        /// <summary>The image file a texture was loaded from ("Orlanth-temple"), or null.</summary>
        public static string Name(uint hash) => hash != 0 && Names.TryGetValue(hash, out string n) ? n : null;

        public static void Load(string gameDir)
        {
            string root = Path.Combine(gameDir, "KoDp");
            if (!Directory.Exists(root)) return;
            var names = new HashSet<string>(System.StringComparer.OrdinalIgnoreCase);
            foreach (string f in Directory.GetFiles(root, "*.*", SearchOption.AllDirectories))
            {
                string ext = Path.GetExtension(f).ToLowerInvariant();
                if (ext != ".png" && ext != ".jpg") continue;
                string n = Path.GetFileNameWithoutExtension(f);
                if (ext == ".png") names.Add(n);
                Names[IwUi.Hash(n)] = n;
            }
            foreach (string n in names)
            {
                if (!n.EndsWith("_")) continue;
                string plain = n.Substring(0, n.Length - 1);
                if (!names.Contains(plain)) continue;
                Selected.Add(IwUi.Hash(n));
                Normal.Add(IwUi.Hash(plain));
            }
            Log.Info($"TextureVariants: {Selected.Count} selected/normal texture pairs, {Names.Count} texture names");
        }

        /// <summary>True for the "_" variant, false for its plain twin, null for any other texture.</summary>
        public static bool? IsSelectedVariant(uint hash)
        {
            if (hash == 0) return null;
            if (Selected.Contains(hash)) return true;
            if (Normal.Contains(hash)) return false;
            return null;
        }
    }
}
