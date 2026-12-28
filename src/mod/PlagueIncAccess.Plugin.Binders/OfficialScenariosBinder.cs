using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Text;
using Accessibility;
using PlagueIncAccess.Input;
using PlagueIncAccess.Menu;
using PlagueIncAccess.Speech;
using UnityEngine;

namespace PlagueIncAccess.Plugin.Binders;

public sealed class OfficialScenariosBinder : IScreenBinder
{
	private sealed class ScenarioScreen : AccessibleScreen
	{
		public ScenarioScreen(SpeechMgr speech, InputMgr input)
			: base("Official Scenarios", speech, input)
		{
		}

		public override void HandleAction(LogicalAction action)
		{
			if ((action == LogicalAction.NudgeLeft || action == LogicalAction.NudgeRight) && base.Current == null)
			{
				TryFocusLabel("Scenario");
			}
			base.HandleAction(action);
		}
	}

	private const string SliderHint = "Left and Right arrows change the scenario. Enter plays it.";

	private static readonly float[] PopulateDelays = new float[4] { 0f, 0.2f, 0.7f, 1.5f };

	private int _generation;

	private AccessibleScreen _screen;

	private MonoBehaviour _target;

	private AccessibilityCore _core;

	private readonly List<Component> _scenarioButtons = new List<Component>();

	private readonly List<string> _scenarioLabels = new List<string>();

	private int _index = -1;

	public string TargetTypeName => "CMainOfficialSubScreen";

	public void Bind(AccessibilityCore core, MonoBehaviour gameScreen)
	{
		_core = core;
		_target = gameScreen;
		_screen = new ScenarioScreen(core.Speech, core.Input);
		DefaultKeyMap.Apply(_screen, gameScreen);
		_screen.BackAction = BackButtonHelper.ResolveClickBack(gameScreen);
		_screen.Context.Bind(276, LogicalAction.NudgeLeft);
		_screen.Context.Bind(275, LogicalAction.NudgeRight);
		_generation++;
		Recache();
		core.SetActiveScreen(_screen);
		SchedulePopulate(_generation, 0);
	}

	private bool Recache()
	{
		string text = ((_index >= 0 && _index < _scenarioLabels.Count) ? _scenarioLabels[_index] : null);
		CacheScenarios();
		BuildItems();
		if (_scenarioButtons.Count == 0)
		{
			_index = -1;
			return false;
		}
		int num = ((text != null) ? _scenarioLabels.IndexOf(text) : (-1));
		_index = ((num >= 0) ? num : 0);
		SelectScenarioInGame(_scenarioButtons[_index]);
		return true;
	}

	private void SchedulePopulate(int generation, int attempt)
	{
		Action a = delegate
		{
			if (_core != null && _screen != null && generation == _generation && !(_target == null))
			{
				string text = _screen.Current?.Label;
				bool num = Recache();
				if (!string.IsNullOrEmpty(text))
				{
					_screen.TryFocusLabel(text);
				}
				if (num || attempt >= PopulateDelays.Length - 1)
				{
					_core.Output(Header(), SpeechPriority.UI, null, interrupt: true);
				}
				else
				{
					SchedulePopulate(generation, attempt + 1);
				}
			}
		};
		if (attempt == 0)
		{
			AccessibilityHost.RunNextFrame(a);
		}
		else
		{
			AccessibilityMgr.RunAfterDelay(PopulateDelays[attempt], a);
		}
	}

	private string Header()
	{
		if (_scenarioButtons.Count == 0)
		{
			return "Official Scenarios. No scenarios on this screen.";
		}
		int num = 0;
		for (int i = 0; i < _scenarioButtons.Count; i++)
		{
			if (!IsLocked(_scenarioButtons[i]))
			{
				num++;
			}
		}
		string text = _scenarioButtons.Count + ((_scenarioButtons.Count == 1) ? " scenario" : " scenarios");
		string text2 = ((num == _scenarioButtons.Count) ? ", all unlocked" : ((num == 0) ? ", none unlocked yet" : (", " + num + " unlocked")));
		return "Official Scenarios. " + text + text2 + ". Left and Right arrows change the scenario. Enter plays it. Space reads the details.";
	}

	public void Refresh()
	{
		_generation++;
		Recache();
	}

	public void Unbind()
	{
		_generation++;
		_screen = null;
		_target = null;
		_core = null;
		_scenarioButtons.Clear();
		_scenarioLabels.Clear();
		_index = -1;
	}

