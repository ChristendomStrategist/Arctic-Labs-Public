using System;
using System.Reflection;
using UnityEngine;

namespace UnfairFlipsAccess.Windowless;

internal static class SettingsSim
{
	private static FieldInfo _fAudioEnabled;

	public static SettingsSnapshot Capture()
	{
		SettingsSnapshot settingsSnapshot = new SettingsSnapshot();
		try
		{
			settingsSnapshot.Audio = FindOne<AudioButton>();
			settingsSnapshot.Quit = FindOne<QuitButton>();
			settingsSnapshot.SoundOn = SoundOn(settingsSnapshot.Audio);
			settingsSnapshot.MetaReady = GameBinding.Meta != null;
		}
		catch (Exception e)
		{
			ModLog.Error("SettingsSim.Capture", e);
		}
		return settingsSnapshot;
	}

	public static bool SoundOn(AudioButton b)
	{
		if (b == null)
		{
			return false;
		}
		try
		{
			if (_fAudioEnabled == null)
			{
				_fAudioEnabled = typeof(AudioButton).GetField("audioEnabled", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
			}
			if (_fAudioEnabled == null)
			{
				return false;
			}
			return (bool)_fAudioEnabled.GetValue(b);
		}
		catch
		{
			return false;
		}
	}

	private static T FindOne<T>() where T : UnityEngine.Object
	{
		try
		{
			return UnityEngine.Object.FindObjectOfType<T>();
		}
		catch
		{
			return null;
		}
	}
}
