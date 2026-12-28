using System;
using System.Reflection;
using System.Text;
using Accessibility;
using PlagueIncAccess.Input;
using PlagueIncAccess.Menu;
using PlagueIncAccess.Speech;
using PlagueIncAccess.Windowless;
using UnityEngine;

namespace PlagueIncAccess.Plugin.Binders;

public sealed class NewGameBinder : IScreenBinder, IBinderContract
{
	private sealed class ModeScreen : AccessibleScreen
	{
		public ModeScreen(SpeechMgr speech, InputMgr input)
			: base("New Game", speech, input)
		{
		}

		public override void HandleAction(LogicalAction action)
		{
			if ((action == LogicalAction.NudgeLeft || action == LogicalAction.NudgeRight) && base.Current == null)
			{
				TryFocusLabel("Game mode");
			}
			base.HandleAction(action);
		}
	}

	private readonly WindowlessGameModeScreen _model = new WindowlessGameModeScreen();

	private AccessibilityCore _core;

	private AccessibleScreen _screen;

	private MonoBehaviour _gameScreen;

	private CActionMgrGuard _guard;

	private static readonly (string field, string label)[] ModeToggles = new(string, string)[9]
	{
		("buttonClassic", "Classic"),
		("buttonSpeed", "Speed run"),
		("buttonCure", "The Cure"),
		("buttonOutbreak", "Outbreak"),
		("buttonOfficial", "Official scenarios"),
		("buttonCustom", "Custom scenarios"),
		("buttonTutorial", "Tutorial"),
		("buttonUltimateBoardGame", "Ultimate board game"),
		("buttonSantasLittleHelper", "Santa's little helper")
	};

	private static readonly string[] StartButtons = new string[6] { "buttonStart", "buttonStartCure", "buttonStartCureTutorial", "buttonStartOutbreak", "buttonStartSTWScenario", "buttonStartTutorial" };

	private static bool s_orientationSpoken;

	private const string SliderHint = "Left and Right arrows change the mode. Enter starts it.";

	public string TargetTypeName => "CMainNewSubScreen";

	public string[] RequiredGameMembers => new string[12]
	{
		"CMainNewSubScreen.SetGameType", "CMainNewSubScreen.Forward", "CMainNewSubScreen.cureTheWorld", "CMainNewSubScreen.buttonStart", "CMainNewSubScreen.buttonClassic", "CMainNewSubScreen.buttonSpeed", "CMainNewSubScreen.buttonCure", "CMainNewSubScreen.buttonOutbreak", "CMainNewSubScreen.buttonOfficial", "CMainNewSubScreen.buttonCustom",
		"CGameManager.gameType", "CGameManager.GameTypeNames"
	};

	public void Bind(AccessibilityCore core, MonoBehaviour gameScreen)
	{
		_core = core;
		_gameScreen = gameScreen;
		_screen = new ModeScreen(core.Speech, core.Input);
		DefaultKeyMap.Apply(_screen, gameScreen);
		_screen.Context.Bind(276, LogicalAction.NudgeLeft);
		_screen.Context.Bind(275, LogicalAction.NudgeRight);
		try
		{
			_guard = new CActionMgrGuard();
			_guard.Detach(new string[4] { "INPUT_ACCEPT", "INPUT_GOBACK", "INPUT_CONTINUE", "INPUT_EXIT" });
		}
		catch (Exception e)
		{
			AccessibilityUtils.LogFatalError(e);
		}
		_model.Attach(core);
		_model.UseSubScreen(gameScreen);
		Rebuild();
		core.SetActiveScreen(_screen);
		if (!s_orientationSpoken)
		{
			s_orientationSpoken = true;
			core.Output(_model.Header());
		}
		AccessibilityHost.RunNextFrame(delegate
		{
			try
			{
				if (_screen != null && _gameScreen != null)
				{
					Rebuild();
				}
			}
			catch (Exception e2)
			{
				AccessibilityUtils.LogFatalError(e2);
			}
		});
	}

	public void Refresh()
	{
		Rebuild();
	}

	public void Unbind()
	{
		try
		{
			_guard?.Restore();
		}
		catch (Exception e)
		{
			AccessibilityUtils.LogFatalError(e);
		}
		_guard = null;
		_screen = null;
		_gameScreen = null;
		_core = null;
	}

