using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Reflection;
using PlagueIncAccess;
using PlagueIncAccess.Input;
using PlagueIncAccess.Menu;
using PlagueIncAccess.Plugin;
using PlagueIncAccess.Plugin.Binders;
using PlagueIncAccess.Speech;
using UnityEngine;

namespace Accessibility;

public sealed class AccessibilityHost : MonoBehaviour
{
	private static readonly Queue<Action> s_nextFrameActions;

	private int _uePollTick;

	private int _rebindPollTick;

	private int _mpLobbyPollTick;

	private static bool s_selfTestDone;

	private static bool s_shiftLatched;

	private static bool s_ctrlLatched;

	private static bool s_altLatched;

	private const float LatchGraceSeconds = 0.4f;

	private static float s_shiftSeenAt;

	private static float s_ctrlSeenAt;

	private static float s_altSeenAt;

	private bool _ctrlTapSolo;

	private static readonly KeyCode[] WatchedKeys;

	private static FieldInfo s_uiInputSelectionField;

	private static int s_uiInputRetryIn;

	private void OnApplicationFocus(bool focused)
	{
		if (!focused)
		{
			ClearModifierLatches();
		}
	}

	private static void UpdateModifierLatch(KeyCode left, KeyCode right, ref bool latched, ref float seenAt)
	{
		try
		{
			if (Input.GetKey(left) || Input.GetKey(right))
			{
				latched = true;
				seenAt = Time.unscaledTime;
			}
			else if (Input.GetKeyUp(left) || Input.GetKeyUp(right))
			{
				latched = false;
			}
			else if (latched && Time.unscaledTime - seenAt > 0.4f)
			{
				latched = false;
			}
		}
		catch
		{
			latched = false;
		}
	}

	internal static void ClearModifierLatches()
	{
		s_shiftLatched = false;
		s_ctrlLatched = false;
		s_altLatched = false;
	}

	public static void RunNextFrame(Action a)
	{
		if (a != null)
		{
			s_nextFrameActions.Enqueue(a);
		}
	}

	private static bool IsUIInputSelected()
	{
		try
		{
			if (s_uiInputSelectionField == null)
			{
				if (--s_uiInputRetryIn > 0)
				{
					return false;
				}
				s_uiInputRetryIn = 600;
				Type type = null;
				Assembly[] assemblies = AppDomain.CurrentDomain.GetAssemblies();
				foreach (Assembly assembly in assemblies)
				{
					try
					{
						type = assembly.GetType("UIInput");
					}
					catch
					{
						continue;
					}
					if (type != null)
					{
						break;
					}
				}
				if (type == null)
				{
					return false;
				}
				s_uiInputSelectionField = type.GetField("selection", BindingFlags.Static | BindingFlags.Public);
				if (s_uiInputSelectionField == null)
				{
					return false;
				}
			}
			return s_uiInputSelectionField.GetValue(null) != null;
		}
		catch
		{
			return false;
		}
	}

	private static bool IsTextEntryPassthrough(KeyCode k)
	{
		if (k >= KeyCode.F1)
		{
			return k <= KeyCode.F12;
		}
		return false;
	}

	// In the Scenario Creator a few fields only take what was typed on Enter. The box that names
	// a new item is left alone: there Enter would also create it.
	private static bool SCSubmits
	{
		get
		{
			Type naming = TypeCache.Resolve("GameItemCreateNewOverlay");
			return naming != null && UnityEngine.Object.FindObjectOfType(naming) == null;
		}
	}

	private static string EntryName(AccessibilityCore core)
	{
		int at = core.ActiveScreen?.FocusedIndex ?? (-1);
		AccessibleItem item = (at < 0) ? null : core.ActiveScreen.GetItemAt(at);
		if (AccessibilityMgr.CurrentBinder is NameScreenBinder || item == null || item.Role != ItemRole.TextInput || string.IsNullOrEmpty(item.Label))
		{
			return "Name";
		}
		return item.Label;
	}

	private static void CloseTextEntry(string verb)
	{
		if (AccessibilityMgr.CurrentBinder is CustomScenariosBinder scenarios)
		{
			scenarios.CloseSearch(verb == "Saved");
			return;
		}
		try
		{
			Type type = null;
			Assembly[] assemblies = AppDomain.CurrentDomain.GetAssemblies();
			foreach (Assembly assembly in assemblies)
			{
				try
				{
					type = assembly.GetType("UIInput");
				}
				catch
				{
					continue;
				}
				if (type != null)
				{
					break;
				}
			}
			if (type == null)
			{
				return;
			}
			FieldInfo field = type.GetField("selection", BindingFlags.Static | BindingFlags.Public);
			object obj2 = field?.GetValue(null);
			string text = null;
			if (obj2 != null)
			{
				text = type.GetProperty("value", BindingFlags.Instance | BindingFlags.Public)?.GetValue(obj2, null) as string;
				if (verb == "Saved" && SCSubmits)
				{
					GameRef.TryCall(obj2, "Submit");
				}
			}
			field?.SetValue(null, null);
			Type type2 = null;
			assemblies = AppDomain.CurrentDomain.GetAssemblies();
			foreach (Assembly assembly2 in assemblies)
			{
				try
				{
					type2 = assembly2.GetType("UICamera");
				}
				catch
				{
					continue;
				}
				if (type2 != null)
				{
					break;
				}
			}
			(type2?.GetProperty("selectedObject", BindingFlags.Static | BindingFlags.Public))?.SetValue(null, null, null);
			AccessibilityCore core = AccessibilityMgr.Core;
			if (core != null)
			{
				string text2 = verb + ". " + EntryName(core) + " is " + (string.IsNullOrEmpty(text) ? "empty" : text) + ".";
				core.Output(text2, SpeechPriority.UI, null, interrupt: true);
			}
		}
		catch (Exception e)
		{
			AccessibilityUtils.LogFatalError(e);
		}
	}

