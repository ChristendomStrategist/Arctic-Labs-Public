using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using Accessibility;
using PlagueIncAccess.Menu;
using PlagueIncAccess.Speech;
using UnityEngine;

namespace PlagueIncAccess.Plugin.Binders;

public sealed class NameScreenBinder : IScreenBinder
{
	private AccessibleScreen _screen;

	private MonoBehaviour _gameScreen;

	private AccessibilityCore _core;

	private CActionMgrGuard _guard;

	private List<object> _detachedSubmitHandlers;

	private string _kept;

	public string TargetTypeName => "CGSNameSubScreen";

	public void Bind(AccessibilityCore core, MonoBehaviour gameScreen)
	{
		_core = core;
		_gameScreen = gameScreen;
		_screen = new AccessibleScreen("Name Disease", core.Speech, core.Input);
		DefaultKeyMap.Apply(_screen, gameScreen);
		_screen.BackAction = GsBack.ResolveBack(_gameScreen);
		try
		{
			UnityEngine.Input.ResetInputAxes();
		}
		catch (Exception e)
		{
			AccessibilityUtils.LogFatalError(e);
		}
		try
		{
			_guard = new CActionMgrGuard();
			_guard.Detach(new string[4] { "INPUT_ACCEPT", "INPUT_GOBACK", "INPUT_CONTINUE", "INPUT_EXIT" });
		}
		catch (Exception e2)
		{
			AccessibilityUtils.LogFatalError(e2);
		}
		DeselectUIInput();
		DetachOnSubmit();
		try
		{
			AccessibilityHost.RunNextFrame(delegate
			{
				try
				{
					DeselectUIInput();
				}
				catch (Exception e3)
				{
					AccessibilityUtils.LogFatalError(e3);
				}
				PIALog.Info("NameScreenBinder: deferred DeselectUIInput executed");
			});
		}
		catch (Exception e4)
		{
			AccessibilityUtils.LogFatalError(e4);
		}
		AccessibleItem item = new AccessibleItem("Edit name")
		{
			// The box is emptied so typing replaces the old name; until then the old name stands.
			ValueProvider = delegate
			{
				string typed = GetCurrentName();
				return !string.IsNullOrEmpty(typed) ? typed : (string.IsNullOrEmpty(_kept) ? "empty" : _kept);
			},
			OnActivate = OpenNameEditor,
			Description = "Press Space or Enter to open the editbox. Type your name, then press Enter to close the editbox. Down to Random name. Down again to Continue."
		};
		_screen.AddItem(item);
		Action action = ResolveDirectInvoke("OnClickRandomName") ?? ResolveButtonClick("randomButton");
		PIALog.Info("NameScreenBinder: randomAction resolved? " + (action != null));
		if (action != null)
		{
			_screen.AddItem(new AccessibleItem("Random name", ItemRole.Button, action)
			{
				OnFocus = delegate
				{
					try
					{
						DeselectUIInput();
					}
					catch
					{
					}
				}
			});
		}
		else
		{
			_screen.AddItem(new AccessibleItem("Random name (unavailable)", ItemRole.StaticText));
		}
		Action chooseOption = ResolveDirectInvoke("ChooseOption");
		Action onClickNext = GsContinue.ResolveContinue(_gameScreen);
		PIALog.Info("NameScreenBinder: chooseOption=" + (chooseOption != null) + " onClickNext=" + (onClickNext != null));
		Action action2 = null;
		action2 = ((chooseOption == null || onClickNext == null) ? (onClickNext ?? chooseOption) : ((Action)delegate
		{
			chooseOption();
			onClickNext();
		}));
		if (action2 != null)
		{
			_screen.AddItem(new AccessibleItem("Continue", ItemRole.Button, action2)
			{
				OnFocus = delegate
				{
					try
					{
						DeselectUIInput();
					}
					catch
					{
					}
				}
			});
		}
		else
		{
			_screen.AddItem(new AccessibleItem("Continue (unavailable)", ItemRole.StaticText));
		}
		PIALog.Info("NameScreenBinder: bound with " + _screen.ItemCount + " items.");
		core.SetActiveScreen(_screen);
		string currentName = GetCurrentName();
		if (!string.IsNullOrEmpty(currentName))
		{
			core.Output("Current name: " + currentName + ".", SpeechPriority.UI, "name-current", interrupt: true);
		}
		string text = currentName ?? "";
		_kept = text;
		try
		{
			SetInputValue("");
		}
		catch (Exception e5)
		{
			AccessibilityUtils.LogFatalError(e5);
		}
		try
		{
			AccessibilityHost.RunNextFrame(delegate
			{
				try
				{
					SetInputValue("");
					PIALog.Info("NameScreenBinder: re-cleared input.value next frame.");
				}
				catch (Exception e6)
				{
					AccessibilityUtils.LogFatalError(e6);
				}
			});
		}
		catch (Exception e7)
		{
			AccessibilityUtils.LogFatalError(e7);
		}
		for (int num = _screen.ItemCount - 1; num >= 0; num--)
		{
			AccessibleItem itemAt = _screen.GetItemAt(num);
			if (itemAt != null && itemAt.Label == "Continue" && itemAt.OnActivate != null)
			{
				Action inner = itemAt.OnActivate;
				string toRestore = text;
				itemAt.OnActivate = delegate
				{
					try
					{
						if (string.IsNullOrEmpty(GetCurrentName()) && !string.IsNullOrEmpty(toRestore))
						{
							SetInputValue(toRestore);
							PIALog.Info("NameScreenBinder: Continue restored snapshot '" + toRestore + "' before commit.");
						}
					}
					catch (Exception e8)
					{
						AccessibilityUtils.LogFatalError(e8);
					}
					inner();
				};
				break;
			}
		}
	}

