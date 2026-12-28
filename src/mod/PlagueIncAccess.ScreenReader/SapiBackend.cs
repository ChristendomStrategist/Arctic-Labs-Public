using System;
using System.Reflection;
using System.Runtime.InteropServices;

namespace PlagueIncAccess.ScreenReader;

public sealed class SapiBackend : IScreenReaderBackend
{
	private object _spVoice;

	private Type _spVoiceType;

	private const int SVSFlagsAsync = 1;

	private const int SVSFPurgeBeforeSpeak = 2;

	public string Name => "SAPI";

	public bool IsAvailable { get; private set; }

	public bool Initialize()
	{
		try
		{
			_spVoiceType = Type.GetTypeFromProgID("SAPI.SpVoice", throwOnError: false);
			if (_spVoiceType == null)
			{
				return false;
			}
			_spVoice = Activator.CreateInstance(_spVoiceType);
			IsAvailable = _spVoice != null;
			return IsAvailable;
		}
		catch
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
			int num = 1 | (interrupt ? 2 : 0);
			_spVoiceType.InvokeMember("Speak", BindingFlags.InvokeMethod, null, _spVoice, new object[2] { text, num });
			return true;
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
			_spVoiceType.InvokeMember("Speak", BindingFlags.InvokeMethod, null, _spVoice, new object[2]
			{
				string.Empty,
				3
			});
		}
		catch
		{
		}
	}

	public void Shutdown()
	{
		try
		{
			if (_spVoice != null && Marshal.IsComObject(_spVoice))
			{
				Marshal.ReleaseComObject(_spVoice);
			}
		}
		catch
		{
		}
		_spVoice = null;
		_spVoiceType = null;
		IsAvailable = false;
	}
}
