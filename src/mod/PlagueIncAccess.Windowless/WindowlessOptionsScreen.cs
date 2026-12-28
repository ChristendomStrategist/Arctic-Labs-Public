using System;
using System.Collections.Generic;
using System.Reflection;
using System.Text;
using PlagueIncAccess.Plugin.Binders;
using UnityEngine;

namespace PlagueIncAccess.Windowless;

public sealed class WindowlessOptionsScreen : WindowlessScreen
{
	private const BindingFlags BF = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

	private const BindingFlags SF = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;

	private static readonly OptionSetting[] s_settings = BuildTable();

	public override string Title => "Options";

	private static OptionSetting[] BuildTable()
	{
		return new OptionSetting[21]
		{
			Volume("Pref_Audio_MasterVolume", "Master volume", "Scales music and sound effects together.", "MasterVolume", "SetVolumeMaster"),
			Volume("Pref_Audio_MusicVolume", "Music volume", "The background score only. Lower this to hear speech over the game.", "MusicVolumeBase", "SetVolumeMusic"),
			Volume("Pref_Audio_SFXVolume", "Sound effects volume", "Interface clicks and world sounds only.", "SFXVolumeBase", "SetVolumeSFX"),
			Flag("Pref_General_AutoPause", "Auto pause", "Pauses the simulation automatically when an event needs your attention.", "mbAutoPause", "AutoPause"),
			Flag("Pref_General_BackPause", "Pause in background", "Pauses the game when its window loses focus. Multiplayer games keep running regardless.", "mbBackPause", "BackgroundPause"),
			Flag("Pref_General_ExtraPopups", "Extra popups", "Shows the optional news and information popups during a game.", "mbExtraPopups", "ExtraPopups"),
			EnumProp("Pref_General_Tooltip", "Gameplay", "Tooltips", "Shows the hover tooltips on interface elements.", "Tooltips", SpeakOnOff),
			EnumProp("Pref_General_Interface", "Gameplay", "Interface", "Full shows every panel; Lite hides the secondary ones for a simpler screen.", "InterfaceType", SpeakLower),
			Flag("Pref_General_PityMode", "Pity mode", "Eases the difficulty after repeated losses. Turning it on also clears the game's record of your recent attempts.", "mbPityMode", "PityMode"),
			VideoField("Pref_General_PlayVideo", "Gameplay", "Intro videos", "Plays the cutscene videos that introduce a game.", "playVideo", SpeakOnOff),
			Sensitivity("Pref_General_Mouse_Sensitivity", "Mouse sensitivity", "How fast the world map scrolls when dragged with the mouse.", "mouseSensivity", "MouseSensivityConverted"),
			Sensitivity("Pref_General_Key_Sensitivity", "Keyboard sensitivity", "How fast the world map scrolls when moved with the keyboard.", "keySensivity", "KeySensivityConverted"),
			VideoField("Pref_Video_WindowMode", "Video", "Window mode", "Fullscreen or windowed, at the current resolution.", "windowMode", SpeakLower, ApplyWindowMode),
			Resolution(),
			VideoField("Pref_Video_FPS", "Video", "Frame rate limit", "The highest frame rate the game will draw.", "targetFps", SpeakFps),
			VideoField("Pref_Video_VSync", "Video", "Vertical sync", "Syncs drawing to your monitor to remove tearing, at some cost in responsiveness.", "vSync", SpeakVSync),
			VideoField("Pref_Video_AA", "Video", "Anti aliasing", "Smooths jagged edges. Higher costs more performance.", "msaaLevel", SpeakAA),
			VideoField("Pref_Video_Anisotropic", "Video", "Anisotropic filtering", "Sharpens textures viewed at a steep angle.", "anisotropicFiltering", SpeakLower),
			EnumProp("Pref_Video_Dynamics", "Video", "Dynamic effects", "Animated map decoration such as moving vehicles and aircraft.", "ShowDynamics", SpeakOnOff),
			EnumProp("Pref_Video_Particles", "Video", "Particle effects", "Smoke, dust and similar particle systems on the map.", "ShowParticles", SpeakOnOff),
			LanguageSetting()
		};
	}

	protected override void BuildRows(List<ModelRow> rows)
	{
		OptionSetting[] array = s_settings;
		foreach (OptionSetting optionSetting in array)
		{
			OptionSetting s = optionSetting;
			string text = SafeRead(s);
			rows.Add(new ModelRow
			{
				Label = ((text == null) ? (s.Name + ", not available") : (s.Name + ", " + text)),
				Group = s.Group,
				Tag = s,
				Detail = () => Describe(s),
				Commit = delegate
				{
					Apply(s, 1, enterPressed: true);
				}
			});
		}
	}

