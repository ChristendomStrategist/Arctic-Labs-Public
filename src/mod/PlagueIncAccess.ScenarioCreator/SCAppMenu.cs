using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using PlagueIncAccess.Input;
using PlagueIncAccess.Menu;
using PlagueIncAccess.Plugin;
using PlagueIncAccess.Plugin.Binders;
using PlagueIncAccess.Speech;
using UnityEngine;

namespace PlagueIncAccess.ScenarioCreator;

public static class SCAppMenu
{
	private static readonly (string label, string method, string description)[] Commands = new(string, string, string)[4]
	{
		("Save scenario", "SaveScenario", "Saves the scenario. The first save asks for a name."),
		("New scenario", "NewScenario", "Starts a new scenario. You are asked to confirm if the current one has unsaved changes."),
		("Back to the start menu", "BackToStartMenu", "Leaves the editor and returns to the scenario creator's title screen."),
		("Quit the scenario creator", "CloseApplication", "Closes the scenario creator.")
	};

	private static AccessibilityCore s_core;

	private static AccessibleScreen s_menu;

	private static bool s_open;

	private static readonly (string field, string group)[] Sections = new(string, string)[5]
	{
		("scenarioButton", "Scenario"),
		("diseaseSection", "Disease"),
		("worldSection", "World"),
		("governmentSection", "Government actions"),
		("eventsSection", "Events")
	};

	public static bool IsOpen => s_open;

	public static void Attach(AccessibilityCore core)
	{
		s_core = core;
	}

	public static void Toggle()
	{
		if (s_open)
		{
			Close();
		}
		else
		{
			Open();
		}
	}

	public static void Open()
	{
		if (s_core == null)
		{
			return;
		}
		object obj = TabManager();
		if (obj == null)
		{
			s_core.Output("The scenario creator menu is not available yet.", SpeechPriority.Critical, null, interrupt: true);
			return;
		}
		s_menu = new AccessibleScreen("Scenario creator menu", s_core.Speech, s_core.Input);
		s_menu.Context.Bind(273, LogicalAction.MovePrev);
		s_menu.Context.Bind(274, LogicalAction.MoveNext);
		s_menu.Context.Bind(13, LogicalAction.Activate);
		s_menu.Context.Bind(271, LogicalAction.Activate);
		s_menu.Context.Bind(32, LogicalAction.ReadContext);
		s_menu.Context.BindShift(32, LogicalAction.ReadCurrent);
		s_menu.Context.Bind(8, LogicalAction.Back);
		s_menu.Context.Bind(27, LogicalAction.Back);
		s_menu.BackAction = Close;
		AddSidebarDestinations();
		s_menu.AddItem(new AccessibleItem("File", ItemRole.GroupHeader));
		(string, string, string)[] commands = Commands;
		for (int i = 0; i < commands.Length; i++)
		{
			var (label, text, description) = commands[i];
			bool saving = text == "SaveScenario";
			// With no scenario open the game's own save screen breaks.
			if (!saving || GameRef.Bool(GameRef.Static("ScenarioCreatorAPI", "Instance"), "scenarioCreated"))
			{
				AddCommand(obj, label, text, description);
			}
			if (saving && GameRef.Bool(GameRef.Static("ScenarioCreatorAPI", "Instance"), "scenarioCreated"))
			{
				AddOverlayCommand("Save under another name", "Save_Overlay", "Saves a copy with a new name, or over another saved scenario.");
			}
			if (saving)
			{
				AddOverlayCommand("Load scenario", "Load_Overlay", "Opens the list of saved scenarios. Choose one, then Load.");
			}
			if (text == "NewScenario")
			{
				AddOverlayCommand("Import from the Steam Workshop", "Import_Scenario_Overlay", "Copies a scenario you subscribe to into your own files, to edit it.");
				AddOverlayCommand("Publish", "Publish_Overlay", "Shares a saved scenario on the Steam Workshop, or updates one you shared.");
			}
			if (text == "BackToStartMenu")
			{
				AddPlayGameCommand();
			}
		}
		s_menu.AddItem(new AccessibleItem("Settings and help", ItemRole.GroupHeader));
		AddOverlayCommand("Options", "Options_Overlay", "Language, sound and screen settings.");
		AddOverlayCommand("Scenario creator guide", "Help_Overlay", "The game's own guide to making scenarios.");
		AddOverlayCommand("Contact the developers", "Contact_Overlay", "Report a problem to Ndemic Creations.");
		AddOverlayCommand("Terms and conditions", "T&C_Overlay", "The terms for sharing scenarios.");
		if (s_menu.ItemCount == 0)
		{
			s_core.Output("The scenario creator menu has nothing available right now.", SpeechPriority.Critical, null, interrupt: true);
			s_menu = null;
			return;
		}
		s_open = true;
		s_core.SetActiveScreen(s_menu);
		s_core.Output("Scenario creator menu. Go to for the editors, File for saving and loading. Up and Down arrows choose, Enter runs it, Escape closes.", SpeechPriority.Critical, null, interrupt: true);
		PIALog.Info("SCAppMenu: opened with " + s_menu.ItemCount + " command(s).");
	}

