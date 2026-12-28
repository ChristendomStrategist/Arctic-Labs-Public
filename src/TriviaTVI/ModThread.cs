using System;
using System.Threading;
using TriviaTVI.UE;

namespace TriviaTVI
{
    /// <summary>
    /// The mod's own thread: waits for the engine and the game window, installs
    /// the game-thread dispatcher, then posts a tick roughly every 33 ms. All game
    /// state is read inside those ticks, on the game thread.
    /// </summary>
    internal static class ModThread
    {
        public const int TickMs = 33;

        public static void Run()
        {
            try
            {
                Speech.Init(Entry.ModDir);
                if (!Globals.Find())
                {
                    Speech.Say("Trivia TVI could not recognise this version of the game.");
                    return;
                }

                var deadline = DateTime.Now.AddMinutes(3);
                while (!(Names.Validate() && Objects.Validate()))
                {
                    if (DateTime.Now > deadline)
                    {
                        Log.Error("Engine data never became valid; giving up.");
                        Speech.Say("Trivia TVI could not read the game's data.");
                        return;
                    }
                    Thread.Sleep(1000);
                }

                IntPtr hwnd = IntPtr.Zero;
                while ((hwnd = GameThread.FindGameWindow()) == IntPtr.Zero) Thread.Sleep(250);
                GameThread.Tick = Mod.Tick;
                GameThread.Key = Mod.OnKey;
                GameThread.FocusGained = Mod.OnFocusGained;
                GameThread.Install(hwnd);
                GameThread.Post(Mod.Init);

                while (true)
                {
                    if (!Native.IsWindow(GameThread.Hwnd))
                    {
                        Log.Info("Game window closed");
                        Speech.Shutdown();
                        return;
                    }
                    GameThread.PostTick();
                    Thread.Sleep(TickMs);
                }
            }
            catch (Exception ex)
            {
                Log.Exception("ModThread", ex);
            }
        }
    }
}
