using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Text;
using Accessibility;
using PlagueIncAccess.Plugin.Binders;
using UnityEngine;

namespace PlagueIncAccess.Windowless;

public sealed class WindowlessMainMenuScreen : WindowlessScreen
{
	private struct Gate
	{
		public bool Ok;

		public string Reason;

		public static Gate Yes()
		{
			Gate result = default(Gate);
			result.Ok = true;
			result.Reason = null;
			return result;
		}

		public static Gate No(string why)
		{
			Gate result = default(Gate);
			result.Ok = false;
			result.Reason = why;
			return result;
		}
	}

	private sealed class MenuAction
	{
		public string Label;

		public string What;

		public Func<Gate> Available;

		public Func<string> Note;

		public Action Run;

		public bool Navigates;
	}

	private const BindingFlags BF = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

	private const BindingFlags SF = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;

	private const string StartCategoryFallback = "Start";

	private readonly List<MenuAction> _actions = new List<MenuAction>();

	public override string Title => "Main menu";

	public WindowlessMainMenuScreen()
	{
		_actions.Add(new MenuAction
		{
			Label = "New game",
			What = "Opens the game type list: classic, speed run, official scenarios, custom scenarios, tutorial and the Cure.",
			Available = () => Gate.Yes(),
			Navigates = true,
			Run = delegate
			{
				InvokeOnStartSub("SinglePlayer");
			}
		});
		_actions.Add(new MenuAction
		{
			Label = "Continue a saved game",
			What = "Opens the load screen and lists your saved games.",
			Available = () => (SavedGameCount() != 0) ? Gate.Yes() : Gate.No("you have no saved games"),
			Note = delegate
			{
				int num = SavedGameCount();
				if (num < 0)
				{
					return "The save list could not be read; the screen may be empty.";
				}
				string text = LastSaveSummary();
				string text2 = num + ((num == 1) ? " saved game." : " saved games.");
				return (!string.IsNullOrEmpty(text)) ? (text2 + " Most recent: " + text + ".") : text2;
			},
			Navigates = true,
			Run = delegate
			{
				InvokeOnStartSub("Load");
			}
		});
		_actions.Add(new MenuAction
		{
			Label = "Multiplayer",
			What = "Opens the multiplayer lobby browser. Needs a working internet connection and an up to date game.",
			Available = MultiplayerGate,
			Navigates = true,
			Run = delegate
			{
				InvokeOnStartSub("MultiPlayer");
			}
		});
		_actions.Add(new MenuAction
		{
			Label = "The Cure",
			What = "Starts the Cure campaign, where you fight an outbreak instead of spreading one.",
			Available = () => DlcGate("HasCureDLC", "The Cure"),
			Navigates = false,
			Run = delegate
			{
				InvokeOnMenuScreen("JumpToCureGame");
			}
		});
		_actions.Add(new MenuAction
		{
			Label = "Xenolith",
			What = "Starts a new game with the Xenolith disease preselected.",
			Available = () => DlcGate("HasXenolithDLC", "Xenolith"),
			Navigates = false,
			Run = delegate
			{
				InvokeOnMenuScreen("JumpToXenolithGame");
			}
		});
		_actions.Add(new MenuAction
		{
			Label = "Leaderboards and statistics",
			What = "Opens the leaderboards and statistics chooser.",
			Available = () => Gate.Yes(),
			Navigates = true,
			Run = delegate
			{
				InvokeOnStartSub("Leaderboard");
			}
		});
		_actions.Add(new MenuAction
		{
			Label = "Achievements",
			What = "This build never opens its achievements page — the game hides that tab. Your achievements still unlock normally and are announced when they do. To read them, press Control Shift Tab during a game to reach the achievements view, or open the Steam overlay with Shift Tab.",
			Available = () => Gate.No("the game hides this page; Control Shift Tab in a game lists them"),
			Navigates = false,
			Run = null
		});
		_actions.Add(new MenuAction
		{
			Label = "Scenario creator",
			What = "Asks for confirmation, then launches the separate Scenario Creator application. PIE Access reads it too, and F10 opens its menu.",
			Available = () => Gate.Yes(),
			Navigates = false,
			Run = delegate
			{
				InvokeOnStartSub("ScenarioCreator");
			}
		});
		_actions.Add(new MenuAction
		{
			Label = "Help and info",
			What = "Opens how to play, credits, licences, privacy policy, report a bug, and the game version.",
			Available = () => Gate.Yes(),
			Navigates = true,
			Run = OpenHelpAndInfo
		});
		_actions.Add(new MenuAction
		{
			Label = "Options",
			What = "Opens settings: accessibility, audio, controls, gameplay and video.",
			Available = () => Gate.Yes(),
			Navigates = true,
			Run = delegate
			{
				InvokeOnStartSub("Options");
			}
		});
		_actions.Add(new MenuAction
		{
			Label = "Quit",
			What = "Asks for confirmation, then closes Plague Inc.",
			Available = () => Gate.Yes(),
			Navigates = false,
			Run = delegate
			{
				InvokeOnStartSub("Quit");
			}
		});
	}

