using System;
using System.Runtime.InteropServices;

namespace PlagueIncAccess.ScreenReader;

public sealed class TolkBackend : IScreenReaderBackend
{
	private string _detectedReader;

	private bool _trySapi;

	private const string TOLK = "Tolk.dll";

	private const CallingConvention CC = CallingConvention.Cdecl;

	public string Name => _detectedReader ?? "Tolk";

	public bool IsAvailable { get; private set; }

	public TolkBackend(bool trySapi = true)
	{
		_trySapi = trySapi;
	}

	public bool Initialize()
	{
		try
		{
			Tolk_Load();
			Tolk_TrySAPI(_trySapi);
			IntPtr intPtr = Tolk_DetectScreenReader();
			_detectedReader = ((intPtr == IntPtr.Zero) ? null : Marshal.PtrToStringUni(intPtr));
			IsAvailable = Tolk_HasSpeech();
			return IsAvailable;
		}
		catch (DllNotFoundException)
		{
			IsAvailable = false;
			return false;
		}
		catch (Exception)
		{
			IsAvailable = false;
			return false;
		}
	}

	public bool Speak(string text, bool interrupt)
	{
		if (!IsAvailable || string.IsNullOrEmpty(text))
		{
			return false;
		}
		try
		{
			return Tolk_Output(text, interrupt);
		}
		catch
		{
			return false;
		}
	}

	public void Cancel()
	{
		if (!IsAvailable)
		{
			return;
		}
		try
		{
			Tolk_Silence();
		}
		catch
		{
		}
	}

	public void Shutdown()
	{
		if (IsAvailable)
		{
			try
			{
				Tolk_Unload();
			}
			catch
			{
			}
			IsAvailable = false;
		}
	}

	[DllImport("Tolk.dll", CallingConvention = CallingConvention.Cdecl)]
	private static extern void Tolk_Load();

	[DllImport("Tolk.dll", CallingConvention = CallingConvention.Cdecl)]
	private static extern void Tolk_Unload();

	[DllImport("Tolk.dll", CallingConvention = CallingConvention.Cdecl)]
	private static extern bool Tolk_IsLoaded();

	[DllImport("Tolk.dll", CallingConvention = CallingConvention.Cdecl)]
	private static extern IntPtr Tolk_DetectScreenReader();

	[DllImport("Tolk.dll", CallingConvention = CallingConvention.Cdecl)]
	private static extern bool Tolk_HasSpeech();

	[DllImport("Tolk.dll", CallingConvention = CallingConvention.Cdecl, CharSet = CharSet.Unicode)]
	private static extern bool Tolk_Speak([MarshalAs(UnmanagedType.LPWStr)] string str, bool interrupt);

	[DllImport("Tolk.dll", CallingConvention = CallingConvention.Cdecl, CharSet = CharSet.Unicode)]
	private static extern bool Tolk_Output([MarshalAs(UnmanagedType.LPWStr)] string str, bool interrupt);

	[DllImport("Tolk.dll", CallingConvention = CallingConvention.Cdecl)]
	private static extern bool Tolk_Silence();

	[DllImport("Tolk.dll", CallingConvention = CallingConvention.Cdecl)]
	private static extern void Tolk_TrySAPI(bool trySAPI);
}