	private void Rebuild()
	{
		if (_screen == null || _gameScreen == null)
		{
			return;
		}
		_screen.ClearItems();
		_model.UseSubScreen(_gameScreen);
		_model.RefreshFromGame();
		if (_model.Count == 0)
		{
			BuildLegacyItems();
			return;
		}
		_screen.AddItem(new AccessibleItem("Game mode", ItemRole.Slider, CommitSelectedMode)
		{
			ValueProvider = () => _model.Current(),
			OnLeft = delegate
			{
				AnnounceSlide(-1);
			},
			OnRight = delegate
			{
				AnnounceSlide(1);
			},
			DescriptionProvider = delegate
			{
				string text = _model.Detail();
				return (!string.IsNullOrEmpty(text)) ? text : "Left and Right arrows change the mode. Enter starts it.";
			},
			Description = "Left and Right arrows change the mode. Enter starts it."
		});
		_screen.AddItem(new AccessibleItem("Start", ItemRole.Button, ClickActiveStart));
		_screen.AddItem(new AccessibleItem("Tutorial", ItemRole.Button, delegate
		{
			try
			{
				_model.StartTutorial();
			}
			catch (Exception e)
			{
				AccessibilityUtils.LogFatalError(e);
			}
		})
		{
			Description = "Starts the in-game tutorial. Press Enter to begin — moving onto this row does not start it. The tutorial is a guided Classic game on Casual, with the disease, the genes and the difficulty locked, so it walks through the same setup screens a normal run does."
		});
		// Only wired up on the Cure version of this menu; on the other the game leaves them dead.
		if (GameRef.Bool(_gameScreen, "cureTheWorld"))
		{
			AddToggleItem("Ultimate board game", "buttonUltimateBoardGame", previewOnFocus: true);
			AddToggleItem("Santa's little helper", "buttonSantasLittleHelper", previewOnFocus: true);
		}
		LogItems();
	}

	private void LogItems()
	{
		try
		{
			StringBuilder stringBuilder = new StringBuilder("NewGameBinder items:");
			for (int i = 0; i < _screen.ItemCount; i++)
			{
				AccessibleItem itemAt = _screen.GetItemAt(i);
				if (itemAt != null)
				{
					stringBuilder.Append($" [{i}]'{itemAt.Label}' role={itemAt.Role} disabled={itemAt.IsDisabled} onFocus={itemAt.OnFocus != null}");
				}
			}
			PIALog.Info(stringBuilder.ToString());
		}
		catch (Exception e)
		{
			AccessibilityUtils.LogFatalError(e);
		}
	}

	private void AnnounceSlide(int direction)
	{
		string line = null;
		try
		{
			line = _model.Slide(direction);
		}
		catch (Exception e)
		{
			AccessibilityUtils.LogFatalError(e);
		}
		if (string.IsNullOrEmpty(line))
		{
			return;
		}
		AccessibilityHost.RunNextFrame(delegate
		{
			try
			{
				_core?.Speech.Speak(line, SpeechPriority.UI, "sp-gamemode");
			}
			catch
			{
			}
		});
	}

	private void CommitSelectedMode()
	{
		try
		{
			_model.Commit();
		}
		catch (Exception e)
		{
			AccessibilityUtils.LogFatalError(e);
		}
		try
		{
			if (_screen != null && _gameScreen != null)
			{
				Rebuild();
			}
		}
		catch (Exception e2)
		{
			AccessibilityUtils.LogFatalError(e2);
		}
	}

	private void BuildLegacyItems()
	{
		_screen.AddItem(new AccessibleItem("Game modes", ItemRole.GroupHeader));
		(string, string)[] modeToggles = ModeToggles;
		for (int i = 0; i < modeToggles.Length; i++)
		{
			var (fieldName, label) = modeToggles[i];
			AddToggleItem(label, fieldName, previewOnFocus: true);
		}
		_screen.AddItem(new AccessibleItem("Start", ItemRole.Button, ClickActiveStart));
	}

