using System;
using System.Reflection;
using Accessibility;
using PlagueIncAccess.Menu;
using PlagueIncAccess.Windowless;
using UnityEngine;

namespace PlagueIncAccess.Plugin.Binders;

public sealed class PlagueEditorBinder : IScreenBinder
{
	private AccessibleScreen _screen;

	private MonoBehaviour _editor;

	private static readonly WindowlessPlagueEditorScreen EditorModel = new WindowlessPlagueEditorScreen();

	private AccessibilityCore _core;

	public string TargetTypeName => "LobbyPlagueEditorUI";

	public void Bind(AccessibilityCore core, MonoBehaviour gameScreen)
	{
		_core = core;
		_editor = gameScreen;
		try
		{
			GameObject gameObject = MpLobbyEnterGuard.ResolveLobbyGameObject();
			if (gameObject != null)
			{
				MpLobbyEnterGuard.Arm(gameObject);
			}
			AccessibilityMgr.RunAfterDelay(0f, delegate
			{
				try
				{
					GameObject gameObject2 = MpLobbyEnterGuard.ResolveLobbyGameObject();
					if (gameObject2 != null)
					{
						MpLobbyEnterGuard.Arm(gameObject2);
					}
				}
				catch (Exception e)
				{
					AccessibilityUtils.LogFatalError(e);
				}
			});
		}
		catch (Exception e2)
		{
			AccessibilityUtils.LogFatalError(e2);
		}
		_screen = new AccessibleScreen("Plague Editor", core.Speech, core.Input);
		DefaultKeyMap.Apply(_screen, gameScreen);
		_screen.BackAction = Finish;
		Rebuild();
		core.SetActiveScreen(_screen);
		// The game only calls the editor open at the end of showing it.
		AccessibleScreen bound = _screen;
		AccessibilityHost.RunNextFrame(delegate
		{
			if (_screen == bound && _screen != null)
			{
				Rebuild();
				_core.Output(EditorModel.Brief(), PlagueIncAccess.Speech.SpeechPriority.UI, null, interrupt: true);
			}
		});
	}

	private static void Finish()
	{
		object lobby = GameRef.Static("MultiplayerLobbyScreen", "instance") ?? SceneFind.First(TypeCache.Resolve("MultiplayerLobbyScreen"));
		GameRef.TryCall(lobby, "FinishEditPlague");
	}

	public void Refresh()
	{
		Rebuild();
	}

	public void Unbind()
	{
		MpLobbyEnterGuard.ScheduleRelease();
		_screen = null;
		_editor = null;
		_core = null;
	}

	private bool TryBuildFromModel()
	{
		try
		{
			if (_core == null || _editor == null)
			{
				return false;
			}
			EditorModel.Attach(_core);
			EditorModel.SetEditor(_editor);
			EditorModel.Refresh();
			if (EditorModel.Count == 0)
			{
				return false;
			}
			foreach (ModelRow row in EditorModel.Rows)
			{
				ModelRow captured = row;
				_screen.AddItem(new AccessibleItem(captured.Label, (captured.Commit == null) ? ItemRole.StaticText : ItemRole.Button)
				{
					Group = captured.Group,
					DescriptionProvider = () => (captured.Detail == null) ? null : captured.Detail(),
					OnActivate = delegate
					{
						if (captured.Commit != null)
						{
							captured.Commit();
							Rebuild();
						}
					}
				});
			}
			return true;
		}
		catch (Exception e)
		{
			AccessibilityUtils.LogFatalError(e);
			return false;
		}
	}