	private void Update()
	{
		while (s_nextFrameActions.Count > 0)
		{
			try
			{
				s_nextFrameActions.Dequeue()?.Invoke();
			}
			catch (Exception e)
			{
				AccessibilityUtils.LogFatalError(e);
			}
		}
		AccessibilityMgr.DrainDelayedActions();
		_uePollTick++;
		if (_uePollTick >= 30)
		{
			_uePollTick = 0;
			AccessibilityMgr.PollUnityExplorerVisibility();
		}
		_rebindPollTick++;
		if (_rebindPollTick >= 30)
		{
			_rebindPollTick = 0;
			AccessibilityMgr.PollRebindIfStale();
		}
		if (!s_selfTestDone && Time.realtimeSinceStartup > 25f)
		{
			s_selfTestDone = true;
			AccessibilityMgr.RunBinderSelfTest(speakSummary: false);
		}
		_mpLobbyPollTick++;
		if (_mpLobbyPollTick >= 30)
		{
			_mpLobbyPollTick = 0;
			if (AccessibilityMgr.CurrentBinder is MultiplayerLobbyBinder multiplayerLobbyBinder)
			{
				try
				{
					multiplayerLobbyBinder.LobbyTick();
				}
				catch (Exception e2)
				{
					AccessibilityUtils.LogFatalError(e2);
				}
			}
			if (AccessibilityMgr.OverlayStackEnabled)
			{
				try
				{
					AccessibilityMgr.SweepZombieOverlays();
				}
				catch (Exception e3)
				{
					AccessibilityUtils.LogFatalError(e3);
				}
			}
		}
		AccessibilityCore core = AccessibilityMgr.Core;
		if (core == null)
		{
			return;
		}
		if (!core.Enabled)
		{
			if (Input.GetKeyDown(KeyCode.F8))
			{
				core.OnKey(new KeyChord(289));
			}
			return;
		}
		MpChat.Tick();
		bool chat = MpChat.OwnsKeyboard;
		bool flag = chat || IsUIInputSelected();
		UpdateModifierLatch(KeyCode.LeftShift, KeyCode.RightShift, ref s_shiftLatched, ref s_shiftSeenAt);
		UpdateModifierLatch(KeyCode.LeftControl, KeyCode.RightControl, ref s_ctrlLatched, ref s_ctrlSeenAt);
		UpdateModifierLatch(KeyCode.LeftAlt, KeyCode.RightAlt, ref s_altLatched, ref s_altSeenAt);
		bool flag2 = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift) || s_shiftLatched;
		bool flag3 = Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl) || s_ctrlLatched;
		bool flag4 = Input.GetKey(KeyCode.LeftAlt) || Input.GetKey(KeyCode.RightAlt) || s_altLatched;
		if (!flag)
		{
			if (Input.GetKeyDown(KeyCode.LeftControl) || Input.GetKeyDown(KeyCode.RightControl))
			{
				_ctrlTapSolo = true;
			}
			else if (flag3 && _ctrlTapSolo && Input.anyKeyDown)
			{
				_ctrlTapSolo = false;
			}
			if ((Input.GetKeyUp(KeyCode.LeftControl) || Input.GetKeyUp(KeyCode.RightControl)) && !flag3)
			{
				if (_ctrlTapSolo)
				{
					AccessibilityMgr.DumpScreenTreeNow();
				}
				_ctrlTapSolo = false;
			}
		}
		for (int i = 0; i < WatchedKeys.Length; i++)
		{
			KeyCode keyCode = WatchedKeys[i];
			if (!Input.GetKeyDown(keyCode))
			{
				continue;
			}
			if (chat && !IsTextEntryPassthrough(keyCode))
			{
				if (MpChat.IsOpen)
				{
					switch (keyCode)
					{
					case KeyCode.Escape:
						MpChat.Close();
						break;
					case KeyCode.Return:
					case KeyCode.KeypadEnter:
						MpChat.Send();
						break;
					case KeyCode.UpArrow:
					case KeyCode.DownArrow:
						MpChat.ReadTyped();
						break;
					}
				}
				continue;
			}
			if (flag)
			{
				switch (keyCode)
				{
				case KeyCode.Escape:
					CloseTextEntry("Cancelled");
					continue;
				case KeyCode.Return:
				case KeyCode.KeypadEnter:
					CloseTextEntry("Saved");
					continue;
				}
				if (!IsTextEntryPassthrough(keyCode))
				{
					continue;
				}
			}
			bool flag5 = flag2 && keyCode != KeyCode.LeftShift && keyCode != KeyCode.RightShift;
			bool flag6 = flag3 && keyCode != KeyCode.LeftControl && keyCode != KeyCode.RightControl;
			bool flag7 = flag4 && keyCode != KeyCode.LeftAlt && keyCode != KeyCode.RightAlt;
			Stopwatch stopwatch = ((keyCode == KeyCode.Tab || flag7 || flag6 || flag5) ? Stopwatch.StartNew() : null);
			core.OnKey(new KeyChord((int)keyCode, flag5, flag6, flag7));
			if (stopwatch != null)
			{
				stopwatch.Stop();
				long elapsedMilliseconds = stopwatch.ElapsedMilliseconds;
				string text = "none";
				try
				{
					text = core?.ActiveScreen?.Name ?? "none";
				}
				catch
				{
				}
				string text2 = "Chord " + keyCode.ToString() + " shift=" + flag5 + " ctrl=" + flag6 + " alt=" + flag7 + " | RAW ctrl=" + flag3 + " shift=" + flag2 + " alt=" + flag4 + " | screen=" + text + " took " + elapsedMilliseconds + "ms";
				if (elapsedMilliseconds > 50)
				{
					PIALog.Warn("SLOW " + text2);
				}
				else
				{
					PIALog.Info(text2);
				}
			}
		}
		if (flag4 || flag3)
		{
			return;
		}
		for (KeyCode keyCode2 = KeyCode.A; keyCode2 <= KeyCode.Z; keyCode2++)
		{
			if (!Input.GetKeyDown(keyCode2))
			{
				continue;
			}
			char c = (char)(97 + (keyCode2 - 97));
			if (flag)
			{
				try
				{
					core.Speech.Speak(flag2 ? char.ToUpperInvariant(c).ToString() : c.ToString());
				}
				catch
				{
				}
				continue;
			}
			KeyChord chord = new KeyChord((int)keyCode2, flag2, flag3, flag4);
			if (!core.OnKey(chord) && !flag2)
			{
				core.OnText(c);
			}
		}
		for (KeyCode keyCode3 = KeyCode.Alpha0; keyCode3 <= KeyCode.Alpha9; keyCode3++)
		{
			if (!Input.GetKeyDown(keyCode3))
			{
				continue;
			}
			char ch = (char)(48 + (keyCode3 - 48));
			if (flag)
			{
				try
				{
					core.Speech.Speak(ch.ToString());
				}
				catch
				{
				}
				continue;
			}
			KeyChord chord2 = new KeyChord((int)keyCode3, flag2, flag3, flag4);
			if (!core.OnKey(chord2) && !flag2)
			{
				core.OnText(ch);
			}
		}
		for (KeyCode keyCode4 = KeyCode.Keypad0; keyCode4 <= KeyCode.Keypad9; keyCode4++)
		{
			if (!Input.GetKeyDown(keyCode4))
			{
				continue;
			}
			char ch2 = (char)(48 + (keyCode4 - 256));
			if (flag)
			{
				try
				{
					core.Speech.Speak(ch2.ToString());
				}
				catch
				{
				}
				continue;
			}
			KeyChord chord3 = new KeyChord((int)keyCode4, flag2, flag3, flag4);
			if (!core.OnKey(chord3) && !flag2)
			{
				core.OnText(ch2);
			}
		}
	}

	static AccessibilityHost()
	{
		s_nextFrameActions = new Queue<Action>();
		WatchedKeys = new KeyCode[33]
		{
			KeyCode.UpArrow,
			KeyCode.DownArrow,
			KeyCode.LeftArrow,
			KeyCode.RightArrow,
			KeyCode.Home,
			KeyCode.End,
			KeyCode.PageUp,
			KeyCode.PageDown,
			KeyCode.Return,
			KeyCode.KeypadEnter,
			KeyCode.Space,
			KeyCode.Escape,
			KeyCode.Tab,
			KeyCode.Backspace,
			KeyCode.F1,
			KeyCode.F2,
			KeyCode.F3,
			KeyCode.F4,
			KeyCode.F5,
			KeyCode.F6,
			KeyCode.F7,
			KeyCode.F8,
			KeyCode.F9,
			KeyCode.F10,
			KeyCode.F11,
			KeyCode.F12,
			KeyCode.LeftControl,
			KeyCode.RightControl,
			KeyCode.LeftBracket,
			KeyCode.RightBracket,
			KeyCode.Comma,
			KeyCode.Period,
			KeyCode.Slash
		};
	}
}
