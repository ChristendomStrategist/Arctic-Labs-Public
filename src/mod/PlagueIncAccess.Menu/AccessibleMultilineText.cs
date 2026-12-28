using System.Collections.Generic;

namespace PlagueIncAccess.Menu;

public class AccessibleMultilineText : AccessibleItem
{
	private readonly List<string> _lines;

	private int _curLine;

	public int LineCount => _lines.Count;

	public AccessibleMultilineText(string label, IList<string> lines)
	{
		base.Label = label;
		base.Role = ItemRole.StaticText;
		_lines = ((lines == null) ? new List<string>() : new List<string>(lines));
	}

	public override string ToSpeech()
	{
		return ToSpeech(verbose: false);
	}

	public override string ToSpeech(bool verbose)
	{
		string text = ((_lines.Count > 0) ? _lines[0] : "");
		if (string.IsNullOrEmpty(base.Label))
		{
			return text;
		}
		if (!string.IsNullOrEmpty(text))
		{
			return base.Label + ": " + text;
		}
		return base.Label;
	}

	public string ReadNextLine()
	{
		_curLine++;
		if (_curLine >= _lines.Count)
		{
			_curLine = _lines.Count - 1;
			return null;
		}
		return _lines[_curLine];
	}

	public string ReadPrevLine()
	{
		if (_curLine <= 0)
		{
			_curLine = 0;
			return null;
		}
		_curLine--;
		return _lines[_curLine];
	}

	public string ReadCurrentLine()
	{
		if (_curLine < 0 || _curLine >= _lines.Count)
		{
			return "";
		}
		return _lines[_curLine];
	}

	public string ReadAllLines()
	{
		return string.Join(". ", _lines.ToArray());
	}

	public void Reset()
	{
		_curLine = 0;
	}
}
