using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Text;
using Accessibility;
using PlagueIncAccess.Menu;
using PlagueIncAccess.Plugin.Binders;
using UnityEngine;

namespace PlagueIncAccess.ScenarioCreator;

public static class SCScreenRouter
{
	private const BindingFlags BF = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

	private static readonly Dictionary<string, string> Titles = new Dictionary<string, string>(StringComparer.Ordinal)
	{
		{ "CTitleScreen", "Scenario creator" },
		{ "CScenarioScreen", "Scenario" },
		{ "CGameScreen", "Screen" },
		{ "CHUDScreen", "Editor" },
		{ "CDiseaseScreen", "Disease" },
		{ "CSymptomsScreen", "Symptoms" },
		{ "CTransmissionScreen", "Transmissions" },
		{ "CAbilitiesScreen", "Abilities" },
				{ "CWorldScreen", "Country data" },
		{ "CBaseCountryScreen", "Country data" },
		{ "CAirRoutesScreen", "Air routes" },
		{ "CSeaRoutesScreen", "Sea routes" },
		{ "CEventScreen", "Events" },
		{ "CEditEventScreen", "Edit event" },
		{ "CEventAdvancedSubscreen", "Advanced event" },
		{ "COptionsScreen", "Options" },
		{ "CHelpScreen", "Help" },
		{ "CTermsScreen", "Terms" },
		{ "CContactUsScreen", "Contact us" },
		{ "CTranslationScreen", "Translations" },
		{ "LoadScenarioScreen", "Load scenario" },
		{ "SaveScenarioScreen", "Save scenario" },
		{ "ImportScenarioScreen", "Import from the Steam Workshop" },
		{ "PublishScenarioScreen", "Publish scenario" },
		{ "BaseScenarioScreen", "Scenario file" },
		{ "ButtonSelectScreen", "Choose an option" },
		{ "CSimpleBindingScreen", "Settings" },
		{ "CSideBar", "Sidebar" },
		{ "CTaskbar", "Taskbar" },
		{ "CNewScenarioOverlay", "New scenario" },
		{ "CDiseaseSelectOverlay", "Choose a disease" },
		{ "CImportActionOverlay", "Import actions" },
		{ "CNewsOverlay", "News" },
		{ "CPrivacyOverlay", "Privacy" },
		{ "CSteamErrorOverlay", "Steam error" },
		{ "CEditorOverlay", "Editor" },
		{ "CBaseTriggerOverlay", "Trigger" },
		{ "CEventTriggerOverlay", "Which events have or have not happened" },
		{ "CTechTriggerOverlay", "Which traits are or are not evolved" },
		{ "ConditionEditorOverlay", "Edit condition" },
		{ "ExpressionEditorOverlay", "Edit expression" },
		{ "OutcomeExpressionEditorOverlay", "Edit outcome" },
		{ "VariableSelectOverlay", "Choose a variable" },
		{ "EventDefaultsOverlay", "Default events" },
		{ "GameItemCreateNewOverlay", "Create new" },
		{ "GameItemRenameOverlay", "Rename" },
		{ "HandleEditorOverlay", "Edit handle" },
		{ "InformationOverlay", "Information" },
		{ "LoadingModalOverlay", "Loading" },
		{ "ConfirmationModal", "Confirm" },
		{ "ErrorModal", "Message" },
		{ "MessageModal", "Message" },
		{ "StatusModal", "Status" },
		{ "RejectionModal", "Rejected" },
		{ "CommentModal", "Comment" },
		{ "ChangeVisibilityModal", "Change visibility" }
	};

	private static readonly Dictionary<string, Func<IScreenBinder>> Specific = new Dictionary<string, Func<IScreenBinder>>(StringComparer.Ordinal)
	{
		{
			"LoadScenarioScreen",
			() => new SCFilesBinder("LoadScenarioScreen", "Load scenario")
		},
		{
			"SaveScenarioScreen",
			() => new SCFilesBinder("SaveScenarioScreen", "Save scenario")
		},
		{
			"PublishScenarioScreen",
			() => new SCFilesBinder("PublishScenarioScreen", "Publish on the Steam Workshop")
		},
		{
			"CEventScreen",
			() => new SCEventsBinder("CEventScreen", "Events")
		},
		{
			"ConditionEditorOverlay",
			() => new SCConditionBinder("ConditionEditorOverlay", "Conditions for an outcome")
		},
		{
			"ExpressionEditorOverlay",
			() => new SCExpressionBinder("ExpressionEditorOverlay", "Edit condition")
		},
		{
			"OutcomeExpressionEditorOverlay",
			() => new SCExpressionBinder("OutcomeExpressionEditorOverlay", "Edit outcome")
		},
		{
			"VariableSelectOverlay",
			() => new SCVariableBinder("VariableSelectOverlay", "Choose what to use")
		},
		{
			"CNewScenarioOverlay",
			() => new SCNewScenarioBinder()
		},
		{
			"ConfirmationModal",
			() => new SCModalBinder("ConfirmationModal", "Confirm")
		},
		{
			"ErrorModal",
			() => new SCModalBinder("ErrorModal", "Message")
		},
		{
			"MessageModal",
			() => new SCModalBinder("MessageModal", "Message")
		},
		{
			"StatusModal",
			() => new SCModalBinder("StatusModal", "Status")
		},
		{
			"RejectionModal",
			() => new SCModalBinder("RejectionModal", "Rejected")
		},
		{
			"CommentModal",
			() => new SCModalBinder("CommentModal", "Comment")
		},
		{
			"AppendOverwriteModal",
			() => new SCModalBinder("AppendOverwriteModal", "Append or overwrite")
		}
	};