	private static object ResolveGameType(string memberName)
	{
		try
		{
			Type type = TypeCache.Resolve("IGame")?.GetNestedType("GameType", BindingFlags.Public);
			if (type == null || !type.IsEnum)
			{
				return null;
			}
			string[] names = Enum.GetNames(type);
			foreach (string text in names)
			{
				if (string.Equals(text, memberName, StringComparison.Ordinal))
				{
					return Enum.Parse(type, text);
				}
			}
		}
		catch (Exception e)
		{
			AccessibilityUtils.LogFatalError(e);
		}
		return null;
	}

	private void AddToggleItem(string label, string fieldName, bool previewOnFocus, string gameTypeName = null)
	{
		Component toggle = null;
		ref Component reference = ref toggle;
		object obj = _gameScreen.GetType().GetField(fieldName, BindingFlags.Instance | BindingFlags.Public)?.GetValue(_gameScreen);
		reference = (Component)((obj is Component) ? obj : null);
		if (toggle == null)
		{
			_screen.AddItem(new AccessibleItem(label + ", unavailable", ItemRole.StaticText)
			{
				Description = "This build of the game does not offer " + label + " on this screen."
			});
			return;
		}
		bool isDisabled = !toggle.gameObject.activeInHierarchy;
		_screen.AddItem(new AccessibleItem(label, ItemRole.Button, SelectThisToggle)
		{
			ValueProvider = LiveStatus,
			IsDisabled = isDisabled,
			OnFocus = (previewOnFocus ? new Action(SelectThisToggle) : null),
			DescriptionProvider = ReadLiveTitleAndDescription
		});
		string LiveStatus()
		{
			try
			{
				object obj3 = toggle.GetType().GetProperty("value")?.GetValue(toggle, null);
				bool flag = false;
				int num;
				if (obj3 is bool)
				{
					flag = (bool)obj3;
					num = 1;
				}
				else
				{
					num = 0;
				}
				return (((uint)num & (flag ? 1u : 0u)) != 0) ? "selected" : null;
			}
			catch
			{
				return null;
			}
		}
		string ReadLiveTitleAndDescription()
		{
			string text = ReadFirstActiveLabel(new string[3] { "textTypeTitle", "textTypeTitleCure", "textTypeTitleSTWScenario" });
			string text2 = ReadFirstActiveLabel(new string[3] { "textTypeDescription", "textTypeDescriptionCure", "textTypeDescriptionSTWScenario" });
			if (string.IsNullOrEmpty(text) && string.IsNullOrEmpty(text2))
			{
				return null;
			}
			if (string.IsNullOrEmpty(text2))
			{
				return text;
			}
			if (string.IsNullOrEmpty(text))
			{
				return text2;
			}
			return text + ". " + text2;
		}
		void SelectThisToggle()
		{
			try
			{
				toggle.GetType().GetProperty("value")?.SetValue(toggle, true, null);
			}
			catch
			{
			}
		}
	}

	private string ReadFirstActiveLabel(string[] candidateFields)
	{
		if (_gameScreen == null)
		{
			return null;
		}
		foreach (string name in candidateFields)
		{
			object obj = _gameScreen.GetType().GetField(name, BindingFlags.Instance | BindingFlags.Public)?.GetValue(_gameScreen);
			Component component = (Component)((obj is Component) ? obj : null);
			if (component == null || !component.gameObject.activeInHierarchy)
			{
				continue;
			}
			try
			{
				string text = component.GetType().GetProperty("text")?.GetValue(component, null) as string;
				if (!string.IsNullOrEmpty(text))
				{
					return text;
				}
			}
			catch
			{
			}
		}
		return null;
	}

	private void ClickActiveStart()
	{
		if (_gameScreen == null)
		{
			return;
		}
		string[] startButtons = StartButtons;
		foreach (string name in startButtons)
		{
			object obj = _gameScreen.GetType().GetField(name, BindingFlags.Instance | BindingFlags.Public)?.GetValue(_gameScreen);
			Component component = (Component)((obj is Component) ? obj : null);
			if (!(component == null) && component.gameObject.activeInHierarchy)
			{
				NguiClick.Click(component);
				return;
			}
		}
		_core?.Speech.Speak("Start is not available yet.", SpeechPriority.UI, null, interrupt: true);
	}
}