	public static void Close()
	{
		if (s_open)
		{
			s_open = false;
			s_menu = null;
			PIALog.Info("SCAppMenu: closed, returning to the screen underneath.");
			SCScreenRouter.Rebind("app menu closed");
		}
	}

	private static void AddCommand(object tabManager, string label, string methodName, string description)
	{
		MethodInfo method;
		try
		{
			method = tabManager.GetType().GetMethod(methodName, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic, null, Type.EmptyTypes, null);
		}
		catch
		{
			method = null;
		}
		if (method == null)
		{
			PIALog.Info("SCAppMenu: TabManager." + methodName + "() not found, omitting '" + label + "'.");
		}
		else
		{
			s_menu.AddItem(new AccessibleItem(label, ItemRole.Button, delegate
			{
				Run(tabManager, method, label);
			})
			{
				Description = description
			});
		}
	}

	private static void AddPlayGameCommand()
	{
		s_menu.AddItem(new AccessibleItem("Play Plague Inc", ItemRole.Button, PlayGame)
		{
			Description = "Launches the main game and opens its custom scenarios screen. The scenario creator stays open."
		});
	}

	private static void PlayGame()
	{
		s_open = false;
		s_menu = null;
		try
		{
			if (Process.GetProcessesByName("PlagueIncEvolved").Length != 0)
			{
				s_core?.Output("Plague Inc is already running. Switch to it with Alt Tab.", SpeechPriority.Critical, null, interrupt: true);
			}
			else
			{
				string text = FindGameExe();
				if (string.IsNullOrEmpty(text))
				{
					s_core?.Output("Could not find Plague Inc next to the scenario creator.", SpeechPriority.Critical, null, interrupt: true);
				}
				else
				{
					Process process = new Process();
					process.StartInfo.FileName = text;
					process.StartInfo.Arguments = "OpenScreen-CMainMenuScreen:CMainCustomSubScreen";
					process.StartInfo.WorkingDirectory = Path.GetDirectoryName(text);
					process.StartInfo.UseShellExecute = false;
					// Steam only lets the game start by itself when it knows which game it is.
					foreach (string name in new string[2] { "SteamAppId", "SteamGameId" })
					{
						if (string.IsNullOrEmpty(Environment.GetEnvironmentVariable(name)))
						{
							process.StartInfo.EnvironmentVariables[name] = "246620";
						}
					}
					process.Start();
					s_core?.Output("Starting Plague Inc. The scenario creator stays open.", SpeechPriority.Critical, null, interrupt: true);
					PIALog.Info("SCAppMenu: launched " + text);
				}
			}
		}
		catch (Exception ex)
		{
			AccessibilityUtils.LogFatalError(ex);
			s_core?.Output("Plague Inc could not be started: " + ex.Message, SpeechPriority.Critical, null, interrupt: true);
		}
		SCScreenRouter.Rebind("after Play Plague Inc");
	}

