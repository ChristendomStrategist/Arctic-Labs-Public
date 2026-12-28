using System;
using System.Collections;
using System.Reflection;
using Accessibility;
using PlagueIncAccess.Menu;
using PlagueIncAccess.Speech;
using PlagueIncAccess.Windowless;
using UnityEngine;

namespace PlagueIncAccess.Plugin.Binders;

public sealed class DiseaseSelectBinder : IScreenBinder, IBinderContract
{
	private readonly WindowlessDiseaseSelectScreen _model = new WindowlessDiseaseSelectScreen();

	private AccessibleScreen _screen;

	private MonoBehaviour _target;

	private AccessibilityCore _core;

	private CActionMgrGuard _guard;

	private static bool s_orientationSpoken;

	public string TargetTypeName => "CGSDiseaseSubScreen";

	public string[] RequiredGameMembers => new string[9] { "CGSDiseaseSubScreen.allDiseases", "CGSDiseaseSubScreen.GetButton", "CGSDiseaseSubScreen.SelectDisease", "CGSDiseaseSubScreen.selectedType", "CGSDiseaseSubScreen.buttons", "CGSScreen.DiseaseType", "CGSScreen.DiseaseTypesUnlocked", "CGameManager.ActiveDiseases", "CGameManager.DiseaseUnlockOrder" };

	public void Bind(AccessibilityCore core, MonoBehaviour gameScreen)
	{
		_core = core;
		_target = gameScreen;
		_screen = new AccessibleScreen("Disease Select", core.Speech, core.Input);
		DefaultKeyMap.Apply(_screen, gameScreen);
		_screen.BackAction = GsBack.ResolveBack(_target);
		DetachCgsActionListeners();
		_model.Attach(core);
		_model.UseSubScreen(gameScreen);
		BuildItems();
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
				if (_screen != null && _target != null)
				{
					BuildItems();
				}
			}
			catch (Exception e)
			{
				AccessibilityUtils.LogFatalError(e);
			}
		});
	}

	public void Unbind()
	{
		try
		{
			_guard?.Restore();
		}
		catch
		{
		}
		_guard = null;
		_screen = null;
		_target = null;
		_core = null;
	}

	public void Refresh()
	{
		BuildItems();
	}

	private void DetachCgsActionListeners()
	{
		try
		{
			if (GsContinue.ResolveCgsScreen(_target) == null)
			{
				PIALog.Warn("DiseaseSelectBinder: CGSScreen not resolved for guard");
				return;
			}
			_guard = new CActionMgrGuard();
			_guard.Detach(new string[4] { "INPUT_ACCEPT", "INPUT_GOBACK", "INPUT_CONTINUE", "INPUT_EXIT" });
		}
		catch (Exception e)
		{
			AccessibilityUtils.LogFatalError(e);
		}
	}

	private void BuildItems()
	{
		if (_screen == null || _target == null)
		{
			return;
		}
		_model.UseSubScreen(_target);
		_model.RefreshFromGame();
		_screen.ClearItems();
		if (_model.Count == 0)
		{
			BuildLegacyItems();
			AddContinue();
			return;
		}
		foreach (ModelRow row in _model.Rows)
		{
			ModelRow captured = row;
			_screen.AddItem(new AccessibleItem(captured.Label, ItemRole.ListItem)
			{
				IsDisabled = false,
				IsSelectedProvider = () => _model.IsSelectedInGame(captured.Tag),
				DescriptionProvider = () => (captured.Detail == null) ? null : captured.Detail(),
				OnActivate = delegate
				{
					if (captured.Commit != null)
					{
						captured.Commit();
					}
					BuildItems();
				}
			});
		}
		AddContinue();
	}

	private void AddContinue()
	{
		Action action = GsContinue.ResolveContinue(_target);
		if (action != null)
		{
			_screen.AddItem(new AccessibleItem("Continue", ItemRole.Button, action));
		}
	}

	private void BuildLegacyItems()
	{
		IList list = _target.GetType().GetField("buttons", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(_target) as IList;
		PIALog.Warn("DiseaseSelectBinder: model empty, falling back to widget walk. buttons=" + (list?.Count ?? (-1)));
		if (list == null)
		{
			return;
		}
		foreach (object item in list)
		{
			if (item != null)
			{
				Type type = item.GetType();
				object obj = null;
				bool flag = false;
				try
				{
					obj = type.GetField("diseaseType", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(item);
				}
				catch
				{
				}
				try
				{
					object obj3 = type.GetField("locked", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(item);
					flag = obj3 is bool && (bool)obj3;
				}
				catch
				{
				}
				if (obj != null)
				{
					string text = Prettify(obj.ToString());
					Action onActivate = MakeLegacySelectAction(item, flag, text);
					_screen.AddItem(new AccessibleItem(flag ? (text + ", locked") : text, ItemRole.ListItem, onActivate)
					{
						IsDisabled = false,
						Description = (flag ? "This disease is locked. Complete the previous disease type on Normal difficulty or higher to unlock it. Expansion diseases need the relevant content pack." : null)
					});
				}
			}
		}
	}

	private Action MakeLegacySelectAction(object button, bool locked, string label)
	{
		return delegate
		{
			if (locked)
			{
				_core?.Output(label + " is locked. Complete the previous disease type on Normal difficulty or higher to unlock it.", SpeechPriority.Critical, null, interrupt: true);
				return;
			}
			try
			{
				(_target?.GetType().GetMethod("SelectDisease", BindingFlags.Instance | BindingFlags.Public))?.Invoke(_target, new object[3] { button, false, false });
			}
			catch (Exception e)
			{
				AccessibilityUtils.LogFatalError(e);
			}
		};
	}

	private static string Prettify(string enumName)
	{
		if (string.IsNullOrEmpty(enumName))
		{
			return "Unknown";
		}
		string text = enumName.Replace('_', ' ').ToLowerInvariant();
		return char.ToUpperInvariant(text[0]) + text.Substring(1);
	}
}
