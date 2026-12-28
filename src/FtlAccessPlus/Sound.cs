using System;
using System.Runtime.InteropServices;
using System.Text;

namespace FtlAccessPlus
{
    /// <summary>
    /// Watches FTLGame.exe's calls into BASS that start a sound, through its
    /// import table. FtlAccess hovers the game's own buttons as focus moves, and
    /// FTL may play a hover sound for each; letter navigation can move many
    /// times at once. Test mode only, for now: every call is logged, and calls
    /// made while <see cref="Hold"/> is set (during a letter search) are marked,
    /// to find out whether those searches are audible before suppressing anything.
    /// </summary>
    internal static unsafe class Sound
    {
        public static int Hold;
        public static int Held;

        [UnmanagedFunctionPointer(CallingConvention.StdCall)] private delegate int ChannelPlayFn(uint handle, int restart);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] private delegate int MixerAddFn(uint mixer, uint channel, uint flags);

        private static ChannelPlayFn _play;
        private static MixerAddFn _mixerAdd;
        private static readonly ChannelPlayFn PlayDetour = OnPlay;
        private static readonly MixerAddFn MixerAddDetour = OnMixerAdd;

        public static void Install()
        {
            IntPtr exe = Native.GetModuleHandleW(null);
            IntPtr slot = ImportSlot(exe, "bass.dll", "BASS_ChannelPlay");
            if (slot != IntPtr.Zero)
            {
                _play = (ChannelPlayFn)Marshal.GetDelegateForFunctionPointer(Mem.Ptr(slot), typeof(ChannelPlayFn));
                SetSlot(slot, Marshal.GetFunctionPointerForDelegate(PlayDetour));
            }
            IntPtr slot2 = ImportSlot(exe, "bassmix.dll", "BASS_Mixer_StreamAddChannel");
            if (slot2 != IntPtr.Zero)
            {
                _mixerAdd = (MixerAddFn)Marshal.GetDelegateForFunctionPointer(Mem.Ptr(slot2), typeof(MixerAddFn));
                SetSlot(slot2, Marshal.GetFunctionPointerForDelegate(MixerAddDetour));
            }
            Log.Info("sound watch: BASS_ChannelPlay " + (slot != IntPtr.Zero ? "on" : "not found") +
                     ", BASS_Mixer_StreamAddChannel " + (slot2 != IntPtr.Zero ? "on" : "not found"));
        }

        private static int OnPlay(uint handle, int restart)
        {
            if (Hold > 0) Held++;
            Dev.Speech("sound", (Hold > 0 ? "during search " : "") + "BASS_ChannelPlay " + handle.ToString("X"), false);
            return _play(handle, restart);
        }

        private static int OnMixerAdd(uint mixer, uint channel, uint flags)
        {
            if (Hold > 0) Held++;
            Dev.Speech("sound", (Hold > 0 ? "during search " : "") + "BASS_Mixer_StreamAddChannel " + channel.ToString("X"), false);
            return _mixerAdd(mixer, channel, flags);
        }

        /// <summary>Address of the import-table slot through which <paramref name="module"/> calls dll!name.</summary>
        private static IntPtr ImportSlot(IntPtr module, string dll, string name)
        {
            byte* b = (byte*)module;
            int pe = *(int*)(b + 0x3C);
            int impRva = *(int*)(b + pe + 0x80);       // optional header data directory 1 (PE32)
            if (impRva == 0) return IntPtr.Zero;
            for (int* d = (int*)(b + impRva); d[3] != 0; d += 5)
            {
                if (!string.Equals(Ansi(b + d[3]), dll, StringComparison.OrdinalIgnoreCase)) continue;
                int* names = (int*)(b + (d[0] != 0 ? d[0] : d[4]));
                int* slots = (int*)(b + d[4]);
                for (int i = 0; names[i] != 0; i++)
                {
                    if (names[i] < 0) continue;     // by ordinal
                    if (Ansi(b + names[i] + 2) == name) return (IntPtr)(slots + i);
                }
            }
            return IntPtr.Zero;
        }

        private static string Ansi(byte* p)
        {
            var sb = new StringBuilder();
            while (*p != 0) sb.Append((char)*p++);
            return sb.ToString();
        }

        private static void SetSlot(IntPtr slot, IntPtr value)
        {
            Native.VirtualProtect(slot, (UIntPtr)4, Native.PAGE_EXECUTE_READWRITE, out uint old);
            *(IntPtr*)slot = value;
            Native.VirtualProtect(slot, (UIntPtr)4, old, out _);
        }
    }
}