	protected override void BuildRows(List<ModelRow> rows)
	{
		foreach (MenuAction action in _actions)
		{
			MenuAction a = action;
			Gate gate = Evaluate(a);
			string label = (gate.Ok ? a.Label : (a.Label + ", unavailable, " + (gate.Reason ?? "not available right now")));
			rows.Add(new ModelRow
			{
				Label = label,
				Tag = a,
				Detail = () => Describe(a),
				Commit = delegate
				{
					Commit(a);
				}
			});
		}
	}

	public string Header()
	{
		int count = base.Count;
		if (count != 0)
		{
			return "Main menu. " + count + ((count == 1) ? " option." : " options.");
		}
		return "Main menu. Nothing available.";
	}

	private static Gate Evaluate(MenuAction a)
	{
		if (a.Available == null)
		{
			return Gate.Yes();
		}
		try
		{
			return a.Available();
		}
		catch (Exception e)
		{
			PIALog.Error("WindowlessMainMenu gate " + a.Label, e);
			return Gate.Yes();
		}
	}

	private static string Describe(MenuAction a)
	{
		StringBuilder stringBuilder = new StringBuilder();
		stringBuilder.Append(a.Label).Append(". ");
		Gate gate = Evaluate(a);
		if (!gate.Ok)
		{
			stringBuilder.Append("Unavailable: ").Append(gate.Reason ?? "not available right now").Append(". ");
		}
		if (!string.IsNullOrEmpty(a.What))
		{
			stringBuilder.Append(a.What);
		}
		if (a.Note != null)
		{
			string value = null;
			try
			{
				value = a.Note();
			}
			catch
			{
			}
			if (!string.IsNullOrEmpty(value))
			{
				stringBuilder.Append(' ');
				stringBuilder.Append(value);
			}
		}
		return stringBuilder.ToString();
	}

	private void Commit(MenuAction a)
	{
		Gate gate = Evaluate(a);
		if (!gate.Ok)
		{
			Say(a.Label + " is unavailable. " + (gate.Reason ?? "It cannot be used right now") + ".", interrupt: true);
			return;
		}
		if (a.Run == null)
		{
			Say(a.Label + " cannot be opened from here.", interrupt: true);
			return;
		}
		object startBefore = (a.Navigates ? StartSub() : null);
		try
		{
			a.Run();
		}
		catch (Exception e)
		{
			AccessibilityUtils.LogFatalError(e);
			Say(a.Label + " failed.", interrupt: true);
			return;
		}
		if (a.Navigates && StillOnStartScreen(startBefore))
		{
			Say(a.Label + " did not open.", interrupt: true);
		}
	}

	private void OpenHelpAndInfo()
	{
		object obj = FindSubScreenByType("CMainAboutSubScreen") ?? FindSubScreenByType("CMainHelpSubScreen");
		if (obj == null)
		{
			Say("Help and info is not reachable.", interrupt: true);
		}
		else
		{
			NavigateTo(obj);
		}
	}