	private static string SafeRead(OptionSetting s)
	{
		if (s == null || s.Read == null)
		{
			return null;
		}
		try
		{
			string text = s.Read();
			return string.IsNullOrEmpty(text) ? null : text;
		}
		catch (Exception e)
		{
			AccessibilityUtils.LogFatalError(e);
			return null;
		}
	}

	private string Describe(OptionSetting s)
	{
		StringBuilder stringBuilder = new StringBuilder();
		stringBuilder.Append(s.Name);
		string text = SafeRead(s);
		stringBuilder.Append((text == null) ? ", cannot be read right now" : (", " + text));
		if (!string.IsNullOrEmpty(s.What))
		{
			stringBuilder.Append(". ");
			stringBuilder.Append(s.What);
		}
		string value = null;
		if (s.ExtraDetail != null)
		{
			try
			{
				value = s.ExtraDetail();
			}
			catch (Exception e)
			{
				AccessibilityUtils.LogFatalError(e);
			}
		}
		if (!string.IsNullOrEmpty(value))
		{
			stringBuilder.Append(' ');
			stringBuilder.Append(value);
		}
		switch (s.Kind)
		{
		case SettingKind.Percent:
			stringBuilder.Append(" Left and Right arrows change it by 5 percent.");
			break;
		case SettingKind.Choice:
			stringBuilder.Append(" Left and Right arrows change it.");
			break;
		case SettingKind.Info:
			stringBuilder.Append(" This one is read only here.");
			break;
		}
		return stringBuilder.ToString();
	}

	public void Adjust(int direction)
	{
		Apply(Focused(), (direction >= 0) ? 1 : (-1), enterPressed: false);
	}

	public void Toggle()
	{
		Apply(Focused(), 1, enterPressed: true);
	}

	public void Persist()
	{
		object obj = Options();
		if (obj == null)
		{
			return;
		}
		try
		{
			MethodInfo method = obj.GetType().GetMethod("SavePrefs", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic, null, Type.EmptyTypes, null);
			if (method != null)
			{
				method.Invoke(obj, null);
			}
		}
		catch (Exception e)
		{
			AccessibilityUtils.LogFatalError(e);
		}
	}

	private OptionSetting Focused()
	{
		ModelRow current = base.Current;
		if (current == null)
		{
			return null;
		}
		return current.Tag as OptionSetting;
	}

	private void Apply(OptionSetting s, int direction, bool enterPressed)
	{
		if (s == null)
		{
			Say("Nothing selected.", interrupt: true);
			return;
		}
		if (s.Kind == SettingKind.Info || s.Write == null)
		{
			string text = SafeRead(s);
			Say((text == null) ? (s.Name + " cannot be read right now. " + s.What) : (s.Name + ", " + text + ". " + s.What), interrupt: true);
			return;
		}
		if (s.Kind == SettingKind.Percent && enterPressed)
		{
			string text2 = SafeRead(s);
			Say((text2 == null) ? (s.Name + " cannot be read right now.") : (s.Name + ", " + text2 + ". Use Left and Right arrows to adjust."), interrupt: true);
			return;
		}
		string text3 = SafeRead(s);
		bool flag;
		try
		{
			flag = s.Write(direction);
		}
		catch (Exception e)
		{
			AccessibilityUtils.LogFatalError(e);
			flag = false;
		}
		if (flag)
		{
			Persist();
		}
		Refresh();
		string text4 = SafeRead(s);
		if (text4 == null)
		{
			Say(s.Name + " could not be read back, so it may not have changed.", interrupt: true);
		}
		else if (!flag)
		{
			Say(s.Name + ", " + text4 + ", could not be changed.", interrupt: true);
		}
		else
		{
			Say((text4 == text3) ? (s.Name + ", " + text4 + ", unchanged.") : (s.Name + ", " + text4), interrupt: true);
		}
	}

	private static bool Alive(object o)
	{
		if (o == null)
		{
			return false;
		}
		UnityEngine.Object @object = (UnityEngine.Object)((o is UnityEngine.Object) ? o : null);
		if (@object != null)
		{
			return @object != null;
		}
		return true;
	}

	private static object Options()
	{
		try
		{
			object obj = TypeCache.Resolve("COptionsManager")?.GetField("instance", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(null);
			return Alive(obj) ? obj : null;
		}
		catch
		{
			return null;
		}
	}

	private static object Sound()
	{
		try
		{
			object obj = TypeCache.Resolve("CSoundManager")?.GetField("instance", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(null);
			return Alive(obj) ? obj : null;
		}
		catch
		{
			return null;
		}
	}

