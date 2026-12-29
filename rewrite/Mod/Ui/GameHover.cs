using UnityEngine;

namespace HearthstoneAccess
{
    // Outside matches: the game's own "the mouse is over it" and "the mouse left it" for one thing at a time, told to
    // the thing itself instead of moving the mouse there. Hovering is how the game shows a card's keywords, marks it as
    // seen and plays its sound. It lasts while the screen that reads the thing asks for it each frame.
    internal static class GameHover
    {
        private static PegUIElement s_over;
        private static object s_shows;
        private static bool s_told;
        private static int s_askedFrame;

        // Asked each frame while something is being read. listening: whether it takes the mouse right now (a card on a
        // page that's still turning doesn't): it's told once it does. shows: what's there; when that changes, the mouse
        // has left and come back (a card in a pack once it's turned over).
        internal static void Over(PegUIElement element, bool listening = true, object shows = null)
        {
            s_askedFrame = Time.frameCount;
            Pointer.Hide(); // the game's mouse is out of the way, so it doesn't hover something else
            if (!ReferenceEquals(element, s_over) || !Equals(shows, s_shows))
            {
                Leave();
                s_over = element;
                s_shows = shows;
            }
            if (!s_told && listening && GameUi.IsOn(element))
            {
                s_told = true;
                element.TriggerOver();
            }
        }

        // Each frame (MenuHooks.Frame): nothing has asked for it for a few frames, so what read it is gone or covered
        internal static void Frame()
        {
            if (s_over is object && Time.frameCount - s_askedFrame > 3)
            {
                Leave();
            }
        }

        internal static void Leave()
        {
            if (s_told && s_over != null)
            {
                s_over.TriggerOut();
            }
            s_over = null;
            s_shows = null;
            s_told = false;
        }
    }
}
