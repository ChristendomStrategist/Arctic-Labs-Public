using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace UnfairFlipsAccess;

internal static class MessageWatcher
{
	private static List<string> _lastVisible = new List<string>();

	private static float _nextPoll;

	private static bool _primed;

	private const float PollSeconds = 0.25f;

	public static void Reset()
	{
		_lastVisible = new List<string>();
		_nextPoll = 0f;
		_primed = false;
	}

	public static void Tick()
	{
		if (!GameBinding.Ready)
		{
			return;
		}
		float realtimeSinceStartup = Time.realtimeSinceStartup;
		if (realtimeSinceStartup < _nextPoll)
		{
			return;
		}
		_nextPoll = realtimeSinceStartup + 0.25f;
		try
		{
			string[] array = GameBinding.VisibleMessages();
			List<string> list = new List<string>();
			if (array != null)
			{
				string[] array2 = array;
				foreach (string text in array2)
				{
					if (!string.IsNullOrEmpty(text))
					{
						string text2 = Strip(text);
						if (text2.Length != 0 && !IsFlipResultCard(text2))
						{
							list.Add(text2);
						}
					}
				}
			}
			if (!_primed)
			{
				_primed = true;
				_lastVisible = list;
				return;
			}
			for (int j = 0; j < list.Count; j++)
			{
				if (!_lastVisible.Contains(list[j]))
				{
					Speech.Say(list[j], interrupt: false);
					ModLog.Info("message: " + list[j]);
				}
			}
			_lastVisible = list;
		}
		catch (Exception e)
		{
			ModLog.Error("MessageWatcher.Tick", e);
		}
	}

	private static bool IsFlipResultCard(string clean)
	{
		if (clean == "TAILS")
		{
			return true;
		}
		if (!clean.StartsWith("HEADS", StringComparison.Ordinal))
		{
			return false;
		}
		for (int i = 5; i < clean.Length; i++)
		{
			if (clean[i] != '!')
			{
				return false;
			}
		}
		return true;
	}

	internal static string Strip(string s)
	{
		if (string.IsNullOrEmpty(s))
		{
			return string.Empty;
		}
		StringBuilder stringBuilder = new StringBuilder(s.Length);
		bool flag = false;
		string text = s;
		foreach (char c in text)
		{
			switch (c)
			{
			case '<':
				flag = true;
				continue;
			case '>':
				flag = false;
				continue;
			}
			if (!flag)
			{
				stringBuilder.Append(c);
			}
		}
		StringBuilder stringBuilder2 = new StringBuilder(stringBuilder.Length);
		bool flag2 = false;
		text = stringBuilder.ToString();
		foreach (char c2 in text)
		{
			if (char.IsWhiteSpace(c2))
			{
				if (!flag2 && stringBuilder2.Length > 0)
				{
					stringBuilder2.Append(' ');
				}
				flag2 = true;
			}
			else
			{
				stringBuilder2.Append(c2);
				flag2 = false;
			}
		}
		return stringBuilder2.ToString().Trim();
	}
}