	private void Rebuild()
	{
		if (_screen == null || _editor == null)
		{
			return;
		}
		int focused = _screen.FocusedIndex;
		_screen.ClearItems();
		bool built = TryBuildFromModel();
		if (built)
		{
			_screen.TryFocusIndex(Math.Min(focused, _screen.ItemCount - 1));
		}
		else
		{
			AddLabelItem("Title", "titleLabel");
			AddLabelItem("Unlocks", "unlockedLabel");
			AddLabelItem("Unlock progress", "unlockedPerLabel");
			_screen.AddItem(new AccessibleItem("Slots", ItemRole.GroupHeader));
			AddMenuTab("Disease", "menuDiseaseItem");
			AddMenuTab("Gene 1", "menuGene1Item");
			AddMenuTab("Gene 2", "menuGene2Item");
			AddMenuTab("Gene 3", "menuGene3Item");
			_screen.AddItem(new AccessibleItem("Available options", ItemRole.GroupHeader));
			if (EnumerateGrid() == 0)
			{
				_screen.AddItem(new AccessibleItem("No options on this tab.", ItemRole.StaticText));
			}
			EnumerateDetails("diseaseDetailsUI", "Selected disease");
			EnumerateDetails("geneDetailsUI", "Selected gene");
			AddRootButton("Accept changes", "acceptChangesBtn");
		}
	}

	private void AddLabelItem(string display, string fieldName)
	{
		FieldInfo f = _editor.GetType().GetField(fieldName, BindingFlags.Instance | BindingFlags.Public);
		if (f == null)
		{
			return;
		}
		_screen.AddItem(new AccessibleItem(display, ItemRole.StaticText)
		{
			ValueProvider = delegate
			{
				try
				{
					object value = f.GetValue(_editor);
					Component component = (Component)((value is Component) ? value : null);
					return (component?.GetType().GetProperty("text")?.GetValue(component, null) as string) ?? "";
				}
				catch
				{
					return "";
				}
			}
		});
	}

