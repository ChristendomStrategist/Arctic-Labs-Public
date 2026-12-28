using System;
using System.Runtime.InteropServices;

namespace FtlAccessPlus
{
    /// <summary>
    /// FtlAccess functions the add-on calls, and the object layouts it reads.
    /// Member functions are thiscall; static ones are cdecl. A C++ bool comes
    /// back in AL, so it is declared as byte.
    /// </summary>
    internal static class Ftl
    {
        // ---- delegate shapes -------------------------------------------------
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] public delegate IntPtr GetInstanceFn();
        [UnmanagedFunctionPointer(CallingConvention.ThisCall)] public delegate byte ThisBoolFn(IntPtr self);
        [UnmanagedFunctionPointer(CallingConvention.ThisCall)] public delegate void ThisVoidFn(IntPtr self);
        [UnmanagedFunctionPointer(CallingConvention.ThisCall)] public delegate void ThisPtrFn(IntPtr self, IntPtr arg);
        [UnmanagedFunctionPointer(CallingConvention.ThisCall)] public delegate void ThisIntFn(IntPtr self, int arg);
        [UnmanagedFunctionPointer(CallingConvention.ThisCall)] public delegate byte AnnounceFn(IntPtr self, IntPtr wstr, int interrupt);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] public delegate int StringToIntFn(IntPtr str);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] public delegate IntPtr StringToPtrFn(IntPtr str);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] public delegate IntPtr CaptureFn(IntPtr result, IntPtr app);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] public delegate byte PauseFn(IntPtr app, IntPtr wasPausedByReview);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] public delegate int AppToIntFn(IntPtr app);

        // Hooked signatures.
        [UnmanagedFunctionPointer(CallingConvention.ThisCall)] public delegate byte HandleKeyFn(IntPtr self, IntPtr context, int key);
        [UnmanagedFunctionPointer(CallingConvention.ThisCall)] public delegate byte OutputFn(IntPtr self, IntPtr wstr, int interrupt);
        /// <summary>InfoBoxAccess::Capture: fills *result from a game InfoBox (null gives an empty one) and returns result.</summary>
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] public delegate IntPtr InfoBoxCaptureFn(IntPtr result, IntPtr box, int flag);

        // ---- bound functions ---------------------------------------------------
        public static GetInstanceFn ServiceGetInstance;
        public static ThisBoolFn ServiceIsReady;
        public static AnnounceFn Announce;
        public static StringToIntFn GetHotkey;
        public static StringToPtrFn LocGet;
        public static CaptureFn HudCapture;
        public static ThisVoidFn SnapshotDtor;
        public static PauseFn PauseForReview;
        public static AppToIntFn GetVisibility;
        public static GetInstanceFn HudGetInstance;
        public static ThisVoidFn HudRefresh;
        public static ThisPtrFn HudExit;
        public static ThisVoidFn HudOpenWeaponTargeting;
        public static ThisVoidFn HudCancelWeaponTargeting;
        public static ThisBoolFn ShipBuilderTextInput;
        public static ThisBoolFn ShipInfoTextInput;
        public static GetInstanceFn ShipInfoGetInstance;
        public static GetInstanceFn StarMapGetInstance;
        public static ThisIntFn StarMapMoveImportant;

        public static void Bind()
        {
            ServiceGetInstance = Fn<GetInstanceFn>(Targets.ServiceGetInstance);
            ServiceIsReady = Fn<ThisBoolFn>(Targets.ServiceIsReady);
            Announce = Fn<AnnounceFn>(Targets.Announce);
            GetHotkey = Fn<StringToIntFn>(Targets.GetHotkey);
            LocGet = Fn<StringToPtrFn>(Targets.LocGet);
            HudCapture = Fn<CaptureFn>(Targets.HudCapture);
            SnapshotDtor = Fn<ThisVoidFn>(Targets.SnapshotDtor);
            PauseForReview = Fn<PauseFn>(Targets.PauseForReview);
            GetVisibility = Fn<AppToIntFn>(Targets.GetVisibility);
            HudGetInstance = Fn<GetInstanceFn>(Targets.HudGetInstance);
            HudRefresh = Fn<ThisVoidFn>(Targets.HudRefresh);
            HudExit = Fn<ThisPtrFn>(Targets.HudExit);
            HudOpenWeaponTargeting = Fn<ThisVoidFn>(Targets.HudOpenWeaponTargeting);
            HudCancelWeaponTargeting = Fn<ThisVoidFn>(Targets.HudCancelWeaponTargeting);
            ShipBuilderTextInput = Fn<ThisBoolFn>(Targets.ShipBuilderTextInput);
            ShipInfoTextInput = Fn<ThisBoolFn>(Targets.ShipInfoTextInput);
            ShipInfoGetInstance = Fn<GetInstanceFn>(Targets.ShipInfoGetInstance);
            StarMapGetInstance = Fn<GetInstanceFn>(Targets.StarMapGetInstance);
            StarMapMoveImportant = Fn<ThisIntFn>(Targets.StarMapMoveImportant);
        }

        private static T Fn<T>(int rva) where T : class =>
            (T)(object)Marshal.GetDelegateForFunctionPointer(Mem.At(rva), typeof(T));

        // ---- helpers -------------------------------------------------------------

        public static bool ServiceReady()
        {
            IntPtr s = ServiceGetInstance();
            return s != IntPtr.Zero && ServiceIsReady(s) != 0;
        }

        /// <summary>FTL's configured key for a hotkey name such as "weapon1".</summary>
        public static int Hotkey(NativeString name) => GetHotkey(name.Ptr);

        /// <summary>FtlAccess's text for a localization key, or "".</summary>
        public static string Loc(string key)
        {
            using (var s = new NativeString(key))
                return Mem.ReadWString(LocGet(s.Ptr));
        }
    }

    /// <summary>
    /// FtlAccess::GameplayHudHandler (Ship Review). Field offsets come from
    /// GameplayHudHandler::Enter, HandleKey, Activate and OpenWeaponTargeting.
    /// </summary>
    internal static class Hud
    {
        public const int App = 0x000;              // CApp*
        public const int EnemyPresent = 0x024;     // snapshot (this+4) byte +0x20
        public const int WeaponsBegin = 0x0F0;     // std::vector<GameplayWeaponView>, 0x54 bytes each
        public const int WeaponsEnd = 0x0F4;
        public const int WeaponViewSize = 0x54;
        public const int Focus = 0x27C;            // focused row
        public const int View = 0x294;             // 0 main, 5 weapons, 9-11 weapon targeting, 12-14 special targeting
        public const int Open = 0x298;             // Ship Review open (Enter writes a dword 1 here)
        public const int PausedByReview = 0x29C;   // Ship Review paused the game, restore on close

        public const int ViewWeapons = 5;
        public static bool IsWeaponTargeting(int view) => view >= 9 && view <= 11;

        // GameplayHudSnapshot (GameplayHudAccess::Capture's result), 0x1C8 bytes.
        public const int SnapshotSize = 0x1C8;
        public const int SnapVisibility = 0x00;    // 2 = ordinary gameplay
        public const int SnapEnemy = 0x20;         // an enemy ship other than the player's is present
    }
}