	private static AccessibilityCore s_core;

	private static MonoBehaviour s_modal;

	private static IScreenBinder s_bound;

	private static string s_boundName;

	private static int s_generation;

	public static void Attach(AccessibilityCore core)
	{
		s_core = core;
	}

	public static void Rebind(string reason)
	{
		s_boundName = null;
		OnScreenChanged(reason);
	}

	public static void OnModalShown(MonoBehaviour modal)
	{
		s_modal = modal;
		SCAppMenu.Close();
		Rebind("modal shown");
	}

	public static void OnModalHidden(MonoBehaviour modal)
	{
		if (s_modal == modal)
		{
			s_modal = null;
			Rebind("modal closed");
		}
	}

	public static void OnScreenChanged(string reason)
	{
		if (s_core != null && !SCAppMenu.IsOpen)
		{
			int generation = ++s_generation;
			AccessibilityHost.RunNextFrame(delegate
			{
				Rebind(generation, reason, 0, force: false);
			});
		}
	}

	private static void Rebind(int generation, string reason, int attempt, bool force)
	{
		if (s_core == null || generation != s_generation)
		{
			return;
		}
		try
		{
			MonoBehaviour monoBehaviour = CurrentSurface();
			if (monoBehaviour == null)
			{
				if (attempt < 3)
				{
					AccessibilityMgr.RunAfterDelay(0.15f, delegate
					{
						Rebind(generation, reason, attempt + 1, force);
					});
				}
				else
				{
					PIALog.Info("SCScreenRouter: no active screen after " + reason + ".");
				}
				return;
			}
			string name = monoBehaviour.GetType().Name;
			if (!force && s_bound != null && name == s_boundName)
			{
				PIALog.Info("SCScreenRouter: " + name + " already bound, ignoring " + reason + ".");
				return;
			}
			string title = TitleFor(monoBehaviour, name);
			DeselectUIInput();
			IScreenBinder screenBinder3 = BinderFor(monoBehaviour.GetType(), name, title);
			Unbind();
			screenBinder3.Bind(s_core, monoBehaviour);
			s_bound = screenBinder3;
			s_boundName = name;
			PIALog.Info("SCScreenRouter: bound " + name + " as '" + title + "' via " + screenBinder3.GetType().Name + " (" + reason + ")");
			LogItems(title);
			if (attempt != 0)
			{
				return;
			}
			AccessibilityMgr.RunAfterDelay(0.3f, delegate
			{
				if (generation == s_generation && s_bound != null)
				{
					try
					{
						s_bound.Refresh();
						LogItems(title + " (settled)");
					}
					catch (Exception e)
					{
						AccessibilityUtils.LogFatalError(e);
					}
				}
			});
		}
		catch (Exception e2)
		{
			AccessibilityUtils.LogFatalError(e2);
		}
	}

	private static void LogItems(string title)
	{
		try
		{
			AccessibleScreen accessibleScreen = s_core?.ActiveScreen;
			if (accessibleScreen == null)
			{
				return;
			}
			StringBuilder stringBuilder = new StringBuilder("SCScreenRouter items [" + title + "]:");
			for (int i = 0; i < accessibleScreen.ItemCount; i++)
			{
				AccessibleItem itemAt = accessibleScreen.GetItemAt(i);
				if (itemAt != null)
				{
					stringBuilder.Append($" [{i}]'{itemAt.Label}' role={itemAt.Role}");
				}
			}
			PIALog.Info(stringBuilder.ToString());
		}
		catch (Exception e)
		{
			AccessibilityUtils.LogFatalError(e);
		}
	}

	private static void DeselectUIInput()
	{
		try
		{
			PropertyInfo propertyInfo = TypeCache.Resolve("UIInput")?.GetProperty("selection", BindingFlags.Static | BindingFlags.Public);
			if (propertyInfo != null && propertyInfo.GetValue(null, null) != null)
			{
				propertyInfo.SetValue(null, null, null);
				PIALog.Info("SCScreenRouter: cleared a stale text field focus.");
			}
		}
		catch (Exception e)
		{
			AccessibilityUtils.LogFatalError(e);
		}
	}

	private static void Unbind()
	{
		try
		{
			s_bound?.Unbind();
		}
		catch (Exception e)
		{
			AccessibilityUtils.LogFatalError(e);
		}
		s_bound = null;
		s_boundName = null;
	}

