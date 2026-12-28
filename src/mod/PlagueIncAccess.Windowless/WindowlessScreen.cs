using System;
using System.Collections.Generic;
using PlagueIncAccess.Speech;

namespace PlagueIncAccess.Windowless;

public abstract class WindowlessScreen
{
	protected AccessibilityCore Core;

	private readonly List<ModelRow> _rows = new List<ModelRow>();

	private int _cursor = -1;

	public abstract string Title { get; }

	/// <summary>Rows count people, so Fake News and scenario names apply.</summary>
	protected virtual bool PopulationWords => false;

	public int Count => _rows.Count;

	public int Cursor => _cursor;

	public ModelRow Current
	{
		get
		{
			if (_cursor < 0 || _cursor >= _rows.Count)
			{
				return null;
			}
			return _rows[_cursor];
		}
	}

	public IList<ModelRow> Rows => _rows;

	protected abstract void BuildRows(List<ModelRow> rows);

	public void Attach(AccessibilityCore core)
	{
		Core = core;
	}

	public void Refresh()
	{
		object obj = ((Current != null) ? Current.Tag : null);
		_rows.Clear();
		try
		{
			BuildRows(_rows);
			if (PopulationWords)
			{
				foreach (ModelRow row in _rows)
				{
					row.Label = PlagueIncAccess.Plugin.PopWords.Adjust(row.Label);
					Func<string> detail = row.Detail;
					if (detail != null)
					{
						row.Detail = () => PlagueIncAccess.Plugin.PopWords.Adjust(detail());
					}
				}
			}
		}
		catch (Exception e)
		{
			AccessibilityUtils.LogFatalError(e);
		}
		_cursor = ((_rows.Count <= 0) ? (-1) : 0);
		if (obj == null)
		{
			return;
		}
		for (int i = 0; i < _rows.Count; i++)
		{
			if (_rows[i].Tag == obj)
			{
				_cursor = i;
				break;
			}
		}
	}

	public bool Move(int delta)
	{
		if (_rows.Count == 0)
		{
			return false;
		}
		int num = _cursor + delta;
		if (num < 0 || num >= _rows.Count)
		{
			return false;
		}
		_cursor = num;
		return true;
	}

	public bool MoveTo(int index)
	{
		if (index < 0 || index >= _rows.Count)
		{
			return false;
		}
		_cursor = index;
		return true;
	}

	public bool JumpToLetter(char c)
	{
		if (_rows.Count == 0)
		{
			return false;
		}
		char c2 = char.ToUpperInvariant(c);
		for (int i = 1; i <= _rows.Count; i++)
		{
			int num = (_cursor + i) % _rows.Count;
			string label = _rows[num].Label;
			if (!string.IsNullOrEmpty(label) && char.ToUpperInvariant(label[0]) == c2)
			{
				_cursor = num;
				return true;
			}
		}
		return false;
	}

	public void SpeakCurrent(bool interrupt = true)
	{
		ModelRow current = Current;
		if (current == null)
		{
			Say(Title + " is empty.", interrupt);
		}
		else
		{
			Say($"{current.Label}, {_cursor + 1} of {_rows.Count}", interrupt);
		}
	}

	public void SpeakDetail()
	{
		ModelRow current = Current;
		if (current != null && current.Detail != null)
		{
			string text = null;
			try
			{
				text = current.Detail();
			}
			catch (Exception e)
			{
				AccessibilityUtils.LogFatalError(e);
			}
			if (!string.IsNullOrEmpty(text))
			{
				Say(text, interrupt: true);
			}
		}
	}

	public void Activate()
	{
		ModelRow current = Current;
		if (current != null && current.Commit != null)
		{
			try
			{
				current.Commit();
			}
			catch (Exception e)
			{
				AccessibilityUtils.LogFatalError(e);
			}
			Refresh();
		}
	}

	protected void Say(string text, bool interrupt = false)
	{
		try
		{
			Core?.Output(text, SpeechPriority.UI, null, interrupt);
		}
		catch
		{
		}
	}
}
