using System;
using System.Text;
using System.Text.RegularExpressions;
using PlagueIncAccess.Speech;

namespace PlagueIncAccess;

public static class AccessibilityUtils
{
	private static bool s_logEnabled;

	private static readonly Regex s_boldLinesRegex = new Regex("^<b>.*</b>$");

	private static readonly Regex s_htmlTagsRegex = new Regex("<[^>]*>");

	private static readonly Regex s_nguiColourOpen = new Regex("\\[[0-9a-fA-F]{6,8}\\]");

	private static readonly Regex s_nguiColourClose = new Regex("\\[-\\]");

	private static readonly Regex s_localisationTagRegex = new Regex("\\b[A-Za-z][A-Za-z0-9]*(?:_[A-Za-z0-9]+)+\\b");

	public static Action<string> DebugSink { get; set; }

	public static Action<string> ErrorSink { get; set; }

	public static void EnableLogs(bool enabled)
	{
		s_logEnabled = enabled;
	}

	public static void LogDebug(string text)
	{
		if (!s_logEnabled)
		{
			return;
		}
		try
		{
			DebugSink?.Invoke(text);
		}
		catch
		{
		}
	}

	public static void LogFatalError(Exception e)
	{
		try
		{
			ErrorSink?.Invoke("FATAL ERROR - UNCAUGHT EXCEPTION");
			ErrorSink?.Invoke(e.Message);
			ErrorSink?.Invoke(e.Source);
			ErrorSink?.Invoke(e.StackTrace);
		}
		catch
		{
		}
	}

	public static string ResolveLocalisationTags(string text)
	{
		if (string.IsNullOrEmpty(text) || text.IndexOf('_') < 0)
		{
			return text;
		}
		try
		{
			return s_localisationTagRegex.Replace(text, delegate(Match m)
			{
				string text2 = Loc.Resolve(m.Value);
				return string.IsNullOrEmpty(text2) ? m.Value : text2;
			});
		}
		catch
		{
			return text;
		}
	}

	public static string CurateText(string text)
	{
		try
		{
			if (string.IsNullOrEmpty(text))
			{
				return string.Empty;
			}
			LogDebug("CT Before: " + text);
			// Some game texts carry the two characters \\ and n where a line should end.
			text = text.Replace("\\n", "\n").Trim();
			text = PlagueIncAccess.Plugin.PopWords.NamePoints(text);
			text = FixWeirdText(text);
			text = HandleNewLines(text);
			text = HandleSequentialBolds(text);
			text = RemoveHTMLTags(text);
			text = RemoveLooseFormattingTags(text);
			text = RemoveReadOnlyCharacters(text);
			text = FixForwardSlashes(text);
			text = ResolveLocalisationTags(text);
			text = CapitalizeSentences(text);
			text = RemoveUnderscores(text);
			text = CollapsePeriods(text);
			text = NormalizeSpaces(text);
			text = text.Trim();
			text = ExpandPlusSigns(text);
			text = ConvertNumbersToWrittenNumbers(text);
			if (text.Length == 0)
			{
				return text;
			}
			text = AddPeriodIfNeeded(text);
			LogDebug("CT After: " + text);
			return text;
		}
		catch (Exception e)
		{
			LogFatalError(e);
			return string.Empty;
		}
	}

	private static string CapitalizeSentences(string text)
	{
		StringBuilder stringBuilder = new StringBuilder(text.Length);
		bool flag = true;
		for (int i = 0; i < text.Length; i++)
		{
			if (flag && char.IsLetterOrDigit(text[i]))
			{
				stringBuilder.Append(char.ToUpper(text[i]));
				flag = false;
			}
			else
			{
				stringBuilder.Append(text[i]);
			}
			if (text[i] == '.' || text[i] == '?' || text[i] == '!' || text[i] == ';')
			{
				flag = true;
			}
		}
		return stringBuilder.ToString();
	}

	private static string CollapsePeriods(string text)
	{
		return text.Replace("...", ".").Replace("..", ".");
	}

	private static string RemoveUnderscores(string text)
	{
		return text.Replace("_", " ");
	}

	private static string NormalizeSpaces(string text)
	{
		StringBuilder stringBuilder = new StringBuilder();
		bool flag = false;
		foreach (char c in text)
		{
			if (c == ' ')
			{
				if (!flag)
				{
					stringBuilder.Append(c);
				}
				flag = true;
			}
			else
			{
				flag = false;
				stringBuilder.Append(c);
			}
		}
		return stringBuilder.ToString();
	}