	private static MonoBehaviour CurrentSurface()
	{
		if (s_modal != null && s_modal.gameObject.activeInHierarchy)
		{
			return s_modal;
		}
		object obj = UIManager();
		if (obj == null)
		{
			return null;
		}
		MonoBehaviour monoBehaviour = NewestVisibleOverlay(obj);
		if (monoBehaviour != null)
		{
			return monoBehaviour;
		}
		try
		{
			object obj2 = obj.GetType().GetMethod("GetCurrentScreen", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.Invoke(obj, null) ?? ReflCache.ReadMember(obj, "currentScreen");
			MonoBehaviour monoBehaviour2 = (MonoBehaviour)((obj2 is MonoBehaviour) ? obj2 : null);
			if (monoBehaviour2 != null && monoBehaviour2.gameObject.activeInHierarchy)
			{
				return monoBehaviour2;
			}
		}
		catch (Exception e)
		{
			AccessibilityUtils.LogFatalError(e);
		}
		return null;
	}

	private static MonoBehaviour NewestVisibleOverlay(object uiManager)
	{
		try
		{
			if (!(ReflCache.ReadMember(uiManager, "currentOverlays") is IEnumerable enumerable))
			{
				return null;
			}
			MonoBehaviour result = null;
			foreach (object item in enumerable)
			{
				MonoBehaviour monoBehaviour = (MonoBehaviour)((item is MonoBehaviour) ? item : null);
				if (!(monoBehaviour == null) && monoBehaviour.gameObject.activeInHierarchy && !IsChrome(monoBehaviour.GetType().Name))
				{
					result = monoBehaviour;
				}
			}
			return result;
		}
		catch
		{
			return null;
		}
	}

	private static IScreenBinder BinderFor(Type type, string name, string title)
	{
		if (Specific.TryGetValue(name, out Func<IScreenBinder> specific))
		{
			return specific();
		}
		HashSet<string> bases = SCFormReader.NamesOf(type);
		if (bases.Contains("CBaseCountryScreen"))
		{
			return new SCCountryBinder(name, title);
		}
		if (bases.Contains("CGovActionsBase"))
		{
			return new SCActionsBinder(name, title);
		}
		if (bases.Contains("TechManagementScreen"))
		{
			return new SCTraitsBinder(name, title);
		}
		return new SCFormBinder(name, title);
	}

	public static bool IsOverlay(MonoBehaviour screen)
	{
		return screen != null && NewestVisibleOverlay(UIManager()) == screen;
	}

	public static void Show(string overlay)
	{
		object manager = UIManager();
		manager.GetType().GetMethod("ShowOverlay", new Type[2] { typeof(string), typeof(float) }).Invoke(manager, new object[2] { overlay, -1f });
	}

	public static void Hide(MonoBehaviour overlay)
	{
		object manager = UIManager();
		foreach (MethodInfo method in manager.GetType().GetMethods(BF))
		{
			ParameterInfo[] parameters = method.GetParameters();
			if (method.Name == "HideOverlay" && parameters.Length == 2 && parameters[0].ParameterType != typeof(string))
			{
				method.Invoke(manager, new object[2] { overlay, -1f });
				return;
			}
		}
	}

	private static bool IsChrome(string typeName)
	{
		if (!string.Equals(typeName, "CTaskbar", StringComparison.OrdinalIgnoreCase))
		{
			return string.Equals(typeName, "CSideBar", StringComparison.OrdinalIgnoreCase);
		}
		return true;
	}

	private static string TitleFor(MonoBehaviour screen, string typeName)
	{
		if (Titles.TryGetValue(typeName, out var value))
		{
			return value;
		}
		try
		{
			string name = screen.gameObject.name;
			if (!string.IsNullOrEmpty(name))
			{
				string human = Humanise(name);
				human = human.Replace("Gov Actions", "Government actions,");
				return human.EndsWith(" Panel") ? human.Substring(0, human.Length - 6) : human;
			}
		}
		catch
		{
		}
		return Humanise(typeName);
	}

	private static string Humanise(string raw)
	{
		if (string.IsNullOrEmpty(raw))
		{
			return "Screen";
		}
		string text = raw.Replace('_', ' ').Replace('-', ' ').Trim();
		StringBuilder stringBuilder = new StringBuilder(text.Length + 8);
		for (int i = 0; i < text.Length; i++)
		{
			char c = text[i];
			if (i > 0 && char.IsUpper(c) && !char.IsUpper(text[i - 1]) && text[i - 1] != ' ')
			{
				stringBuilder.Append(' ');
			}
			stringBuilder.Append(c);
		}
		string text2 = stringBuilder.ToString().Trim();
		if (text2.Length == 0)
		{
			return "Screen";
		}
		return char.ToUpperInvariant(text2[0]) + text2.Substring(1);
	}

	private static object UIManager()
	{
		try
		{
			return TypeCache.Resolve("CUIManager")?.GetField("instance", BindingFlags.Static | BindingFlags.Public)?.GetValue(null);
		}
		catch
		{
			return null;
		}
	}
}
