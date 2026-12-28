namespace AccessibleOperatorII
{
    internal static class Help
    {
        public static string For(Screen s)
        {
            string common = "Up and Down arrows move, Enter activates, Left and Right change values, F2 repeats, I reads details.";
            if (s == null) return common;
            var h = s as IHelp;
            return h != null ? h.Help() : common;
        }
    }

    internal interface IHelp
    {
        string Help();
    }
}
