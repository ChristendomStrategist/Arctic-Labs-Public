using System;
using System.Runtime.ExceptionServices;
using System.Runtime.InteropServices;
using System.Security;

namespace FtlAccessPlus
{
    /// <summary>
    /// Space on Ship Info's Upgrades tab reads the focused system's description.
    /// FtlAccess gets it in ShipInfoAccess::FocusUpgrade: it moves FTL's mouse
    /// over that system's button (CommandGui::MouseMove) and at once copies
    /// FTL's info box (InfoBoxAccess::Capture). But FTL fills that box only in
    /// Upgrades::OnLoop, from the button hovered at the time, and every frame
    /// CommandGui::OnLoop hovers again whatever is under the real mouse
    /// pointer. So FtlAccess read the description of the system under the real
    /// pointer, the same one for every system (oxygen, for one player).
    ///
    /// The add-on runs Upgrades::OnLoop just before FtlAccess copies the
    /// Upgrades info box, so the box describes the button FtlAccess has just
    /// hovered. Nothing else changes: the next frame redoes all of it anyway.
    /// </summary>
    internal static class UpgradeDetails
    {
        // FTLGame.exe 1.6.14, the build FtlAccess 1.2.0 runs on (RVAs).
        private const int UpgradesVtableRva = 0x50D278;   // written into CommandGui+0x3268 by its constructor
        private const int UpgradesOnLoopRva = 0x146EF0;   // Upgrades::OnLoop, vtable slot 6
        private const int OnLoopSlot = 6;

        // Layouts.
        private const int AppGui = 0x08;                  // CApp: CommandGui*
        private const int GuiUpgrades = 0x3268;           // CommandGui: Upgrades (the Upgrades tab)
        private const int UpgradesOpen = 0x04;            // Upgrades: open (OnLoop does nothing when 0)
        private const int UpgradesInfoBox = 0x198;        // Upgrades: InfoBox; FtlAccess reads CommandGui+0x3400

        private static Ftl.InfoBoxCaptureFn _original;
        private static readonly Ftl.InfoBoxCaptureFn Detour = OnCapture;
        private static Ftl.ThisVoidFn _onLoop;
        private static IntPtr _onLoopAt;
        private static bool _warned;

        public static void Install()
        {
            _original = Targets.InfoBoxCapture.Prepare(Detour);
            Targets.InfoBoxCapture.Activate();
        }

        [HandleProcessCorruptedStateExceptions, SecurityCritical]
        private static IntPtr OnCapture(IntPtr result, IntPtr box, int flag)
        {
            try
            {
                if (box != IntPtr.Zero) Refresh(box);
            }
            catch (Exception ex)
            {
                if (!_warned) Log.Error("upgrade description", ex);
                _warned = true;
            }
            return _original(result, box, flag);
        }

        /// <summary>When <paramref name="box"/> is the open Upgrades tab's info box, fills it now.</summary>
        private static void Refresh(IntPtr box)
        {
            // Ship Info's handler keeps the CApp while Ship Info is open, and 0 otherwise.
            IntPtr handler = Ftl.ShipInfoGetInstance();
            IntPtr app = handler == IntPtr.Zero ? IntPtr.Zero : Mem.Ptr(handler);
            if (app == IntPtr.Zero) return;
            IntPtr gui = Mem.Ptr(app + AppGui);
            if (gui == IntPtr.Zero) return;
            IntPtr upgrades = gui + GuiUpgrades;
            if (box != upgrades + UpgradesInfoBox || Mem.U8(upgrades + UpgradesOpen) == 0) return;

            IntPtr exe = Native.GetModuleHandleW(null);
            IntPtr vtable = Mem.Ptr(upgrades);
            IntPtr onLoop = vtable == exe + UpgradesVtableRva ? Mem.Ptr(vtable + OnLoopSlot * 4) : IntPtr.Zero;
            if (onLoop != exe + UpgradesOnLoopRva)
            {
                // Not the FTL build this was worked out on: leave FtlAccess as it was.
                if (!_warned) Log.Warn("upgrade descriptions: FTL's Upgrades screen is not where expected (vtable " + Mem.Hex(vtable) + ", FTL at " + Mem.Hex(exe) + "); left alone");
                _warned = true;
                return;
            }
            if (_onLoop == null || _onLoopAt != onLoop)
            {
                _onLoop = (Ftl.ThisVoidFn)Marshal.GetDelegateForFunctionPointer(onLoop, typeof(Ftl.ThisVoidFn));
                _onLoopAt = onLoop;
            }
            _onLoop(upgrades);
            Dev.Note("upgrade description: info box refreshed for the hovered system");
        }
    }
}
