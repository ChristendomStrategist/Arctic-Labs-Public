using System;
using System.Collections.Concurrent;
using System.Runtime.ExceptionServices;
using System.Security;
using System.Text;
using System.Threading;

namespace TriviaTVI.UE
{
    /// <summary>
    /// Runs the mod on the game thread without patching any game code: the game's
    /// window procedure is subclassed, and the mod thread posts it a private
    /// message every tick. UE4 pumps the message queue once per frame on the game
    /// thread (FWindowsPlatformApplicationMisc::PumpMessages), so the tick lands
    /// between frames, where calling UFunctions is safe.
    ///
    /// The same window procedure sees WM_KEYDOWN before UE4 does, so the mod can
    /// take a key away from the game by not passing it on.
    /// </summary>
    internal static class GameThread
    {
        public const uint WM_TVI_TICK = Native.WM_APP + 0x4753; // 'GS'

        public static IntPtr Hwnd { get; private set; }
        public static uint ThreadId { get; private set; }
        public static bool IsGameThread => Native.GetCurrentThreadId() == ThreadId;

        /// <summary>Called on the game thread for every tick message.</summary>
        public static Action Tick;

        /// <summary>Called on the game thread for key messages; return true to swallow the key.</summary>
        public static Func<KeyEvent, bool> Key;

        /// <summary>Called on the game thread when the game window gets the keyboard focus back.</summary>
        public static Action FocusGained;

        private static Native.WndProc _proc;      // kept alive for the native side
        private static IntPtr _oldProc;
        private static int _tickPending;
        private static readonly ConcurrentQueue<Action> Work = new ConcurrentQueue<Action>();

        public static IntPtr FindGameWindow()
        {
            uint me = Native.GetCurrentProcessId();
            IntPtr found = IntPtr.Zero;
            var sb = new StringBuilder(64);
            Native.EnumWindows((h, l) =>
            {
                Native.GetWindowThreadProcessId(h, out uint pid);
                if (pid != me) return true;
                sb.Clear();
                Native.GetClassNameW(h, sb, sb.Capacity);
                if (sb.ToString() == "UnrealWindow" && Native.IsWindowVisible(h)) { found = h; return false; }
                return true;
            }, IntPtr.Zero);
            return found;
        }

        public static void Install(IntPtr hwnd)
        {
            Hwnd = hwnd;
            ThreadId = Native.GetWindowThreadProcessId(hwnd, out _);
            _proc = WndProc;
            _oldProc = Native.SetWindowLongPtr(hwnd, Native.GWLP_WNDPROC, System.Runtime.InteropServices.Marshal.GetFunctionPointerForDelegate(_proc));
            Log.Info($"Window procedure subclassed (hwnd {Mem.Hex(hwnd)}, game thread {ThreadId})");
        }

        /// <summary>Posts one tick unless the previous one has not been handled yet.</summary>
        public static void PostTick()
        {
            if (Hwnd == IntPtr.Zero) return;
            if (Interlocked.CompareExchange(ref _tickPending, 1, 0) != 0) return;
            if (!Native.PostMessageW(Hwnd, WM_TVI_TICK, IntPtr.Zero, IntPtr.Zero))
                Interlocked.Exchange(ref _tickPending, 0);
        }

        /// <summary>Queue work for the next game-thread tick.</summary>
        public static void Post(Action a) => Work.Enqueue(a);

        /// <summary>Run on the game thread and wait (from another thread) for the result.</summary>
        public static T Run<T>(Func<T> f, int timeoutMs = 5000)
        {
            if (IsGameThread) return f();
            T result = default;
            Exception err = null;
            using (var done = new ManualResetEventSlim())
            {
                Post(() =>
                {
                    try { result = f(); } catch (Exception ex) { err = ex; }
                    done.Set();
                });
                PostTick();
                if (!done.Wait(timeoutMs)) throw new TimeoutException("game thread did not run the request");
            }
            if (err != null) throw new Exception("game thread call failed", err);
            return result;
        }

        [HandleProcessCorruptedStateExceptions, SecurityCritical]
        private static IntPtr WndProc(IntPtr hwnd, uint msg, IntPtr wParam, IntPtr lParam)
        {
            if (msg == WM_TVI_TICK)
            {
                Interlocked.Exchange(ref _tickPending, 0);
                // One failing job must not take the rest of the queue, or the tick, with it.
                while (Work.TryDequeue(out var a))
                {
                    try { a(); }
                    catch (Exception ex) { Log.Exception("game thread job", ex); }
                }
                try { Tick?.Invoke(); }
                catch (Exception ex) { Log.Exception("tick", ex); }
                return IntPtr.Zero;
            }

            if (msg == Native.WM_SETFOCUS)
            {
                // UE releases every held key when the window loses focus; whatever the
                // mod holds (auto-walk's W) has to be pressed again.
                try { FocusGained?.Invoke(); } catch (Exception ex) { Log.Exception("focus", ex); }
            }

            if (msg == Native.WM_KEYDOWN || msg == Native.WM_SYSKEYDOWN || msg == Native.WM_KEYUP || msg == Native.WM_SYSKEYUP)
            {
                bool swallow = false;
                try
                {
                    long lp = (long)lParam;
                    int vk = (int)wParam;
                    // Letters are never extended keys on a real keyboard: the mod marks
                    // the keys it posts itself (auto-walk's W) with the extended bit.
                    bool synthetic = (lp & 0x01000000) != 0 && vk >= 'A' && vk <= 'Z';
                    bool down = msg == Native.WM_KEYDOWN || msg == Native.WM_SYSKEYDOWN;
                    // Bit 30 is the key's previous state: an auto-repeat on a key-down,
                    // but set on every key-up, which is no repeat.
                    var ev = new KeyEvent(vk, down, down && (lp & 0x40000000) != 0, false, synthetic);
                    swallow = Key != null && Key(ev);
                }
                catch (Exception ex)
                {
                    Log.Exception("key", ex);
                }
                if (swallow) return IntPtr.Zero;
            }

            return Native.CallWindowProcW(_oldProc, hwnd, msg, wParam, lParam);
        }

        /// <summary>Inject a key into the mod's own handling (dev command channel).</summary>
        public static bool InjectKey(int vk, bool down)
        {
            var ev = new KeyEvent(vk, down, false, true, false);
            return Key != null && Key(ev);
        }
    }

    internal readonly struct KeyEvent
    {
        public readonly int Vk;
        public readonly bool Down;
        public readonly bool Repeat;
        public readonly bool Injected;
        public readonly bool Synthetic;
        public KeyEvent(int vk, bool down, bool repeat, bool injected, bool synthetic)
        {
            Vk = vk; Down = down; Repeat = repeat; Injected = injected; Synthetic = synthetic;
        }
    }
}