	private static string FindGameExe()
	{
		try
		{
			string directoryName = Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location);
			for (int i = 0; i < 5; i++)
			{
				if (string.IsNullOrEmpty(directoryName))
				{
					break;
				}
				string text = Path.Combine(directoryName, "PlagueIncEvolved.exe");
				if (File.Exists(text))
				{
					return text;
				}
				directoryName = Path.GetDirectoryName(directoryName);
			}
			string text2 = Path.Combine(Directory.GetCurrentDirectory(), "PlagueIncEvolved.exe");
			return File.Exists(text2) ? text2 : null;
		}
		catch
		{
			return null;
		}
	}

	private static void AddSidebarDestinations()
	{
		object obj = SideBar();
		if (obj == null)
		{
			PIALog.Info("SCAppMenu: no sidebar yet, so no destinations to offer.");
			return;
		}
		bool flag = false;
		(string, string)[] sections = Sections;
		for (int i = 0; i < sections.Length; i++)
		{
			(string, string) tuple = sections[i];
			string item = tuple.Item1;
			string item2 = tuple.Item2;
			GameObject gameObject = SectionObject(obj, item);
			if (gameObject == null || !gameObject.activeInHierarchy)
			{
				continue;
			}
			List<KeyValuePair<string, Component>> list = new List<KeyValuePair<string, Component>>();
			CollectButtons(gameObject.transform, list);
			if (list.Count == 0)
			{
				continue;
			}
			if (!flag)
			{
				s_menu.AddItem(new AccessibleItem("Go to", ItemRole.GroupHeader));
				flag = true;
			}
			// The numbers fold the section on screen.
			list.RemoveAll(entry => int.TryParse(entry.Key, out _));
			foreach (KeyValuePair<string, Component> item3 in list)
			{
				Component captured = item3.Value;
				string label = item3.Key;
				s_menu.AddItem(new AccessibleItem((list.Count == 1) ? item2 : (item2 + ": " + label), ItemRole.Button, delegate
				{
					GoTo(captured, label);
				})
				{
					Description = "Opens the " + item2 + " editor."
				});
			}
		}
		if (!flag)
		{
			PIALog.Info("SCAppMenu: sidebar present but no active sections — no scenario open yet.");
		}
	}

	private static void GoTo(Component button, string label)
	{
		s_open = false;
		s_menu = null;
		try
		{
			s_core?.Output(label + ".", SpeechPriority.Critical, null, interrupt: true);
			NguiClick.Click(button);
		}
		catch (Exception e)
		{
			AccessibilityUtils.LogFatalError(e);
		}
		SCScreenRouter.Rebind("went to " + label);
	}

	private static void CollectButtons(Transform t, List<KeyValuePair<string, Component>> outp)
	{
		if (t == null || !t.gameObject.activeSelf)
		{
			return;
		}
		Component component = t.GetComponent("UIButton") ?? t.GetComponent("UIImageButton");
		if (component != null)
		{
			string text = FirstLabel(t, 3);
			outp.Add(new KeyValuePair<string, Component>(string.IsNullOrEmpty(text) ? t.gameObject.name : text.Trim(), component));
			return;
		}
		for (int i = 0; i < t.childCount; i++)
		{
			CollectButtons(t.GetChild(i), outp);
		}
	}

	private static string FirstLabel(Transform t, int depth)
	{
		if (t == null || depth < 0 || !t.gameObject.activeSelf)
		{
			return null;
		}
		Component component = t.GetComponent("UILabel");
		if (component != null)
		{
			string text = component.GetType().GetProperty("text")?.GetValue(component, null) as string;
			if (!string.IsNullOrEmpty(text))
			{
				return text;
			}
		}
		for (int i = 0; i < t.childCount; i++)
		{
			string text2 = FirstLabel(t.GetChild(i), depth - 1);
			if (!string.IsNullOrEmpty(text2))
			{
				return text2;
			}
		}
		return null;
	}

	private static GameObject SectionObject(object sidebar, string fieldName)
	{
		try
		{
			object obj = sidebar.GetType().GetField(fieldName, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(sidebar);
			return (GameObject)((obj is GameObject) ? obj : null);
		}
		catch
		{
			return null;
		}
	}

	private static object SideBar()
	{
		try
		{
			Type type = TypeCache.Resolve("CSideBar");
			object obj = type?.GetField("instance", BindingFlags.Static | BindingFlags.Public)?.GetValue(null);
			if (obj != null)
			{
				return obj;
			}
			return (type == null) ? null : PlagueIncAccess.SceneFind.First(type);
		}
		catch
		{
			return null;
		}
	}

	private static void AddOverlayCommand(string label, string overlayName, string description)
	{
		s_menu.AddItem(new AccessibleItem(label, ItemRole.Button, delegate
		{
			s_open = false;
			s_menu = null;
			try
			{
				s_core?.Output(label + ".", SpeechPriority.Critical, null, interrupt: true);
				object obj = UIManager();
				MethodInfo methodInfo = obj?.GetType().GetMethod("ShowOverlay", BindingFlags.Instance | BindingFlags.Public, null, new Type[2]
				{
					typeof(string),
					typeof(float)
				}, null);
				if (methodInfo == null)
				{
					s_core?.Output(label + " is not available in this build.", SpeechPriority.Critical, null, interrupt: true);
				}
				else
				{
					methodInfo.Invoke(obj, new object[2] { overlayName, -1f });
				}
			}
			catch (Exception e)
			{
				AccessibilityUtils.LogFatalError(e);
				s_core?.Output(label + " failed.", SpeechPriority.Critical, null, interrupt: true);
			}
			SCScreenRouter.Rebind("after " + label);
		})
		{
			Description = description
		});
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

	private static void Run(object tabManager, MethodInfo method, string label)
	{
		s_open = false;
		s_menu = null;
		try
		{
			s_core?.Output(label + ".", SpeechPriority.Critical, null, interrupt: true);
			method.Invoke(tabManager, null);
		}
		catch (Exception e)
		{
			AccessibilityUtils.LogFatalError(e);
			s_core?.Output(label + " failed.", SpeechPriority.Critical, null, interrupt: true);
		}
		SCScreenRouter.Rebind("after " + label);
	}

	private static object TabManager()
	{
		try
		{
			Type type = TypeCache.Resolve("TabManager");
			object obj = type?.GetField("instance", BindingFlags.Static | BindingFlags.Public)?.GetValue(null);
			if (obj != null)
			{
				return obj;
			}
			return (type == null) ? null : PlagueIncAccess.SceneFind.First(type);
		}
		catch
		{
			return null;
		}
	}
}
