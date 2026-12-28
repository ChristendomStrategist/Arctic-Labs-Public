using System;
using System.Reflection;
using PlagueIncAccess.Menu;
using PlagueIncAccess.Plugin;
using PlagueIncAccess.Plugin.Binders;
using PlagueIncAccess.Speech;
using UnityEngine;

namespace PlagueIncAccess.ScenarioCreator;

public sealed class SCNewScenarioBinder : IScreenBinder
{
	private const BindingFlags BF = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

	private static readonly (string field, string label)[] Labs = new(string, string)[4]
	{
		("diseaseToggle", "Disease lab"),
		("worldToggle", "World lab"),
		("governmentToggle", "Government actions lab"),
		("eventsToggle", "Events lab")
	};

	private AccessibilityCore _core;

	private MonoBehaviour _screenObj;

	private AccessibleScreen _screen;

	public string TargetTypeName => "CNewScenarioOverlay";

	public void Bind(AccessibilityCore core, MonoBehaviour gameScreen)
	{
		_core = core;
		_screenObj = gameScreen;
		_screen = new AccessibleScreen("New scenario", core.Speech, core.Input);
		DefaultKeyMap.Apply(_screen, gameScreen);
		Build();
		core.SetActiveScreen(_screen);
		core.Output("New scenario. Choose which labs to include, then Create new scenario. A lab you leave unticked uses the game's defaults, and you can still change that later.", SpeechPriority.Critical, null, interrupt: true);
	}

	public void Refresh()
	{
		Build();
	}

	public void Unbind()
	{
		_screen = null;
		_screenObj = null;
		_core = null;
	}

	private void Build()
	{
		if (_screen != null && !(_screenObj == null))
		{
			string text = _screen.Current?.Label;
			_screen.ClearItems();
			_screen.AddItem(new AccessibleItem("Labs to include", ItemRole.GroupHeader));
			(string, string)[] labs = Labs;
			for (int i = 0; i < labs.Length; i++)
			{
				var (fieldName, label) = labs[i];
				AddLab(label, fieldName);
			}
			_screen.AddItem(new AccessibleItem("Finish", ItemRole.GroupHeader));
			AddButton("Create new scenario", "createScenarioButton", "Builds the scenario with the labs you ticked and opens the editor.");
			AddExit();
			if (!string.IsNullOrEmpty(text))
			{
				_screen.TryFocusLabel(text);
			}
		}
	}

	private void AddLab(string label, string fieldName)
	{
		Component component = Comp(fieldName);
		if (!(component == null))
		{
			object captured = component;
			string text = LabDescription(component);
			_screen.AddItem(new AccessibleItem(label, ItemRole.Toggle, delegate
			{
				Flip(captured, label);
			})
			{
				ValueProvider = () => (!Ticked(captured)) ? "not included" : "included",
				Description = (string.IsNullOrEmpty(text) ? "Enter includes or excludes this lab." : (text + " Enter includes or excludes this lab."))
			});
		}
	}

	private static string LabDescription(Component toggle)
	{
		try
		{
			Component component = toggle.GetComponent("LabEditorHelper");
			if (component == null)
			{
				return null;
			}
			Type type = component.GetType();
			string text = Localise(type.GetField("title", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(component) as string);
			string text2 = Localise(type.GetField("text", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(component) as string);
			if (string.IsNullOrEmpty(text) && string.IsNullOrEmpty(text2))
			{
				return null;
			}
			if (string.IsNullOrEmpty(text2))
			{
				return text;
			}
			return string.IsNullOrEmpty(text) ? text2 : (text + ". " + text2);
		}
		catch
		{
			return null;
		}
	}

	private static string Localise(string tag)
	{
		if (string.IsNullOrEmpty(tag))
		{
			return null;
		}
		try
		{
			string text = Loc.Resolve(tag);
			return string.IsNullOrEmpty(text) ? tag : text;
		}
		catch
		{
			return tag;
		}
	}

	private void Flip(object toggle, string label)
	{
		try
		{
			PropertyInfo property = toggle.GetType().GetProperty("value");
			if (property == null)
			{
				_core?.Output(label + " cannot be changed.", SpeechPriority.Critical, null, interrupt: true);
				return;
			}
			bool flag = !Ticked(toggle);
			property.SetValue(toggle, flag, null);
			_core?.Output(label + (flag ? ", included." : ", not included."), SpeechPriority.UI, null, interrupt: true);
		}
		catch (Exception e)
		{
			AccessibilityUtils.LogFatalError(e);
		}
	}

	private static bool Ticked(object toggle)
	{
		try
		{
			object obj = toggle.GetType().GetProperty("value")?.GetValue(toggle, null);
			return obj is bool && (bool)obj;
		}
		catch
		{
			return false;
		}
	}

	private void AddButton(string label, string fieldName, string description)
	{
		Component btn = Comp(fieldName);
		if (!(btn == null))
		{
			_screen.AddItem(new AccessibleItem(label, ItemRole.Button, delegate
			{
				NguiClick.Click(btn);
			})
			{
				Description = description
			});
		}
	}

	private void AddExit()
	{
		try
		{
			if (!(_screenObj.GetType().GetField("exitButtons", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(_screenObj) is Array array))
			{
				return;
			}
			foreach (object item in array)
			{
				Component btn = (Component)((item is Component) ? item : null);
				if (!(btn == null) && btn.gameObject.activeInHierarchy)
				{
					_screen.AddItem(new AccessibleItem("Cancel", ItemRole.Button, delegate
					{
						NguiClick.Click(btn);
					})
					{
						Description = "Closes this without creating a scenario."
					});
					break;
				}
			}
		}
		catch (Exception e)
		{
			AccessibilityUtils.LogFatalError(e);
		}
	}

	private Component Comp(string fieldName)
	{
		try
		{
			object obj = _screenObj.GetType().GetField(fieldName, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(_screenObj);
			return (Component)((obj is Component) ? obj : null);
		}
		catch
		{
			return null;
		}
	}
}
