using System;
using System.Collections.Generic;
using Accessibility;
using PlagueIncAccess.Input;
using PlagueIncAccess.Menu;
using PlagueIncAccess.Speech;
using UnityEngine;

namespace PlagueIncAccess.Plugin.Binders;

// The mod's usual list screen, for menus the game fills in after showing them: a spoken header once
// there is something to describe, rows with their detail on Space, Tab between groups, and a rebuild
// that keeps the player's place whenever the game's own list changes.
public abstract class SetupListBinder : IScreenBinder, IBinderContract
{
	private const float PollSeconds = 0.4f;

	private const int HeaderPatience = 5;

	private CActionMgrGuard _guard;

	private readonly List<string> _keys = new List<string>();

	private string _signature;

	private bool _headerSpoken;

	private int _generation;

	protected AccessibilityCore Core;

	protected AccessibleScreen Screen;

	protected MonoBehaviour Target;

	public abstract string TargetTypeName { get; }

	public abstract string[] RequiredGameMembers { get; }

	protected abstract string Title { get; }

	protected virtual string[] GuardedActions => new string[4] { "INPUT_ACCEPT", "INPUT_GOBACK", "INPUT_CONTINUE", "INPUT_EXIT" };

	// Whatever changes when the rows need rebuilding.
	protected abstract string Signature();

	protected abstract string Header();

	protected abstract void AddRows();

	protected virtual bool Ready => true;

	protected virtual void OnBound()
	{
	}

	protected virtual void OnPoll()
	{
	}

	protected virtual void OnRowsChanged()
	{
	}

	protected virtual Action ResolveBack()
	{
		return GsBack.ResolveBack(Target) ?? BackButtonHelper.ResolveClickBack(Target);
	}

	public void Bind(AccessibilityCore core, MonoBehaviour gameScreen)
	{
		Core = core;
		Target = gameScreen;
		Screen = new AccessibleScreen(Title, core.Speech, core.Input)
		{
			BackAction = ResolveBack()
		};
		DefaultKeyMap.Apply(Screen, gameScreen, tabCyclesGroups: true);
		Screen.Context.Bind(276, LogicalAction.NudgeLeft);
		Screen.Context.Bind(275, LogicalAction.NudgeRight);
		_guard = new CActionMgrGuard();
		_guard.Detach(GuardedActions, GuardedObjects());
		_headerSpoken = false;
		_signature = null;
		int generation = ++_generation;
		OnBound();
		Rebuild();
		core.SetActiveScreen(Screen);
		AccessibilityHost.RunNextFrame(delegate
		{
			Poll(generation, 0);
		});
	}

	private GameObject[] GuardedObjects()
	{
		MonoBehaviour parent = GsContinue.ResolveCgsScreen(Target);
		return (parent == null) ? new GameObject[1] { Target.gameObject } : new GameObject[2] { Target.gameObject, parent.gameObject };
	}

	private void Poll(int generation, int round)
	{
		if (generation != _generation || Screen == null || Target == null)
		{
			return;
		}
		try
		{
			OnPoll();
			bool changed = Signature() != _signature;
			if (changed)
			{
				Rebuild();
			}
			if (!_headerSpoken)
			{
				if (Ready || round >= HeaderPatience)
				{
					_headerSpoken = true;
					Core.Output(Header(), SpeechPriority.UI, null, interrupt: true);
				}
			}
			else if (changed)
			{
				OnRowsChanged();
			}
		}
		catch (Exception e)
		{
			AccessibilityUtils.LogFatalError(e);
		}
		AccessibilityMgr.RunAfterDelay(PollSeconds, delegate
		{
			Poll(generation, round + 1);
		});
	}

	public void Refresh()
	{
		Rebuild();
	}

	public virtual void Unbind()
	{
		_generation++;
		_guard?.Restore();
		_guard = null;
		Screen = null;
		Target = null;
		Core = null;
	}

	protected void Rebuild()
	{
		if (Screen == null || Target == null)
		{
			return;
		}
		int index = Screen.FocusedIndex;
		string key = (index >= 0 && index < _keys.Count) ? _keys[index] : null;
		Screen.ClearItems();
		_keys.Clear();
		_signature = Signature();
		AddRows();
		if (key != null && !FocusKey(key))
		{
			Screen.TryFocusIndex(Math.Min(index, Screen.ItemCount - 1));
		}
	}

	protected string CurrentKey
	{
		get
		{
			int index = Screen?.FocusedIndex ?? (-1);
			return (index >= 0 && index < _keys.Count) ? _keys[index] : null;
		}
	}

	protected bool FocusKey(string key)
	{
		return Screen.TryFocusIndex(_keys.IndexOf(key));
	}

	protected void Group(string name)
	{
		_keys.Add("group " + name);
		Screen.AddItem(new AccessibleItem(name, ItemRole.GroupHeader));
	}

	protected AccessibleItem Row(string key, string label, ItemRole role, Action activate, Func<string> detail = null)
	{
		AccessibleItem item = new AccessibleItem(label, role, (activate == null) ? null : (Action)delegate
		{
			Guarded(activate);
		})
		{
			DescriptionProvider = detail
		};
		_keys.Add(key);
		Screen.AddItem(item);
		return item;
	}

	protected AccessibleItem Text(string key, string label, Func<string> detail = null)
	{
		return Row(key, label, ItemRole.StaticText, null, detail);
	}

	protected void Guarded(Action act)
	{
		try
		{
			act();
		}
		catch (Exception e)
		{
			AccessibilityUtils.LogFatalError(e);
			Say("The game refused that. " + (e.InnerException ?? e).Message);
		}
	}

	protected void Say(string text)
	{
		Core?.Output(text, SpeechPriority.UI, null, interrupt: true);
	}
}
