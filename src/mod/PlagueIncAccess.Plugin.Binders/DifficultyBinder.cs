using System;
using System.Collections;
using System.Reflection;
using Accessibility;
using PlagueIncAccess.Menu;
using PlagueIncAccess.Windowless;
using UnityEngine;

namespace PlagueIncAccess.Plugin.Binders;

public sealed class DifficultyBinder : IScreenBinder, IBinderContract
{
	private readonly WindowlessDifficultyScreen _model = new WindowlessDifficultyScreen();

	private AccessibleScreen _screen;

	private MonoBehaviour _target;

	private AccessibilityCore _core;

	private CActionMgrGuard _guard;

	private static readonly string[] DefaultDescriptions = new string[4] { "Casual: humans don't take action against your disease. Recommended for new players.", "Normal: standard difficulty. Doctors and governments respond at typical rates.", "Brutal: humans react faster, scientists work harder, hygiene is better.", "Mega Brutal: hardest setting. Genetic re-shuffles can wipe progress." };

	private static bool s_orientationSpoken;

	public string TargetTypeName => "CGSDifficultySubScreen";

	public string[] RequiredGameMembers => new string[7] { "CGameManager.Difficulties", "CGameManager.GetDifficultyLocalisedString", "CGameManager.DifficultyDescriptions", "CGSDifficultySubScreen.ChooseDifficulty", "CGSDifficultySubScreen.buttons", "CGSDifficultySubScreen.cgsScreen", "CGSScreen.Difficulty" };

	public void Bind(AccessibilityCore core, MonoBehaviour gameScreen)
	{
		_core = core;
		_target = gameScreen;
		_screen = new AccessibleScreen("Difficulty", core.Speech, core.Input);
		DefaultKeyMap.Apply(_screen, gameScreen);
		_screen.BackAction = GsBack.ResolveBack(_target);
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
			catch (Exception e2)
			{
				AccessibilityUtils.LogFatalError(e2);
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
		AddCheats();
		Action action = GsContinue.ResolveContinue(_target);
		if (action != null)
		{
			_screen.AddItem(new AccessibleItem("Continue", ItemRole.Button, action));
		}
	}

	private void AddCheats()
	{
		try
		{
			if (_target == null)
			{
				return;
			}
			Component btn = null;
			ref Component reference = ref btn;
			object obj = _target.GetType().GetField("cheatButton", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(_target);
			reference = (Component)((obj is Component) ? obj : null);
			if (btn == null)
			{
				return;
			}
			MethodInfo press = _target.GetType().GetMethod("PressCheats", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic, null, Type.EmptyTypes, null);
			_screen.AddItem(new AccessibleItem("Cheats", ItemRole.Button, delegate
			{
				try
				{
					if (press != null)
					{
						press.Invoke(_target, null);
					}
					else
					{
						NguiClick.Click(btn);
					}
				}
				catch (Exception e)
				{
					AccessibilityUtils.LogFatalError(e);
				}
			})
			{
				Description = "Opens the cheats list. Cheats are unlocked by playing, and using one forfeits your score and XP for the run."
			});
		}
		catch (Exception e2)
		{
			AccessibilityUtils.LogFatalError(e2);
		}
	}

	private void BuildLegacyItems()
	{
		Type type = _target.GetType();
		IList list = type.GetField("buttons", BindingFlags.Instance | BindingFlags.Public)?.GetValue(_target) as IList;
		MethodInfo method = type.GetMethod("ChooseDifficulty", BindingFlags.Instance | BindingFlags.Public);
		PIALog.Warn("DifficultyBinder: model empty, falling back to widget walk. buttons=" + (list?.Count ?? (-1)));
		if (list != null && list.Count > 0)
		{
			int num = 0;
			{
				foreach (object item2 in list)
				{
					int num2 = num;
					try
					{
						FieldInfo fieldInfo = item2?.GetType().GetField("difficulty", BindingFlags.Instance | BindingFlags.Public);
						if (fieldInfo != null)
						{
							num2 = Convert.ToInt32(fieldInfo.GetValue(item2));
						}
					}
					catch
					{
					}
					string label = ((num2 >= 0 && num2 < GameConstants.DifficultyLevels.Length) ? GameConstants.DifficultyLevels[num2] : ("Difficulty " + num2));
					string description = ((num2 >= 0 && num2 < DefaultDescriptions.Length) ? DefaultDescriptions[num2] : null);
					AccessibleItem item = new AccessibleItem(label, ItemRole.ListItem, MakeLegacyChooseAction(method, item2, label))
					{
						Description = description
					};
					_screen.AddItem(item);
					num++;
				}
				return;
			}
		}
		for (int i = 0; i < GameConstants.DifficultyLevels.Length; i++)
		{
			AccessibleItem accessibleItem = new AccessibleItem(GameConstants.DifficultyLevels[i], ItemRole.ListItem);
			if (i < DefaultDescriptions.Length)
			{
				accessibleItem.Description = DefaultDescriptions[i];
			}
			_screen.AddItem(accessibleItem);
		}
	}

	private Action MakeLegacyChooseAction(MethodInfo choose, object button, string label)
	{
		return delegate
		{
			try
			{
				choose?.Invoke(_target, new object[2] { button, false });
				PIALog.Info("DifficultyBinder (legacy): ChooseDifficulty invoked for " + label);
			}
			catch (Exception e)
			{
				PIALog.Error("ChooseDifficulty failed", e);
			}
		};
	}
}
