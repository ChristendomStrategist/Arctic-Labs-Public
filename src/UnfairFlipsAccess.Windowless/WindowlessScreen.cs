using System;
using System.Collections.Generic;
using System.Text;

namespace UnfairFlipsAccess.Windowless;

internal abstract class WindowlessScreen
{
	private readonly List<ModRow> _rows = new List<ModRow>();

	private int _cursor = -1;

	private string _spokenGroup;

	public abstract string Title { get; }

	public int Count => _rows.Count;

	public int Cursor => _cursor;

	public IList<ModRow> Rows => _rows;

	public ModRow Current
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

	public string CurrentGroup
	{
		get
		{
			if (Current == null)
			{
				return null;
			}
			return Current.Group;
		}
	}

	protected abstract void BuildRows(List<ModRow> rows);

	public void Refresh()
	{
		object obj = ((Current != null) ? Current.Tag : null);
		_rows.Clear();
		try
		{
			BuildRows(_rows);
		}
		catch (Exception e)
		{
			ModLog.Error("BuildRows in " + Title, e);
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

	public bool JumpGroup(int dir)
	{
		if (_rows.Count == 0 || _cursor < 0)
		{
			return false;
		}
		string group = _rows[_cursor].Group;
		if (dir > 0)
		{
			for (int i = _cursor + 1; i < _rows.Count; i++)
			{
				if (!SameGroup(_rows[i].Group, group))
				{
					_cursor = i;
					return true;
				}
			}
			return false;
		}
		int num = _cursor - 1;
		while (num >= 0 && SameGroup(_rows[num].Group, group))
		{
			num--;
		}
		if (num < 0)
		{
			return false;
		}
		string group2 = _rows[num].Group;
		while (num > 0 && SameGroup(_rows[num - 1].Group, group2))
		{
			num--;
		}
		_cursor = num;
		return true;
	}

	private static bool SameGroup(string a, string b)
	{
		return string.Equals(a ?? "", b ?? "", StringComparison.Ordinal);
	}

	public void SpeakCurrent(bool interrupt = true)
	{
		ModRow current = Current;
		if (current == null)
		{
			Speech.Say(Title + " is empty.", interrupt);
			_spokenGroup = null;
			return;
		}
		string text = "";
		if (!string.IsNullOrEmpty(current.Group) && !SameGroup(current.Group, _spokenGroup))
		{
			text = current.Group + ", ";
		}
		_spokenGroup = current.Group;
		string text2 = "";
		if (current.Unavailable != null)
		{
			string text3 = SafeCall(current.Unavailable);
			if (!string.IsNullOrEmpty(text3))
			{
				text2 = ", unavailable, " + text3;
			}
		}
		Speech.Say(text + current.Label + text2 + ", " + (_cursor + 1) + " of " + _rows.Count, interrupt);
	}

	public void ResetGroupAnnounce()
	{
		_spokenGroup = null;
	}

	public void SpeakDetail()
	{
		ModRow current = Current;
		if (current == null)
		{
			return;
		}
		if (current.Detail == null)
		{
			Speech.Say("No detail for " + current.Label + ".");
			return;
		}
		string text = SafeCall(current.Detail);
		if (!string.IsNullOrEmpty(text))
		{
			Speech.Say(text);
		}
	}

	public void Activate()
	{
		ModRow current = Current;
		if (current == null)
		{
			return;
		}
		if (current.Unavailable != null)
		{
			string text = SafeCall(current.Unavailable);
			if (!string.IsNullOrEmpty(text))
			{
				Speech.Say(current.Label + " is unavailable. " + text);
				return;
			}
		}
		if (current.Commit == null)
		{
			Speech.Say(current.Label + " is information only.");
			return;
		}
		try
		{
			current.Commit();
		}
		catch (Exception e)
		{
			ModLog.Error("commit failed on row '" + current.Label + "'", e);
			Speech.Say("That action failed. See the log.");
		}
		Refresh();
	}

	public void SpeakAll()
	{
		if (_rows.Count == 0)
		{
			Speech.Say(Title + " is empty.");
			return;
		}
		StringBuilder stringBuilder = new StringBuilder();
		stringBuilder.Append(Title).Append(". ");
		string text = null;
		for (int i = 0; i < _rows.Count; i++)
		{
			ModRow modRow = _rows[i];
			if (!string.IsNullOrEmpty(modRow.Group) && modRow.Group != text)
			{
				stringBuilder.Append(modRow.Group).Append(". ");
				text = modRow.Group;
			}
			stringBuilder.Append(modRow.Label).Append(". ");
		}
		Speech.Say(stringBuilder.ToString());
	}

	private static string SafeCall(Func<string> f)
	{
		try
		{
			return f();
		}
		catch (Exception e)
		{
			ModLog.Error("row callback threw", e);
			return null;
		}
	}
}