	private static object Video()
	{
		object obj = Options();
		if (obj == null)
		{
			return null;
		}
		return Fld(obj, "videoSettings");
	}

	private static Type LocManager()
	{
		try
		{
			return TypeCache.Resolve("CLocalisationManager");
		}
		catch
		{
			return null;
		}
	}

	private static object Fld(object o, string name)
	{
		try
		{
			return o?.GetType().GetField(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(o);
		}
		catch
		{
			return null;
		}
	}

	private static bool SetFld(object o, string name, object value)
	{
		try
		{
			FieldInfo fieldInfo = o?.GetType().GetField(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
			if (fieldInfo == null)
			{
				return false;
			}
			fieldInfo.SetValue(o, value);
			return true;
		}
		catch
		{
			return false;
		}
	}

	private static object Prp(object o, string name)
	{
		try
		{
			PropertyInfo propertyInfo = o?.GetType().GetProperty(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
			return (propertyInfo != null && propertyInfo.CanRead) ? propertyInfo.GetValue(o, null) : null;
		}
		catch
		{
			return null;
		}
	}

	private static bool SetPrp(object o, string name, object value)
	{
		try
		{
			PropertyInfo propertyInfo = o?.GetType().GetProperty(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
			if (propertyInfo == null || !propertyInfo.CanWrite)
			{
				return false;
			}
			propertyInfo.SetValue(o, value, null);
			return true;
		}
		catch
		{
			return false;
		}
	}

	private static Type SetterType(object o, string name)
	{
		try
		{
			ParameterInfo[] array = ((o?.GetType().GetProperty(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic))?.GetSetMethod(nonPublic: true))?.GetParameters();
			return (array != null && array.Length == 1) ? array[0].ParameterType : null;
		}
		catch
		{
			return null;
		}
	}

	private static bool CallFloat(object o, string method, float value)
	{
		try
		{
			MethodInfo methodInfo = o?.GetType().GetMethod(method, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic, null, new Type[1] { typeof(float) }, null);
			if (methodInfo == null)
			{
				return false;
			}
			methodInfo.Invoke(o, new object[1] { value });
			return true;
		}
		catch
		{
			return false;
		}
	}

	private static float ToF(object o)
	{
		try
		{
			return (o == null) ? 0f : Convert.ToSingle(o);
		}
		catch
		{
			return 0f;
		}
	}

	private static bool ToBool(object o)
	{
		try
		{
			return o != null && Convert.ToBoolean(o);
		}
		catch
		{
			return false;
		}
	}

	private static float Clamp01(float v)
	{
		if (!(v < 0f))
		{
			if (!(v > 1f))
			{
				return v;
			}
			return 1f;
		}
		return 0f;
	}

	private static string Percent(float v)
	{
		return (int)Math.Round((double)Clamp01(v) * 100.0) + " percent";
	}

	private static float StepPercent(float current, int direction)
	{
		int num = (int)Math.Round((double)Clamp01(current) * 100.0);
		int num2 = ((direction >= 0) ? ((num / 5 + 1) * 5) : (((num + 4) / 5 - 1) * 5));
		if (num2 < 0)
		{
			num2 = 0;
		}
		if (num2 > 100)
		{
			num2 = 100;
		}
		return (float)num2 / 100f;
	}

	private static object NextEnum(Type t, object current, int direction)
	{
		try
		{
			if (t == null || !t.IsEnum)
			{
				return null;
			}
			Array values = Enum.GetValues(t);
			if (values.Length == 0)
			{
				return null;
			}
			long num = Convert.ToInt64(current);
			int num2 = 0;
			for (int i = 0; i < values.Length; i++)
			{
				if (Convert.ToInt64(values.GetValue(i)) == num)
				{
					num2 = i;
					break;
				}
			}
			int num3 = num2 + ((direction >= 0) ? 1 : (-1));
			if (num3 < 0)
			{
				num3 = values.Length - 1;
			}
			if (num3 >= values.Length)
			{
				num3 = 0;
			}
			return values.GetValue(num3);
		}
		catch
		{
			return null;
		}
	}

	private static string SpeakOnOff(object v)
	{
		try
		{
			return (Convert.ToInt64(v) == 1) ? "on" : "off";
		}
		catch
		{
			return null;
		}
	}

	private static string SpeakLower(object v)
	{
		string text = v?.ToString();
		if (!string.IsNullOrEmpty(text))
		{
			return text.ToLowerInvariant();
		}
		return null;
	}

	private static string SpeakAA(object v)
	{
		try
		{
			long num = Convert.ToInt64(v);
			return (num <= 0) ? "off" : (num + " times");
		}
		catch
		{
			return null;
		}
	}

	private static string SpeakFps(object v)
	{
		try
		{
			return Convert.ToInt64(v) + " frames per second";
		}
		catch
		{
			return null;
		}
	}

	private static string SpeakVSync(object v)
	{
		try
		{
			long num = Convert.ToInt64(v);
			if ((ulong)num <= 2uL && (ulong)num <= 2uL && (ulong)num <= 2uL)
			{
				if ((ulong)num <= 2uL)
				{
					switch (num)
					{
					case 0L:
						return "off";
					case 1L:
						return "on, every frame";
					case 2L:
						return "on, every second frame";
					}
				}
			}
			return SpeakLower(v);
		}
		catch
		{
			return null;
		}
	}

	private static OptionSetting Volume(string key, string name, string what, string readProp, string writeMethod)
	{
		return new OptionSetting(key, "Audio", name, what, SettingKind.Percent, delegate
		{
			object obj = Sound();
			if (obj == null)
			{
				return (string)null;
			}
			object obj2 = Prp(obj, readProp);
			return (obj2 != null) ? Percent(ToF(obj2)) : null;
		}, delegate(int dir)
		{
			object obj3 = Sound();
			if (obj3 == null)
			{
				return false;
			}
			object obj4 = Prp(obj3, readProp);
			return obj4 != null && CallFloat(obj3, writeMethod, StepPercent(ToF(obj4), dir));
		});
	}

	private static OptionSetting Flag(string key, string name, string what, string field, string prop)
	{
		return new OptionSetting(key, "Gameplay", name, what, SettingKind.Choice, delegate
		{
			object obj = Options();
			if (obj == null)
			{
				return (string)null;
			}
			object obj2 = Fld(obj, field);
			if (obj2 == null)
			{
				return (string)null;
			}
			return (!ToBool(obj2)) ? "off" : "on";
		}, delegate
		{
			object obj3 = Options();
			if (obj3 == null)
			{
				return false;
			}
			object obj4 = Fld(obj3, field);
			if (obj4 == null)
			{
				return false;
			}
			Type type = SetterType(obj3, prop);
			if (type == null || !type.IsEnum)
			{
				return false;
			}
			object value;
			try
			{
				value = Enum.ToObject(type, (!ToBool(obj4)) ? 1 : 0);
			}
			catch
			{
				return false;
			}
			return SetPrp(obj3, prop, value);
		});
	}

	private static OptionSetting EnumProp(string key, string group, string name, string what, string prop, Func<object, string> speak)
	{
		return new OptionSetting(key, group, name, what, SettingKind.Choice, delegate
		{
			object obj = Options();
			if (obj == null)
			{
				return (string)null;
			}
			object obj2 = Prp(obj, prop);
			return (obj2 != null) ? speak(obj2) : null;
		}, delegate(int dir)
		{
			object obj3 = Options();
			if (obj3 == null)
			{
				return false;
			}
			object obj4 = Prp(obj3, prop);
			if (obj4 == null)
			{
				return false;
			}
			object obj5 = NextEnum(obj4.GetType(), obj4, dir);
			return obj5 != null && SetPrp(obj3, prop, obj5);
		});
	}

	private static OptionSetting VideoField(string key, string group, string name, string what, string field, Func<object, string> speak, Action<object> extraApply = null)
	{
		return new OptionSetting(key, group, name, what, SettingKind.Choice, delegate
		{
			object obj = Video();
			if (obj == null)
			{
				return (string)null;
			}
			object obj2 = Fld(obj, field);
			return (obj2 != null) ? speak(obj2) : null;
		}, delegate(int dir)
		{
			object obj3 = Video();
			if (obj3 == null)
			{
				return false;
			}
			object obj4 = Fld(obj3, field);
			if (obj4 == null)
			{
				return false;
			}
			object obj5 = NextEnum(obj4.GetType(), obj4, dir);
			if (obj5 == null || !SetFld(obj3, field, obj5))
			{
				return false;
			}
			if (extraApply != null)
			{
				extraApply(obj5);
			}
			return true;
		});
	}

	private static OptionSetting Sensitivity(string key, string name, string what, string field, string prop)
	{
		return new OptionSetting(key, "Gameplay", name, what, SettingKind.Percent, delegate
		{
			object obj = Options();
			if (obj == null)
			{
				return (string)null;
			}
			object obj2 = Fld(obj, field);
			return (obj2 != null) ? Percent(ToF(obj2)) : null;
		}, delegate(int dir)
		{
			object obj3 = Options();
			if (obj3 == null)
			{
				return false;
			}
			object obj4 = Fld(obj3, field);
			if (obj4 == null)
			{
				return false;
			}
			float num = StepPercent(ToF(obj4), dir);
			return SetPrp(obj3, prop, num) || SetFld(obj3, field, num);
		});
	}

	private static OptionSetting Resolution()
	{
		return new OptionSetting("Pref_Video_ResolutionW", "Video", "Screen resolution", "Change this on the game's own Video options tab, which gives you ten seconds to confirm and reverts by itself if the new mode does not work.", SettingKind.Info, delegate
		{
			object obj = Video();
			if (obj == null)
			{
				return (string)null;
			}
			object obj2 = Fld(obj, "windowWidth");
			object obj3 = Fld(obj, "windowHeight");
			if (obj2 != null && obj3 != null)
			{
				try
				{
					return Convert.ToInt32(obj2) + " by " + Convert.ToInt32(obj3);
				}
				catch
				{
					return (string)null;
				}
			}
			return (string)null;
		}, null);
	}

	private static void ApplyWindowMode(object mode)
	{
		try
		{
			object obj = Video();
			if (obj == null)
			{
				return;
			}
			object obj2 = Fld(obj, "windowWidth");
			object obj3 = Fld(obj, "windowHeight");
			if (obj2 != null && obj3 != null)
			{
				int num = Convert.ToInt32(obj2);
				int num2 = Convert.ToInt32(obj3);
				if (num >= 800 && num2 >= 600)
				{
					Screen.SetResolution(num, num2, Convert.ToInt64(mode) == 0);
				}
			}
		}
		catch (Exception e)
		{
			AccessibilityUtils.LogFatalError(e);
		}
	}

	private static OptionSetting LanguageSetting()
	{
		return new OptionSetting("Pref_Accessability_Language", "Language", "Language", "Sets the language of all in-game text.", SettingKind.Choice, () => ActiveLanguage(), delegate(int dir)
		{
			string value = ActiveLanguage();
			string[] array = Languages();
			if (string.IsNullOrEmpty(value) || array == null || array.Length == 0)
			{
				return false;
			}
			int num = Array.IndexOf(array, value);
			if (num < 0)
			{
				num = 0;
			}
			int num2 = num + ((dir >= 0) ? 1 : (-1));
			if (num2 < 0)
			{
				num2 = array.Length - 1;
			}
			if (num2 >= array.Length)
			{
				num2 = 0;
			}
			return SetActiveLanguage(array[num2]) && string.Equals(ActiveLanguage(), array[num2], StringComparison.Ordinal);
		}, delegate
		{
			StringBuilder stringBuilder = new StringBuilder();
			string text = ActiveLanguage();
			string text2 = (string.IsNullOrEmpty(text) ? null : LocalisedLanguageName(text));
			if (!string.IsNullOrEmpty(text2) && !string.Equals(text2, text, StringComparison.Ordinal))
			{
				stringBuilder.Append("Written in that language as ");
				stringBuilder.Append(text2);
				stringBuilder.Append('.');
			}
			string[] array2 = Languages();
			if (array2 != null && array2.Length != 0)
			{
				if (stringBuilder.Length > 0)
				{
					stringBuilder.Append(' ');
				}
				stringBuilder.Append(array2.Length);
				stringBuilder.Append(" languages available.");
			}
			return stringBuilder.ToString();
		});
	}

	private static string ActiveLanguage()
	{
		try
		{
			PropertyInfo propertyInfo = LocManager()?.GetProperty("ActiveLanguage", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
			return (propertyInfo != null && propertyInfo.CanRead) ? (propertyInfo.GetValue(null, null) as string) : null;
		}
		catch
		{
			return null;
		}
	}

	private static bool SetActiveLanguage(string value)
	{
		try
		{
			PropertyInfo propertyInfo = LocManager()?.GetProperty("ActiveLanguage", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
			if (propertyInfo == null || !propertyInfo.CanWrite)
			{
				return false;
			}
			propertyInfo.SetValue(null, value, null);
			return true;
		}
		catch
		{
			return false;
		}
	}

	private static string[] Languages()
	{
		try
		{
			return (LocManager()?.GetMethod("GetLanguages", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic, null, Type.EmptyTypes, null))?.Invoke(null, null) as string[];
		}
		catch
		{
			return null;
		}
	}

	private static string LocalisedLanguageName(string key)
	{
		try
		{
			return (LocManager()?.GetMethod("GetLanguageNameLocalised", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic, null, new Type[1] { typeof(string) }, null))?.Invoke(null, new object[1] { key }) as string;
		}
		catch
		{
			return null;
		}
	}
}
