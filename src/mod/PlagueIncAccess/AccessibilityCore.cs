using System;
using System.Collections.Generic;
using PlagueIncAccess.Config;
using PlagueIncAccess.Input;
using PlagueIncAccess.Menu;
using PlagueIncAccess.ScreenReader;
using PlagueIncAccess.Speech;

namespace PlagueIncAccess;

public sealed class AccessibilityCore : IDisposable
{
	private sealed class ScreenOverlayUI : AccessibleUI
	{
		internal readonly AccessibleScreen Screen;

		internal ScreenOverlayUI(AccessibleScreen s)
		{
			Screen = s;
		}

		public bool HandleAccessibleInput(LogicalAction action)
		{
			Screen.HandleAction(action);
			return true;
		}

		public string GetAccessibleHelp()
		{
			return Screen.GetHelp();
		}

		public string GetFocusAnnouncement()
		{
			return null;
		}

		public void HandleAccessibleText(char ch)
		{
			Screen.HandleText(ch);
		}
	}

	private AccessibleScreen _activeScreen;

	private readonly List<AccessibleUI> _uiStack = new List<AccessibleUI>();

	private string _helpOverride;

	private bool _helpDisabled;

	private Action _pendingNotificationDismiss;

	public PlagueIncAccess.ScreenReader.ScreenReader Reader { get; }

	public SpeechMgr Speech { get; }

	public InputMgr Input { get; }

	public AccessibilityConfig Config { get; }

	public bool Enabled { get; private set; } = true;

	public AccessibleScreen ActiveScreen => _activeScreen;

	public AccessibleUI FocusedUI
	{
		get
		{
			if (_uiStack.Count != 0)
			{
				return _uiStack[_uiStack.Count - 1];
			}
			return null;
		}
	}

	public bool HasPendingNotification => _pendingNotificationDismiss != null;

	public AccessibilityCore(AccessibilityConfig config, IEnumerable<IScreenReaderBackend> backends)
	{
		Config = config ?? new AccessibilityConfig();
		Reader = PlagueIncAccess.ScreenReader.ScreenReader.CreateWithFallback(backends);
		Speech = new SpeechMgr(Reader);
		Input = new InputMgr();
	}

	public void Output(string text, SpeechPriority priority = SpeechPriority.UI, string coalesceKey = null, bool interrupt = false)
	{
		if (Enabled)
		{
			string text2 = AccessibilityUtils.CurateText(text);
			if (!string.IsNullOrEmpty(text2))
			{
				Speech.Speak(text2, priority, coalesceKey, interrupt);
			}
		}
	}

	public void OutputAndWait(string text, Action onStart, Action onEnd)
	{
		if (!Enabled)
		{
			onStart?.Invoke();
			onEnd?.Invoke();
			return;
		}
		string text2 = AccessibilityUtils.CurateText(text);
		if (string.IsNullOrEmpty(text2))
		{
			onStart?.Invoke();
			onEnd?.Invoke();
			return;
		}
		try
		{
			onStart?.Invoke();
		}
		catch
		{
		}
		Speech.Speak(text2, SpeechPriority.Critical, null, interrupt: true);
		try
		{
			onEnd?.Invoke();
		}
		catch
		{
		}
	}

	public void SetActiveScreen(AccessibleScreen next)
	{
		ClearPendingNotification();
		if (_activeScreen == next)
		{
			return;
		}
		try
		{
			if (next != null && next.ItemCount > 0 && !next.HasFocusableItem())
			{
				PIALog.Warn("SetActiveScreen: '" + next.Name + "' has " + next.ItemCount + " item(s) but none focusable — adding a fallback so it is not a dead end.");
				next.AddItem(new AccessibleItem("This screen has nothing to select. Press Escape to go back.", ItemRole.StaticText));
			}
		}
		catch
		{
		}
		try
		{
			_activeScreen?.OnExit();
		}
		catch
		{
		}
		_activeScreen = next;
		try
		{
			_activeScreen?.OnEnter();
		}
		catch
		{
		}
	}