	private void NavigateTo(object targetSub)
	{
		object obj = CUI();
		object obj2 = MenuScreen();
		if (obj == null || obj2 == null)
		{
			Say("The menu is not ready yet.", interrupt: true);
			return;
		}
		try
		{
			Invoke0(obj, "SaveBreadcrumbCurrent");
		}
		catch
		{
		}
		try
		{
			MethodInfo method = obj2.GetType().GetMethod("HideSubScreen", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic, null, new Type[1] { typeof(string) }, null);
			if (method != null)
			{
				method.Invoke(obj2, new object[1] { StartCategory() });
			}
		}
		catch
		{
		}
		MethodInfo method2 = obj.GetType().GetMethod("SetSubScreen", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
		if (method2 == null)
		{
			Say("The menu is not reachable.", interrupt: true);
			return;
		}
		method2.Invoke(obj, new object[1] { targetSub });
	}

	private static object SavesObj()
	{
		try
		{
			Type type = TypeCache.Resolve("CGameManager");
			if (type == null)
			{
				return null;
			}
			return type.GetField("saves", BindingFlags.Static | BindingFlags.Public)?.GetValue(null) ?? type.GetProperty("saves", BindingFlags.Static | BindingFlags.Public)?.GetValue(null, null);
		}
		catch
		{
			return null;
		}
	}

	private static int SavedGameCount()
	{
		try
		{
			object obj = SavesObj();
			if (obj == null)
			{
				return -1;
			}
			MethodInfo method = obj.GetType().GetMethod("GetSavedGames", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic, null, Type.EmptyTypes, null);
			return ((method == null) ? null : (method.Invoke(obj, null) as ICollection))?.Count ?? (-1);
		}
		catch
		{
			return -1;
		}
	}

	private static string LastSaveSummary()
	{
		try
		{
			object obj = SavesObj();
			if (obj == null)
			{
				return null;
			}
			MethodInfo method = obj.GetType().GetMethod("GetLastSave", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic, null, Type.EmptyTypes, null);
			object obj2 = ((method == null) ? null : method.Invoke(obj, null));
			if (obj2 == null)
			{
				return null;
			}
			Type type = obj2.GetType();
			List<string> list = new List<string>();
			string text = type.GetField("diseaseName", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(obj2) as string;
			if (!string.IsNullOrEmpty(text))
			{
				string text2 = null;
				try
				{
					text2 = AccessibilityMgr.LocaliseGameKey(text);
				}
				catch
				{
				}
				list.Add(string.IsNullOrEmpty(text2) ? text : text2);
			}
			object obj4 = type.GetField("gameTurn", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(obj2);
			if (obj4 != null)
			{
				int num = Convert.ToInt32(obj4);
				if (num > 0)
				{
					list.Add("day " + num);
				}
			}
			object obj5 = type.GetField("infectedPercent", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(obj2);
			if (obj5 != null)
			{
				int num2 = Convert.ToInt32(obj5);
				if (num2 > 0)
				{
					list.Add(num2 + "% infected");
				}
			}
			if (type.GetField("date", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(obj2) is DateTime { Year: >2000 } dateTime)
			{
				list.Add(dateTime.ToString("d MMMM yyyy"));
			}
			return (list.Count == 0) ? null : string.Join(", ", list.ToArray());
		}
		catch
		{
			return null;
		}
	}

	private static Gate MultiplayerGate()
	{
		object obj;
		try
		{
			obj = TypeOf("CNetworkManager")?.GetField("network", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(null);
		}
		catch
		{
			obj = null;
		}
		if (!Alive(obj))
		{
			return Gate.No("the online service is not running");
		}
		try
		{
			PropertyInfo property = obj.GetType().GetProperty("IsInternetAvailable", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
			if (property != null && !Convert.ToBoolean(property.GetValue(obj, null)))
			{
				return Gate.No("no internet connection");
			}
		}
		catch
		{
		}
		try
		{
			object obj4 = obj.GetType().GetField("GameNetworkVersion", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(obj);
			object obj5 = TypeOf("CGameManager")?.GetField("multiplayerVersionRequired", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(null);
			if (obj4 != null && obj5 != null && Convert.ToInt32(obj4) < Convert.ToInt32(obj5))
			{
				return Gate.No("this copy of the game is too old for multiplayer, update it");
			}
		}
		catch
		{
		}
		return Gate.Yes();
	}

	private static Gate DlcGate(string hasMethod, string productName)
	{
		try
		{
			MethodInfo methodInfo = GameType("Main")?.GetMethod(hasMethod, BindingFlags.Static | BindingFlags.Public, null, Type.EmptyTypes, null);
			if (methodInfo == null)
			{
				return Gate.Yes();
			}
			return Convert.ToBoolean(methodInfo.Invoke(null, null)) ? Gate.Yes() : Gate.No("you do not own the " + productName + " expansion");
		}
		catch
		{
			return Gate.No("ownership of the " + productName + " expansion could not be checked");
		}
	}

	private static Type TypeOf(string name)
	{
		try
		{
			return TypeCache.Resolve(name);
		}
		catch
		{
			return null;
		}
	}

	private static Type GameType(string name)
	{
		try
		{
			return TypeOf("CMainMenuScreen")?.Assembly.GetType(name, throwOnError: false);
		}
		catch
		{
			return null;
		}
	}

	private static object CUI()
	{
		try
		{
			return TypeOf("CUIManager")?.GetField("instance", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(null);
		}
		catch
		{
			return null;
		}
	}

	private static object MenuScreen()
	{
		object obj = CUI();
		if (obj != null)
		{
			try
			{
				if (obj.GetType().GetField("mGameScreens", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(obj) is IDictionary dictionary)
				{
					foreach (DictionaryEntry item in dictionary)
					{
						if (Alive(item.Value) && item.Value.GetType().Name == "CMainMenuScreen")
						{
							return item.Value;
						}
					}
				}
			}
			catch
			{
			}
			try
			{
				object obj3 = obj.GetType().GetMethod("GetCurrentScreen", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic, null, Type.EmptyTypes, null)?.Invoke(obj, null);
				if (Alive(obj3) && obj3.GetType().Name == "CMainMenuScreen")
				{
					return obj3;
				}
			}
			catch
			{
			}
		}
		return FindInScene("CMainMenuScreen");
	}

	private static object StartSub()
	{
		object obj = MenuScreen();
		if (obj != null)
		{
			try
			{
				object obj2 = obj.GetType().GetField("startSubScreen", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(obj);
				if (Alive(obj2))
				{
					return obj2;
				}
			}
			catch
			{
			}
		}
		return FindInScene("CMainStartSubScreen");
	}

	private static object FindSubScreenByType(string typeName)
	{
		object obj = MenuScreen();
		if (obj == null)
		{
			return null;
		}
		try
		{
			if (!(obj.GetType().GetField("subScreens", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(obj) is IEnumerable enumerable))
			{
				return null;
			}
			foreach (object item in enumerable)
			{
				if (Alive(item) && item.GetType().Name == typeName)
				{
					return item;
				}
			}
		}
		catch
		{
		}
		return null;
	}

	private static object FindInScene(string typeName)
	{
		try
		{
			Type type = TypeOf(typeName);
			if (type == null)
			{
				return null;
			}
			UnityEngine.Object @object = PlagueIncAccess.SceneFind.First(type);
			return (@object == null) ? null : @object;
		}
		catch
		{
			return null;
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

	private void InvokeOnStartSub(string method)
	{
		object obj = StartSub();
		if (obj == null)
		{
			Say("The main menu is not ready yet.", interrupt: true);
		}
		else
		{
			Invoke0(obj, method);
		}
	}

	private void InvokeOnMenuScreen(string method)
	{
		object obj = MenuScreen();
		if (obj == null)
		{
			Say("The main menu is not ready yet.", interrupt: true);
		}
		else
		{
			Invoke0(obj, method);
		}
	}

	private static void Invoke0(object target, string method)
	{
		if (target != null)
		{
			MethodInfo method2 = target.GetType().GetMethod(method, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic, null, Type.EmptyTypes, null);
			if (method2 == null)
			{
				throw new MissingMethodException(target.GetType().Name + "." + method);
			}
			method2.Invoke(target, null);
		}
	}

	private static string StartCategory()
	{
		try
		{
			object obj = StartSub();
			string text = obj?.GetType().GetField("category", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(obj) as string;
			if (!string.IsNullOrEmpty(text))
			{
				return text;
			}
		}
		catch
		{
		}
		return "Start";
	}

	private static bool StillOnStartScreen(object startBefore)
	{
		if (startBefore == null)
		{
			return false;
		}
		object obj = MenuScreen();
		if (obj == null)
		{
			return false;
		}
		try
		{
			if (!(obj.GetType().GetField("currentSubScreen", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(obj) is IDictionary dictionary))
			{
				return false;
			}
			string text = StartCategory();
			if (text == null || !dictionary.Contains(text))
			{
				return false;
			}
			return dictionary[text] == startBefore;
		}
		catch
		{
			return false;
		}
	}
}
