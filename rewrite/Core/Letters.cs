using System;
using System.Text;

namespace HearthstoneAccess.Core
{
    // A letter in a long list of names (menus and lists): it goes to the next name that starts with it, and round to the
    // top. An accent doesn't matter: E finds Émile.
    internal static class Letters
    {
        // The place of the name that a letter pressed this frame goes to, or -1: no letter, or no name starts with it
        internal static int Find(int count, int current, Func<int, string> nameAt)
        {
            foreach (var key in KeyContext.Down)
            {
                if (!key.NoModifiers || key.Code == null || key.Code.Length != 1 || !char.IsLetter(key.Code[0]))
                {
                    continue;
                }
                for (int i = 1; i <= count; i++)
                {
                    int index = (current + i) % count;
                    if (StartsWith(nameAt(index), key.Code))
                    {
                        return index;
                    }
                }
            }
            return -1;
        }

        private static bool StartsWith(string name, string letter)
        {
            if (string.IsNullOrEmpty(name))
            {
                return false;
            }
            try
            {
                // The accent becomes a sign of its own, after the letter
                name = name.Normalize(NormalizationForm.FormD);
            }
            catch (ArgumentException)
            {
                // Half a sign in it: as it is
            }
            return name.StartsWith(letter, StringComparison.OrdinalIgnoreCase);
        }
    }
}