	public void TransitioningScreens()
	{
		ClearPendingNotification();
		try
		{
			_activeScreen?.OnExit();
		}
		catch
		{
		}
		_activeScreen = null;
	}

	public void ShowUI(AccessibleUI ui)
	{
		if (ui != null && FocusedUI != ui)
		{
			_uiStack.Add(ui);
			Input.IsBlocked = true;
			string text = SafeFocusAnnouncement(ui);
			if (!string.IsNullOrEmpty(text))
			{
				Output(text, SpeechPriority.Critical, null, interrupt: true);
			}
		}
	}

	public void HideUI(AccessibleUI ui)
	{
		if (ui == null || _uiStack.RemoveAll((AccessibleUI u) => u == ui) == 0 || FocusedUI != null)
		{
			return;
		}
		Input.IsBlocked = false;
		if (_activeScreen == null)
		{
			return;
		}
		try
		{
			_activeScreen.OnGainedFocus();
		}
		catch
		{
		}
	}

	public void PushOverlayScreen(AccessibleScreen screen)
	{
		if (screen == null)
		{
			return;
		}
		foreach (AccessibleUI item in _uiStack)
		{
			if (item is ScreenOverlayUI screenOverlayUI && screenOverlayUI.Screen == screen)
			{
				return;
			}
		}
		screen.IsOverlay = true;
		ScreenOverlayUI ui = new ScreenOverlayUI(screen);
		ShowUI(ui);
		try
		{
			screen.OnEnter();
		}
		catch (Exception e)
		{
			AccessibilityUtils.LogFatalError(e);
		}
	}

	public void PopOverlayScreen(AccessibleScreen screen)
	{
		if (screen == null)
		{
			return;
		}
		ScreenOverlayUI screenOverlayUI = null;
		foreach (AccessibleUI item in _uiStack)
		{
			if (item is ScreenOverlayUI screenOverlayUI2 && screenOverlayUI2.Screen == screen)
			{
				screenOverlayUI = screenOverlayUI2;
				break;
			}
		}
		if (screenOverlayUI != null)
		{
			try
			{
				screen.OnExit();
			}
			catch (Exception e)
			{
				AccessibilityUtils.LogFatalError(e);
			}
			HideUI(screenOverlayUI);
		}
	}

	public void SetNotification(Action dismissCallback)
	{
		_pendingNotificationDismiss = dismissCallback;
		if (dismissCallback != null)
		{
			Input.IsBlocked = true;
		}
		else
		{
			Input.IsBlocked = false;
		}
	}

	public void ClearPendingNotification()
	{
		_pendingNotificationDismiss = null;
		Input.IsBlocked = false;
	}

	public void ResetInputGate()
	{
		_pendingNotificationDismiss = null;
		_uiStack.Clear();
		Input.IsBlocked = false;
	}

	public void OverrideHelp(string text)
	{
		_helpOverride = text;
		_helpDisabled = false;
	}

	public void BlockHelp()
	{
		_helpDisabled = true;
	}

	public void ResetHelp()
	{
		_helpOverride = null;
		_helpDisabled = false;
	}

	public void SpeakHelp()
	{
		if (_helpDisabled)
		{
			return;
		}
		string text = _helpOverride;
		if (string.IsNullOrEmpty(text))
		{
			if (HasPendingNotification)
			{
				text = "A message is up. Press Enter to dismiss it, or Backspace to cancel.";
			}
			else
			{
				AccessibleUI focusedUI = FocusedUI;
				text = ((focusedUI != null) ? SafeHelp(focusedUI) : ((_activeScreen == null) ? "Loading. Please wait." : SafeScreenHelp(_activeScreen)));
			}
			if (string.IsNullOrEmpty(text))
			{
				text = "Loading. Please wait.";
			}
		}
		Output(text, SpeechPriority.Critical, null, interrupt: true);
	}

