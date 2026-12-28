namespace AccessDragonPass.Access
{
    /// <summary>Shift+F1: the keys for the screen you are on, most useful first.</summary>
    internal static class Help
    {
        public static string For(ScreenContext ctx, ScreenHandler handler)
        {
            string specific = handler.Help(ctx);
            string general =
                "Up and Down arrows move through everything on the screen. Tab and Shift Tab move between buttons only. " +
                "Enter or Space presses the focused button. Escape goes back. " +
                "Number keys pick a choice by its number, F6 lists the choices. " +
                "F and Shift F change the list filter; Left and Right change the focused slider or filter, Page Up and Page Down by 10, Home and End to its ends. " +
                "F3 asks the next advisor, Shift F3 asks them all, Control F3 describes the advisor you last asked. " +
                "F5 reads the whole screen. Control R repeats the screen name. D reads more detail. H repeats the tutorial hint. " +
                "A letter jumps to the next button starting with it. F12 toggles the debug log.";
            return TextUtil.Join(specific, general);
        }
    }
}