	private void AddMenuTab(string label, string fieldName)
	{
		Component menuItem = null;
		ref Component reference = ref menuItem;
		object obj = _editor.GetType().GetField(fieldName, BindingFlags.Instance | BindingFlags.Public)?.GetValue(_editor);
		reference = (Component)((obj is Component) ? obj : null);
		if (menuItem == null)
		{
			return;
		}
		Component mainTgl = null;
		ref Component reference2 = ref mainTgl;
		object member = GetMember(menuItem, "mainTgl");
		reference2 = (Component)((member is Component) ? member : null);
		Component liveLbl = null;
		ref Component reference3 = ref liveLbl;
		object member2 = GetMember(menuItem, "nameLbl");
		reference3 = (Component)((member2 is Component) ? member2 : null);
		AccessibleItem item = new AccessibleItem(label, ItemRole.Tab, delegate
		{
			if (mainTgl != null)
			{
				try
				{
					mainTgl.GetType().GetProperty("value")?.SetValue(mainTgl, true, null);
				}
				catch
				{
				}
			}
			else
			{
				NguiClick.Click(menuItem);
			}
			Rebuild();
		})
		{
			ValueProvider = delegate
			{
				string text = LiveStatus();
				string text2 = LiveContent();
				string text3;
				if (string.IsNullOrEmpty(text) || string.IsNullOrEmpty(text2))
				{
					text3 = text;
					if (text3 == null)
					{
						return text2;
					}
				}
				else
				{
					text3 = text + ", " + text2;
				}
				return text3;
			}
		};
		_screen.AddItem(item);
		string LiveContent()
		{
			try
			{
				return (liveLbl?.GetType().GetProperty("text")?.GetValue(liveLbl, null) as string) ?? "";
			}
			catch
			{
				return "";
			}
		}
		string LiveStatus()
		{
			try
			{
				object obj3 = mainTgl?.GetType().GetProperty("value")?.GetValue(mainTgl, null);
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
	}

	private int EnumerateGrid()
	{
		object obj = _editor.GetType().GetField("itemGrid", BindingFlags.Instance | BindingFlags.Public)?.GetValue(_editor);
		Component component = (Component)((obj is Component) ? obj : null);
		if (component == null)
		{
			return 0;
		}
		int num = 0;
		Component coreBtn = null;
		foreach (Transform item in component.transform)
		{
			Transform transform = item;
			if (transform == null || !transform.gameObject.activeInHierarchy)
			{
				continue;
			}
			Component baseItem = transform.GetComponent("LobbyPlagueEditorBaseItem") ?? transform.GetComponent("LobbyPlagueEditorDiseaseItem") ?? transform.GetComponent("LobbyPlagueEditorGeneItem");
			if (baseItem == null)
			{
				continue;
			}
			string label = ReadLabel(baseItem, "nameLbl") ?? transform.name;
			ref Component reference = ref coreBtn;
			object member = GetMember(baseItem, "coreBtn");
			reference = (Component)((member is Component) ? member : null);
			_screen.AddItem(new AccessibleItem(label, ItemRole.Button, delegate
			{
				if (coreBtn != null)
				{
					NguiClick.Click(coreBtn);
				}
				else
				{
					NguiClick.Click(baseItem);
				}
				Rebuild();
			})
			{
				ValueProvider = LiveStatus
			});
			num++;
			string LiveStatus()
			{
				try
				{
					object obj3 = baseItem.GetType().GetProperty("isSelected")?.GetValue(baseItem, null);
					bool flag = false;
					int num2;
					if (obj3 is bool)
					{
						flag = (bool)obj3;
						num2 = 1;
					}
					else
					{
						num2 = 0;
					}
					return (((uint)num2 & (flag ? 1u : 0u)) != 0) ? "selected" : null;
				}
				catch
				{
					return null;
				}
			}
		}
		return num;
	}

	private void EnumerateDetails(string fieldName, string headerLabel)
	{
		object obj = _editor.GetType().GetField(fieldName, BindingFlags.Instance | BindingFlags.Public)?.GetValue(_editor);
		Component component = (Component)((obj is Component) ? obj : null);
		if (component == null || !component.gameObject.activeInHierarchy)
		{
			return;
		}
		_screen.AddItem(new AccessibleItem(headerLabel, ItemRole.GroupHeader));
		AddSubLabel(component, "Name", "titleLbl");
		AddSubLabel(component, "Description", "descriptionLbl");
		AddSubLabel(component, "Unlock", "unlockLbl");
		Component confirmBtn = null;
		ref Component reference = ref confirmBtn;
		object obj2 = component.GetType().GetField("confirmBtn", BindingFlags.Instance | BindingFlags.Public)?.GetValue(component);
		reference = (Component)((obj2 is Component) ? obj2 : null);
		if (confirmBtn != null && confirmBtn.gameObject.activeInHierarchy)
		{
			string label = ReadLabel(component, "confirmBtnLbl") ?? "Confirm";
			_screen.AddItem(new AccessibleItem(label, ItemRole.Button, delegate
			{
				NguiClick.Click(confirmBtn);
				Rebuild();
			}));
		}
	}

	private void AddSubLabel(Component owner, string display, string fieldName)
	{
		FieldInfo f = owner.GetType().GetField(fieldName, BindingFlags.Instance | BindingFlags.Public);
		if (f == null)
		{
			return;
		}
		_screen.AddItem(new AccessibleItem(display, ItemRole.StaticText)
		{
			ValueProvider = delegate
			{
				try
				{
					object value = f.GetValue(owner);
					Component component = (Component)((value is Component) ? value : null);
					return (component?.GetType().GetProperty("text")?.GetValue(component, null) as string) ?? "";
				}
				catch
				{
					return "";
				}
			}
		});
	}

	private void AddRootButton(string label, string fieldName)
	{
		Component btn = null;
		ref Component reference = ref btn;
		object obj = _editor.GetType().GetField(fieldName, BindingFlags.Instance | BindingFlags.Public)?.GetValue(_editor);
		reference = (Component)((obj is Component) ? obj : null);
		if (!(btn == null))
		{
			_screen.AddItem(new AccessibleItem(label, ItemRole.Button, delegate
			{
				NguiClick.Click(btn);
			}));
		}
	}

	private static object GetMember(object owner, string name)
	{
		if (owner == null)
		{
			return null;
		}
		try
		{
			FieldInfo field = owner.GetType().GetField(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
			if (field != null)
			{
				return field.GetValue(owner);
			}
			PropertyInfo property = owner.GetType().GetProperty(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
			if (property != null)
			{
				return property.GetValue(owner, null);
			}
		}
		catch
		{
		}
		return null;
	}

	private static string ReadLabel(object obj, string fieldName)
	{
		object member = GetMember(obj, fieldName);
		Component component = (Component)((member is Component) ? member : null);
		if (component == null)
		{
			return null;
		}
		try
		{
			return component.GetType().GetProperty("text")?.GetValue(component, null) as string;
		}
		catch
		{
			return null;
		}
	}
}