	private static bool IsLocked(Component scenarioBtn)
	{
		try
		{
			object obj = ReflCache.ReadMember(scenarioBtn, "IsLocked") ?? ReflCache.ReadMember(scenarioBtn, "m_isLocked");
			return obj is bool && (bool)obj;
		}
		catch
		{
			return false;
		}
	}

	private string UnlockRequirement(Component scenarioBtn)
	{
		try
		{
			object obj = scenarioBtn.GetType().GetField("unlockText", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(scenarioBtn);
			Component component = (Component)((obj is Component) ? obj : null);
			return component?.GetType().GetProperty("text")?.GetValue(component, null) as string;
		}
		catch
		{
			return null;
		}
	}

	private void CacheScenarios()
	{
		_scenarioButtons.Clear();
		_scenarioLabels.Clear();
		try
		{
			if (!(_target.GetType().GetField("mpScenarios", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(_target) is IList list))
			{
				return;
			}
			int num = 0;
			foreach (object item2 in list)
			{
				if (item2 != null)
				{
					Component component = (Component)((item2 is Component) ? item2 : null);
					if (!(component == null))
					{
						_scenarioButtons.Add(component);
						string item = ResolveScenarioLabel(component) ?? ("Scenario " + (num + 1));
						_scenarioLabels.Add(item);
						num++;
					}
				}
			}
		}
		catch (Exception e)
		{
			AccessibilityUtils.LogFatalError(e);
		}
	}

	private void BuildItems()
	{
		_screen.ClearItems();
		_screen.AddItem(new AccessibleItem("Scenario", ItemRole.Slider, ClickPlay)
		{
			ValueProvider = CurrentValue,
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
				string text = BuildDetailString();
				return (!string.IsNullOrEmpty(text)) ? text : "Left and Right arrows change the scenario. Enter plays it.";
			},
			Description = "Left and Right arrows change the scenario. Enter plays it."
		});
		_screen.AddItem(new AccessibleItem("Details", ItemRole.GroupHeader));
		AddLabelItem("Title", "textTypeTitle");
		AddLabelItem("Description", "textTypeDescription");
		AddButtonItem("More info (Steam page)", "moreInfoButton");
		AddButtonItem("Play", "scenarioContinue");
	}

	private string CurrentValue()
	{
		if (_index < 0 || _index >= _scenarioLabels.Count)
		{
			return "no scenario selected";
		}
		string text = _scenarioLabels[_index] + ", " + (_index + 1) + " of " + _scenarioLabels.Count;
		if (!IsLocked(_scenarioButtons[_index]))
		{
			return text;
		}
		return text + ", locked";
	}

	private void AnnounceSlide(int direction)
	{
		if (_scenarioButtons.Count == 0 || direction == 0)
		{
			return;
		}
		int count = _scenarioButtons.Count;
		_index = ((_index + ((direction > 0) ? 1 : (-1))) % count + count) % count;
		try
		{
			SelectScenarioInGame(_scenarioButtons[_index]);
		}
		catch (Exception e)
		{
			AccessibilityUtils.LogFatalError(e);
		}
		int captured = _index;
		AccessibilityHost.RunNextFrame(delegate
		{
			try
			{
				if (_core != null && captured == _index)
				{
					string text = ReadLabel("textTypeDescription");
					if (!string.IsNullOrEmpty(text))
					{
						_core.Speech.Speak(text, SpeechPriority.UI, "sp-scenario");
					}
				}
			}
			catch
			{
			}
		});
	}

	private void SelectScenarioInGame(Component button)
	{
		try
		{
			object obj = button.GetType().GetField("scenario", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(button);
			_target.GetType().GetField("mpCurrentScenario", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.SetValue(_target, button);
			MethodInfo method = _target.GetType().GetMethod("SetCurrentScenario", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
			if (method != null && obj != null)
			{
				method.Invoke(_target, new object[1] { obj });
			}
			Component component = button.GetComponent("UIToggle");
			component?.GetType().GetProperty("value")?.SetValue(component, true, null);
		}
		catch (Exception e)
		{
			AccessibilityUtils.LogFatalError(e);
		}
	}

	private void ClickPlay()
	{
		if (_index < 0 || _index >= _scenarioButtons.Count)
		{
			_core?.Output("No scenario selected.", SpeechPriority.UI, null, interrupt: true);
			return;
		}
		if (IsLocked(_scenarioButtons[_index]))
		{
			string text = UnlockRequirement(_scenarioButtons[_index]);
			_core?.Output(_scenarioLabels[_index] + " is locked." + (string.IsNullOrEmpty(text) ? "" : (" " + text)), SpeechPriority.Critical, null, interrupt: true);
			return;
		}
		try
		{
			MethodInfo method = _target.GetType().GetMethod("RunScenarioStartup", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic, null, Type.EmptyTypes, null);
			if (method != null)
			{
				method.Invoke(_target, null);
				_core?.Output("Starting " + _scenarioLabels[_index], SpeechPriority.Critical, null, interrupt: true);
				return;
			}
			object obj = _target.GetType().GetField("scenarioContinue", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(_target);
			Component component = (Component)((obj is Component) ? obj : null);
			if (component != null && component.gameObject.activeInHierarchy)
			{
				NguiClick.Click(component);
				_core?.Output("Starting " + _scenarioLabels[_index], SpeechPriority.Critical, null, interrupt: true);
			}
			else
			{
				_core?.Output("Scenario locked. Play unavailable.", SpeechPriority.UI, null, interrupt: true);
			}
		}
		catch (Exception e)
		{
			AccessibilityUtils.LogFatalError(e);
		}
	}

	private string BuildDetailString()
	{
		StringBuilder sb = new StringBuilder();
		Action<string, string> obj = delegate(string label, string field)
		{
			string value = ReadLabel(field);
			if (!string.IsNullOrEmpty(value))
			{
				if (sb.Length > 0)
				{
					sb.Append(". ");
				}
				sb.Append(label);
				sb.Append(": ");
				sb.Append(value);
			}
		};
		obj("Title", "textTypeTitle");
		obj("Description", "textTypeDescription");
		return sb.ToString();
	}

	private string ResolveScenarioLabel(Component scenarioBtn)
	{
		try
		{
			object obj = scenarioBtn.GetType().GetField("scenario", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(scenarioBtn);
			if (obj == null)
			{
				return null;
			}
			string text = obj.GetType().GetField("scenTitle", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(obj) as string;
			if (string.IsNullOrEmpty(text))
			{
				return null;
			}
			Type type = ResolveType("CLocalisationManager");
			if (type != null)
			{
				MethodInfo[] methods = type.GetMethods(BindingFlags.Static | BindingFlags.Public);
				foreach (MethodInfo methodInfo in methods)
				{
					if (methodInfo.Name != "GetText")
					{
						continue;
					}
					ParameterInfo[] parameters = methodInfo.GetParameters();
					if (parameters.Length >= 1 && !(parameters[0].ParameterType != typeof(string)))
					{
						object[] array = new object[parameters.Length];
						array[0] = text;
						for (int j = 1; j < parameters.Length; j++)
						{
							array[j] = (parameters[j].ParameterType.IsValueType ? Activator.CreateInstance(parameters[j].ParameterType) : null);
						}
						try
						{
							return methodInfo.Invoke(null, array) as string;
						}
						catch
						{
						}
					}
				}
			}
			return text;
		}
		catch
		{
			return null;
		}
	}

	private string ReadLabel(string fieldName)
	{
		try
		{
			object obj = _target.GetType().GetField(fieldName, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(_target);
			Component component = (Component)((obj is Component) ? obj : null);
			return (component?.GetType().GetProperty("text")?.GetValue(component, null) as string) ?? "";
		}
		catch
		{
			return "";
		}
	}

	private void AddLabelItem(string label, string fieldName)
	{
		_screen.AddItem(new AccessibleItem(label, ItemRole.StaticText)
		{
			ValueProvider = () => ReadLabel(fieldName)
		});
	}

	private void AddButtonItem(string label, string fieldName)
	{
		try
		{
			Component btn = null;
			ref Component reference = ref btn;
			object obj = _target.GetType().GetField(fieldName, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(_target);
			reference = (Component)((obj is Component) ? obj : null);
			if (!(btn == null))
			{
				_screen.AddItem(new AccessibleItem(label, ItemRole.Button, delegate
				{
					NguiClick.Click(btn);
				}));
			}
		}
		catch
		{
		}
	}

	private static Type ResolveType(string name)
	{
		Assembly[] assemblies = AppDomain.CurrentDomain.GetAssemblies();
		foreach (Assembly assembly in assemblies)
		{
			Type[] types;
			try
			{
				types = assembly.GetTypes();
			}
			catch (ReflectionTypeLoadException ex)
			{
				types = ex.Types;
			}
			catch
			{
				continue;
			}
			if (types == null)
			{
				continue;
			}
			Type[] array = types;
			foreach (Type type in array)
			{
				if (type != null && type.Name == name)
				{
					return type;
				}
			}
		}
		return null;
	}
}
