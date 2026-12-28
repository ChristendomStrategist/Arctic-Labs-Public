using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace UnfairFlipsAccess;

internal static class Speech
{
	private const string TOLK = "Tolk.dll";

	private const CallingConvention CC = CallingConvention.Cdecl;

	private static bool _loaded;

	private static readonly List<string> _history = new List<string>();

	private const int HistoryMax = 40;

	private static int _histCursor = -1;

	public static string LastSpoken { get; private set; } = "";

	[DllImport("Tolk.dll", CallingConvention = CallingConvention.Cdecl)]
	private static extern void Tolk_Load();

	[DllImport("Tolk.dll", CallingConvention = CallingConvention.Cdecl)]
	private static extern void Tolk_Unload();

	[DllImport("Tolk.dll", CallingConvention = CallingConvention.Cdecl)]
	private static extern IntPtr Tolk_DetectScreenReader();

	[DllImport("Tolk.dll", CallingConvention = CallingConvention.Cdecl)]
	private static extern bool Tolk_HasSpeech();

	[DllImport("Tolk.dll", CallingConvention = CallingConvention.Cdecl)]
	private static extern void Tolk_TrySAPI(bool trySAPI);

	[DllImport("Tolk.dll", CallingConvention = CallingConvention.Cdecl, CharSet = CharSet.Unicode)]
	private static extern bool Tolk_Speak([MarshalAs(UnmanagedType.LPWStr)] string str, bool interrupt);

	public static void Init()
	{
		try
		{
			Tolk_Load();
			Tolk_TrySAPI(trySAPI: true);
			IntPtr intPtr = Tolk_DetectScreenReader();
			string text = ((intPtr == IntPtr.Zero) ? null : Marshal.PtrToStringUni(intPtr));
			bool flag = Tolk_HasSpeech();
			_loaded = true;
			ModLog.Info("Tolk loaded. reader=" + (text ?? "none (SAPI fallback)") + " hasSpeech=" + flag);
		}
		catch (Exception e)
		{
			_loaded = false;
			ModLog.Error("Tolk load failed -- speech will be log-only", e);
		}
	}

	public static void Say(string text, bool interrupt = true, bool buffer = true)
	{
		if (string.IsNullOrEmpty(text))
		{
			return;
		}
		LastSpoken = text;
		if (buffer)
		{
			_history.Insert(0, text);
			if (_history.Count > 40)
			{
				_history.RemoveAt(_history.Count - 1);
			}
			_histCursor = -1;
		}
		if (!_loaded)
		{
			ModLog.Info("[speak-no-tolk] " + text);
			return;
		}
		try
		{
			ModLog.Info("[speak ok=" + Tolk_Speak(text, interrupt) + "] " + text);
		}
		catch (Exception e)
		{
			ModLog.Error("Tolk_Speak threw", e);
		}
	}

	public static void Repeat()
	{
		if (LastSpoken.Length == 0)
		{
			Say("Nothing said yet.", interrupt: true, buffer: false);
		}
		else
		{
			Say(LastSpoken, interrupt: true, buffer: false);
		}
	}

	public static void HistoryWalk(int dir)
	{
		if (_history.Count == 0)
		{
			Say("No history yet.", interrupt: true, buffer: false);
			return;
		}
		if (_histCursor < 0)
		{
			_histCursor = 0;
		}
		else
		{
			_histCursor = Math.Max(0, Math.Min(_history.Count - 1, _histCursor + dir));
		}
		Say(((_histCursor == 0) ? "Newest. " : ((_histCursor == _history.Count - 1) ? "Oldest. " : "")) + _history[_histCursor], interrupt: true, buffer: false);
	}

	public static void Shutdown()
	{
		if (_loaded)
		{
			try
			{
				Tolk_Unload();
			}
			catch
			{
			}
			_loaded = false;
		}
	}
}