	private static string AddPeriodIfNeeded(string text)
	{
		if (text.EndsWith(".") || text.EndsWith(".\"") || text.EndsWith("!") || text.EndsWith("?"))
		{
			return text;
		}
		return text + ".";
	}

	private static string FixWeirdText(string text)
	{
		return text.Replace("DNA POINTS", "DNA points").Replace("EVOLVED", "Evolved").Replace("PLAGUE INC", "Plague Inc");
	}

	private static string HandleNewLines(string text)
	{
		string[] array = text.Split('\n');
		if (array.Length <= 1)
		{
			return text;
		}
		StringBuilder stringBuilder = new StringBuilder();
		for (int i = 0; i < array.Length - 1; i++)
		{
			string text2 = array[i];
			if (s_boldLinesRegex.IsMatch(text2))
			{
				stringBuilder.Append(text2 + ". ");
			}
			else
			{
				stringBuilder.Append(text2 + " ");
			}
		}
		stringBuilder.Append(array[array.Length - 1]);
		return stringBuilder.ToString();
	}

	private static string RemoveHTMLTags(string text)
	{
		return s_htmlTagsRegex.Replace(text, "");
	}

	private static string HandleSequentialBolds(string text)
	{
		return text.Replace("</b> <b>", "</b>. <b>");
	}

	private static string RemoveLooseFormattingTags(string text)
	{
		text = text.Replace("[X]", "").Replace("[x]", "");
		text = s_nguiColourOpen.Replace(text, "");
		text = s_nguiColourClose.Replace(text, "");
		text = text.Replace("[b]", "").Replace("[/b]", "").Replace("[i]", "")
			.Replace("[/i]", "")
			.Replace("[u]", "")
			.Replace("[/u]", "")
			.Replace("[s]", "")
			.Replace("[/s]", "")
			.Replace("[sub]", "")
			.Replace("[/sub]", "")
			.Replace("[sup]", "")
			.Replace("[/sup]", "");
		return text;
	}

	private static string RemoveReadOnlyCharacters(string text)
	{
		return text.Replace("*", "");
	}

	private static string FixForwardSlashes(string text)
	{
		return text.Replace("/", " ");
	}

	private static string ExpandPlusSigns(string text)
	{
		StringBuilder stringBuilder = new StringBuilder();
		for (int i = 0; i < text.Length; i++)
		{
			char c = text[i];
			if (c == '+' || c == '-')
			{
				bool flag = true;
				switch (c)
				{
				case '+':
					if (stringBuilder.Length > 0 && stringBuilder[stringBuilder.Length - 1] != ' ')
					{
						stringBuilder.Append(' ');
					}
					stringBuilder.Append("plus");
					break;
				case '-':
					if (i > 0 && i < text.Length - 1 && text[i - 1] == ' ' && text[i + 1] != ' ')
					{
						stringBuilder.Append("minus");
					}
					else
					{
						flag = false;
					}
					break;
				}
				if (flag)
				{
					int num = i + 1;
					if (num <= text.Length - 1 && text[num] != ' ')
					{
						stringBuilder.Append(' ');
					}
				}
				else
				{
					stringBuilder.Append(c);
				}
			}
			else
			{
				stringBuilder.Append(c);
			}
		}
		return stringBuilder.ToString();
	}

	private static string ConvertNumbersToWrittenNumbers(string text)
	{
		StringBuilder stringBuilder = new StringBuilder();
		string[] array = text.Split(' ');
		for (int i = 0; i < array.Length; i++)
		{
			string text2 = array[i];
			StringBuilder stringBuilder2 = new StringBuilder();
			if (i > 0)
			{
				stringBuilder.Append(' ');
			}
			if (text2.Length > 1 && text2[text2.Length - 1] == '.')
			{
				stringBuilder2.Append(text2[text2.Length - 1]);
				text2 = text2.Substring(0, text2.Length - 1);
			}
			if (int.TryParse(text2, out var result))
			{
				stringBuilder.Append(NumberToWordsConverter.Convert(result));
			}
			else
			{
				stringBuilder.Append(text2);
			}
			stringBuilder.Append(stringBuilder2);
		}
		return stringBuilder.ToString();
	}
}