	public bool OnKey(KeyChord chord)
	{
		return Input.OnKey(chord);
	}

	public bool OnKey(int keyCode)
	{
		return OnKey(new KeyChord(keyCode));
	}

	public void OnText(char ch)
	{
		DispatchText(ch);
	}

	public bool DispatchAction(LogicalAction action)
	{
		if (!Enabled)
		{
			return false;
		}
		switch (action)
		{
		case LogicalAction.ToggleHelp:
			SpeakHelp();
			return true;
		case LogicalAction.SilenceSpeech:
			Speech.FlushBelow(SpeechPriority.Critical);
			return true;
		default:
		{
			if (_pendingNotificationDismiss != null && action == LogicalAction.Activate)
			{
				AccessibilityUtils.LogDebug("DispatchAction Activate -> firing pending notification dismiss");
				Action pendingNotificationDismiss = _pendingNotificationDismiss;
				_pendingNotificationDismiss = null;
				Input.IsBlocked = false;
				try
				{
					pendingNotificationDismiss?.Invoke();
				}
				catch (Exception e)
				{
					AccessibilityUtils.LogFatalError(e);
				}
				return true;
			}
			if (_pendingNotificationDismiss != null && (action == LogicalAction.Back || action == LogicalAction.SilenceSpeech))
			{
				AccessibilityUtils.LogDebug("DispatchAction Back/Silence -> cancelling pending notification");
				_pendingNotificationDismiss = null;
				Input.IsBlocked = false;
				Output("Cancelled", SpeechPriority.UI, null, interrupt: true);
				return true;
			}
			AccessibleUI focusedUI = FocusedUI;
			if (focusedUI != null)
			{
				try
				{
					return focusedUI.HandleAccessibleInput(action);
				}
				catch (Exception e2)
				{
					AccessibilityUtils.LogFatalError(e2);
					return false;
				}
			}
			if (_activeScreen != null)
			{
				try
				{
					_activeScreen.HandleAction(action);
					return true;
				}
				catch (Exception e3)
				{
					AccessibilityUtils.LogFatalError(e3);
					return false;
				}
			}
			return false;
		}
		}
	}

	public void DispatchText(char ch)
	{
		if (!Enabled)
		{
			return;
		}
		AccessibleUI focusedUI = FocusedUI;
		if (focusedUI != null)
		{
			try
			{
				focusedUI.HandleAccessibleText(ch);
				return;
			}
			catch (Exception e)
			{
				AccessibilityUtils.LogFatalError(e);
				return;
			}
		}
		if (_activeScreen == null)
		{
			return;
		}
		try
		{
			_activeScreen.HandleText(ch);
		}
		catch (Exception e2)
		{
			AccessibilityUtils.LogFatalError(e2);
		}
	}

	public void ToggleEnabled()
	{
		Enabled = !Enabled;
		string text = (Enabled ? "Accessibility enabled." : "Accessibility disabled.");
		try
		{
			Reader.Speak(text, interrupt: true);
		}
		catch
		{
		}
	}

	private static string SafeFocusAnnouncement(AccessibleUI ui)
	{
		try
		{
			return ui.GetFocusAnnouncement();
		}
		catch
		{
			return null;
		}
	}

	private static string SafeHelp(AccessibleUI ui)
	{
		try
		{
			return ui.GetAccessibleHelp();
		}
		catch
		{
			return null;
		}
	}

	private static string SafeScreenHelp(AccessibleScreen screen)
	{
		try
		{
			return screen.GetHelp();
		}
		catch
		{
			return "Up and Down move between options. Enter or Space activate the option. Backspace or Escape go back. Type a letter to jump to a matching option. Shift Down reads a long description. F1 repeats this help.";
		}
	}

	public void Dispose()
	{
		try
		{
			_activeScreen?.OnExit();
		}
		catch
		{
		}
		_activeScreen = null;
		_uiStack.Clear();
		Speech?.Dispose();
	}
}
