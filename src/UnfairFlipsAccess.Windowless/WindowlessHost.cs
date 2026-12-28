using System.Collections.Generic;

namespace UnfairFlipsAccess.Windowless;

internal sealed class WindowlessHost
{
	private readonly List<WindowlessScreen> _stack = new List<WindowlessScreen>();

	public WindowlessScreen Active
	{
		get
		{
			if (_stack.Count <= 0)
			{
				return null;
			}
			return _stack[_stack.Count - 1];
		}
	}

	public int Depth => _stack.Count;

	public void SetRoot(WindowlessScreen screen)
	{
		_stack.Clear();
		if (screen != null)
		{
			_stack.Add(screen);
		}
	}

	public void Push(WindowlessScreen screen)
	{
		if (screen != null)
		{
			_stack.Add(screen);
			screen.Refresh();
			screen.ResetGroupAnnounce();
			Speech.Say(screen.Title + ", " + screen.Count + ((screen.Count == 1) ? " row." : " rows."));
			screen.SpeakCurrent(interrupt: false);
		}
	}

	public bool Pop()
	{
		if (_stack.Count <= 1)
		{
			return false;
		}
		_stack.RemoveAt(_stack.Count - 1);
		WindowlessScreen active = Active;
		if (active == null)
		{
			return true;
		}
		active.Refresh();
		active.ResetGroupAnnounce();
		Speech.Say(active.Title + ".");
		active.SpeakCurrent(interrupt: false);
		return true;
	}

	public void Reset()
	{
		while (_stack.Count > 1)
		{
			_stack.RemoveAt(_stack.Count - 1);
		}
	}

	public void RefreshAndSpeak()
	{
		WindowlessScreen active = Active;
		if (active != null)
		{
			active.Refresh();
			active.SpeakCurrent();
		}
	}
}