	public void Refresh()
	{
	}

	public void Unbind()
	{
		try
		{
			DeselectUIInput();
		}
		catch (Exception e)
		{
			AccessibilityUtils.LogFatalError(e);
		}
		try
		{
			_guard?.Restore();
		}
		catch
		{
		}
		_guard = null;
		ReattachOnSubmit();
		_screen = null;
		_gameScreen = null;
		_core = null;
		_detachedSubmitHandlers = null;
	}

	private void DetachOnSubmit()
	{
		try
		{
			object obj = ResolveInput();
			if (obj == null || !(obj.GetType().GetField("onSubmit", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(obj) is IList list))
			{
				return;
			}
			_detachedSubmitHandlers = new List<object>();
			foreach (object item in list)
			{
				_detachedSubmitHandlers.Add(item);
			}
			list.Clear();
			PIALog.Info($"NameScreenBinder: detached {_detachedSubmitHandlers.Count} onSubmit handler(s)");
		}
		catch (Exception e)
		{
			AccessibilityUtils.LogFatalError(e);
		}
	}

	private void ReattachOnSubmit()
	{
		if (_detachedSubmitHandlers == null || _detachedSubmitHandlers.Count == 0)
		{
			return;
		}
		try
		{
			object obj = ResolveInput();
			if (obj == null || !(obj.GetType().GetField("onSubmit", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(obj) is IList list))
			{
				return;
			}
			foreach (object detachedSubmitHandler in _detachedSubmitHandlers)
			{
				list.Add(detachedSubmitHandler);
			}
			_detachedSubmitHandlers.Clear();
		}
		catch (Exception e)
		{
			AccessibilityUtils.LogFatalError(e);
		}
	}

	private object ResolveInput()
	{
		try
		{
			return _gameScreen.GetType().GetField("input", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(_gameScreen);
		}
		catch
		{
			return null;
		}
	}

	private void DeselectUIInput()
	{
		try
		{
			object obj = _gameScreen.GetType().GetField("input", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(_gameScreen);
			if (obj != null)
			{
				Type type = obj.GetType();
				FieldInfo field = type.GetField("selection", BindingFlags.Static | BindingFlags.Public);
				if (field != null)
				{
					field.SetValue(null, null);
				}
				type.GetProperty("selected")?.SetValue(obj, false, null);
				Type type2 = ResolveType("UICamera");
				PropertyInfo propertyInfo = type2?.GetProperty("selectedObject", BindingFlags.Static | BindingFlags.Public);
				if (propertyInfo != null)
				{
					propertyInfo.SetValue(null, null, null);
				}
				else
				{
					(type2?.GetField("selectedObject", BindingFlags.Static | BindingFlags.Public) ?? type2?.GetField("mSel", BindingFlags.Static | BindingFlags.NonPublic))?.SetValue(null, null);
				}
			}
		}
		catch (Exception e)
		{
			AccessibilityUtils.LogFatalError(e);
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

	private string GetCurrentName()
	{
		try
		{
			object obj = _gameScreen.GetType().GetField("input", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(_gameScreen);
			Component component = (Component)((obj is Component) ? obj : null);
			if (component == null)
			{
				return null;
			}
			return component.GetType().GetProperty("value")?.GetValue(component, null) as string;
		}
		catch
		{
			return null;
		}
	}

	private void SetInputValue(string value)
	{
		object obj = _gameScreen.GetType().GetField("input", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(_gameScreen);
		Component component = (Component)((obj is Component) ? obj : null);
		if (!(component == null))
		{
			component.GetType().GetProperty("value")?.SetValue(component, value ?? "", null);
		}
	}

	private void OpenNameEditor()
	{
		try
		{
			_core?.Output("Type your disease name and press Enter when done.", SpeechPriority.UI, null, interrupt: true);
			AccessibilityHost.RunNextFrame(delegate
			{
				try
				{
					try
					{
						object obj = _gameScreen.GetType().GetField("input", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(_gameScreen);
						obj?.GetType().GetProperty("value")?.SetValue(obj, "", null);
					}
					catch
					{
					}
					Action action = ResolveDirectInvoke("OnSelectChangeName");
					if (action != null)
					{
						action();
					}
					else
					{
						Action action2 = ResolveButtonClick("changeName");
						if (action2 != null)
						{
							action2();
						}
						else
						{
							object obj3 = _gameScreen.GetType().GetField("input", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(_gameScreen);
							if (obj3 != null)
							{
								Type type = obj3.GetType();
								PropertyInfo property = type.GetProperty("selected");
								if (property != null)
								{
									property.SetValue(obj3, true, null);
								}
								else
								{
									type.GetProperty("isSelected")?.SetValue(obj3, true, null);
								}
							}
						}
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
	}

	private Action ResolveDirectInvoke(string methodName)
	{
		try
		{
			MethodInfo method = _gameScreen.GetType().GetMethod(methodName, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic, null, Type.EmptyTypes, null);
			if (method == null)
			{
				return null;
			}
			MethodInfo captured = method;
			MonoBehaviour screen = _gameScreen;
			return delegate
			{
				try
				{
					captured.Invoke(screen, null);
				}
				catch (Exception e)
				{
					AccessibilityUtils.LogFatalError(e);
				}
			};
		}
		catch
		{
			return null;
		}
	}

	private Action ResolveButtonClick(string fieldName)
	{
		try
		{
			object btn = _gameScreen.GetType().GetField(fieldName, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(_gameScreen);
			if (btn == null)
			{
				return null;
			}
			return delegate
			{
				NguiClick.Click(btn);
			};
		}
		catch
		{
			return null;
		}
	}
}
